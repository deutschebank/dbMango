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
