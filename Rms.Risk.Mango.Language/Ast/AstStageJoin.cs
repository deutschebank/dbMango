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
namespace Rms.Risk.Mango.Language.Ast;

/// <summary>Represents a lookup stage joining another collection or pipeline.</summary>
public class AstStageJoin : AstStage
{
    /// <summary>Creates an initially empty join stage.</summary>
    public AstStageJoin()
    {

    }

    /// <summary>Creates a join with its collection, output field, conditions, variables and optional pipeline.</summary>
    public AstStageJoin(string collection, string asField, IEnumerable<AstEquivalence> on, IEnumerable<AstLet> let, AstPipeline? pipeline = null)
    {
        Init(collection, asField, on, let, pipeline);
    }

    /// <summary>Sets the collection and output field and adds conditions, variables and an optional pipeline.</summary>
    public void Init(string collection, string asField, IEnumerable<AstEquivalence> on, IEnumerable<AstLet> let, AstPipeline? pipeline = null)
    {
        Collection = collection.Trim('\"');
        AsField = PreprocessFieldName(asField);
        foreach(var x in on)
            Add(x);
        foreach(var x in let)
            Add(x);
        if (pipeline != null)
            Add(pipeline);
    }

    /// <summary>Gets the foreign collection name.</summary>
    public string Collection { get; private set;} = "";
    /// <summary>Gets the field receiving matched documents.</summary>
    public string AsField { get; private set; } = "";

    /// <summary>Gets the join field equivalences.</summary>
    public IReadOnlyList<AstEquivalence> On => Children.OfType<AstEquivalence>().ToList();
    /// <summary>Gets variables passed to the joined pipeline.</summary>
    public IReadOnlyList<AstLet> Let => Children.OfType<AstLet>().ToList();
    /// <summary>Gets the optional joined pipeline.</summary>
    public AstPipeline? Pipeline => Children.OfType<AstPipeline>().FirstOrDefault();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        sb.Append($"{Spaces(indent)}JOIN ");
        if (!string.IsNullOrEmpty(Collection)) sb.Append($"{JsonSerializer.Serialize(Collection)} ");
        sb.Append("AS ");
        AppendField(sb, AsField);
        sb.AppendLine(On.Count > 0 ? " ON" : "");
            
        var first = true;
        foreach (var field in On)
        {
            if ( !first )
                sb.AppendLine(",");
            else
                first = false;

            field.Append(sb, indent + 1);
        }
        if (On.Count > 0) sb.AppendLine();

        if ( Let.Count > 0 )
        {
            sb.AppendLine($"{Spaces(indent+1)}LET");
            for (var index = 0; index < Let.Count; index++)
            {
                if (index > 0) sb.AppendLine(",");
                Let[index].Append(sb, indent + 2);
            }
            sb.AppendLine();
        }

        if( Pipeline != null )
        {
            sb.AppendLine($"{Spaces(indent + 1)}PIPELINE {{");
            Pipeline.Append(sb, indent + 2);
            sb.AppendLine($"{Spaces(indent + 1)}}}");
        }
        if (Options is { Count: > 0 })
        {
            sb.Append(Spaces(indent));
            AppendOptions(sb);
            sb.AppendLine();
        }
    }    

    /// <inheritdoc />
    public override JsonNode? AsJson()
    {
        var body = new JsonObject();
        if (!string.IsNullOrEmpty(Collection)) body["from"] = Collection;
        if (On.FirstOrDefault() is { } eqv)
        {
            body["localField"] = eqv.Left.Name;
            body["foreignField"] = eqv.Right.Name;
        }
        var stage = new JsonObject { ["$lookup"] = body };


        if (!string.IsNullOrWhiteSpace(AsField))
        {
            body.Add( new("as", JsonValue.Create(AsField)) );
        }

        if ( Let?.Count > 0 ) 
        {
            var fields =AstLet.AsJson(Let);
            body.Add( new("let", fields) );
        }

        if ( Pipeline != null ) 
            body.Add( new("pipeline", Pipeline.AsJson()) );

        return ApplyOptions(stage);        
    }

}
