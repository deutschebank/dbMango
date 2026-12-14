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
export function create(id, mode, anchor, receiver, callback, readOnly, immediateChanges = false) {
    let disposed = false;
    const bridge = {
        invokeMethodAsync(...args) {
            return disposed || immediateChanges ? Promise.resolve() : receiver.invokeMethodAsync(...args);
        }
    };
    DashboardUtils.LoadCodeEditor(id, mode, anchor, bridge, callback, readOnly);
    if (!anchor.codeMirrorLink) throw new Error("The code editor has not initialized.");
    const editor = anchor.codeMirrorLink;
    const changed = (instance, change) => {
        if (!disposed && change.origin !== "setValue")
            return receiver.invokeMethodAsync(callback, instance.getValue());
    };
    if (immediateChanges) editor.on("change", changed);
    return {
        dispose() {
            if (disposed) return;
            disposed = true;
            receiver = null;
            clearTimeout(anchor.codeMirrorChangeTimer);
            clearTimeout(anchor.codeMirrorAnalysisTimer);
            if (immediateChanges) editor.off("change", changed);
            anchor.codeMirrorLink = null;
            if (editor) editor.toTextArea();
        }
    };
}
