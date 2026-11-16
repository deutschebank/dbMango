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
using System.Text.RegularExpressions;

namespace Rms.Risk.Mango.Language.Ast;

/// <summary>Base node for the AFH abstract syntax tree.</summary>
public abstract partial class AstNodeBase
{
    private readonly Lazy<List<AstNodeBase>>          _children   = new();
    private readonly Lazy<Dictionary<string, object>> _properties = new();
    
    /// <summary>Whether the node has no children.</summary>
    public bool                       Empty    => Count == 0;
    /// <summary>Number of child nodes.</summary>
    public int                        Count    => _children.IsValueCreated ? _children.Value.Count : 0;
    /// <summary>Child nodes in insertion order.</summary>
    public IReadOnlyList<AstNodeBase> Children => _children.Value;
    /// <summary>Parent node, if attached to a tree.</summary>
    public AstNodeBase?               Parent   { get; set; } = null;


    /// <summary>Adds a child and assigns its parent to this node.</summary>
    public void Add(AstNodeBase child)
    {
        _children.Value.Add(child);
        child.Parent = this;
    }

    /// <summary>Stores an auxiliary named property on this node.</summary>
    public void SetProperty(string name, object value) => _properties.Value[name] = value;

    /// <summary>Gets a named property, optionally searching ancestor nodes.</summary>
    /// <typeparam name="T">Expected property type.</typeparam>
    /// <param name="name">Property name.</param>
    /// <param name="defaultValue">Value returned when the property is absent.</param>
    /// <param name="checkParent">Whether to search ancestor nodes.</param>
    /// <returns>The stored value or the supplied default.</returns>
    public T? GetProperty<T>(string name, T? defaultValue = default(T), bool checkParent = true )
    {
        if (_properties.IsValueCreated && _properties.Value.TryGetValue(name, out var v))
            return (T)v;

        if (Parent == null || !checkParent)
            return defaultValue;

        return Parent.GetProperty<T>(name);
    }

    /// <inheritdoc />
    public override string ToString() => AsText();

    /// <summary>Renders this node as AFH text.</summary>
    public string AsText()
    {
        var sb = new StringBuilder();
        Append(sb, 0);
        return sb.ToString();
    }

    /// <summary>Appends this node's AFH representation at the specified indentation level.</summary>
    /// <param name="sb">Builder receiving the rendered text.</param>
    /// <param name="indent">Indentation level.</param>
    public abstract void Append(StringBuilder sb, int indent);
    /// <summary>Converts this node to its MongoDB JSON representation.</summary>
    public abstract JsonNode? AsJson();

    /// <summary>Returns two spaces per indentation level.</summary>
    protected static string Spaces(int indent)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < indent; i++)
            sb.Append("  ");
        return sb.ToString();
    }

    [GeneratedRegex("^[a-zA-Z_][a-zA-Z0-9_]+$")]
    private static partial Regex SimpleVarNameRegex();

    [GeneratedRegex("^[a-zA-Z_][a-zA-Z0-9_.]+$")]
    private static partial Regex ComplexVarNameRegex();

    /// <summary>Removes surrounding quotes and leading dollar signs from a field name.</summary>
    protected static string PreprocessFieldName(string? name)
        => name?.Trim('\"').Trim('\'').TrimStart('$') ?? "";

    /// <summary>Appends a field reference using the appropriate AFH notation.</summary>
    protected static void AppendField(StringBuilder sb, string name)
    {
        if ( SimpleVarNameRegex().IsMatch(name) )
            sb.Append(name);
        else if ( ComplexVarNameRegex().IsMatch(name) )
            sb.Append($"${name}");    
        else
            sb.Append($"\'{name}'");    
    }

    /// <summary>Appends a field name, quoting names outside the simple identifier pattern.</summary>
    protected static void AppendFieldName(StringBuilder sb, string name)
    {
        if ( SimpleVarNameRegex().IsMatch(name) )
            sb.Append(name);
        else
            sb.Append($"\"{name}\"");
    }

}
