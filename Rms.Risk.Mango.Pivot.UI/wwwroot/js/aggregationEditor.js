export function attach(root, receiver) {
    let drag = null, target = null, ghost = null, frame = 0;
    const clear = () => {
        target?.classList.remove("ae-drop-target");
        ghost?.remove();
        if (drag && root.hasPointerCapture(drag.pointer)) root.releasePointerCapture(drag.pointer);
        drag = target = ghost = null;
        cancelAnimationFrame(frame);
    };
    const track = () => {
        if (!drag?.active) return;
        const viewport = root.querySelector(".ae-flow") || root;
        const bounds = viewport.getBoundingClientRect();
        const inside = drag.x >= bounds.left && drag.x <= bounds.right;
        const delta = !inside ? 0 : drag.y < bounds.top + 55 ? -12 : drag.y > bounds.bottom - 55 ? 12 : 0;
        if (delta) {
            viewport.scrollTop += delta;
        }
        frame = requestAnimationFrame(track);
    };
    const down = event => {
        if (drag || event.button !== 0 || root.dataset.aeReadonly === "true") return;
        const handle = event.target.closest("[data-ae-handle], [data-ae-palette]");
        if (!handle || !root.contains(handle)) return;
        drag = { id: handle.dataset.aeHandle || "", palette: handle.dataset.aePalette || "", pointer: event.pointerId,
            x: event.clientX, y: event.clientY, startX: event.clientX, startY: event.clientY, active: false };
        root.setPointerCapture(event.pointerId);
        event.preventDefault();
    };
    const move = event => {
        if (!drag || event.pointerId !== drag.pointer) return;
        drag.x = event.clientX; drag.y = event.clientY;
        if (!drag.active && Math.hypot(drag.x - drag.startX, drag.y - drag.startY) > 5) {
            drag.active = true;
            ghost = document.createElement("div");
            ghost.textContent = drag.palette || "Move stage";
            ghost.style.cssText = "position:fixed;pointer-events:none;z-index:1200;padding:8px;background:var(--secondary);color:var(--light);border:1px solid var(--info)";
            root.appendChild(ghost);
            track();
        }
        if (!drag.active) return;
        ghost.style.left = `${event.clientX + 12}px`; ghost.style.top = `${event.clientY + 12}px`;
        target?.classList.remove("ae-drop-target");
        target = document.elementFromPoint(event.clientX, event.clientY)?.closest("[data-ae-index]");
        if (target && root.contains(target)) target.classList.add("ae-drop-target"); else target = null;
    };
    const up = async event => {
        if (!drag || event.pointerId !== drag.pointer) return;
        const drop = drag?.active && target ? {
            id: drag.id, palette: drag.palette, owner: target.dataset.aeOwner,
            branch: target.dataset.aeBranch, index: Number(target.dataset.aeIndex)
        } : null;
        clear();
        if (drop) {
            await receiver.invokeMethodAsync("Drop", drop.id, drop.palette, drop.owner, drop.branch, drop.index);
            if (drop.id) requestAnimationFrame(() =>
                root.querySelector(`[data-ae-stage="${CSS.escape(drop.id)}"] button`)?.focus({ preventScroll: true }));
        }
    };
    const key = e => { if (e.key === "Escape") clear(); };
    root.addEventListener("pointerdown", down);
    root.addEventListener("pointermove", move);
    root.addEventListener("pointerup", up);
    root.addEventListener("pointercancel", clear);
    root.addEventListener("keydown", key);
    return {
        dispose() {
            clear();
            root.removeEventListener("pointerdown", down);
            root.removeEventListener("pointermove", move);
            root.removeEventListener("pointerup", up);
            root.removeEventListener("pointercancel", clear);
            root.removeEventListener("keydown", key);
        }
    };
}
