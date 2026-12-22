<template>
    <main class="content" :aria-busy="loading || !isInitDotnet">
        <SplitPanels class="split-view" :direction="direction" :aria-label="t('accessibility.resizePanels')">
            <template #panel1>
                <div class="toolbar" role="toolbar" :aria-label="t('accessibility.inputToolbar')">
                    <div class="toolgroup">
                        <ComboBox name="language" :title="t('input.language.title')"
                                  :aria-label="t('input.language.title')" :placeholder="t('input.language.placeholder')"
                                  position="below" v-model="language">
                            <ComboBoxItem title="CSharp" value="CSharp">C#</ComboBoxItem>
                            <ComboBoxItem title="VisualBasic" value="VisualBasic">VB</ComboBoxItem>
                            <ComboBoxItem title="Mono IL" value="IL">IL</ComboBoxItem>
                            <ComboBoxItem title="CoreCLR IL" value="CIL">CIL</ComboBoxItem>
                        </ComboBox>
                        <ToggleButton v-if="!isIL" v-model="isScript" :aria-label="t('input.language.script')">
                            {{ t("input.language.script") }}
                        </ToggleButton>
                    </div>
                    <div class="toolgroup">
                        <button type="button" :title="loading ? message : t('input.process.title')"
                                :aria-label="loading ? message : t('input.process.title')" :aria-busy="loading"
                                @click="processAsync" :disabled="loading || isSyntaxTree" class="icon-button">
                            <ProgressRing v-if="loading" style="width: 12px; height: 12px;" />
                            <TriangleRight12Filled v-else style="fill: currentColor;" aria-hidden="true" />
                        </button>
                        <ComboBox name="version" v-if="inputLanguages.length" v-model="inputLanguage"
                                  :aria-label="t('input.version.title')" :title="t('input.version.title')" position="below"
                                  :placeholder="t('input.version.placeholder')">
                            <ComboBoxItem v-for="item in inputLanguages" :title="item" :value="item">
                                {{ getVersion(item) }}
                            </ComboBoxItem>
                        </ComboBox>
                    </div>
                </div>
                <CodeMirror class="editor" v-model:value="code" :language="getLauguage()" :readonly="loading"
                            :lint-gutter="lintGutter" :linter="linter" :keymap="keymapProp" :signature="signature" ref="editor"
                            :roslyn-tooltip="roslynTooltip.input" :roslyn-completion="roslynCompletion" @change="onChange"
                            :content-attrs="{ 'aria-label': t('accessibility.inputEditor'), 'aria-description': t('accessibility.editorDescription') }" />
            </template>
            <template #panel2>
                <div class="toolbar" role="toolbar" :aria-label="t('accessibility.outputToolbar')">
                    <div class="toolgroup">
                        <ComboBox name="output" :title="t('output.language.title')"
                                  :aria-label="t('output.language.title')" :placeholder="t('output.language.placeholder')"
                                  position="below" v-model="output">
                            <ComboBoxItem title="CSharp" value="CSharp">C#</ComboBoxItem>
                            <ComboBoxItem title="IL" value="IL">IL</ComboBoxItem>
                            <ComboBoxItem title="Run" value="Run">{{ t("output.language.run") }}</ComboBoxItem>
                            <ComboBoxItem title="SyntaxTree" value="SyntaxTree" :disabled="isIL">
                                {{ t("output.language.syntaxTree") }}
                            </ComboBoxItem>
                        </ComboBox>
                        <button type="button" class="icon-button" v-if="isInitLinter || isIL"
                                :title="t('output.format.title')" :aria-label="t('output.format.title')"
                                @click="formatEditorAsync" :disabled="loading">
                            <CodeText16Regular style="fill: currentColor;" aria-hidden="true" />
                        </button>
                    </div>
                    <div class="toolgroup">
                        <button type="button" class="icon-button" v-if="hasHash" :title="t('output.share.title')"
                                :aria-label="t('output.share.title')" @click="shareCurrentUrlAsync">
                            <Share16Regular style="fill: currentColor;" aria-hidden="true" />
                        </button>
                        <button type="button" class="icon-button" v-if="isInitLinter && !diagnostics.errors.length"
                                :aria-label="t('output.download.title')" :title="t('output.download.title')"
                                @click="downloadAssemblyAsync" :disabled="loading">
                            <ArrowDownload16Regular style="fill: currentColor;" aria-hidden="true" />
                        </button>
                        <button type="button" class="icon-button" v-if="!isInitLinter" :title="t('output.linter.title')"
                                :aria-label="t('output.linter.title')" @click="initLinterAsync" :disabled="loading">
                            <Sparkle16Regular style="fill: currentColor;" aria-hidden="true" />
                        </button>
                        <ComboBox name="version" v-if="outputLanguages.length" v-model="outputLanguage" position="below"
                                  :aria-label="t('output.version.title')" :title="t('output.version.title')"
                                  :placeholder="t('output.version.placeholder')">
                            <ComboBoxItem v-for="item in outputLanguages" :title="item" :value="item">
                                {{ getVersion(item) }}
                            </ComboBoxItem>
                        </ComboBox>
                    </div>
                </div>
                <div class="editor">
                    <CodeMirror v-if="isDecompile && results.decompiled && !diagnostics.errors.length"
                                v-model:value="results.decompiled" :language="getOutputLanguage()"
                                :roslyn-tooltip="roslynTooltip.output" :readonly="true" style="flex: 1;"
                                :content-attrs="{ 'aria-label': t('accessibility.outputEditor'), 'aria-description': t('accessibility.editorDescription') }" />
                    <div class="output" v-else>
                        <ol class="syntax-tree" v-if="isSyntaxTree && syntaxTree" role="tree"
                            :aria-label="t('output.language.syntaxTree')">
                            <SyntaxTreeItem :item="syntaxTree" />
                        </ol>
                        <output v-else-if="isRun && results.outputs.length && !diagnostics.errors.length"
                                :aria-label="t('accessibility.consoleOutput')" aria-live="polite">
                            <pre class="unset" v-for="item in renderConsole(results.outputs)" v-html="item"></pre>
                        </output>
                        <table cellpadding="4" :aria-label="t('accessibility.diagnostics')"
                               v-else-if="diagnostics.errors.length || diagnostics.warnings.length || diagnostics.infos.length">
                            <thead>
                                <tr>
                                    <th scope="col" :aria-label="t('accessibility.severity')"></th>
                                    <th scope="col">ID</th>
                                    <th scope="col">{{ t("output.diagnostic.message") }}</th>
                                    <th scope="col">{{ t("output.diagnostic.location") }}</th>
                                </tr>
                            </thead>
                            <tbody>
                                <tr v-for="item in [...diagnostics.errors, ...diagnostics.warnings, ...diagnostics.infos]">
                                    <td :class="item.severity.toLowerCase() + '-icon'" :title="item.severity"
                                        :aria-label="item.severity"></td>
                                    <td>{{ item.id }}</td>
                                    <td class="message">{{ item.message }}</td>
                                    <td>{{ getLocation(item) }}</td>
                                </tr>
                            </tbody>
                        </table>
                    </div>
                </div>
            </template>
        </SplitPanels>
        <footer class="status-bar" :aria-label="t('accessibility.status')">
            <div style="height: 20px;" role="status" aria-live="polite">
                <Alert16Regular style="fill: currentColor; margin: 3px 4px -3px 0;" aria-hidden="true" />
                <span>{{ message }}</span>
            </div>
            <div style="height: 20px; border-radius: 2px;" role="button" tabindex="0"
                 :aria-label="t('accessibility.clearOutput', [diagnostics.errors.length, diagnostics.warnings.length])"
                 @dblclick="resetResults" @keydown.enter="resetResults" @keydown.space.prevent="resetResults">
                <span :title="t('status.errors', [diagnostics.errors.length])">
                    <DismissCircle16Regular style="fill: currentColor; margin: 3px 0 -3px 0;" aria-hidden="true" />
                    <span style="margin: 0 0 0 4px;">{{ diagnostics.errors.length }}</span>
                </span>
                <span :title="t('status.warnings', [diagnostics.warnings.length])" style="margin: 0 0 0 4px;">
                    <Warning16Regular style="fill: currentColor; margin: 3px 0 -3px 0;" aria-hidden="true" />
                    <span style="margin: 0 0 0 4px;">{{ diagnostics.warnings.length }}</span>
                </span>
            </div>
        </footer>
    </main>
    <div class="loading-progress" v-if="!isInitDotnet" role="progressbar" :aria-label="t('message.loadingDotnet')">
    </div>
