import { hoverTooltip } from "@codemirror/view";
import { mapTextTagsToType, renderPartsTo } from "../helpers/render-parts";
import type { dotnet } from "../worker";

export function createTooltip(getInfoTipAsync: typeof dotnet.getInfoTipAsync, options?: Parameters<typeof hoverTooltip>[1]) {
    return hoverTooltip(async (_, pos) => {
        const tooltip = await getInfoTipAsync(pos);
        if (!tooltip) { return null; }
        const span = tooltip.span;
        return {
            pos: span.start,
            end: span.end,
            create() {
                const dom = document.createElement("div")
                dom.classList.add("mirrorsharp-infotip");
                dom.role = "tooltip";
                tooltip.sections.forEach((section, index) => {
                    const element = document.createElement("div");
                    element.className = "mirrorsharp-parts-section";
                    if (index === 0) {
                        const icon = document.createElement("span");
                        icon.classList.add("cm-completionIcon", `cm-completionIcon-${mapTextTagsToType(tooltip.tags)}`);
                        icon.ariaHidden = "true";
                        element.appendChild(icon);
                    }
                    renderPartsTo(element, section.taggedParts, false);
                    dom.appendChild(element);
                });
                return { dom };
            }
        };
    }, options);
}