// Copyright 2026 Deutsche Bank AG
// SPDX-License-Identifier: Apache-2.0

let mermaidPromise;
let nextDiagramId = 0;

function loadMermaid() {
    mermaidPromise ??= import("https://cdn.jsdelivr.net/npm/mermaid@11.12.0/dist/mermaid.esm.min.mjs")
        .then(({ default: mermaid }) => {
            mermaid.initialize({
                startOnLoad: false,
                securityLevel: "strict",
                suppressErrorRendering: true,
                theme: "dark",
                flowchart: { htmlLabels: false, useMaxWidth: false }
            });
            return mermaid;
        });
    return mermaidPromise;
}

export async function renderDiagrams(root) {
    const blocks = [...root.querySelectorAll("pre.mermaid, pre > code.language-mermaid")]
        .map(block => block.matches("pre") ? block : block.parentElement);
    if (blocks.length === 0)
        return;

    const mermaid = await loadMermaid();
    for (const block of blocks) {
        if (!root.isConnected)
            return;
        const source = block.textContent;
        const { svg, bindFunctions } = await mermaid.render(`doc-mermaid-${++nextDiagramId}`, source);
        if (!root.isConnected)
            return;

        const diagram = document.createElement("figure");
        diagram.className = "doc-diagram";
        diagram.innerHTML = svg;
        const svgElement = diagram.querySelector("svg");
        svgElement.setAttribute("role", "img");
        svgElement.setAttribute("aria-label", "Syntax diagram. Text source follows.");

        const caption = document.createElement("figcaption");
        caption.textContent = "Scroll horizontally to follow long diagrams.";
        diagram.append(caption);

        const details = document.createElement("details");
        const summary = document.createElement("summary");
        summary.textContent = "Diagram source";
        const sourceBlock = document.createElement("pre");
        const code = document.createElement("code");
        code.textContent = source;
        sourceBlock.append(code);
        details.append(summary, sourceBlock);
        diagram.append(details);
        block.replaceWith(diagram);
        bindFunctions?.(diagram);
    }
}
