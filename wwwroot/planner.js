import { observeSeatNames } from "./seat-names.js";
import { setupRoomZoom } from "./room-zoom.js";
import { connectionToMove, prepareTableSnap } from "./table-snap.js";
import { positionTableActions } from "./table-actions.js";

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
    const adjustment = workspace.querySelector("[data-connection-adjustment]");
    const adjustmentHint = adjustment.querySelector("[data-connection-hint]");
    const closeTableActions = positionTableActions(workspace, options);
    let drag = null;
    let connection = null;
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

        const editing = source.matches("[data-drag-table]") ? connection : null;
        if (editing && editing.source !== source.closest("[data-table-piece]"))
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
            connection: editing,
            started: false,
            viewLeft: view.left,
            viewTop: view.top,
            tableX: editing?.origin.x ?? Number(table?.dataset.x),
            tableY: editing?.origin.y ?? Number(table?.dataset.y)
        };
    }

    function startDrag(event) {
        drag.started = true;
        workspace.classList.add("is-dragging");
        closeTableActions();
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
            drag.findSnap = prepareTableSnap(room, drag.table, drag.connection);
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
            const provisional = {
                x: drag.tableX + (x - (view.left - drag.viewLeft)) / scale,
                y: drag.tableY + (y - (view.top - drag.viewTop)) / scale
            };
            drag.position = drag.connection ? provisional : fitPosition(drag.table, provisional.x, provisional.y);
            const snap = event.altKey ? null : drag.findSnap(drag.position, Math.min(36, 16 / scale));
            updateSnap(drag, snap);
            const position = snap?.groupPosition ?? drag.position;
            if (drag.connection)
                showConnectionPosition(drag.connection, position);
            else
                showTablePosition(drag.table, position);
        }
    }

    function updateSnap(interaction, snap) {
        const previous = interaction.snap?.target.element.querySelector("[data-drag-table]");
        const target = snap?.target.element.querySelector("[data-drag-table]");
        if (previous !== target) {
            previous?.classList.remove("snap-target");
            target?.classList.add("snap-target");
            snapStatus.textContent = target ? (interaction.connection ? "Placér for at flytte samlingen" : "Slip for at sætte bordene sammen") : "";
        }
        interaction.snap = snap;
    }

    function showConnectionPosition(editing, position) {
        editing.group.classList.add("reconnect-dragging");
        for (const piece of editing.pieces) {
            piece.classList.add("reconnect-dragging");
            piece.style.setProperty("--piece-drag-x", `${position.x - editing.origin.x}px`);
            piece.style.setProperty("--piece-drag-y", `${position.y - editing.origin.y}px`);
        }
    }

    function resetConnectionPosition(editing) {
        editing.group.classList.remove("reconnect-dragging");
        for (const piece of editing.pieces) {
            piece.classList.remove("reconnect-dragging");
            piece.style.removeProperty("--piece-drag-x");
            piece.style.removeProperty("--piece-drag-y");
        }
    }

    function endConnectionAdjustment() {
        if (!connection)
            return;
        updateSnap(connection.preview, null);
        resetConnectionPosition(connection);
        for (const piece of connection.pieces)
            piece.classList.remove("reconnect-moving");
        connection = null;
        adjustment.hidden = true;
        adjustmentHint.textContent = "";
    }

    function beginConnectionAdjustment(button) {
        const editing = connectionToMove(room, button.dataset.movingId, button.dataset.neighborId);
        if (!editing)
            return;
        connection = editing;
        editing.preview = { connection: true, position: editing.origin };
        for (const piece of editing.pieces)
            piece.classList.add("reconnect-moving");
        adjustment.hidden = false;
        adjustmentHint.textContent = `Træk ${editing.source.dataset.tableName} hen til kanten, eller brug piletasterne og Enter.`;
        editing.source.querySelector("[data-drag-table]").focus({ preventScroll: true });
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
        } else if (completed.connection) {
            endConnectionAdjustment();
            if (completed.snap)
                await attach(completed.snap, completed.connection.neighborId);
        } else {
            if (completed.snap)
                await attach(completed.snap);
            else if (completed.position)
                await commit("MoveTable", completed.table.dataset.anchorId, completed.position.x, completed.position.y);
            clearTablePosition(completed.table);
        }
    }

    function attach({ movingId, target, position }, neighborId = null) {
        return commit("AttachTable", movingId, target.id, position.x, position.y, neighborId);
    }

    function cancelDrag(event) {
        if (event && drag?.pointerId !== event.pointerId)
            return;
        const canceled = clearDrag();
        if (canceled?.connection)
            endConnectionAdjustment();
        else if (canceled?.started && !canceled.guestId)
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

    workspace.addEventListener("click", event => {
        const button = event.target.closest(".table-actions button, [data-cancel-reconnect]");
        if (!button)
            return;
        endConnectionAdjustment();
        if (button.hasAttribute("data-reconnect"))
            beginConnectionAdjustment(button);
    }, options);

    const directions = new Map([
        ["ArrowLeft", [-20, 0]], ["ArrowRight", [20, 0]],
        ["ArrowUp", [0, -20]], ["ArrowDown", [0, 20]]
    ]);

    workspace.addEventListener("keydown", event => {
        if (event.key === "Escape" && (drag?.started || connection)) {
            cancelDrag();
            endConnectionAdjustment();
            return;
        }

        const source = event.target.closest("[data-drag-table]");
        if (!source || source.disabled || pending || drag)
            return;

        if (connection) {
            if (connection.source === source.closest("[data-table-piece]"))
                moveConnectionWithKeyboard(event, connection);
            return;
        }

        if (event.key.toLowerCase() === "r" && !event.ctrlKey && !event.metaKey && !event.altKey) {
            event.preventDefault();
            closeTableActions();
            void commit("RotateTable", source.closest("[data-table-piece]").dataset.tableId);
            return;
        }

        const movement = directions.get(event.key);
        if (!movement)
            return;

        event.preventDefault();
        closeTableActions();
        const table = source.closest("[data-table-group]");
        const position = fitPosition(table, Number(table.dataset.x) + movement[0], Number(table.dataset.y) + movement[1]);
        void commit("MoveTable", table.dataset.anchorId, position.x, position.y);
    }, options);

    function moveConnectionWithKeyboard(event, editing) {
        const preview = editing.preview;
        if (event.key === "Enter") {
            event.preventDefault();
            if (preview.snap) {
                const { snap } = preview;
                endConnectionAdjustment();
                void attach(snap, editing.neighborId);
            }
            return;
        }
        const movement = directions.get(event.key);
        if (!movement)
            return;
        event.preventDefault();
        const previous = preview.position;
        preview.position = {
            x: Math.max(0, Math.min(roomWidth, previous.x + movement[0])),
            y: Math.max(0, Math.min(roomHeight, previous.y + movement[1]))
        };
        const snap = prepareTableSnap(room, editing.group, editing)(preview.position, 24);
        updateSnap(preview, snap);
        showConnectionPosition(editing, snap?.groupPosition ?? preview.position);
    }

    return {
        dispose() {
            cancelDrag();
            endConnectionAdjustment();
            clearTimeout(clickTimer);
            stopRoomZoom();
            stopObservingSeatNames();
            listeners.abort();
        }
    };
}
