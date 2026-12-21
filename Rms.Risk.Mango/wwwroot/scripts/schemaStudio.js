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

export function fitViewport(element) {
    let frame;
    const fit = () => {
        if (!element.isConnected) return;
        let bottom = 8;
        for (let parent = element.parentElement; parent && parent !== document.body; parent = parent.parentElement) {
            const style = getComputedStyle(parent);
            bottom += parseFloat(style.paddingBottom) + parseFloat(style.borderBottomWidth);
        }
        const height = Math.max(0, Math.floor(innerHeight - element.getBoundingClientRect().top - scrollY - bottom)) + "px";
        if (element.style.height !== height) element.style.height = height;
    };
    const schedule = () => {
        cancelAnimationFrame(frame);
        frame = requestAnimationFrame(fit);
    };
    const observer = new ResizeObserver(schedule);
    for (let parent = element.parentElement; parent; parent = parent.parentElement) {
        observer.observe(parent);
        for (let sibling = parent.previousElementSibling; sibling; sibling = sibling.previousElementSibling)
            observer.observe(sibling);
    }
    addEventListener("resize", schedule);
    fit();
    return {
        dispose() {
            observer.disconnect();
            removeEventListener("resize", schedule);
            cancelAnimationFrame(frame);
        }
    };
}
