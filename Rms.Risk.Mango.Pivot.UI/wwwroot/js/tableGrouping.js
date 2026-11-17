export function observe(anchor, receiver) {
    const viewport = anchor.closest(".tc-group-viewport");
    let pending = false;
    let disposed = false;
    let operation = 0;
    const active = token => !disposed && anchor.isConnected && token === operation;
    const contentTop = () => viewport.querySelector("thead").getBoundingClientRect().bottom;
    // Keep the scroll viewport as tall as one page of rows so expansion never shows fewer rows.
    const averageHeight = rows => Array.from(rows)
        .reduce((sum, row) => sum + row.getBoundingClientRect().height, 0) / rows.length;
    const updatePageHeight = () => {
        if (disposed || !anchor.isConnected) return;
        const rows = viewport.querySelectorAll("tr[data-group-entry]");
        const pageRows = Number(anchor.dataset.pageRows);
        if (rows.length === 0 || !(pageRows > 0)) return;
        const rowHeight = averageHeight(rows);
        if (!(rowHeight > 0)) return;
        const header = viewport.querySelector("thead")?.getBoundingClientRect().height ?? 0;
        const footer = viewport.querySelector("tfoot")?.getBoundingClientRect().height ?? 0;
        const height = `${Math.ceil(header + footer + pageRows * rowHeight)}px`;
        if (viewport.parentElement.style.getPropertyValue("--tc-group-page-height") !== height)
            viewport.parentElement.style.setProperty("--tc-group-page-height", height);
    };
    const rowHeight = () => {
        const rows = viewport.querySelectorAll("tr[data-group-entry]");
        if (rows.length === 0) return 32;
        const first = rows[0];
        const before = Number(first.dataset.groupPosition) - Number(anchor.dataset.segmentStart);
        const beforeHeight = parseFloat(first.previousElementSibling?.style.height);
        if (before > 0 && beforeHeight > 0) return beforeHeight / before;
        const last = rows[rows.length - 1];
        const after = Number(anchor.dataset.segmentStart) + Number(anchor.dataset.segmentCount)
            - Number(last.dataset.groupPosition) - 1;
        const afterHeight = parseFloat(last.nextElementSibling?.style.height);
        if (after > 0 && afterHeight > 0) return afterHeight / after;
        return averageHeight(rows);
    };
    const move = async direction => {
        const token = ++operation;
        pending = true;
        try {
            const top = contentTop();
            let row;
            for (let attempt = 0; attempt < 160 && active(token); attempt++) {
                row = Array.from(viewport.querySelectorAll("tr[data-group-entry]"))
                    .find(item => item.getBoundingClientRect().bottom > top
                        && item.getBoundingClientRect().top < viewport.getBoundingClientRect().bottom);
                if (row) break;
                await new Promise(resolve => setTimeout(resolve, 30));
            }
            if (!row || !active(token)) return;
            const position = Number(row.dataset.groupPosition);
            const rowTop = row.getBoundingClientRect().top;
            const start = anchor.dataset.segmentStart;
            const delta = await receiver.invokeMethodAsync("ShiftSegmentAsync", direction);
            if (active(token) && delta !== 0) {
                for (let attempt = 0; attempt < 160 && anchor.dataset.segmentStart === start && active(token); attempt++)
                    await new Promise(resolve => setTimeout(resolve, 30));
                await positionRow(position, () => rowTop, token);
            }
        } finally {
            if (token === operation) pending = false;
        }
    };
    const positionRow = async (position, getTop, token) => {
        const generation = anchor.dataset.groupGeneration;
        let stable = 0;
        for (let attempt = 0; attempt < 160 && active(token); attempt++) {
            // Expansion, filtering or a newer seek invalidates the old visible-row coordinate.
            if (generation !== anchor.dataset.groupGeneration) return;
            const start = Number(anchor.dataset.segmentStart);
            const count = Number(anchor.dataset.segmentCount);
            if (count === 0) {
                viewport.scrollTop = 0;
                return;
            }
            if (position < start || position >= start + count) return;
            if (viewport.clientHeight === 0) {
                await new Promise(resolve => setTimeout(resolve, 30));
                continue;
            }
            const top = getTop();
            const row = viewport.querySelector(`tr[data-group-position="${position}"]`);
            const first = viewport.querySelector("tr[data-group-entry]");
            if (first) {
                const delta = row
                    ? row.getBoundingClientRect().top - top
                    : first.getBoundingClientRect().top - top
                        + (position - Number(first.dataset.groupPosition)) * rowHeight();
                const before = viewport.scrollTop;
                viewport.scrollTop += delta;
                stable = row && (Math.abs(delta) < 1 || viewport.scrollTop === before) ? stable + 1 : 0;
                if (stable >= 5) return;
            }
            await new Promise(resolve => setTimeout(resolve, 30));
        }
        if (active(token) && generation === anchor.dataset.groupGeneration)
            throw new Error("Unable to position the grouped table row.");
    };
    const scroll = () => {
        if (pending || disposed) return;
        if (viewport.scrollTop + viewport.clientHeight >= viewport.scrollHeight - viewport.clientHeight * 2)
            void move(1).catch(reportPositioningError);
        else if (viewport.scrollTop < viewport.clientHeight * 2)
            void move(-1).catch(reportPositioningError);
    };
    const reportPositioningError = error => {
        if (!disposed) {
            console.error("Unable to position the grouped table viewport", error);
            void receiver.invokeMethodAsync("ReportPositioningErrorAsync", String(error))
                .catch(reportError => console.error("Unable to report the grouped table positioning error", reportError));
        }
    };
    viewport.addEventListener("scroll", scroll, { passive: true });
    let refreshing = false;
    let refreshRequested = false;
    const refresh = async () => {
        refreshRequested = true;
        if (refreshing) return;
        refreshing = true;
        try {
            while (refreshRequested && !disposed) {
                refreshRequested = false;
                await receiver.invokeMethodAsync("RefreshViewportAsync");
            }
        } catch (error) {
            if (!disposed)
                console.error("Unable to refresh the grouped table viewport", error);
        } finally {
            refreshing = false;
        }
    };
    const resizeObserver = new ResizeObserver(() => {
        updatePageHeight();
        void refresh();
    });
    resizeObserver.observe(viewport);
    // Virtualize can refine spacer sizes without loading the newly enlarged window.
    const spacerObserver = new MutationObserver(records => {
        updatePageHeight();
        if (records.some(record => record.target === anchor.nextElementSibling ||
            record.target === anchor.parentElement.lastElementChild))
            void refresh();
    });
    spacerObserver.observe(anchor.parentElement, {
        subtree: true, childList: true, attributes: true, attributeFilter: ["style", "data-page-rows"]
    });
    updatePageHeight();
    return {
        reset() {
            operation++;
            pending = false;
            viewport.scrollTop = 0;
        },
        async seek(localRow) {
            const token = ++operation;
            pending = true;
            try {
                await positionRow(Number(anchor.dataset.segmentStart) + localRow, contentTop, token);
            } finally {
                if (token === operation) pending = false;
            }
        },
        dispose() {
            disposed = true;
            operation++;
            resizeObserver.disconnect();
            spacerObserver.disconnect();
            viewport.removeEventListener("scroll", scroll);
        }
    };
}
