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
namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class AggregationParserValidationTests
{
    [Test]
    public void RootJsonObjectThrowsInvalidCastException()
    {
        Assert.That(
            () => LanguageParser.ParseAggregationJsonToAST("collection", "{ \"$match\": {} }"),
            Throws.TypeOf<InvalidCastException>());
    }

    [Test]
    public void EachPipelineStageMustBeAnObject()
    {
        Assert.That(
            () => LanguageParser.ParseAggregationJsonToAST("collection", "[1]"),
            Throws.Exception.With.Message.EqualTo("Json object expected as stage"));
    }

    [Test]
    public void RecognizedStagesRequireObjectBodies()
    {
        Assert.That(
            () => LanguageParser.ParseAggregationJsonToAST("collection", "[{ \"$sort\": [] }]"),
            Throws.Exception.With.Message.EqualTo("Json object expected as body of $sort stage"));
    }

    [Test]
    public void LookupRequiresAllMandatoryFields()
    {
        var exception = Assert.Throws<Exception>(
            () => LanguageParser.ParseAggregationJsonToAST("collection", "[{ \"$lookup\": { \"from\": \"customers\" } }]"));

        Assert.That(exception!.Message, Does.StartWith("Invalid lookup stage:"));
    }

    [TestCase("{ \"$add\": 1 }")]
    [TestCase("{ \"$add\": [] }")]
    [TestCase("{ \"$add\": [1] }")]
    public void ExpressionOperationsValidateParameterShape(string operation)
    {
        Assert.That(
            () => LanguageParser.ParseAggregationJsonToAST("collection", $"[{{ \"$match\": {{ \"value\": {operation} }} }}]"),
            Throws.Exception);
    }
}
