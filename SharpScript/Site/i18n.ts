import { createI18n } from "vue-i18n";

export default createI18n({
    legacy: false,
    locale: (() => {
        const supportLanguages = ["en-US", "zh-CN"] as const;
        const supportLanguageCodes = [
            ["en", "en-au", "en-ca", "en-gb", "en-ie", "en-in", "en-nz", "en-sg", "en-us", "en-za", "en-bz", "en-hk", "en-id", "en-jm", "en-kz", "en-mt", "en-my", "en-ph", "en-pk", "en-tt", "en-vn", "en-zw", "en-053", "en-021", "en-029", "en-011", "en-018", "en-014"],
            ["zh", "zh-hans", "zh-cn", "zh-hans-cn", "zh-sg", "zh-hans-sg"]
        ] as const;
        const fallbackLanguage = "en-US";
        const languages = navigator.languages || [navigator.language || fallbackLanguage];
        for (const lang of languages) {
            const temp = supportLanguageCodes.findIndex(codes => codes.some(x => x === lang.toLowerCase()));
            if (temp !== -1) {
                return supportLanguages[temp];
            }
        }
        return fallbackLanguage;
    })(),
    fallbackLocale: "en-US",
    messages: {
        "en-US": {
            description: ".NET language playground on WASM",
            accessibility: {
                inputToolbar: "Input controls",
                outputToolbar: "Output controls",
                inputEditor: "Source code editor",
                outputEditor: "Generated code editor",
                editorDescription: "Tab to indent, Shift+Tab to outdent, Esc to exit editor",
                consoleOutput: "Program output",
                diagnostics: "Compilation diagnostics",
                severity: "Severity",
                clearOutput: "Clear program output. Errors: {0}. Warnings: {1}",
                resizePanels: "Resize editor panels",
                status: "Compiler status",
                signatureHelp: "Signature help",
                previousSignature: "Previous signature",
                nextSignature: "Next signature",
                signaturePosition: "Signature {0} of {1}"
            },
            input: {
                language: {
                    title: "Change Language",
                    placeholder: "Select a language",
                    script: "Script Mode"
                },
                process: {
                    title: "Process"
                },
                version: {
                    title: "Change Version",
                    placeholder: "Select a version"
                }
            },
            output: {
                language: {
                    title: "Change Output",
                    placeholder: "Select an output",
                    run: "Run",
                    syntaxTree: "Syntax Tree"
                },
                format: {
                    title: "Format (Shift+Alt+F)"
                },
                share: {
                    title: "Share"
                },
                download: {
                    title: "Download Assembly"
                },
                linter: {
                    title: "Init Linter"
                },
                diagnostic: {
                    message: "Message",
                    location: "Location"
                },
                version: {
                    title: "Change Output Version",
                    placeholder: "Select a version"
                }
            },
            status: {
                alert: "Status",
                errors: "Errors: {0}",
                warnings: "Warnings: {0}"
            },
            message: {
                error: "Error: {0}",
                changingLanguage: "Changing language...",
                changingVersion: "Changing version...",
                changingOutput: "Changing output...",
                compiling: "Compiling...",
                initLinter: "Initializing linter...",
                loadingDotnet: "Loading .NET...",
                initWebWorker: "Initializing Web Worker...",
                downloadReferences: "Downloading references...",
                formatting: "Formatting Code..."
            },
            version: {
                default: "Default",
                latestMajor: "Latest Major",
                preview: "Preview",
                latest: "Latest"
            }
        },
        "zh-CN": {
            description: ".NET 语言在线编译器",
            accessibility: {
                inputToolbar: "输入控件",
                outputToolbar: "输出控件",
                inputEditor: "源代码编辑器",
                outputEditor: "生成代码编辑器",
                editorDescription: "Tab 缩进, Shift+Tab 反向缩进, Esc 移出编辑器",
                consoleOutput: "程序输出",
                diagnostics: "编译诊断",
                severity: "严重性",
                clearOutput: "清除程序输出。错误：{0}。警告：{1}",
                resizePanels: "调整编辑器面板大小",
                status: "编译器状态",
                signatureHelp: "签名帮助",
                previousSignature: "上一个签名",
                nextSignature: "下一个签名",
                signaturePosition: "第 {0} 个签名，共 {1} 个"
            },
            input: {
                language: {
                    title: "选择语言",
                    placeholder: "请选择语言",
                    script: "脚本模式"
                },
                process: {
                    title: "执行"
                },
                version: {
                    title: "选择版本",
                    placeholder: "请选择版本"
                }
            },
            output: {
                language: {
                    title: "选择输出",
                    placeholder: "请选择输出",
                    run: "运行",
                    syntaxTree: "语法树"
                },
                format: {
                    title: "格式化 (Shift+Alt+F)"
                },
                share: {
                    title: "分享"
                },
                download: {
                    title: "下载程序集"
                },
                linter: {
                    title: "启动分析器"
                },
                diagnostic: {
                    message: "消息",
                    location: "位置"
                },
                version: {
                    title: "选择输出版本",
                    placeholder: "请选择版本"
                }
            },
            status: {
                alert: "状态",
                errors: "错误: {0}",
                warnings: "警告: {0}"
            },
            message: {
                error: "错误: {0}",
                changingLanguage: "正在切换语言...",
                changingVersion: "正在切换版本...",
                changingOutput: "正在切换输出...",
                compiling: "正在编译...",
                initLinter: "正在初始化分析器...",
                loadingDotnet: "正在加载 .NET...",
                initWebWorker: "正在初始化 Web Worker...",
                downloadReferences: "正在下载引用...",
                formatting: "正在格式化代码..."
            },
            version: {
                default: "默认版本",
                latestMajor: "最新主要",
                preview: "预览版本",
                latest: "最新版本"
            }
        }
    }
});