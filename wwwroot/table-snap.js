function tableLayout(element) {
    return {
        element,
        group: element.closest("[data-table-group]"),
        id: element.dataset.tableId,
        x: Number(element.dataset.x),
        y: Number(element.dataset.y),
        halfWidth: Number(element.dataset.width) / 2,
        halfHeight: Number(element.dataset.height) / 2,
        horizontalClearance: Number(element.dataset.halfWidth),
        verticalClearance: Number(element.dataset.halfHeight),
        round: element.classList.contains("shape-round")
    };
}

function shift(table, dx, dy) {
    return { ...table, x: table.x + dx, y: table.y + dy };
}

function crossesSurface(a, b, edgeTolerance) {
    return Math.abs(a.x - b.x) < a.halfWidth + b.halfWidth - edgeTolerance
        && Math.abs(a.y - b.y) < a.halfHeight + b.halfHeight - edgeTolerance;
}

function fitsRoom(table, { width, height, frame, edgeTolerance }) {
    const x = Math.max(table.horizontalClearance, table.halfWidth + frame);
    const y = Math.max(table.verticalClearance, table.halfHeight + frame);
    return table.x - x >= -edgeTolerance && table.x + x <= width + edgeTolerance
        && table.y - y >= -edgeTolerance && table.y + y <= height + edgeTolerance;
}

function tangentOffset(center, half, otherCenter, otherHalf, overlap, threshold) {
    const relative = otherCenter - center;
    const offsets = [relative - otherHalf + half, relative, relative + otherHalf - half, 0];
    const aligned = offsets.filter(offset => offset !== 0 && Math.abs(offset) <= threshold
        && half + otherHalf - Math.abs(relative - offset) >= overlap);
    if (aligned.length > 0)
        return aligned.reduce((best, offset) => Math.abs(offset) < Math.abs(best) ? offset : best);
    return half + otherHalf - Math.abs(relative) >= overlap ? 0 : null;
}

function offsetsForEdges(moving, fixed, minimum, threshold) {
    const dx = fixed.x - moving.x;
    const dy = fixed.y - moving.y;
    const width = moving.halfWidth + fixed.halfWidth;
    const height = moving.halfHeight + fixed.halfHeight;
    const alignment = Math.min(12, threshold / 2);
    const y = tangentOffset(moving.y, moving.halfHeight, fixed.y, fixed.halfHeight, minimum, alignment);
    const x = tangentOffset(moving.x, moving.halfWidth, fixed.x, fixed.halfWidth, minimum, alignment);
    const adjustments = [];
    if (y !== null)
        adjustments.push([dx - width, y], [dx + width, y]);
    if (x !== null)
        adjustments.push([x, dy - height], [x, dy + height]);
    return adjustments;
}

export function prepareTableSnap(room, draggedGroup) {
    const bounds = {
        width: Number(room.dataset.width),
        height: Number(room.dataset.height),
        frame: Number(room.dataset.frameWidth),
        edgeTolerance: Number(room.dataset.edgeTolerance)
    };
    const minimum = Number(room.dataset.contact);
    const tables = [...room.querySelectorAll("[data-table-piece]")].map(tableLayout);
    const moving = tables.filter(table => table.group === draggedGroup && !table.round);
    const fixed = tables.filter(table => table.group !== draggedGroup && !table.round);
    const originX = Number(draggedGroup.dataset.x);
    const originY = Number(draggedGroup.dataset.y);

    return (position, threshold) => {
        let best = null;
        const deltaX = position.x - originX;
        const deltaY = position.y - originY;

        for (const member of moving) {
            const dragged = shift(member, deltaX, deltaY);
            for (const target of fixed) {
                for (const [x, y] of offsetsForEdges(dragged, target, minimum, threshold)) {
                    const distance = Math.hypot(x, y);
                    if (distance > threshold || (best && distance >= best.distance))
                        continue;

                    const otherGroup = fixed.filter(table => table.group === target.group);
                    const movedGroup = moving.map(table => shift(table, deltaX + x, deltaY + y));
                    if (movedGroup.some(table => !fitsRoom(table, bounds)
                        || otherGroup.some(other => crossesSurface(table, other, bounds.edgeTolerance)))
                        || otherGroup.some(table => !fitsRoom(table, bounds))) {
                        continue;
                    }

                    best = {
                        distance,
                        groupPosition: { x: position.x + x, y: position.y + y },
                        movingId: member.id,
                        target,
                        position: { x: dragged.x + x, y: dragged.y + y }
                    };
                }
            }
        }
        return best;
    };
}
