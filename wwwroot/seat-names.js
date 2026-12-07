const directions = [
    [0, -1], [1, 0], [0, 1], [-1, 0],
    [1, -1], [1, 1], [-1, 1], [-1, -1]
];
const nameGaps = [5, 15, 28, 42, 59];
const lateralShifts = [0, -16, 16, -32, 32];

function centerBox(x, y, width, height) {
    return { x: x - width / 2, y: y - height / 2, width, height };
}

function overlaps(a, b) {
    if (b.oval) {
        const [dx, dy] = labelOffset(a, b.x + b.width / 2, b.y + b.height / 2);
        return Math.hypot(dx / (b.width / 2 + 3), dy / (b.height / 2 + 3)) < 1;
    }
    if (b.radius) {
        const [dx, dy] = labelOffset(a, b.x + b.width / 2, b.y + b.height / 2);
        return Math.hypot(dx, dy) < b.radius + 3;
    }
    return a.x < b.x + b.width + 3 && a.x + a.width + 3 > b.x
        && a.y < b.y + b.height + 3 && a.y + a.height + 3 > b.y;
}

function labelOffset(box, x, y) {
    return [
        Math.max(box.x, Math.min(box.x + box.width, x)) - x,
        Math.max(box.y, Math.min(box.y + box.height, y)) - y
    ];
}

function keepInRoom(box, roomWidth, roomHeight) {
    return {
        ...box,
        x: Math.max(2, Math.min(roomWidth - box.width - 2, box.x)),
        y: Math.max(2, Math.min(roomHeight - box.height - 2, box.y))
    };
}

function* candidateNames(entry, ordered, roomWidth, roomHeight) {
    for (const gap of nameGaps) {
        for (const [x, y] of ordered) {
            for (const shift of lateralShifts) {
                const box = centerBox(
                    entry.x + x * (entry.seat.width / 2 + gap + entry.width / 2) - y * shift,
                    entry.y + y * (entry.seat.height / 2 + gap + entry.height / 2) + x * shift,
                    entry.width, entry.height);
                yield keepInRoom(box, roomWidth, roomHeight);
            }
        }
    }
}

function findNearbyOpenSpace(entry, obstacles, roomWidth, roomHeight) {
    const reach = 165;
    const left = Math.max(2, entry.x - entry.width - reach);
    const top = Math.max(2, entry.y - entry.height - reach);
    const right = Math.min(roomWidth - entry.width - 2, entry.x + reach);
    const bottom = Math.min(roomHeight - entry.height - 2, entry.y + reach);
    let nearest = Infinity;
    let position;

    // At a wall, gaps can sit between the regular directions around a seat.
    for (let y = top; y <= bottom; y += 8) {
        for (let x = left; x <= right; x += 8) {
            const box = { x, y, width: entry.width, height: entry.height };
            const distance = Math.hypot(...labelOffset(box, entry.x, entry.y));
            if (distance < nearest && !obstacles.some(other => overlaps(box, other))) {
                position = box;
                nearest = distance;
            }
        }
    }

    return position;
}

function positionName(entry, obstacles, roomWidth, roomHeight) {
    // Prefer the side of the seat facing away from the table.
    const score = ([x, y]) => (x * entry.outwardX + y * entry.outwardY) / Math.hypot(x, y);
    const ordered = [...directions].sort((a, b) => score(b) - score(a));
    let position;
    let fallback;
    let nearest = Infinity;
    for (const candidate of candidateNames(entry, ordered, roomWidth, roomHeight)) {
        if (overlaps(candidate, entry.seat))
            continue;

        fallback ??= candidate;
        const distance = Math.hypot(...labelOffset(candidate, entry.x, entry.y));
        if (distance < nearest && !obstacles.some(other => overlaps(candidate, other))) {
            position = candidate;
            nearest = distance;
        }
    }
    position ??= findNearbyOpenSpace(entry, obstacles, roomWidth, roomHeight) ?? fallback;
    obstacles.push(position);

    entry.label.style.left = `${position.x - entry.seat.x - entry.button.clientLeft}px`;
    entry.label.style.top = `${position.y - entry.seat.y - entry.button.clientTop}px`;
    entry.label.style.translate = "none";

    // A short line ties names that had to move outwards to their seat.
    const [dx, dy] = labelOffset(position, entry.x, entry.y);
    const gap = Math.hypot(dx, dy) - entry.seat.width / 2;
    entry.button.style.setProperty("--name-line-length", `${gap > 9 ? gap : 0}px`);
    entry.button.style.setProperty("--name-line-angle", `${Math.atan2(dy, dx)}rad`);
}

function layoutNames(room, roomWidth, roomHeight) {
    const obstacles = [];
    const entries = [];
    for (const table of room.querySelectorAll("[data-table-piece]")) {
        const x = Number(table.dataset.x);
        const y = Number(table.dataset.y);
        const surface = table.querySelector("[data-drag-table]");
        const tableWidth = surface.offsetWidth;
        const tableHeight = surface.offsetHeight;
        const tabletop = centerBox(x, y, tableWidth, tableHeight);
        if (table.classList.contains("shape-round"))
            tabletop.radius = tableWidth / 2;
        tabletop.oval = table.classList.contains("shape-oval");
        obstacles.push(tabletop);

        for (const button of table.querySelectorAll("[data-seat-id]")) {
            const relativeX = button.offsetLeft;
            const relativeY = button.offsetTop;
            const centerX = x + relativeX;
            const centerY = y + relativeY;
            const seat = {
                ...centerBox(centerX, centerY, button.offsetWidth, button.offsetHeight),
                radius: button.offsetWidth / 2
            };
            obstacles.push(seat);

            const label = button.querySelector("[data-seat-name]");
            if (label) {
                entries.push({
                    button, seat, label, x: centerX, y: centerY,
                    width: label.offsetWidth, height: label.offsetHeight,
                    outwardX: relativeX / tableWidth, outwardY: relativeY / tableHeight
                });
            }
        }
    }

    // Let seats closest to a corner find room for their names first.
    const cornerDistance = ({ x, y }) => Math.min(x, roomWidth - x) + Math.min(y, roomHeight - y);
    for (const entry of entries.sort((a, b) => cornerDistance(a) - cornerDistance(b)))
        positionName(entry, obstacles, roomWidth, roomHeight);
}

export function observeSeatNames(room) {
    let frame = null;
    let active = true;

    function schedule() {
        if (!active || frame !== null)
            return;
        frame = requestAnimationFrame(() => {
            frame = null;
            layoutNames(room, Number(room.dataset.width), Number(room.dataset.height));
        });
    }

    const observer = new MutationObserver(schedule);
    observer.observe(room, {
        subtree: true, childList: true, characterData: true,
        attributeFilter: ["data-x", "data-y", "data-half-width", "data-half-height", "data-rotation", "data-width", "data-height", "data-chair-angle"]
    });
    document.fonts.ready.then(schedule);
    schedule();

    return () => {
        active = false;
        observer.disconnect();
        if (frame !== null)
            cancelAnimationFrame(frame);
    };
}
