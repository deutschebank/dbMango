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
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using MongoDB.Bson;
using Moq;
using Rms.Risk.Mango.Components.Commands;
using Rms.Risk.Mango.Components.JForms;
using Rms.Risk.Mango.Interfaces;
using Rms.Risk.Mango.Pivot.Core.MongoDb;
using Rms.Risk.Mango.Services;

namespace Tests.Rms.Risk.Mango.Commands;

[TestFixture]
internal class CommandFormTests
{
    [Test]
    public async Task InvalidDraftClearsThePreviouslyExecutableCommand()
    {
        var session = new Mock<IUserSession>();
        session.SetupGet(x => x.DatabaseInstance).Returns("db");
        session.SetupGet(x => x.DatabaseConfig).Returns(new MongoDbConfigRecord { MongoDbDatabase = "db" });
        var activator = new CapturingActivator();
        await using var services = new ServiceCollection().AddLogging()
            .AddSingleton(session.Object).AddSingleton(Mock.Of<IJSRuntime>()).AddSingleton<IComponentActivator>(activator).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var definition = CommandCatalog.Guided.Single(x => x.Command == "distinct");
            var parameters = new CmdBase.CommandParams("Distinct values", CmdType.Read, _ => { }) { Guided = definition };
            await renderer.RenderComponentAsync<CmdGuided>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Collection"] = "trades", ["Parameters"] = parameters
            }));
            var component = activator.Components.OfType<CmdGuided>().Single();
            var change = typeof(CmdGuided).GetMethod("Change", BindingFlags.Instance | BindingFlags.NonPublic)!;
            change.Invoke(component, [definition.Inputs.Single(x => x.Key == "key"), "Desk"]);
            Assert.That(parameters.CanExecute, Is.True);
            Assert.That(BsonDocument.Parse(parameters.CommandJson)["key"].AsString, Is.EqualTo("Desk"));
            change.Invoke(component, [definition.Inputs.Single(x => x.Key == "query"), "{invalid"]);
            Assert.That(parameters.CanExecute, Is.False);
            Assert.That(parameters.CommandJson, Is.Empty, "Never execute the previous valid filter after an invalid edit.");
            change.Invoke(component, [definition.Inputs.Single(x => x.Key == "query"), "{}"]);
            Assert.That(parameters.CanExecute, Is.True);
        });
    }

    [Test]
    public void JsonTemplateDoesNotSilentlyKeepTheOldValue()
    {
        var template = new TemplateRec
        {
            Parameters = [new() { Name = "Filter", Type = "json", Path = "$.filter", Text = "{invalid" }]
        };
        Assert.Throws<FormatException>(() => template.UpdateCommand("""{"filter":{"old":true}}"""));
    }

    private sealed class CapturingActivator : IComponentActivator
    {
        internal List<IComponent> Components { get; } = [];
        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
