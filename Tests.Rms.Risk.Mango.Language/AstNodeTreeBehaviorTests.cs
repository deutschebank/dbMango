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
internal class AstNodeTreeBehaviorTests
{
    [Test]
    public void AddingChildSetsParentAndExposesChild()
    {
        var operation = new AstExpressionOperation("+", []);
        var child = new AstExpressionNumber(1);

        operation.Add(child);

        Assert.Multiple(() =>
        {
            Assert.That(operation.Count, Is.EqualTo(1));
            Assert.That(operation.Children.Single(), Is.SameAs(child));
            Assert.That(child.Parent, Is.SameAs(operation));
        });
    }

    [Test]
    public void PropertiesCanBeInheritedOrReadLocally()
    {
        var parent = new AstExpressionOperation("+", []);
        var child = new AstExpressionBrackets(new AstExpressionNumber(1));
        var inheritedChild = new AstExpressionBrackets(new AstExpressionNumber(2));
        parent.Add(child);
        parent.Add(inheritedChild);
        parent.SetProperty("scope", "parent");
        child.SetProperty("scope", "child");

        Assert.Multiple(() =>
        {
            Assert.That(child.GetProperty<string>("scope"), Is.EqualTo("child"));
            Assert.That(inheritedChild.GetProperty<string>("scope"), Is.EqualTo("parent"));
            Assert.That(child.GetProperty<string>("missing", "default"), Is.Null);
            Assert.That(parent.GetProperty<string>("scope"), Is.EqualTo("parent"));
        });
    }
}
