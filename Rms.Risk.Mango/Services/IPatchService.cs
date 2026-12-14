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
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Rms.Risk.Mango.Services;

/// <summary>Stored patch definition and its target databases.</summary>
public class PatchRecord
{
    /// <summary>Gets or sets the patch identifier.</summary>
    [BsonId]
    public BsonObjectId      Id               { get; set; } = new(ObjectId.GenerateNewId());
    /// <summary>Gets or sets the patch name.</summary>
    public string            Name             { get; set; } = "";
    /// <summary>Gets or sets descriptive comments.</summary>
    public string            Comments         { get; set; } = "";
    /// <summary>Gets or sets whether the patch is active.</summary>
    public bool              Active           { get; set; }
    /// <summary>Gets or sets the patch timeout text.</summary>
    public string            Timeout          { get; set; } = "20";
    /// <summary>Gets or sets whether only CRUD commands are allowed.</summary>
    public bool              OnlyCRUDCommands  { get; set; }
    /// <summary>Gets or sets the target databases.</summary>
    public List<DatabaseRec> DatabasesToApply { get; set; } = [];
    /// <summary>Gets or sets the patch stages.</summary>
    public List<StageRec>    Patch            { get; set; } = [new()];
}

/// <summary>Identifies a selectable database and instance.</summary>
public class DatabaseRec
{
    /// <summary>Gets or sets the database name.</summary>
    public string DatabaseName { get; set; } = "";
    /// <summary>Gets or sets the instance name.</summary>
    public string InstanceName { get; set; } = "";
    /// <summary>Gets or sets whether the database is selected.</summary>
    public bool   IsSelected   { get; set; }

    /// <summary>Creates a copy of the database selection.</summary>
    public DatabaseRec Clone() => new() 
    { 
        DatabaseName = DatabaseName, 
        InstanceName = InstanceName, 
        IsSelected   = IsSelected 
    };
}

/// <summary>One optional command stage in a patch.</summary>
public class StageRec
{
    /// <summary>Gets or sets the command text.</summary>
    public string Text { get; set; } = "{\n}";
    /// <summary>Gets or sets whether the stage is enabled.</summary>
    public bool   Use  { get; set; } = true;
}

/// <summary>Stores patch definitions and validates their commands.</summary>
public interface IPatchService
{
    /// <summary>Loads patches, optionally restricting results to active patches.</summary>
    Task<List<PatchRecord>> LoadPatches(bool              activeOnly);
    /// <summary>Saves a patch definition.</summary>
    Task                    SavePatch(PatchRecord         rec);
    /// <summary>Deletes a patch definition.</summary>
    Task                    DeletePatch(PatchRecord       rec);
    /// <summary>Lists databases available at the requested access level.</summary>
    Task<List<DatabaseRec>> LoadDatabasesList(string      accessLevel);
    /// <summary>Validates CRUD restrictions for a patch.</summary>
    void                    CheckCRUDCommands(PatchRecord rec);
    /// <summary>Checks whether a BSON command is a CRUD command.</summary>
    bool                    IsCRUDCommand(BsonDocument    bson);

    /// <summary>Parses JSON and checks whether it represents a CRUD command.</summary>
    bool IsCRUDCommand(string json)
    {
        var bson    = BsonDocument.Parse( json );
        return IsCRUDCommand(bson);
    }

    /// <summary>Checks whether a CRUD-only patch contains only enabled CRUD commands.</summary>
    bool IsCRUDPatch(PatchRecord rec)
    {
        if ( !rec.OnlyCRUDCommands )
            return false;

        foreach (var stage in rec.Patch)
        {
            if (!stage.Use)
                continue;
            if ( !IsCRUDCommand(stage.Text) )
                return false;
        }

        return true;
    }
}