</template>

<script lang="ts" setup>
    import type { DeepMutable } from "./types";
    import type { Extension } from "@codemirror/state";
    import type { AstNodeItem, DiagnosticSeverity, TextChanges } from "sharp-script";
    import type { setProperty, DotNetWorker, DiagnosticWrapper } from "./worker";
    import type { ChangeHandler, ExtensionHandler, TooltipHandler } from "./components/CodeMirror.vue";
    import { computed, nextTick, onMounted, ref, shallowRef, useTemplateRef, watch, watchPostEffect } from "vue";
    import { useI18n } from "vue-i18n";
    import { useSeoMeta } from "@unhead/vue";
    import { compressToEncodedURIComponent, decompressFromEncodedURIComponent } from "lz-string";
    import { useAnalytics } from "./helpers/analytics";
    import { wrap, proxy } from "comlink";
    import { AnsiUp } from "ansi_up";
    import { keymap, type ViewUpdate } from "@codemirror/view";
    import { createCompletion } from "./editor/completion";
    import { createLinter } from "./editor/diagnostics";
    import { createFormatKeymap, formatAsync } from "./editor/formatting";
    import { createTooltip } from "./editor/hover";
    import { signatureHelp } from "./editor/signature";
    import { csharpExample, vbExample, ilExample, cilExample } from "./helpers/examples";
    import { getCustomCompletionAsync } from "./helpers/fingerprinting";
    import { setTimeoutAsync } from "./helpers/utils";
    import { shareCurrentUrlAsync } from "./helpers/share";
    import { inputSchema, outputSchema } from "./helpers/schema";
    import { useLoading, useMessage } from "./helpers/message.ts";
    import { keywords } from "./package.json";
    import AsyncLock from "async-lock";
    import ComboBox from "./components/ComboBox.vue";
    import ComboBoxItem from "./components/ComboBoxItem.vue";
    import ProgressRing from "./components/ProgressRing.vue";
    import SplitPanels from "./components/SplitPanels.vue";
    import CodeMirror from "./components/CodeMirror.vue";
    import SyntaxTreeItem from "./components/SyntaxTreeItem.vue";
    import ToggleButton from "./components/ToggleButton.vue";
    import TriangleRight12Filled from "@fluentui/svg-icons/icons/triangle_right_12_filled.svg?component";
    import CodeText16Regular from "@fluentui/svg-icons/icons/code_text_16_regular.svg?component";
    import Share16Regular from "@fluentui/svg-icons/icons/share_16_regular.svg?component";
    import ArrowDownload16Regular from "@fluentui/svg-icons/icons/arrow_download_16_regular.svg?component";
    import Sparkle16Regular from "@fluentui/svg-icons/icons/sparkle_16_regular.svg?component";
    import Alert16Regular from "@fluentui/svg-icons/icons/alert_16_regular.svg?component";
    import DismissCircle16Regular from "@fluentui/svg-icons/icons/dismiss_circle_16_regular.svg?component";
    import Warning16Regular from "@fluentui/svg-icons/icons/warning_16_regular.svg?component";

    const { locale, t } = useI18n();
    watchPostEffect(() => document.documentElement.lang = locale.value);

    const title = "SharpScript";
    const description = computed(() => t("description"));
    const author = "wherewhere";
    useSeoMeta({
        // Basic SEO
        title,
        description,
        author: author,

        // Open Graph
        ogTitle: title,
        ogDescription: description,
        ogType: "website",
        ogLocale: () => locale.value.replace('-', '_'),
        ogSiteName: title,

        // Twitter
        twitterCard: "summary",
        twitterSite: "@wherewhere7",

        // Product specific (structured data will be generated)
        articleAuthor: [author],
        articleTag: keywords
    });

    let noreferrer = false;
    const hash = location.hash.substring(1);
    const hasHash = shallowRef(!!hash);
    if (hash) {
        const params = new URLSearchParams(hash);
        if (params.has("noreferrer")) {
            noreferrer = params.get("noreferrer") !== "false";;
        }
    }
    useAnalytics(noreferrer);

    const code = shallowRef(csharpExample);
    const language = shallowRef<"CSharp" | "VisualBasic" | "IL" | "CIL">("CSharp");
    const inputLanguages = ref<readonly string[]>(["Default", "CSharp1", "CSharp2", "CSharp3", "CSharp4", "CSharp5", "CSharp6", "CSharp7", "CSharp7_1", "CSharp7_2", "CSharp7_3", "CSharp8", "CSharp9", "CSharp10", "CSharp11", "CSharp12", "CSharp13", "CSharp14", "CSharp15", "LatestMajor", "Preview", "Latest"]);
    const inputLanguage = shallowRef<string | undefined>("Preview");
    const isScript = shallowRef(false);
    const output = shallowRef<"Run" | "CSharp" | "IL" | "SyntaxTree">("Run");
    const outputLanguages = ref<readonly string[]>([]);
    const outputLanguage = shallowRef<string | undefined>("CSharp1");
    const loading = useLoading();
    const results = ref<{
        decompiled?: string,
        outputs: readonly string[]
    }>({ outputs: [] });
    function resetResults() { results.value = { outputs: [] }; }

    const isRun = computed(() => output.value === "Run");
    const isSyntaxTree = computed(() => output.value === "SyntaxTree");
    const isDecompile = computed(() => !isRun.value && !isSyntaxTree.value);

    const { message, runWithMessage, setPersistent } = useMessage();

    let dotnet: DotNetWorker | undefined;
    watch(
        language,
        async (newValue, oldValue) => {
            if (newValue !== oldValue) {
                try {
                    loading.value = true;
                    await runWithMessage(t("message.changingLanguage"), async () => {
                        if (code.value === getDefaultCode(oldValue)) {
                            code.value = getDefaultCode(newValue);
                        }
                        const isIL = newValue === "IL" || newValue === "CIL";
                        await (isIL ? initDotNetAsync() : initCompilerAsync());
                        await dotnet!.setLanguageTypeAsync(newValue);
                        await dotnet!.setInputLanguageVersionAsync(inputLanguage.value);
                        let currentInputLanguage;
                        [inputLanguages.value, currentInputLanguage] = await Promise.all([
                            dotnet!.getInputLanguageVersionsAsync(),
                            dotnet!.getInputLanguageVersionAsync()
                        ]);
                        if (currentInputLanguage) {
                            inputLanguage.value = currentInputLanguage;
                        }
                        if (output.value === "SyntaxTree") {
                            if (isIL) {
                                syntaxTree.value = undefined;
                            }
                            else {
                                await Promise.all([
                                    updateSyntaxTreeAsync(),
                                    initLinterAsync()
                                ]);
                            }
                        }
                    });
                }
                catch (e: any) {
                    setPersistent(t("message.error", e?.message || `${e}`));
                    console.error(e);
                }
                finally {
                    loading.value = false;
                }
            }
        }
    )
    watch(
        inputLanguage,
        async (newValue, oldValue) => {
            if (newValue !== oldValue) {
                try {
                    loading.value = true;
                    await runWithMessage(t("message.changingVersion"), async () => {
                        await initDotNetAsync();
                        await dotnet!.setInputLanguageVersionAsync(newValue);
                    });
                }
                catch (e: any) {
                    setPersistent(t("message.error", e?.message || `${e}`));
                    console.error(e);
                }
                finally {
                    loading.value = false;
                }
            }
        }
    );
    watch(
        isScript,
        async (newValue, oldValue) => {
            if (newValue !== oldValue) {
                try {
                    loading.value = true;
                    await runWithMessage(t("message.changingOutput"), async () => {
                        await initDotNetAsync();
                        await dotnet!.setSourceCodeKind(newValue ? "Script" : "Regular");
                    });
                }
                catch (e: any) {
                    setPersistent(t("message.error", e?.message || `${e}`));
                    console.error(e);
                }
                finally {
                    loading.value = false;
                }
            }
        }
    );
    watch(
        output,
        async (newValue, oldValue) => {
            if (newValue !== oldValue) {
                try {
                    loading.value = true;
                    await runWithMessage(t("message.changingOutput"), async () => {
                        await initDotNetAsync();
                        if (newValue === "SyntaxTree") {
                            outputLanguages.value = [];
                            if (isIL.value) {
                                syntaxTree.value = undefined;
                            }
                            else {
                                await Promise.all([
                                    updateSyntaxTreeAsync(),
                                    initLinterAsync()
                                ]);
                            }
                        }
                        else {
                            await dotnet!.setOutputTypeAsync(newValue);
                            await dotnet!.setOutputLanguageVersionAsync(outputLanguage.value);
                            let currentOutputLanguage;
                            [outputLanguages.value, currentOutputLanguage] = await Promise.all([
                                dotnet!.getOutputLanguageVersionsAsync(),
                                dotnet!.getOutputLanguageVersionAsync()
                            ]);
                            if (currentOutputLanguage) {
                                outputLanguage.value = currentOutputLanguage;
                            }
                        }
                    });
                }
                catch (e: any) {
                    setPersistent(t("message.error", e?.message || `${e}`));
                    console.error(e);
                }
                finally {
                    loading.value = false;
                }
            }
        }
    );
    watch(
        outputLanguage,
        async (newValue, oldValue) => {
            if (newValue !== oldValue) {
                try {
                    loading.value = true;
                    await runWithMessage(t("message.changingVersion"), async () => {
                        await initDotNetAsync();
                        await dotnet!.setOutputLanguageVersionAsync(newValue);
                    });
                }
                catch (e: any) {
                    setPersistent(t("message.error", e?.message || `${e}`));
                    console.error(e);
                }
                finally {
                    loading.value = false;
                }
            }
        }
    );
    watch(
        () => results.value.decompiled,
        async (newValue, oldValue) => {
            if (newValue !== oldValue && output.value === "CSharp") {
                setCSharpInfoTipLiteAsync(newValue ?? '');
            }
        }
    )

    async function resetCodeAsync(code: string) {
        try {
            return await dotnet!.resetCodeAsync(code);
        }
        catch (e) {
            console.warn(e);
        }
    }

    let changeList: TextChanges[] = [];
    const locker = new AsyncLock();
    async function applyChangesAsync() {
        if (changeList.length) {
            await locker.acquire("applyChanges", async () => {
                if (changeList.length) {
                    const temp = changeList;
                    changeList = [];
                    try {
                        await dotnet!.applyChangesAsync(temp);
                    }
                    catch (e) {
                        changeList = changeList.length
                            ? [...temp, ...changeList]
                            : temp;
                        console.warn(e);
                    }
                }
            });
        }
    }

    async function formatCodeAsync() {
        try {
            return await dotnet!.formatCodeAsync();
        }
        catch (e) {
            console.warn(e);
        }
    }

    const isIL = computed(() => language.value === "IL" || language.value === "CIL");

    const diagnostics = ref({
        errors: [] as DiagnosticWrapper[],
        warnings: [] as DiagnosticWrapper[],
        infos: [] as DiagnosticWrapper[]
    });
    function createDiagnostic<T extends DiagnosticSeverity>(message: string, severity: T) {
        return {
            id: '' as const,
            location: {
                start: { line: 0, character: 0 },
                end: { line: 0, character: 0 }
            } as const,
            message,
            severity,
            actions: [],
            tags: []
        };
    }

    async function processAsync() {
        if (loading.value) {
            return {
                diagnostics: [createDiagnostic("Already handling a request.", "Error")],
                outputs: []
            };
        }
        try {
            loading.value = true;
            return await runWithMessage(t("message.compiling"), async () => {
                setSettings();
                await (isIL.value ? initDotNetAsync() : initCompilerAsync());
                await initEditerAsync();
                await applyChangesAsync();
                await nextTick();
                const result = await dotnet!.processAsync();
                results.value = result;
                diagnostics.value = {
                    errors: [],
                    warnings: [],
                    infos: []
                };
                result.diagnostics.forEach(diagnostic => {
                    switch (diagnostic.severity) {
                        case "Error":
                            diagnostics.value.errors.push(diagnostic);
                            break;
                        case "Warning":
                            diagnostics.value.warnings.push(diagnostic);
                            break;
                        case "Info":
                        case "Hidden":
                        default:
                            if (!diagnostic.tags.some(x => x.startsWith("EnforceOnBuild"))) {
                                diagnostics.value.infos.push(diagnostic);
                            }
                            break;
                    }
                });
                return result;
            });
        }
        catch (e: any) {
            const mesg = e?.message || `${e}`;
            setPersistent(t("message.error", mesg));
            const diagnostic = createDiagnostic(mesg, "Error");
            diagnostics.value.errors.push(diagnostic);
            console.error(e);
            return {
                diagnostics: [diagnostic],
                outputs: []
            };
        }
        finally {
            loading.value = false;
        }
    }

    async function getDiagnosticsAsync() {
        try {
            await applyChangesAsync();
            return await dotnet!.getDiagnosticsAsync();
        }
        catch (e) {
            console.warn(e);
            return new Promise<ReturnType<(typeof dotnet & object)["getDiagnosticsAsync"]>>(() => { });
        }
    }

    async function getCompletionsAsync(position: number) {
        try {
            await applyChangesAsync();
            return await dotnet!.getCompletionsAsync(position);
        }
        catch (e) {
            console.warn(e);
            return [];
        }
    }

    async function getInfoTipAsync(position: number) {
        try {
            await applyChangesAsync();
            return await dotnet!.getInfoTipAsync(position);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function getSignatureHelpAsync(position: number, triggerKind: 0 | 1 | 2, triggerCharacter: string) {
        try {
            await applyChangesAsync();
            return await dotnet!.getSignatureHelpAsync(position, triggerKind, triggerCharacter);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function getAstAsync() {
        try {
            await applyChangesAsync();
            return await dotnet!.getAstAsync();
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function setCSharpInfoTipLiteAsync(code: string) {
        try {
            return await dotnet!.setCSharpInfoTipLiteAsync(code);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function getCSharpInfoTipLiteAsync(position: number) {
        try {
            return await dotnet!.getCSharpInfoTipLiteAsync(position);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function diagnosticInvokeAsync(index: number) {
        try {
            return await dotnet!.diagnosticInvokeAsync(index);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function completionGetDescriptionAsync(index: number) {
        try {
            return await dotnet!.completionGetDescriptionAsync(index);
        }
        catch (e) {
            console.warn(e);
        }
    }

    async function completionGetChangeAsync(index: number) {
        try {
            return await dotnet!.completionGetChangeAsync(index);
        }
        catch (e) {
            console.warn(e);
        }
    }

    const editor = useTemplateRef("editor");
    async function formatEditorAsync() {
        try {
            loading.value = true;
            await runWithMessage(t("message.formatting"),
                () => formatAsync(editor.value!.editor!, isIL, formatCodeAsync));
        }
        catch (e) {
            console.warn(e);
        }
        finally {
            loading.value = false;
        }
    }

    async function downloadAssemblyAsync() {
        try {
            loading.value = true;
            await runWithMessage(t("message.compiling"), async () => {
                await applyChangesAsync();
                const href = await dotnet!.getAssemblyLinkAsync();
                if (href) {
                    const link = document.createElement('a');
                    link.href = href;
                    link.download = "SharpScript.zip";
                    link.click();
                }
            });
        }
        catch (e: any) {
            setPersistent(t("message.error", e?.message || `${e}`));
            console.error(e);
        }
        finally {
            loading.value = false;
        }
    }

    let astRequest = 0;
    async function updateSyntaxTreeAsync() {
        if (!isIL.value) {
            await initCompilerAsync();
            const request = ++astRequest;
            const ast = await getAstAsync();
            if (request === astRequest) {
                syntaxTree.value = ast;
            }
        }
    }

    async function initLinterAsync() {
        try {
            loading.value = true;
            await runWithMessage(t("message.initLinter"), async () => {
                await (isIL.value ? initDotNetAsync() : initCompilerAsync());
                await initEditerAsync();
            });
        }
        catch (e) {
            console.warn(e);
        }
        finally {
            loading.value = false;
        }
    }

    const isInitDotnet = shallowRef(false);
    let noWorker = false;
    async function initDotNetAsync() {
        if (!isInitDotnet.value) {
            await runWithMessage(t("message.loadingDotnet"), async () => {
                await locker.acquire("initDotNet", async () => {
                    if (!isInitDotnet.value) {
                        if (noWorker) {
                            dotnet!.init();
                        }
                        else {
                            await runWithMessage(t("message.initWebWorker"),
                                () => dotnet!.init(document.baseURI, proxy<setProperty>((x, y) => document.documentElement.style.setProperty(x, y))));
                        }
                        await dotnet!.startAsync();
                        isInitDotnet.value = true;
                    }
                });
            });
        }
    }

    let isInitCompiler = false;
    async function initCompilerAsync() {
        if (!isInitCompiler) {
            await locker.acquire("initCompiler", async () => {
                if (!isInitCompiler) {
                    await initDotNetAsync();
                    await runWithMessage(t("message.downloadReferences"), async () => {
                        if (noWorker) {
                            await setTimeoutAsync(1);
                        }
                        await dotnet!.initAsync();
                        isInitCompiler = true;
                    });
                }
            });
        }
    }

    const isInitLinter = shallowRef(false);
    const syntaxTree = shallowRef<AstNodeItem>();
    const onChange = shallowRef<ChangeHandler>();
    const linter = ref<Extension | undefined>();
    const lintGutter = ref(false);
    const signature = ref<Extension | undefined>();
    const roslynCompletion = ref<ExtensionHandler>();
    const roslynTooltip = ref({
        input: undefined as TooltipHandler,
        output: undefined as TooltipHandler
    });
    const keymapProp = ref<Extension | undefined>();
    async function initEditerAsync() {
        if (!isInitLinter.value) {
            await resetCodeAsync(code.value);

            onChange.value = ({ changes }: ViewUpdate) => {
                const events: TextChanges = [];
                changes.iterChanges((fromA, toA, _, __, inserted) => {
                    events.push({
                        span: {
                            start: fromA,
                            end: toA,
                        },
                        newText: inserted.toString(),
                    });
                });
                events.sort((a, b) => {
                    if (!("span" in a)) { return 1; }
                    if (!("span" in b)) { return -1; }
                    return (b.span.start - a.span.start);
                });
                changeList.push(events);
            };

            linter.value = createLinter(
                () => {
                    if (isSyntaxTree.value) {
                        updateSyntaxTreeAsync();
                    }
                },
                getDiagnosticsAsync,
                diagnosticInvokeAsync,
                diagnostics,
                language
            );
            lintGutter.value = true;

            roslynCompletion.value = async () => createCompletion(
                getCompletionsAsync,
                completionGetDescriptionAsync,
                completionGetChangeAsync,
                getCustomCompletionAsync(isIL, await dotnet!.fingerprinting)
            );

            roslynTooltip.value.input = options => createTooltip(getInfoTipAsync, options);
            roslynTooltip.value.output = () => createTooltip(getCSharpInfoTipLiteAsync);

            signature.value = signatureHelp(getSignatureHelpAsync, {
                title: t("accessibility.signatureHelp"),
                previous: t("accessibility.previousSignature"),
                next: t("accessibility.nextSignature"),
                position: (current, total) => t("accessibility.signaturePosition", [current, total])
            });

            keymapProp.value = keymap.of(createFormatKeymap(isIL, formatCodeAsync));

            isInitLinter.value = true;
        }
    }

    function getLauguage() {
        switch (language.value) {
            case "IL":
            case "CIL":
                return "il";
            case "CSharp":
                return "csharp";
            case "VisualBasic":
                return "vb";
            default:
                return "plaintext";
        }
    }

    function getOutputLanguage() {
        switch (output.value) {
            case "IL":
                return "il";
            case "CSharp":
                return "csharp";
            default:
                return "plaintext";
        }
    }

    function getVersion(version?: string) {
        switch (version) {
            case "Default":
                return t("version.default");
            case "LatestMajor":
                return t("version.latestMajor");
            case "Preview":
                return t("version.preview");
            case "Latest":
                return t("version.latest");
            default:
                return version ? version.replace("VisualBasic", "VB ").replace("CSharp", "C# ").replace('_', '.') : '';
        }
    }

    function getDefaultCode(language: string) {
        switch (language) {
            case "CSharp":
                return csharpExample;
            case "VisualBasic":
                return vbExample;
            case "IL":
                return ilExample;
            case "CIL":
                return cilExample;
            default:
                return '';
        }
    }

    function getLocation(item: DiagnosticWrapper) {
        return `[${item.location.start.line + 1}, ${item.location.start.character}] - [${item.location.end.line + 1}, ${item.location.end.character}]`;
    }

    let init = false;
    let hashChanged = false;
    function loadSettings() {
        if (hashChanged) {
            hashChanged = false;
            return;
        }
        const hash = location.hash.substring(1);
        if (hasHash.value = !!hash) {
            const params = new URLSearchParams(hash);
            language.value = params.get("language") as "CSharp" | "VisualBasic" | "IL" | "CIL" || "CSharp";
            inputLanguage.value = params.get("version")
                || (language.value === "VisualBasic" ? "Latest" : "Preview");
            output.value = params.get("output") as "Run" | "CSharp" | "IL" | "SyntaxTree" || "Run";
            outputLanguage.value = params.get("csversion") || "CSharp1";
            isScript.value = params.has("script") && params.get("script") !== "false";
            code.value = params.has("code")
                ? decompressFromEncodedURIComponent(params.get("code") || '')
                : getDefaultCode(language.value);
            noreferrer = params.has("noreferrer") && params.get("noreferrer") !== "false";
            init = params.has("init") && params.get("init") !== "false";
            return params.has("noworker") && params.get("noworker") !== "false";
        }
        else {
            language.value = "CSharp";
            inputLanguage.value = "Preview";
            output.value = "Run";
            outputLanguage.value = "CSharp1";
            isScript.value = false;
            code.value = getDefaultCode(language.value);
            noreferrer = init = false;
            return false;
        }
    }

    function setSettings() {
        const settings: Record<string, string> = {};
        if (noreferrer) {
            settings.noreferrer = '';
        }
        if (noWorker) {
            settings.noworker = '';
        }
        if (init) {
            settings.init = '';
        }
        if (language.value !== "CSharp") {
            settings.language = language.value;
        }
        if (output.value !== "Run") {
            settings.output = output.value;
        }
        if (isScript.value) {
            settings.script = '';
        }
        if (inputLanguages.value.length) {
            if (settings.language === "VisualBasic") {
                if (inputLanguage.value !== "Latest") {
                    settings.version = inputLanguage.value!;
                }
            }
            else {
                if (inputLanguage.value !== "Preview") {
                    settings.version = inputLanguage.value!;
                }
            }
        }
        if (settings.output === "CSharp") {
            if (outputLanguage.value !== "CSharp1") {
                settings.csversion = outputLanguage.value!;
            }
        }
        if (code.value) {
            settings.code = compressToEncodedURIComponent(code.value);
        }
        const hash = '#' + new URLSearchParams(settings).toString();
        if (location.hash !== hash) {
            hasHash.value = hashChanged = true;
            location.hash = hash;
        }
    }

    function renderConsole(output: readonly string[]) {
        const ansi_up = new AnsiUp();
        ansi_up.use_classes = true;
        return output.map(line => ansi_up.ansi_to_html(line));
    }

    const direction = shallowRef<"row" | "column">("row");
    onMounted(async () => {
        function onResize() {
            direction.value = innerWidth < innerHeight ? "column" : "row";
        }
        onResize();
        addEventListener("resize", onResize);
        await nextTick();
        const importWorker = () => import("./worker");
        if (loadSettings()) {
            dotnet = await importWorker().then(x => x.dotnet);
            noWorker = true;
        }
        else {
            const url = new URL(importWorker.toString().match(/import\(["'`](\S+)["'`]\)/)![1], import.meta.url);
            dotnet = wrap<DotNetWorker>(new Worker(url.href, { type: "module" }));
        }
        if (init) { initLinterAsync(); }
        addEventListener("hashchange", loadSettings);
        if (!document.modelContext) {
            await import("@w3c/webmcp-polyfill").then(x => x.installWebMCP());
        }
        const modelContext = document.modelContext;
        if (modelContext) {
            modelContext.registerTool({
                name: "process",
                title: "Process code",
                description: "Process the current editor code using the current settings. Use get_settings to inspect them or set_settings to change them before processing. Run mode executes the code in the application.",
                outputSchema,
                execute() {
                    return processAsync() as DeepMutable<ReturnType<typeof processAsync>>;
                }
            });
            modelContext.registerTool({
                name: "get_settings",
                title: "Get settings",
                description: "Get the current editor code and settings. Use before changing them with set_settings or processing the code with process.",
                outputSchema: inputSchema,
                execute() {
                    return {
                        language: language.value,
                        version: inputLanguage.value,
                        output: output.value,
                        csversion: outputLanguage.value,
                        script: isScript.value,
                        code: code.value
                    };
                }
            });
            modelContext.registerTool({
                name: "set_settings",
                title: "Set settings",
                description: "Update the editor code and settings without processing. Use get_settings to inspect the current values and process to apply them. Omitted or empty string fields remain unchanged; script is set to false unless explicitly set to true.",
                inputSchema,
                execute(inputObject) {
                    inputObject.language && (language.value = inputObject.language);
                    inputObject.version && (inputLanguage.value = inputObject.version);
                    inputObject.output && (output.value = inputObject.output);
                    inputObject.csversion && (outputLanguage.value = inputObject.csversion);
                    isScript.value = inputObject.script === true;
                    inputObject.code && (code.value = inputObject.code);
                    return "ok";
                }
            });
        }
    });
</script>

<style lang="scss">
    @use "./styles/fonts";
    @use "./styles/ansi";
    @use "./styles/theme";
    @use "./styles/colors";
    @use "./styles/controls";

    $base-transition: background-color colors.$control-faster-animation-duration ease-in-out;

    * {
        box-sizing: border-box;
    }

    :root {
        width: 100%;
        height: 100%;
        --large-gap-size: 8px;
        --font-size: #{colors.$content-control-font-size};
        --status-bar-height: 32px;

        @include theme.auto-theme {
            accent-color: theme.themed(colors.$accent-fill-color-default);
            color-scheme: theme.themed((light: light, dark: dark));
        }

        @media (max-width: 767px) {
            --large-gap-size: 6px;
            --font-size: #{colors.$caption-text-block-font-size};
            --status-bar-height: 28px;
        }
    }

    body {
        margin: 0;
        width: 100%;
        height: 100%;
        overflow: hidden;
        font-family: colors.$content-control-theme-font-family;
        font-size: var(--font-size);
        line-height: colors.$content-control-line-height;
        transition: $base-transition;

        @include theme.auto-theme {
            background: theme.themed(colors.$solid-background-fill-color-base);
            color: theme.themed(colors.$text-fill-color-primary);
        }

        #vue-app {
            width: 100%;
            height: 100%;
        }
    }

    #shareAPIPolyfill-container {
        color-scheme: light;

        button {
            color: inherit;
            border-radius: 0;
            line-height: normal;
        }
    }
</style>

<style lang="scss" scoped>
    @use "./styles/theme";
    @use "./styles/colors";

    $base-transition: background-color colors.$control-faster-animation-duration ease-in-out;

    :deep(pre.unset) {
        margin-top: 0;
        margin-bottom: 0;
        font-size: inherit;
        font-family: inherit;
        white-space: pre-wrap;
        word-wrap: break-word;
        word-break: break-word;
        overflow: visible;
        width: max-content;
    }

    .toolbar {
        display: flex;
        column-gap: 4px;
        overflow-x: auto;
        overflow-y: hidden;
        white-space: nowrap;
        justify-content: space-between;
        scrollbar-width: none;

        &::-webkit-scrollbar {
            display: none;
        }

        .toolgroup {
            display: flex;
            column-gap: 4px;
            flex-shrink: 0;

            button.icon-button {
                padding: 0;
                display: inline-flex;
                align-items: center;
                justify-content: center;
                width: var(--status-bar-height);
                height: var(--status-bar-height);
            }

            button,
            .combobox {
                height: var(--status-bar-height);
                flex-shrink: 0;
            }
        }
    }

    .loading-progress {
        bottom: 0;
        width: var(--blazor-load-percentage, 0%);
        height: 3px;
        transition: all 0.2s ease-in-out;
        overflow: hidden;
        position: absolute;

        @include theme.auto-theme {
            background: theme.themed(colors.$accent-fill-color-default);
        }
    }

    .content {
        height: 100%;
        padding: var(--large-gap-size) var(--large-gap-size) 0 var(--large-gap-size);

        $status-bar-height: var(--status-bar-height);

        div.split-view {
            height: calc(100% - $status-bar-height);
            gap: var(--large-gap-size);

            :deep(.slotted) {
                display: flex;
                flex-direction: column;
                row-gap: var(--large-gap-size);
                scrollbar-width: none;

                &::-webkit-scrollbar {
                    display: none;
                }
            }

            .editor {
                flex: 1;
                display: flex;
                overflow: auto;
                flex-direction: column;
                border-radius: colors.$overlay-corner-radius;
                transition: $base-transition;

                @include theme.auto-theme {
                    background: theme.themed(colors.$card-background-fill-color-default);
                    border: 1px solid theme.themed(colors.$card-stroke-color-default);
                }

                :deep(.cm-editor) {
                    flex: 1;
                    overflow: inherit;
                }

                &>div {
                    display: flex;
                    overflow: inherit;

                    &:not([class]) {
                        display: flex;
                    }
                }

                &>.output {
                    flex: 1;
                    display: flex;
                    line-height: 1.4;
                    flex-direction: column;
                    font-family: var(--font-monospace);
                    padding: 0 12px;
                    width: 100%;

                    &>output {
                        padding: 4px 0;
                    }

                    .syntax-tree {
                        padding: 0;
                        margin: 4px 0;
                        white-space: nowrap;
                        min-width: fit-content;
                    }

                    table {
                        font-size: var(--font-size);
                        min-width: max-content;

                        th {
                            text-align: start;
                        }

                        td.message {
                            white-space: pre-wrap;
                            word-wrap: break-word;
                            word-break: break-word;
                        }
                    }
                }
            }
        }

        .status-bar {
            display: flex;
            height: $status-bar-height;
            padding-left: 3px;
            padding-right: 4px;
            font-family: var(--font-monospace);
            justify-content: space-between;
            align-items: center;

            >div {
                transform: translateY(-1px);

                &[role="button"]:focus-visible {
                    outline: 2px solid;
                    outline-offset: 1px;

                    @include theme.auto-theme {
                        outline-color: theme.themed(colors.$focus-stroke-color-outer);
                    }
                }
            }
        }
    }
</style>