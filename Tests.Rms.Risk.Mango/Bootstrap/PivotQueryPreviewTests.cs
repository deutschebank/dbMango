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
 * Unless required by applicable law or agreed to in in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */
using System.Reflection;
using Blazored.Modal;
using Blazored.Modal.Services;
using Microsoft.AspNetCore.Components;
using Moq;
using Rms.Risk.Mango.Pivot.Core;
using Rms.Risk.Mango.Pivot.Core.Models;
using Rms.Risk.Mango.Pivot.UI.Pivot;

namespace Tests.Rms.Risk.Mango.Bootstrap;

[TestFixture]
internal class PivotQueryPreviewTests
{
    [TestCase("Forge: trades", "trades")]
    [TestCase("forge: trade data", "trade data")]
    [TestCase("trades", "trades")]
    [TestCase("other: trades", "other: trades")]
    public async Task QueryPreviewUsesSelectedCollection(string collection, string expectedCollection)
    {
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(ModalResult.Ok()));
        ModalParameters? parameters = null;
        modal.Setup(x => x.Show<MessageBoxQueryComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Callback<string, ModalParameters, ModalOptions>((_, p, _) => parameters = p)
            .Returns(reference.Object);

        var query = new PivotQueryComponent { Modal = modal.Object };
        Func<string, PivotDefinition, FilterExpressionTree.ExpressionGroup?, CancellationToken, Task<string>> getQueryText =
            (_, _, _, _) => Task.FromResult("[{\"$match\":{\"status\":\"active\"}}]");
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Pivot"] = new PivotDefinition(),
            ["PivotService"] = Mock.Of<IPivotTableDataSource>(),
            ["Collection"] = collection,
            ["GetQueryText"] = getQueryText
        }).SetParameterProperties(query);
        await (Task)typeof(PivotQueryComponent).GetMethod("RevealTheQuery", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(query, null)!;

        Assert.That(parameters, Is.Not.Null);
        var dialog = new MessageBoxQueryComponent();
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Collection"] = parameters!.Get<string>("Collection"),
            ["TextJson"] = parameters.Get<string>("TextJson")
        }).SetParameterProperties(dialog);
        typeof(MessageBoxQueryComponent).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dialog, null);

        Assert.That(dialog.Text, Does.StartWith($"FROM \"{expectedCollection}\" PIPELINE"));
        Assert.That(dialog.Text, Does.Contain("status"));
    }

    [Test]
    public async Task QueryPreviewKeepsCollectionUsedToGenerateQuery()
    {
        var modal = new Mock<IModalService>();
        var reference = new Mock<IModalReference>();
        reference.SetupGet(x => x.Result).Returns(Task.FromResult(ModalResult.Ok()));
        ModalParameters? parameters = null;
        modal.Setup(x => x.Show<MessageBoxQueryComponent>(It.IsAny<string>(), It.IsAny<ModalParameters>(), It.IsAny<ModalOptions>()))
            .Callback<string, ModalParameters, ModalOptions>((_, p, _) => parameters = p)
            .Returns(reference.Object);

        var pendingQuery = new TaskCompletionSource<string>();
        Func<string, PivotDefinition, FilterExpressionTree.ExpressionGroup?, CancellationToken, Task<string>> getQueryText =
            (_, _, _, _) => pendingQuery.Task;
        var query = new PivotQueryComponent { Modal = modal.Object };
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Pivot"] = new PivotDefinition(),
            ["PivotService"] = Mock.Of<IPivotTableDataSource>(),
            ["Collection"] = "Forge: first",
            ["GetQueryText"] = getQueryText
        }).SetParameterProperties(query);

        var reveal = (Task)typeof(PivotQueryComponent).GetMethod("RevealTheQuery", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(query, null)!;
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["Collection"] = "Forge: second" })
            .SetParameterProperties(query);
        pendingQuery.SetResult("[]");
        await reveal;

        Assert.That(parameters!.Get<string>("Collection"), Is.EqualTo("Forge: first"));
    }

    [Test]
    public void MissingCollectionShowsConversionError()
    {
        var dialog = new MessageBoxQueryComponent();
        ParameterView.FromDictionary(new Dictionary<string, object?> { ["TextJson"] = "[]" })
            .SetParameterProperties(dialog);
        typeof(MessageBoxQueryComponent).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dialog, null);

        var error = typeof(MessageBoxQueryComponent).GetProperty("ErrorMessage", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(dialog) as string;
        Assert.That(error, Does.Contain("A collection name is required"));
        Assert.That(dialog.Text, Is.Empty);
    }

    [Test]
    public void ExistingScriptIsNotChanged()
    {
        const string script = "FROM \"existing\" PIPELINE {\n}";
        var dialog = new MessageBoxQueryComponent();
        ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Collection"] = "Forge: selected",
            ["Text"] = script
        }).SetParameterProperties(dialog);
        typeof(MessageBoxQueryComponent).GetMethod("OnParametersSet", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(dialog, null);

        Assert.That(dialog.Text, Is.EqualTo(script));
    }
}
