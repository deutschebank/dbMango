/* 
 *                                dbMango
 *
 * Copyright 2025 Deutsche Bank AG
 * SPDX-License-Identifier: Apache-2.0
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Authorization;
using MongoDB.Bson;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pages.Admin;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.UI.Controls;
using Rms.Risk.Mango.Services;
using Rms.Risk.Mango.Services.Security;
using System.Collections;

namespace Rms.Risk.Mango.Pages.User;

/// <summary>Opens pivot cell documents and handles authorized edits or deletion.</summary>
/// <param name="auth">Authorization service.</param>
/// <param name="schemaLoader">Collection schema loader.</param>
/// <param name="userSession">Current user session.</param>
/// <param name="modal">Dialog service.</param>
/// <param name="invokeAsync">Dispatcher for UI updates.</param>
/// <param name="showError">Callback for reporting document errors.</param>
public class CellClickHelper(
    IAuthorizationService         auth,
    ISchemaLoader                 schemaLoader,
    IUserSession                  userSession,
    IModalService                 modal,
    Func<Func<Task>, Task>        invokeAsync,
    Func<BsonValue, string, Task> showError
    )
{
    /// <summary>Gets or sets the operation timeout in seconds.</summary>
    public string Timeout { get; set; } = "20";

    /// <summary>Displays the clicked row as a document and applies permitted changes.</summary>
    public async Task<bool> OnCellClick(string collection, List<BsonDocument>  resultBson, IPivotedData data, int row, string columnName)
    {
        try
        {
            BsonDocument bson;
            var enableWrite = false;
            BsonDocument? schema = null;
            BsonValue? oldId = null;

            var id = TableControl.GetValue(data, "_id", row);
            var r = id == null ? null : resultBson.FirstOrDefault(x => x["_id"].ToString() == id.ToString());
            var title = ToBsonValue(id).ToString() ?? "Document";

            if (r == null)
            {
                bson = PivotRowToBson(data, row);
            }
            else
            {
                bson = r;
                oldId = bson["_id"];

                var authRes = await auth.AuthorizeAsync(
                    userSession.User.GetUser(),
                    userSession.Database,
                    [new WriteAccessRequirement()]);

                enableWrite = authRes.Succeeded;

                if (enableWrite)
                {
                    try
                    {
                        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                        schema = await schemaLoader.LoadSchema(userSession.Collection, cts.Token);
                    }
                    catch
                    {
                        schema = null;
                    }
                }

            }

            var res = await Find.ShowBsonDialog(modal, title, bson, schema, enableWrite);
            if (res == null)
                return true;

            if (enableWrite && oldId != null)
            {
                if (res.Value.ShouldUpdate)
                {
                    bson = BsonDocument.Parse(res.Value.Json);
                    await OnUpdate(collection, oldId, bson);
                }
                else
                    await OnDelete(collection, oldId);
            }
        }
        catch (Exception e)
        {
            await ModalDialogUtils.ShowExceptionDialog(modal, "Error", e);
        }
        return true;
    }

    private static BsonDocument PivotRowToBson(IPivotedData data, int row)
    {
        var bson = new BsonDocument();

        foreach (var (header, col) in data.Headers.Select((h, i) => (h, i)))
        {
            var value = data.Get(col, row);
            bson[header] = ToBsonValue(value);
        }

        return bson;
    }

    private static BsonValue ToBsonValue(object? value)
    {
        if (value == null)
            return BsonNull.Value;

        if (value is BsonValue bsonValue)
            return bsonValue;

        if (value is IDictionary dictionary)
        {
            var doc = new BsonDocument();
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = entry.Key.ToString();
                if (string.IsNullOrWhiteSpace(key))
                    continue;

                doc[key] = ToBsonValue(entry.Value);
            }
            return doc;
        }

        if (value is IEnumerable enumerable and not string)
        {
            var arr = new BsonArray();
            foreach (var item in enumerable)
            {
                arr.Add(ToBsonValue(item));
            }
            return arr;
        }

        return BsonValue.Create(value);
    }

    private async Task OnDelete(string collection, BsonValue id)
    {
        var ticket = await Shell.CanExecuteCommand(userSession, invokeAsync, modal);
        if (string.IsNullOrWhiteSpace(ticket))
            return;

        var r = await ModalDialogUtils.ShowConfirmationDialog(modal, $"Delete {id}", "Are you sure to delete document?");
        if (r.Cancelled)
            return;

        var command = BsonDocument.Parse($@"{{
     ""delete"": ""{collection}"",
     ""deletes"": [{{
        ""q"": {{  }},
        ""limit"": 1
     }}]
}}");

        var idDoc = new BsonDocument
        {
            ["_id"] = id
        };

        command["deletes"][0]["q"] = idDoc;

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(int.Parse(Timeout)));
        Shell.UpdateComment(command, ticket, userSession.User.GetEmail());

        var res = await userSession.MongoDbAdmin.RunCommand(command, cts.Token);
        var deleted = res["n"].ToInt32();
        if (deleted != 1)
        {
            await showError( id,
                res.ToJson(new() { Indent = true }) +
                "\n------------------------------------------------------------------\n" +
                command.ToJson(new() { Indent = true })
                );
        }
        else
            await ModalDialogUtils.ShowInfoDialog(modal, $"Delete {id}", "Success");
    }

    private async Task OnUpdate(string collection, BsonValue id, BsonDocument newBson)
    {
        var ticket = await Shell.CanExecuteCommand(userSession, invokeAsync, modal);
        if (string.IsNullOrWhiteSpace(ticket))
            return;

        var r = await ModalDialogUtils.ShowConfirmationDialog(modal, $"Update {id}", "Are you sure to update document?");
        if (r.Cancelled)
            return;

        var command = BsonDocument.Parse($@"{{
    update: ""{collection}"",
    updates: [
       {{
         q: {{ }},
         u: {{ }},
         upsert: false,
         multi: false,
       }}
    ],
    ordered: false,
    bypassDocumentValidation: false
}}");

        var idDoc = new BsonDocument
        {
            ["_id"] = id
        };

        command["updates"][0]["q"] = idDoc;
        command["updates"][0]["u"] = newBson;

        Shell.UpdateComment(command, ticket, userSession.User.GetEmail());

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(int.Parse(Timeout)));
        var res = await userSession.MongoDbAdmin.RunCommand(command, cts.Token);

        var modified = res["nModified"].ToInt32();
        if (modified != 1)
        {
            await showError(id,
                res.ToJson(new() { Indent = true }) +
                "\n------------------------------------------------------------------\n" +
                command.ToJson(new() { Indent = true })
                );

        }
        else
            await ModalDialogUtils.ShowInfoDialog(modal, $"Update {id}", "Success");
    }

}
