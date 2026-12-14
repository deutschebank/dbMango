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
using Rms.Risk.Mango.Language.Parsers;

namespace Tests.Rms.Risk.Mango.Language;

[TestFixture]
internal class SyntaxErrorExceptionTests
{
    [Test]
    public void DetailedConstructorPreservesDiagnosticContext()
    {
        var innerException = new InvalidOperationException("inner");

        var exception = new SyntaxErrorException("parser", 4, 12, "unexpected token", "}", innerException);

        Assert.Multiple(() =>
        {
            Assert.That(exception.Component, Is.EqualTo("parser"));
            Assert.That(exception.Line, Is.EqualTo(4));
            Assert.That(exception.Position, Is.EqualTo(12));
            Assert.That(exception.Symbol, Is.EqualTo("}"));
            Assert.That(exception.InnerException, Is.SameAs(innerException));
            Assert.That(exception.Message, Is.EqualTo("Syntax error in parser: line 4 position 12: unexpected token"));
        });
    }

    [Test]
    public void SummaryConstructorUsesDefaultLocation()
    {
        var exception = new SyntaxErrorException("lexer", "invalid character");

        Assert.Multiple(() =>
        {
            Assert.That(exception.Component, Is.EqualTo("lexer"));
            Assert.That(exception.Line, Is.Zero);
            Assert.That(exception.Position, Is.Zero);
            Assert.That(exception.Symbol, Is.Null);
            Assert.That(exception.Message, Is.EqualTo("Syntax error in lexer: invalid character"));
        });
    }
}
