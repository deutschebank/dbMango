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
using Rms.Risk.Mango.Components.JForms;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class JFormValueConverterTests
{
    [TestCase("1", true)]
    [TestCase("true", true)]
    [TestCase("TRUE", true)]
    [TestCase("yes", true)]
    [TestCase("on", true)]
    [TestCase("  On  ", true)]
    [TestCase("0", false)]
    [TestCase("false", false)]
    [TestCase("no", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void ParseBool_RecognizesExpectedTokens(string? input, bool expected)
    {
        Assert.AreEqual(expected, JFormValueConverter.ParseBool(input));
    }

    [Test]
    public void FormatBool_FormatsDefaultAndZeroOneRepresentations()
    {
        Assert.AreEqual("True", JFormValueConverter.FormatBool(true));
        Assert.AreEqual("False", JFormValueConverter.FormatBool(false));
        Assert.AreEqual("1", JFormValueConverter.FormatBool(true, "1", "0"));
        Assert.AreEqual("0", JFormValueConverter.FormatBool(false, "1", "0"));
    }
}
