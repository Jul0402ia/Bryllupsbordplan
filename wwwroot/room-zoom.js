const levels = [50, 75, 100, 125, 150, 175, 200];

export function setupRoomZoom(workspace, viewport, roomWidth, roomHeight, options) {
    const scroll = viewport.closest("[data-room-scroll]");
    const controls = workspace.querySelector(".room-zoom");
    const display = controls.querySelector("[data-zoom-level]");
    const minus = controls.querySelector('[data-zoom-step="-1"]');
    const plus = controls.querySelector('[data-zoom-step="1"]');
    const standard = levels.indexOf(100);
    let current = standard;

    function render() {
        const fitWidth = scroll.getBoundingClientRect().width;
        const fitHeight = fitWidth * roomHeight / roomWidth;
        const width = fitWidth * levels[current] / 100;
        const height = width * roomHeight / roomWidth;
        scroll.style.height = `${fitHeight}px`;
        viewport.style.width = `${width}px`;
        viewport.style.marginTop = `${Math.max(0, (fitHeight - height) / 2)}px`;
        viewport.style.setProperty("--room-scale", width / roomWidth);
        display.textContent = `${levels[current]} %`;
        minus.disabled = current === 0;
        plus.disabled = current === levels.length - 1;
    }

    controls.addEventListener("click", event => {
        const button = event.target.closest("[data-zoom-step], [data-zoom-reset]");
        if (!button)
            return;

        const x = (scroll.scrollLeft + scroll.clientWidth / 2 - viewport.offsetLeft) / viewport.offsetWidth;
        const y = (scroll.scrollTop + scroll.clientHeight / 2 - viewport.offsetTop) / viewport.offsetHeight;
        current = button.hasAttribute("data-zoom-reset")
            ? standard
            : Math.max(0, Math.min(levels.length - 1, current + Number(button.dataset.zoomStep)));

        render();
        scroll.scrollLeft = viewport.offsetLeft + x * viewport.offsetWidth - scroll.clientWidth / 2;
        scroll.scrollTop = viewport.offsetTop + y * viewport.offsetHeight - scroll.clientHeight / 2;
    }, options);

    const observer = new ResizeObserver(render);
    observer.observe(scroll, { box: "border-box" });
    render();
    return () => observer.disconnect();
}
