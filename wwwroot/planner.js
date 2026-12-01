import { observeSeatNames } from "./seat-names.js";
import { setupRoomZoom } from "./room-zoom.js";
import { prepareTableSnap } from "./table-snap.js";

const movementThreshold = 5;

export function openDialog(dialog) {
    dialog.addEventListener("cancel", event => {
        event.preventDefault();
        dialog.querySelector("[data-dialog-close]").click();
    });
    dialog.showModal();
    dialog.querySelector("[autofocus]")?.focus();
}

export function initialize(workspace, server) {
    const viewport = workspace.querySelector("[data-room-viewport]");
    const room = workspace.querySelector("[data-room-space]");
    const roomWidth = Number(room.dataset.width);
    const roomHeight = Number(room.dataset.height);
    const snapStatus = workspace.querySelector("[data-snap-status]");
    const stopObservingSeatNames = observeSeatNames(room, roomWidth, roomHeight);
    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    let drag = null;
    let pending = false;
    let suppressClick = false;
    let clickTimer;

    const stopRoomZoom = setupRoomZoom(workspace, viewport, roomWidth, roomHeight, options);

    function fitPosition(table, x, y) {
        return {
            x: Math.max(-Number(table.dataset.left), Math.min(roomWidth - Number(table.dataset.right), x)),
            y: Math.max(-Number(table.dataset.top), Math.min(roomHeight - Number(table.dataset.bottom), y))
        };
    }

    function onPointerDown(event) {
        if (event.button !== 0 || drag || pending)
            return;

        const source = event.target.closest("[data-drag-guest], [data-drag-table]");
        if (!source || source.disabled)
            return;

        const table = source.closest("[data-table-group]");
        const view = viewport.getBoundingClientRect();
        drag = {
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            guestId: source.dataset.dragGuest,
            table,
            source,
            started: false,
            viewLeft: view.left,
            viewTop: view.top,
            tableX: Number(table?.dataset.x),
            tableY: Number(table?.dataset.y)
        };
    }

    function startDrag(event) {
        drag.started = true;
        workspace.classList.add("is-dragging");
        workspace.setPointerCapture(event.pointerId);

        if (drag.guestId) {
            drag.ghost = document.createElement("div");
            drag.ghost.className = "drag-ghost";
            drag.ghost.setAttribute("aria-hidden", "true");
            const avatar = drag.source.querySelector(".avatar")?.cloneNode(true);
            if (avatar)
                drag.ghost.append(avatar);
            const name = document.createElement("span");
            name.textContent = drag.source.dataset.guestName;
            drag.ghost.append(name);
            document.body.append(drag.ghost);
            drag.source.classList.add("drag-source");
        } else {
            drag.table.classList.add("dragging");
            drag.findSnap = prepareTableSnap(room, drag.table);
        }
    }

    function getDropTarget(event) {
        const underPointer = document.elementFromPoint(event.clientX, event.clientY);
        const target = underPointer?.closest("[data-seat-id], [data-drop-unplaced]");
        return target && workspace.contains(target) ? target : null;
    }

    function highlight(target) {
        drag.target?.classList.remove("drop-valid", "drop-invalid");
        drag.target = target;

        if (target) {
            const occupiedByOtherGuest = target.dataset.seatOccupied === "true"
                && target.dataset.dragGuest !== drag.guestId;
            target.classList.add(occupiedByOtherGuest ? "drop-invalid" : "drop-valid");
        }
    }

    function showTablePosition(table, position) {
        table.style.setProperty("--drag-x", `${position.x}px`);
        table.style.setProperty("--drag-y", `${position.y}px`);
    }

    function clearTablePosition(table) {
        table.style.removeProperty("--drag-x");
        table.style.removeProperty("--drag-y");
    }

    function onPointerMove(event) {
        if (drag?.pointerId !== event.pointerId)
            return;

        const x = event.clientX - drag.startX;
        const y = event.clientY - drag.startY;

        if (!drag.started) {
            if (Math.hypot(x, y) < movementThreshold)
                return;
            startDrag(event);
        }

        event.preventDefault();
        if (drag.guestId) {
            drag.ghost.style.transform = `translate(${event.clientX + 14}px, ${event.clientY + 13}px)`;
            highlight(getDropTarget(event));
        } else {
            const view = viewport.getBoundingClientRect();
            const scale = view.width / roomWidth;
            drag.position = fitPosition(drag.table,
                drag.tableX + (x - (view.left - drag.viewLeft)) / scale,
                drag.tableY + (y - (view.top - drag.viewTop)) / scale);
            const snap = event.altKey ? null : drag.findSnap(drag.position, Math.min(36, 16 / scale));
            updateSnap(snap);
            showTablePosition(drag.table, snap?.groupPosition ?? drag.position);
        }
    }

    function updateSnap(snap) {
        const previous = drag.snap?.target.element.querySelector("[data-drag-table]");
        const target = snap?.target.element.querySelector("[data-drag-table]");
        if (previous !== target) {
            previous?.classList.remove("snap-target");
            target?.classList.add("snap-target");
            snapStatus.textContent = target ? "Slip for at sætte bordene sammen" : "";
        }
        drag.snap = snap;
    }

    function clearDrag() {
        const previous = drag;
        if (previous?.snap) {
            previous.snap.target.element.querySelector("[data-drag-table]").classList.remove("snap-target");
            snapStatus.textContent = "";
        }
        drag = null;
        if (!previous?.started)
            return previous;

        workspace.classList.remove("is-dragging");
        previous.target?.classList.remove("drop-valid", "drop-invalid");
        previous.source.classList.remove("drag-source");
        previous.table?.classList.remove("dragging");
        previous.ghost?.remove();

        if (workspace.hasPointerCapture(previous.pointerId))
            workspace.releasePointerCapture(previous.pointerId);

        suppressClick = true;
        clearTimeout(clickTimer);
        clickTimer = setTimeout(() => { suppressClick = false; }, 0);
        return previous;
    }

    async function commit(method, ...values) {
        pending = true;
        try {
            await server.invokeMethodAsync(method, ...values);
        } catch (error) {
            console.error("Handlingen kunne ikke sendes til bordplanen.", error);
        } finally {
            pending = false;
        }
    }

    async function onPointerUp(event) {
        if (drag?.pointerId !== event.pointerId)
            return;

        const target = drag.started && drag.guestId ? getDropTarget(event) : null;
        if (drag.started && !drag.guestId)
            onPointerMove(event);
        const completed = clearDrag();
        if (!completed?.started)
            return;

        if (completed.guestId) {
            await commit("DropGuest", completed.guestId, target?.dataset.seatId ?? null,
                target?.hasAttribute("data-drop-unplaced") ?? false);
        } else {
            if (completed.snap) {
                const { movingId, target, position } = completed.snap;
                await commit("AttachTable", movingId, target.id, position.x, position.y);
            } else if (completed.position) {
                await commit("MoveTable", completed.table.dataset.anchorId, completed.position.x, completed.position.y);
            }
            clearTablePosition(completed.table);
        }
    }

    function cancelDrag(event) {
        if (event && drag?.pointerId !== event.pointerId)
            return;
        const canceled = clearDrag();
        if (canceled?.started && !canceled.guestId)
            clearTablePosition(canceled.table);
    }

    workspace.addEventListener("pointerdown", onPointerDown, options);
    window.addEventListener("pointermove", onPointerMove, { ...options, passive: false });
    window.addEventListener("pointerup", onPointerUp, options);
    window.addEventListener("pointercancel", cancelDrag, options);
    workspace.addEventListener("lostpointercapture", cancelDrag, options);
    window.addEventListener("blur", () => cancelDrag(), options);
    workspace.addEventListener("click", event => {
        if (suppressClick && event.detail > 0) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }, { ...options, capture: true });

    const directions = new Map([
        ["ArrowLeft", [-20, 0]], ["ArrowRight", [20, 0]],
        ["ArrowUp", [0, -20]], ["ArrowDown", [0, 20]]
    ]);

    workspace.addEventListener("keydown", event => {
        if (event.key === "Escape" && drag?.started) {
            cancelDrag();
            return;
        }

        const source = event.target.closest("[data-drag-table]");
        if (!source || source.disabled || pending || drag)
            return;

        if (event.key.toLowerCase() === "r" && !event.ctrlKey && !event.metaKey && !event.altKey) {
            event.preventDefault();
            void commit("RotateTable", source.closest("[data-table-piece]").dataset.tableId);
            return;
        }

        const movement = directions.get(event.key);
        if (!movement)
            return;

        event.preventDefault();
        const table = source.closest("[data-table-group]");
        const position = fitPosition(table, Number(table.dataset.x) + movement[0], Number(table.dataset.y) + movement[1]);
        void commit("MoveTable", table.dataset.anchorId, position.x, position.y);
    }, options);

    return {
        dispose() {
            cancelDrag();
            clearTimeout(clickTimer);
            stopRoomZoom();
            stopObservingSeatNames();
            listeners.abort();
        }
    };
}
