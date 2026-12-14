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
﻿using Rms.Risk.Mango.Pivot.Core;

namespace Rms.Risk.Mango.Pivot.UI.Pivot;

/// <summary>A view of selected rows from another pivot data set.</summary>
public class PivotFilteredView : IPivotedData
{
    private readonly IPivotedData      _source;
    private readonly IReadOnlyList<int> _rows;

    /// <summary>Creates a view mapping its rows to the supplied source row indices.</summary>
    /// <param name="source">Underlying pivot data.</param>
    /// <param name="rows">Nonempty list of source row indices.</param>
    public PivotFilteredView(IPivotedData source, IReadOnlyList<int> rows)
    {
        if ((rows?.Count ?? 0) == 0)
            throw new ApplicationException($"{nameof(rows)} must be a non empty list");

        _source = source ?? throw new ArgumentNullException(nameof(source));
        _rows   = rows!;
    }

    /// <inheritdoc />
    public string Id { get; set; } = "";

    /// <inheritdoc />
    public IReadOnlyCollection<string> Headers                   => _source.Headers;
    /// <inheritdoc />
    public int                   Count                           => _rows.Count;
    /// <inheritdoc />
    public object?               Get(int           col, int row) => _source.Get(col, _rows[row]);
    /// <inheritdoc />
    public Type                  GetColumnType(int col)          => _source.GetColumnType(col);

    /// <inheritdoc />
    public IPivotedData Filter(Func<int, bool> filter) => throw new NotImplementedException();
}