const levels = [50, 75, 100, 125, 150, 175, 200, 300, 400, 600, 800, 1200, 1600];

export function setupRoomZoom(workspace, viewport, room, options) {
    const scroll = viewport.closest("[data-room-scroll]");
    const controls = workspace.querySelector(".room-zoom");
    const display = controls.querySelector("[data-zoom-level]");
    const minus = controls.querySelector('[data-zoom-step="-1"]');
    const plus = controls.querySelector('[data-zoom-step="1"]');
    const standard = levels.indexOf(100);
    let current = standard;

    function zoomLimit() {
        const relativeSize = Math.max(Number(room.dataset.width) / 1280, Number(room.dataset.height) / 800, 1);
        return levels.findIndex(level => level >= 200 * relativeSize);
    }

    function render() {
        const roomWidth = Number(room.dataset.width);
        const roomHeight = Number(room.dataset.height);
        current = Math.min(current, zoomLimit());
        const available = scroll.getBoundingClientRect().width;
        const fitWidth = Math.min(available, available * roomWidth / roomHeight);
        const fitHeight = fitWidth * roomHeight / roomWidth;
        const width = fitWidth * levels[current] / 100;
        const height = width * roomHeight / roomWidth;
        scroll.style.height = `${fitHeight}px`;
        viewport.style.width = `${width}px`;
        viewport.style.marginTop = `${Math.max(0, (fitHeight - height) / 2)}px`;
        viewport.style.setProperty("--room-scale", width / roomWidth);
        display.textContent = `${levels[current]} %`;
        minus.disabled = current === 0;
        plus.disabled = current === zoomLimit();
    }

    controls.addEventListener("click", event => {
        const button = event.target.closest("[data-zoom-step], [data-zoom-reset]");
        if (!button)
            return;

        const x = (scroll.scrollLeft + scroll.clientWidth / 2 - viewport.offsetLeft) / viewport.offsetWidth;
        const y = (scroll.scrollTop + scroll.clientHeight / 2 - viewport.offsetTop) / viewport.offsetHeight;
        current = button.hasAttribute("data-zoom-reset")
            ? standard
            : Math.max(0, Math.min(zoomLimit(), current + Number(button.dataset.zoomStep)));

        render();
        scroll.scrollLeft = viewport.offsetLeft + x * viewport.offsetWidth - scroll.clientWidth / 2;
        scroll.scrollTop = viewport.offsetTop + y * viewport.offsetHeight - scroll.clientHeight / 2;
    }, options);

    const observer = new ResizeObserver(render);
    observer.observe(scroll, { box: "border-box" });
    const roomObserver = new MutationObserver(render);
    roomObserver.observe(room, { attributeFilter: ["data-width", "data-height"] });
    render();
    return () => {
        roomObserver.disconnect();
        observer.disconnect();
    };
}
