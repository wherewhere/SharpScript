<template>
    <div class="split-panels" :direction="direction" ref="root">
        <div class="slotted slot1" :id="panel1Id">
            <slot name="panel1"></slot>
        </div>
        <div class="median" ref="median" role="separator" tabindex="0" :aria-label="ariaLabel"
             :aria-controls="`${panel1Id} ${panel2Id}`"
             :aria-orientation="direction === 'row' ? 'vertical' : 'horizontal'" :aria-valuenow="separatorValue"
             aria-valuemin="0" aria-valuemax="100" @pointerdown="pointerdown" @keydown="keydown">
            <span class="handle" aria-hidden="true"></span>
        </div>
        <div v-if="!collapsed" class="slotted slot2" :id="panel2Id">
            <slot name="panel2"></slot>
        </div>
    </div>
</template>

<script lang="ts" setup>
    import { onMounted, shallowRef, useId, useTemplateRef, watch } from "vue";

    const { direction = "row", collapsed, barsize = 8, barhandle, slot1minsize, slot2minsize, ariaLabel = "Resize panels" } = defineProps<{
        direction?: "row" | "column";
        collapsed?: boolean;
        barsize?: number;
        barhandle?: boolean;
        slot1minsize?: number;
        slot2minsize?: number;
        ariaLabel?: string;
    }>();

    const root = useTemplateRef("root");
    const median = useTemplateRef("median");
    const id = useId();
    const panel1Id = `${id}-panel1`;
    const panel2Id = `${id}-panel2`;
    const emit = defineEmits<{
        (e: "splittercollapsed", payload: { collapsed: boolean }): void;
        (e: "splitterresized", payload: { panel1size: number, panel2size: number }): void;
    }>();

    const isResizing = shallowRef(false);
    const separatorValue = shallowRef(50);

    watch(
        isResizing,
        (newValue, oldValue) => {
            if (newValue !== oldValue) {
                if (newValue) {
                    root.value!.setAttribute("resizing", '');
                } else {
                    root.value!.style.userSelect = '';
                    root.value!.style.cursor = '';
                    root.value!.removeAttribute("resizing");
                }
            }
        }
    );
    watch(
        () => direction,
        (newValue, oldValue) => {
            if (newValue !== oldValue) {
                root.value!.style.gridTemplateRows = '';
                root.value!.style.gridTemplateColumns = '';
                updateBarSizeStyle();
            }
        });
    watch(
        () => collapsed,
        (newValue, oldValue) => {
            if (newValue !== oldValue) {
                const realValue = newValue !== null && newValue !== undefined && newValue !== false;
                if (realValue) {
                    root.value!.setAttribute("collapsed", '');
                } else {
                    root.value!.removeAttribute("collapsed");
                }
                emit("splittercollapsed", { collapsed: realValue });
            }
        });
    watch(
        () => barsize,
        (newValue, oldValue) => {
            if (newValue !== oldValue) {
                updateBarSizeStyle();
            }
        });
    watch(
        () => barhandle,
        (newValue, oldValue) => {
            if (newValue !== oldValue) {
                const realValue = newValue !== null && newValue !== undefined && newValue !== false;
                if (realValue) {
                    root.value!.removeAttribute("no-barhandle");
                } else {
                    root.value!.setAttribute("no-barhandle", '');
                }
            }
        });

    let slot1size = 0, slot2size = 0, totalsize = 0, left = 0, right = 0, top = 0;

    function pointerdown(event: PointerEvent) {
        (event.currentTarget as HTMLElement).focus();
        isResizing.value = true;
        const clientRect = root.value!.getBoundingClientRect();
        left = clientRect.x;
        right = clientRect.right;
        top = clientRect.y;
        totalsize = direction === "row" ? clientRect.width : clientRect.height;

        root.value!.addEventListener("pointermove", resizeDrag);
        root.value!.addEventListener("pointerup", pointerup);
        root.value!.addEventListener("touchmove", touchmove);
        root.value!.addEventListener("touchend", pointerup);
    }

    function pointerup() {
        isResizing.value = false;
        emit("splitterresized", { panel1size: slot1size, panel2size: slot2size });
        root.value!.removeEventListener("pointermove", resizeDrag);
        root.value!.removeEventListener("pointerup", pointerup);
        root.value!.removeEventListener("touchmove", touchmove);
        root.value!.removeEventListener("touchend", pointerup);
    }

    function touchmove(e: TouchEvent) {
        if (e.touches.length) {
            const { clientX, clientY } = e.touches[0];
            resizeDrag({ clientX, clientY });
        }
    }

    function resizeDrag(e: { clientX: number, clientY: number }) {
        if (direction === "row") {
            const newMedianStart = (document.body.dir === '' || document.body.dir === "ltr") ? (e.clientX - left) : (right - e.clientX);
            resizeToPixel(newMedianStart - (barsize / 2));
        } else {
            const newMedianTop = e.clientY - top;
            resizeToPixel(newMedianTop - (barsize / 2));
        }
    }

    function resizeToPixel(firstPanelSize: number) {
        totalsize = direction === "row" ? root.value!.clientWidth : root.value!.clientHeight;
        const availableSize = Math.max(0, totalsize - barsize);
        const minimum1 = ensurevalue(slot1minsize);
        const minimum2 = ensurevalue(slot2minsize);
        slot1size = Math.min(Math.max(firstPanelSize, minimum1), Math.max(minimum1, availableSize - minimum2));
        slot2size = Math.max(0, availableSize - slot1size);
        const firstFraction = availableSize ? slot1size / availableSize : 0.5;
        const secondFraction = 1 - firstFraction;

        if (direction === "row") {
            root.value!.style.gridTemplateColumns = `${firstFraction}fr ${barsize}px ${secondFraction}fr`;
        } else {
            root.value!.style.gridTemplateRows = `${firstFraction}fr ${barsize}px ${secondFraction}fr`;
        }
        separatorValue.value = Math.round(firstFraction * 100);
    }

    function resizeToPercent(value: number) {
        totalsize = direction === "row" ? root.value!.clientWidth : root.value!.clientHeight;
        resizeToPixel(Math.max(0, totalsize - barsize) * value / 100);
    }

    function keydown(event: KeyboardEvent) {
        const decreaseKey = direction === "row" ? "ArrowLeft" : "ArrowUp";
        const increaseKey = direction === "row" ? "ArrowRight" : "ArrowDown";
        const step = event.shiftKey ? 10 : 2;

        switch (event.key) {
            case decreaseKey:
                event.preventDefault();
                resizeToPercent(separatorValue.value - step);
                break;
            case increaseKey:
                event.preventDefault();
                resizeToPercent(separatorValue.value + step);
                break;
            case "Home":
                event.preventDefault();
                resizeToPercent(0);
                break;
            case "End":
                event.preventDefault();
                resizeToPercent(100);
                break;
            default:
                return;
        }

        emit("splitterresized", { panel1size: slot1size, panel2size: slot2size });
    }

    function updateBarSizeStyle() {
        if (median.value && median.value.style) {
            if (direction === "row") {
                median.value.style.inlineSize = `${barsize}px`;
                median.value.style.blockSize = '';
            }
            else {
                median.value.style.blockSize = `${barsize}px`;
                median.value.style.inlineSize = '';
            }
        }
    }

    function ensurevalue(value: string | number | undefined) {
        if (!value) { return 0; }
        else if (typeof value === "number") { return value; }
        else {
            const normalized = value.trim().toLowerCase();
            return normalized.endsWith('%') ? totalsize * parseFloat(normalized) / 100
                : normalized.endsWith("px") ? parseFloat(normalized)
                    : normalized.endsWith("fr") ? totalsize * parseFloat(normalized)
                        : 0;
        }
    }

    onMounted(updateBarSizeStyle);
