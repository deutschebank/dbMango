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
internal class OperationMappingTests
{
    [TestCase("AND", AstExpressionOperation.OperationType.AND)]
    [TestCase("$or", AstExpressionOperation.OperationType.OR)]
    [TestCase("==", AstExpressionOperation.OperationType.EQ)]
    [TestCase("!=", AstExpressionOperation.OperationType.NEQ)]
    [TestCase(">=", AstExpressionOperation.OperationType.GTE)]
    [TestCase("*", AstExpressionOperation.OperationType.MULTIPLY)]
    public void GetOperationTypeRecognizesScriptAndMongoOperators(string operation, AstExpressionOperation.OperationType expected)
    {
        Assert.That(AstExpressionOperation.GetOperationType(operation), Is.EqualTo(expected));
    }

    [TestCase(AstExpressionOperation.OperationType.AND, "AND", "$and")]
    [TestCase(AstExpressionOperation.OperationType.EQ, "==", "$eq")]
    [TestCase(AstExpressionOperation.OperationType.MINUS, "-", "$subtract")]
    [TestCase(AstExpressionOperation.OperationType.DIVIDE, "/", "$divide")]
    public void OperationMappingsProduceScriptAndMongoForms(AstExpressionOperation.OperationType operation, string scriptOperator, string mongoOperator)
    {
        Assert.Multiple(() =>
        {
            Assert.That(AstExpressionOperation.GetOperationStr(operation), Is.EqualTo(scriptOperator));
            Assert.That(AstExpressionOperation.GetOperationCall(operation), Is.EqualTo(mongoOperator));
        });
    }

    [Test]
    public void GetOperationTypeRejectsUnknownOperator()
    {
        Assert.That(() => AstExpressionOperation.GetOperationType("XOR"), Throws.Exception.With.Message.EqualTo("Invalid operator 'XOR'"));
    }
}
