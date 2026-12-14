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

/// <summary>Represents an ordered sequence of aggregation stages.</summary>
public class AstPipeline : AstNodeBase
{
    /// <summary>An empty pipeline instance.</summary>
    public static readonly AstPipeline None = new();

    /// <summary>Creates an empty pipeline.</summary>
    public AstPipeline()
    {
    }

    /// <summary>Creates a pipeline containing the supplied stages in order.</summary>
    public AstPipeline(IEnumerable<AstStage> stages)
    {
        foreach (var stage in stages)
            Add(stage);
    }

    /// <summary>Gets the pipeline stages in order.</summary>
    public IReadOnlyList<AstStage> Stages => Children.OfType<AstStage>().ToList();

    /// <inheritdoc />
    public override void Append(StringBuilder sb, int indent)
    {
        foreach (var stage in Stages)
            stage.Append(sb, indent);
    }

    /// <inheritdoc />
    public override JsonNode? AsJson() => new JsonArray([.. Stages.Select(x => x.AsJson())]);
}
