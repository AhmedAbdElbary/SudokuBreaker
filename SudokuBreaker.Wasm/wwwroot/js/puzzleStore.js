export function readAll(storageKey) {
    return window.localStorage.getItem(storageKey);
}

export async function save(storageKey, lockName, puzzleJson, maxItems) {
    const mergeAndWrite = () => {
        const incoming = JSON.parse(puzzleJson);
        let items = [];
        try {
            const raw = window.localStorage.getItem(storageKey);
            if (raw) {
                const parsed = JSON.parse(raw);
                if (Array.isArray(parsed)) {
                    items = parsed;
                }
            }
        } catch {
            items = [];
        }

        items = items.filter(p => p && p.id !== incoming.id && p.fingerprint !== incoming.fingerprint);
        items.unshift(incoming);
        if (items.length > maxItems) {
            items.length = maxItems;
        }

        window.localStorage.setItem(storageKey, JSON.stringify(items));
    };

    if (navigator.locks && typeof navigator.locks.request === 'function') {
        await navigator.locks.request(lockName, () => {
            mergeAndWrite();
        });
    } else {
        mergeAndWrite();
    }
}
