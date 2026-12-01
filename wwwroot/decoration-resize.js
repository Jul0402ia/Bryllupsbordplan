export function prepareDecorationResize(decoration, roomWidth, roomHeight, minimum) {
    const width = Number(decoration.dataset.right) - Number(decoration.dataset.left);
    const height = Number(decoration.dataset.bottom) - Number(decoration.dataset.top);
    const left = Number(decoration.dataset.x) + Number(decoration.dataset.left);
    const top = Number(decoration.dataset.y) + Number(decoration.dataset.top);
    const maximumWidth = Math.max(minimum, Math.floor(roomWidth - left));
    const maximumHeight = Math.max(minimum, Math.floor(roomHeight - top));

    return (dx, dy) => {
        const nextWidth = Math.min(maximumWidth, Math.max(minimum, Math.round(width + dx)));
        const nextHeight = Math.min(maximumHeight, Math.max(minimum, Math.round(height + dy)));
        return {
            width: nextWidth,
            height: nextHeight,
            position: { x: left + nextWidth / 2, y: top + nextHeight / 2 },
            changed: nextWidth !== width || nextHeight !== height
        };
    };
}
