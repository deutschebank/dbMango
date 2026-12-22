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
namespace Rms.Risk.Mango.Pivot.UI.Services;

/// <summary>Bounded or unbounded undo/redo state stack with monotonic revision tracking.</summary>
internal sealed class UndoRedoHistory<TState>(int? maxEntries = null)
{
    private readonly List<TState> _undo = [];
    private readonly List<TState> _redo = [];

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public long Revision { get; private set; }

    public void Push(TState previousState)
    {
        AddBounded(_undo, previousState);
        _redo.Clear();
        Revision++;
    }

    public bool TryUndo(TState currentState, out TState restoredState)
    {
        if (_undo.Count == 0)
        {
            restoredState = default!;
            return false;
        }

        AddBounded(_redo, currentState);
        restoredState = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        Revision++;
        return true;
    }

    public bool TryRedo(TState currentState, out TState restoredState)
    {
        if (_redo.Count == 0)
        {
            restoredState = default!;
            return false;
        }

        AddBounded(_undo, currentState);
        restoredState = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        Revision++;
        return true;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }

    private void AddBounded(List<TState> stack, TState state)
    {
        if (maxEntries is > 0 && stack.Count >= maxEntries.Value)
            stack.RemoveAt(0);
        stack.Add(state);
    }
}
