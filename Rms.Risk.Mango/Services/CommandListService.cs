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
using System.Net;
using Microsoft.AspNetCore.Components;
using MongoDB.Bson;
using Rms.Risk.Mango.Pivot.Core.MongoDb;

namespace Rms.Risk.Mango.Services;

/// <summary>A MongoDB command and its server-provided description.</summary>
/// <param name="Name">Command name.</param>
/// <param name="Description">HTML-encoded server help with formatted line breaks; empty when help is absent.</param>
/// <param name="AdminOnly">Whether the command requires an admin database; conservatively true when unspecified.</param>
public record CommandDef(string Name, MarkupString Description, bool AdminOnly);

/// <summary>Provides the server's MongoDB command list.</summary>
public interface ICommandListService
{
    /// <summary>Fetches a new read-only command snapshot from the supplied administration service on every call.</summary>
    /// <exception cref="InvalidOperationException">The server response contains malformed command metadata.</exception>
    Task<IReadOnlyCollection<CommandDef>> GetCommands(IMongoDbDatabaseAdminService admin, CancellationToken token);
}

internal class CommandListService : ICommandListService
{
    public async Task<IReadOnlyCollection<CommandDef>> GetCommands(IMongoDbDatabaseAdminService admin, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(admin);
        token.ThrowIfCancellationRequested();
        var doc = await admin.RunCommand(new BsonDocument("listCommands", 1), null, token);
        token.ThrowIfCancellationRequested();
        if (doc is null || !doc.TryGetValue("commands", out var commands) || !commands.IsBsonDocument)
            throw new InvalidOperationException("MongoDB listCommands response must contain a 'commands' document.");

        var result = new List<CommandDef>();
        foreach (var command in commands.AsBsonDocument.Elements)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(command.Name) || !command.Value.IsBsonDocument)
                throw new InvalidOperationException($"MongoDB listCommands entry 'commands.{command.Name}' must have a non-empty name and a metadata document.");

            var metadata = command.Value.AsBsonDocument;
            var help = string.Empty;
            if (metadata.TryGetValue("help", out var helpValue))
            {
                if (!helpValue.IsString)
                    throw new InvalidOperationException($"MongoDB listCommands field 'commands.{command.Name}.help' must be a string when present.");
                help = helpValue.AsString;
            }

            var adminOnly = true;
            if (metadata.TryGetValue("adminOnly", out var adminOnlyValue))
            {
                if (!adminOnlyValue.IsBoolean)
                    throw new InvalidOperationException($"MongoDB listCommands field 'commands.{command.Name}.adminOnly' must be a boolean when present.");
                adminOnly = adminOnlyValue.AsBoolean;
            }

            var encodedHelp = WebUtility.HtmlEncode(help).Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "<br/>");
            result.Add(new(command.Name, new MarkupString(encodedHelp), adminOnly));
        }

        return result.AsReadOnly();
    }
}