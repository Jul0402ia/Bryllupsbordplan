import { observeSeatNames } from "./seat-names.js";
import { setupRoomZoom } from "./room-zoom.js";
import { connectionToMove, prepareTableSnap } from "./table-snap.js";
import { positionRoomItemActions } from "./room-item-actions.js";
import { prepareDecorationResize } from "./decoration-resize.js";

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
    const minimumDecorationSide = Number(room.dataset.minDecorationSide);
    const snapStatus = workspace.querySelector("[data-snap-status]");
    const stopObservingSeatNames = observeSeatNames(room, roomWidth, roomHeight);
    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    const adjustment = workspace.querySelector("[data-connection-adjustment]");
    const adjustmentHint = adjustment.querySelector("[data-connection-hint]");
    const closeRoomItemActions = positionRoomItemActions(workspace, options);
    let drag = null;
    let connection = null;
    let pending = false;
    let suppressClick = false;
    let clickTimer;

    const stopRoomZoom = setupRoomZoom(workspace, viewport, roomWidth, roomHeight, options);

    function fitPosition(item, x, y) {
        return {
            x: Math.max(-Number(item.dataset.left), Math.min(roomWidth - Number(item.dataset.right), x)),
            y: Math.max(-Number(item.dataset.top), Math.min(roomHeight - Number(item.dataset.bottom), y))
        };
    }

    function onPointerDown(event) {
        if (event.button !== 0 || drag || pending)
            return;

        const source = event.target.closest("[data-chair-path], [data-drag-guest], [data-room-item-source], [data-resize-decoration]");
        if (!source || source.disabled || source.getAttribute("aria-disabled") === "true")
            return;

        const editing = source.matches("[data-drag-table]") ? connection : null;
        if (editing && editing.source !== source.closest("[data-table-piece]"))
            return;
        const decoration = source.closest("[data-decoration]");
        const item = decoration ?? source.closest("[data-table-group]");
        const resize = source.hasAttribute("data-resize-decoration") ? decorationSizeChanges(decoration) : null;
        const view = viewport.getBoundingClientRect();
        drag = {
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            chairPath: source.dataset.chairPath ? JSON.parse(source.dataset.chairPath) : null,
            guestId: source.dataset.dragGuest,
            item,
            decoration,
            resize,
            source,
            connection: editing,
            started: false,
            viewLeft: view.left,
            viewTop: view.top,
            originX: editing?.origin.x ?? Number(item?.dataset.x),
            originY: editing?.origin.y ?? Number(item?.dataset.y)
        };
    }

    function startDrag(event) {
        drag.started = true;
        workspace.classList.add(drag.resize ? "is-resizing" : "is-dragging");
        closeRoomItemActions();
        workspace.setPointerCapture(event.pointerId);

        if (drag.chairPath) {
            drag.chairSteps = 0;
        } else if (drag.guestId) {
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
            drag.item.classList.add("dragging");
            if (!drag.decoration)
                drag.findSnap = prepareTableSnap(room, drag.item, drag.connection);
        }
    }

    function getDropTarget(event) {
        const underPointer = document.elementFromPoint(event.clientX, event.clientY);
        const target = underPointer?.closest("[data-seat-id]:not([data-chair-path]), [data-drop-unplaced]");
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

    function showItemPosition(item, position) {
        item.style.setProperty("--drag-x", `${position.x}px`);
        item.style.setProperty("--drag-y", `${position.y}px`);
    }

    function clearItemPosition(item) {
        item.style.removeProperty("--drag-x");
        item.style.removeProperty("--drag-y");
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
        if (drag.chairPath) {
            previewChair(drag, x, y);
        } else if (drag.guestId) {
            drag.ghost.style.transform = `translate(${event.clientX + 14}px, ${event.clientY + 13}px)`;
            highlight(getDropTarget(event));
        } else {
            const view = viewport.getBoundingClientRect();
            const scale = view.width / roomWidth;
            const dx = (x - (view.left - drag.viewLeft)) / scale;
            const dy = (y - (view.top - drag.viewTop)) / scale;
            if (drag.resize) {
                drag.size = drag.resize(dx, dy);
                showItemPosition(drag.item, drag.size.position);
                drag.item.style.setProperty("--resized-width", `${drag.size.width}px`);
                drag.item.style.setProperty("--resized-height", `${drag.size.height}px`);
                return;
            }
            const provisional = { x: drag.originX + dx, y: drag.originY + dy };
            drag.position = drag.connection ? provisional : fitPosition(drag.item, provisional.x, provisional.y);
            const snap = event.altKey ? null : drag.findSnap?.(drag.position, Math.min(36, 16 / scale));
            updateSnap(drag, snap);
            const position = snap?.groupPosition ?? drag.position;
            if (drag.connection)
                showConnectionPosition(drag.connection, position);
            else
                showItemPosition(drag.item, position);
        }
    }

    function previewChair(interaction, dx, dy) {
        const { FirstStep, Positions } = interaction.chairPath;
        const origin = Positions[-FirstStep];
        const view = viewport.getBoundingClientRect();
        const scale = view.width / roomWidth;
        const x = origin.X + (dx - (view.left - interaction.viewLeft)) / scale;
        const y = origin.Y + (dy - (view.top - interaction.viewTop)) / scale;
        let best = -FirstStep;
        let nearest = Infinity;
        for (const [index, point] of Positions.entries()) {
            const distance = (point.X - x) ** 2 + (point.Y - y) ** 2;
            if (distance < nearest) {
                best = index;
                nearest = distance;
            }
        }
        interaction.chairSteps = FirstStep + best;
        interaction.source.style.setProperty("--chair-preview-x", `${Positions[best].X}px`);
        interaction.source.style.setProperty("--chair-preview-y", `${Positions[best].Y}px`);
    }

    function clearChairPreview(seat) {
        seat.style.removeProperty("--chair-preview-x");
        seat.style.removeProperty("--chair-preview-y");
    }

    function moveChair(seat, steps) {
        const tableId = seat.closest("[data-table-piece]").dataset.tableId;
        return commit("MoveChair", tableId, seat.dataset.seatId, steps);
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

        workspace.classList.remove("is-dragging", "is-resizing");
        previous.target?.classList.remove("drop-valid", "drop-invalid");
        previous.source.classList.remove("drag-source");
        previous.item?.classList.remove("dragging");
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

        if (completed.chairPath) {
            if (completed.chairSteps)
                await moveChair(completed.source, completed.chairSteps);
            clearChairPreview(completed.source);
        } else if (completed.guestId) {
            await commit("DropGuest", completed.guestId, target?.dataset.seatId ?? null,
                target?.hasAttribute("data-drop-unplaced") ?? false);
        } else if (completed.resize) {
            await resizeDecoration(completed.item, completed.size);
            clearResizePreview(completed.item);
        } else if (completed.connection) {
            endConnectionAdjustment();
            if (completed.snap)
                await attach(completed.snap, completed.connection.neighborId);
        } else {
            if (completed.snap)
                await attach(completed.snap);
            else if (completed.position)
                await moveItem(completed.item, completed.position);
            clearItemPosition(completed.item);
        }
    }

    function decorationSizeChanges(decoration) {
        return prepareDecorationResize(decoration, roomWidth, roomHeight, minimumDecorationSide);
    }

    async function resizeDecoration(item, size) {
        if (size?.changed)
            await commit("ResizeDecoration", item.dataset.decorationId, size.width, size.height);
    }

    function clearResizePreview(item) {
        clearItemPosition(item);
        item.style.removeProperty("--resized-width");
        item.style.removeProperty("--resized-height");
    }

    function moveItem(item, position) {
        const { decorationId, anchorId } = item.dataset;
        return commit(decorationId ? "MoveDecoration" : "MoveTable", decorationId ?? anchorId, position.x, position.y);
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
        else if (canceled?.started && canceled.chairPath)
            clearChairPreview(canceled.source);
        else if (canceled?.started && canceled.resize)
            clearResizePreview(canceled.item);
        else if (canceled?.started && !canceled.guestId)
            clearItemPosition(canceled.item);
    }

    workspace.addEventListener("pointerdown", onPointerDown, options);
    window.addEventListener("pointermove", onPointerMove, { ...options, passive: false });
    window.addEventListener("pointerup", onPointerUp, options);
    window.addEventListener("pointercancel", cancelDrag, options);
    workspace.addEventListener("lostpointercapture", event => {
        // A touch transfers its automatic capture from the pressed button to the workspace.
        if (event.target === workspace)
            cancelDrag(event);
    }, options);
    window.addEventListener("blur", () => cancelDrag(), options);
    workspace.addEventListener("click", event => {
        if (suppressClick && event.detail > 0) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }, { ...options, capture: true });

    workspace.addEventListener("click", event => {
        const button = event.target.closest(".room-item-actions button, [data-cancel-reconnect]");
        if (!button)
            return;
        endConnectionAdjustment();
        if (button.hasAttribute("data-reconnect"))
            beginConnectionAdjustment(button);
        if (button.hasAttribute("data-focus-resize")) {
            const handle = button.closest("[data-decoration]").querySelector("[data-resize-decoration]");
            requestAnimationFrame(() => handle.focus({ preventScroll: true }));
        }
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

        const chair = event.target.closest("[data-chair-path]");
        if (chair && (event.key === "ArrowLeft" || event.key === "ArrowRight")) {
            event.preventDefault();
            if (!chair.disabled && !pending && !drag)
                void moveChair(chair, event.key === "ArrowRight" ? 4 : -4);
            return;
        }

        const source = event.target.closest("[data-room-item-source], [data-resize-decoration]");
        if (!source || source.disabled || source.getAttribute("aria-disabled") === "true" || pending || drag)
            return;

        const decoration = source.closest("[data-decoration]");
        if (source.hasAttribute("data-resize-decoration")) {
            const direction = directions.get(event.key);
            if (direction) {
                event.preventDefault();
                const [x, y] = direction;
                void resizeDecoration(decoration, decorationSizeChanges(decoration)(x / 2, y / 2));
            }
            return;
        }
        if (connection && !decoration) {
            if (connection.source === source.closest("[data-table-piece]"))
                moveConnectionWithKeyboard(event, connection);
            return;
        }

        if (event.key.toLowerCase() === "r" && !event.ctrlKey && !event.metaKey && !event.altKey) {
            event.preventDefault();
            closeRoomItemActions();
            if (decoration)
                void commit("RotateDecoration", decoration.dataset.decorationId);
            else
                void commit("RotateTable", source.closest("[data-table-piece]").dataset.tableId);
            return;
        }

        const movement = directions.get(event.key);
        if (!movement)
            return;

        event.preventDefault();
        closeRoomItemActions();
        const item = decoration ?? source.closest("[data-table-group]");
        const position = fitPosition(item, Number(item.dataset.x) + movement[0], Number(item.dataset.y) + movement[1]);
        void moveItem(item, position);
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