</script>

<style lang="scss" scoped>
    @use "../styles/theme";
    @use "../styles/colors";

    $sizer-base-background: colors.$card-background-fill-color-default;
    $sizer-base-background-pointer-over: colors.$control-fill-color-secondary;
    $sizer-base-background-pressed: colors.$control-fill-color-tertiary;
    $sizer-base-background-disabled: colors.$control-fill-color-disabled;
    $sizer-base-border: colors.$card-stroke-color-default;
    $button-border-top-pointer-over: (
        light: colors.$control-stroke-color-default,
        dark: colors.$control-stroke-color-secondary
    );
    $button-border-bottom-pointer-over: (
        light: colors.$control-stroke-color-secondary,
        dark: colors.$control-stroke-color-default
    );
    $sizer-base-foreground: colors.$control-strong-fill-color-default;

    $sizer-base-thumb-height: 24px;
    $sizer-base-thumb-width: 4px;
    $sizer-base-thumb-radius: 2px;
    $sizer-base-padding: 4px;

    div.split-panels {
        display: grid;

        &[resizing] {
            user-select: none;

            &[direction=row] {
                cursor: col-resize;
            }

            &[direction=column] {
                cursor: row-resize;
            }
        }

        &[direction=row] {
            grid-template-columns: var(--first-size, 1fr) max-content var(--second-size, 1fr);

            .median {
                grid-column: 2 / 3;

                &:hover {
                    cursor: col-resize;
                }

                span.handle {
                    height: $sizer-base-thumb-height;
                }
            }

            .slot1 {
                grid-column: 1 / 2;
                grid-row: 1 / 1;
            }

            .slot2 {
                grid-column: 3 / 4;
                grid-row: 1 / 1;
            }
        }

        &[direction=column] {
            grid-template-rows: var(--first-size, 1fr) max-content var(--second-size, 1fr);

            .median {
                grid-row: 2 / 3;

                &:hover {
                    cursor: row-resize;
                }

                span.handle {
                    width: $sizer-base-thumb-height;
                }
            }

            .slot1 {
                grid-row: 1 / 2;
                grid-column: 1 / 1;
            }

            .slot2 {
                grid-row: 3 / 4;
                grid-column: 1 / 1;
            }
        }

        &[collapsed] {
            grid-template-columns: 1fr !important;
            grid-template-rows: none !important;
        }

        &[collapsed] .median {
            display: none;
        }

        &[collapsed] #slot2 {
            display: none;
        }

        &[no-barhandle] .median span.handle {
            display: none;
        }
    }

    .median {
        box-sizing: border-box;
        border-radius: colors.$control-corner-radius;
        display: inline-flex;
        align-items: center;
        justify-content: center;
        transition: background-color colors.$control-faster-animation-duration ease-in-out;

        &:focus-visible {
            outline: 2px solid;
            outline-offset: -2px;

            @include theme.auto-theme {
                outline-color: theme.themed(colors.$focus-stroke-color-outer);
            }
        }

        span.handle {
            border-radius: 1px;
            margin: $sizer-base-padding;
            transition: border-color colors.$control-faster-animation-duration ease-in-out;
        }

        @include theme.auto-theme {
            background: theme.themed($sizer-base-background);
            border: 1px solid theme.themed($sizer-base-border);

            span.handle {
                border: 1px solid theme.themed($sizer-base-foreground);
            }

            &:not(:disabled) {
                &:hover {
                    background: theme.themed($sizer-base-background-pointer-over);
                    border-top: 1px solid theme.themed($button-border-top-pointer-over);
                    border-bottom: 1px solid theme.themed($button-border-bottom-pointer-over);
                }

                &:active {
                    background: theme.themed($sizer-base-background-pressed);
                }
            }

            &:disabled {
                background: theme.themed($sizer-base-background-disabled);
            }
        }
    }

    .slotted {
        overflow: auto;
    }
</style>