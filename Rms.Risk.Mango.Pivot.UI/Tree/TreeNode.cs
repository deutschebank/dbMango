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
using Microsoft.AspNetCore.Components;

namespace Rms.Risk.Mango.Pivot.UI.Tree;

internal static class TreeNodeCounter
{
    private static int _count;

    public static int GetNew() => Interlocked.Increment(ref _count);
}

/// <summary>A tree node with optional data and custom rendering fragments.</summary>
/// <typeparam name="TItem">Type of data attached to the node.</typeparam>
public class TreeNode<TItem>
{

    /// <summary>Label displayed for the node.</summary>
    public string                Label      { get; set; } = $"New Node {TreeNodeCounter.GetNew()}";
    /// <summary>Data associated with the node.</summary>
    public TItem?                Data       { get; set; }
    /// <summary>Parent node, if any.</summary>
    public TreeNode<TItem>?      Parent     { get; set; }
    /// <summary>Child nodes.</summary>
    public List<TreeNode<TItem>> Children   { get; set; } = [];
    /// <summary>Whether the node is expanded in the tree.</summary>
    public bool                  IsExpanded { get; set; }

    /// <summary>Optional custom renderer for the label.</summary>
    public RenderFragment<TreeNode<TItem>>? LabelFragment { get; set; }
    /// <summary>Optional custom renderer for node contents.</summary>
    public RenderFragment<TreeNode<TItem>>? ContentsFragment { get; set; }

    /// <inheritdoc />
    public override string ToString() => Label;
}