/// <reference types="./env" />
export type DeepMutable<T> =
    T extends Promise<infer U>
        ? Promise<DeepMutable<U>>
        : T extends readonly (infer U)[]
            ? DeepMutable<U>[]
            : T extends (...args: any[]) => any
                ? T
                : T extends object
                    ? { -readonly [K in keyof T]: DeepMutable<T[K]> }
                    : T;
export type lang = "csharp" | "vb" | "il" | "plaintext";