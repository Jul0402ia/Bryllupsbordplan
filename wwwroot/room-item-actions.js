export function positionRoomItemActions(workspace, options) {
    function position(menu) {
        const source = menu.parentElement.querySelector("[data-room-item-source]");
        const { left, right, top, bottom } = source.getBoundingClientRect();
        const { clientWidth, clientHeight } = document.documentElement;
        const { offsetWidth: width, offsetHeight: height } = menu;
        const gap = 8;
        menu.style.left = `${Math.max(gap, Math.min(clientWidth - width - gap, (left + right - width) / 2))}px`;
        const below = bottom + gap;
        const y = below + height <= clientHeight - gap ? below : top - height - gap;
        menu.style.top = `${Math.max(gap, Math.min(clientHeight - height - gap, y))}px`;
        menu.setAttribute("data-positioned", "");
    }

    workspace.addEventListener("toggle", event => {
        if (!event.target.classList.contains("room-item-actions"))
            return;
        if (event.newState === "open")
            position(event.target);
        else
            event.target.removeAttribute("data-positioned");
    }, { ...options, capture: true });

    function close() {
        workspace.querySelector(".room-item-actions:popover-open")?.hidePopover();
    }

    window.addEventListener("scroll", event => {
        if (!(event.target instanceof Element) || !event.target.closest(".room-item-actions"))
            close();
    }, { ...options, capture: true });
    window.addEventListener("resize", close, options);
    return close;
}
