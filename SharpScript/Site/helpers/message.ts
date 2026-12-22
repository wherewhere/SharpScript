import { readonly, shallowRef } from "vue";

export function useMessage() {
    let persistent = '';
    const message = shallowRef(persistent);
    const scopes: { id: symbol, text: string }[] = [];
    const loading = shallowRef(false);

    async function runWithMessage<T>(text: string, action: (setPersistent: (text: string) => void) => T | PromiseLike<T>) {
        const id = Symbol();
        try {
            scopes.push({ id, text });
            message.value = text;
            loading.value = true;
            return await action(text => persistent = text);
        }
        finally {
            const index = scopes.findIndex(x => x.id === id);
            if (index >= 0) {
                scopes.splice(index, 1);
                const last = scopes[scopes.length - 1];
                if (last) {
                    message.value = last.text;
                }
                else {
                    message.value = persistent;
                    loading.value = false;
                }
            }
        }
    }

    return {
        message: readonly(message),
        loading: readonly(loading),
        runWithMessage
    };
}