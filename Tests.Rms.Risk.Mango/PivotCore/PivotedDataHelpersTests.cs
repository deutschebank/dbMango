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
using Rms.Risk.Mango.Pivot.Core;

namespace Tests.Rms.Risk.Mango.PivotCore;

[TestFixture]
internal class PivotedDataHelpersTests
{
    [Test]
    public void CopyToCsv_WritesHeadersAndQuotesTextValues()
    {
        var data = Data();

        Assert.That(data.CopyToCsv().Replace("\r", ""), Is.EqualTo("Name,Count\n\"dbMango\",2\n"));
    }

    [Test]
    public void WriteToCsv_AppliesConfiguredNumericFormat()
    {
        var writer = new StringWriter();

        var count = Data().WriteToCsv(writer, formats: new() { ["Count"] = "0.00" });

        Assert.That(count, Is.EqualTo(1));
        Assert.That(writer.ToString().Replace("\r", ""), Is.EqualTo("Name,Count\n\"dbMango\",2.00\n"));
    }

    [Test]
    public void WriteToCsv_CanOmitHeader()
    {
        var writer = new StringWriter();

        Data().WriteToCsv(writer, writeHeader: false);

        Assert.That(writer.ToString().Replace("\r", ""), Is.EqualTo("\"dbMango\",2\n"));
    }

    private static ArrayBasedPivotData Data()
    {
        var data = new ArrayBasedPivotData(["Name", "Count"]);
        data.Add(["dbMango", 2d]);
        return data;
    }
}
