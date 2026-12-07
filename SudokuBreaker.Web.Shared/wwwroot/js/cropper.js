// Drag-to-select crop rectangle over a screenshot preview.
// Coordinates reported to .NET are in source image pixels (naturalWidth/naturalHeight).

const states = new WeakMap();

export function init(container, image, dotNet) {
    dispose(container);

    const box = document.createElement("div");
    box.className = "crop-box";
    box.hidden = true;
    container.appendChild(box);

    const state = { container, image, dotNet, box, start: null, rect: null };

    const toImage = (event) => {
        const bounds = image.getBoundingClientRect();
        const x = Math.min(Math.max(event.clientX - bounds.left, 0), bounds.width);
        const y = Math.min(Math.max(event.clientY - bounds.top, 0), bounds.height);
        return { x, y, bounds };
    };

    const draw = () => {
        if (!state.rect) {
            box.hidden = true;
            return;
        }

        const bounds = image.getBoundingClientRect();
        const host = container.getBoundingClientRect();
        const sx = bounds.width / image.naturalWidth;
        const sy = bounds.height / image.naturalHeight;
        box.hidden = false;
        box.style.left = `${bounds.left - host.left + state.rect.x * sx}px`;
        box.style.top = `${bounds.top - host.top + state.rect.y * sy}px`;
        box.style.width = `${state.rect.width * sx}px`;
        box.style.height = `${state.rect.height * sy}px`;
    };

    const toSource = (a, b, bounds) => {
        const sx = image.naturalWidth / bounds.width;
        const sy = image.naturalHeight / bounds.height;
        const left = Math.min(a.x, b.x);
        const top = Math.min(a.y, b.y);
        return {
            x: Math.round(left * sx),
            y: Math.round(top * sy),
            width: Math.round(Math.abs(b.x - a.x) * sx),
            height: Math.round(Math.abs(b.y - a.y) * sy)
        };
    };

    state.onDown = (event) => {
        if (event.button !== 0 || !image.naturalWidth || !container.classList.contains("enabled")) {
            return;
        }

        event.preventDefault();
        container.setPointerCapture(event.pointerId);
        state.start = toImage(event);
    };

    state.onMove = (event) => {
        if (!state.start) {
            return;
        }

        const current = toImage(event);
        state.rect = toSource(state.start, current, current.bounds);
        draw();
    };

    state.onUp = async (event) => {
        if (!state.start) {
            return;
        }

        const current = toImage(event);
        const rect = toSource(state.start, current, current.bounds);
        state.start = null;
        if (container.hasPointerCapture(event.pointerId)) {
            container.releasePointerCapture(event.pointerId);
        }

        if (rect.width < 10 || rect.height < 10) {
            draw();
            return;
        }

        state.rect = rect;
        draw();
        await dotNet.invokeMethodAsync("OnCropChanged", rect.x, rect.y, rect.width, rect.height);
    };

    state.onResize = () => draw();

    container.addEventListener("pointerdown", state.onDown);
    container.addEventListener("pointermove", state.onMove);
    container.addEventListener("pointerup", state.onUp);
    container.addEventListener("pointercancel", state.onUp);
    window.addEventListener("resize", state.onResize);
    image.addEventListener("load", state.onResize);
    states.set(container, state);
}

// Shows the first file of an <input type="file"> in an <img> without sending it through the Blazor circuit.
export function preview(input, image) {
    const file = input?.files?.[0];
    if (image.dataset.objectUrl) {
        URL.revokeObjectURL(image.dataset.objectUrl);
        delete image.dataset.objectUrl;
    }

    if (!file) {
        image.removeAttribute("src");
        return;
    }

    const url = URL.createObjectURL(file);
    image.dataset.objectUrl = url;
    image.src = url;
}

export function setRect(container, x, y, width, height) {
    const state = states.get(container);
    if (!state) {
        return;
    }

    state.rect = width > 0 && height > 0 ? { x, y, width, height } : null;
    state.onResize();
}

export function dispose(container) {
    const state = states.get(container);
    if (!state) {
        return;
    }

    container.removeEventListener("pointerdown", state.onDown);
    container.removeEventListener("pointermove", state.onMove);
    container.removeEventListener("pointerup", state.onUp);
    container.removeEventListener("pointercancel", state.onUp);
    window.removeEventListener("resize", state.onResize);
    state.image.removeEventListener("load", state.onResize);
    if (state.image.dataset.objectUrl) {
        URL.revokeObjectURL(state.image.dataset.objectUrl);
        delete state.image.dataset.objectUrl;
    }

    state.box.remove();
    states.delete(container);
}
