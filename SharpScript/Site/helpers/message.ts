import { computed, readonly, shallowRef } from "vue";

export function useMessage() {
    let persistent = '';
    const message = shallowRef(persistent);
    const scopes: { id: symbol, text: string }[] = [];

    async function runWithMessage<T>(text: string, action: () => T | PromiseLike<T>) {
        const id = Symbol();
        scopes.push({ id, text });
        message.value = text;
        try {
            return await action();
        }
        finally {
            const index = scopes.findIndex(x => x.id === id);
            if (index >= 0) {
                scopes.splice(index, 1);
                const last = scopes[scopes.length - 1];
                message.value = last ? last.text : persistent;
            }
        }
    }

    function setPersistent(text: string) {
        persistent = text;
        if (!scopes.length) {
            message.value = text;
        }
    }

    return {
        message: readonly(message),
        runWithMessage,
        setPersistent
    };
}

export function useLoading() {
    const count = shallowRef(0);
    return computed({
        get: () => count.value > 0,
        set: (value: boolean) => value ? count.value++ : count.value--
    });
}