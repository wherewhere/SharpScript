const object = "object";
const string = "string";
const array = "array";
const integer = "integer";

const csharp = "CSharp";
const vb = "VisualBasic";
const run = "Run";
const default_ = "Default";
const preview = "Preview";
const latest = "Latest";
const csharp1 = "CSharp1";
const csharpVersions = [
    csharp1, "CSharp2", "CSharp3", "CSharp4", "CSharp5", "CSharp6",
    "CSharp7", "CSharp7_1", "CSharp7_2", "CSharp7_3"
] as const;

const positionSchema = {
    type: object,
    properties: {
        line: { type: integer },
        character: { type: integer }
    },
    required: ["line", "character"]
} as const;

export const inputSchema = {
    type: object,
    description: "Process code written in the selected input language. The version and script settings apply to CSharp and VisualBasic input; version defaults to Preview for CSharp and Latest for VisualBasic. SyntaxTree output is available only for CSharp and VisualBasic input. The output setting selects the processing mode; csversion applies only to CSharp output and defaults to CSharp1.",
    properties: {
        language: {
            type: string,
            description: "Input language.",
            enum: [csharp, vb, "IL", "CIL"],
            default: csharp
        },
        output: {
            type: string,
            description: "Output mode.",
            enum: [run, csharp, "IL", "SyntaxTree"],
            default: run
        },
        script: {
            type: "boolean",
            description: "Compile input as a script.",
            default: false
        },
        version: {
            type: string,
            description: "Input language version."
        },
        csversion: {
            type: string,
            description: "Output C# language version."
        },
        code: {
            type: string,
            description: "Source code to process."
        }
    },
    allOf: [{
        if: {
            properties: { language: { const: csharp } }
        },
        then: {
            properties: {
                version: {
                    enum: [
                        default_, ...csharpVersions,
                        "CSharp8", "CSharp9", "CSharp10", "CSharp11", "CSharp12",
                        "CSharp13", "CSharp14", "CSharp15", "LatestMajor", preview, latest
                    ],
                    default: preview
                }
            }
        }
    }, {
        if: {
            properties: { language: { const: vb } },
            required: ["language"]
        },
        then: {
            properties: {
                version: {
                    enum: [
                        default_, "VisualBasic9", "VisualBasic10", "VisualBasic11",
                        "VisualBasic12", "VisualBasic14", "VisualBasic15", "VisualBasic15_3",
                        "VisualBasic15_5", "VisualBasic16", "VisualBasic16_9",
                        "VisualBasic17_13", latest
                    ],
                    default: latest
                }
            }
        }
    }, {
        if: {
            properties: { output: { const: csharp } },
            required: ["output"]
        },
        then: {
            properties: {
                csversion: {
                    enum: [
                        ...csharpVersions, "CSharp8_0",
                        "CSharp9_0", "CSharp10_0", "CSharp11_0", "CSharp12_0",
                        "CSharp13_0", "CSharp14_0", "CSharp15_0", latest
                    ],
                    default: csharp1
                }
            }
        }
    }]
} as const;

export const outputSchema = {
    type: object,
    description: "Compilation diagnostics and either decompiled code or execution output.",
    properties: {
        diagnostics: {
            type: array,
            items: {
                type: object,
                properties: {
                    id: {
                        type: string,
                        description: "Diagnostic identifier, if available."
                    },
                    message: {
                        type: string,
                        description: "Diagnostic message, if available."
                    },
                    severity: {
                        type: string,
                        enum: ["Hidden", "Info", "Warning", "Error"]
                    },
                    location: {
                        type: object,
                        properties: {
                            start: positionSchema,
                            end: positionSchema
                        },
                        required: ["start", "end"],
                        description: "Zero-based start and end positions."
                    },
                    tags: { type: array, items: { type: string } },
                    actions: {
                        type: array,
                        items: {
                            type: object,
                            properties: {
                                title: { type: string }
                            },
                            required: ["title"]
                        }
                    }
                },
                required: ["location", "severity", "tags", "actions"]
            }
        },
        decompiled: {
            type: string,
            description: "Decompiled C# or IL, when available."
        },
        outputs: {
            type: array,
            items: { type: string },
            description: "Execution output."
        }
    },
    required: ["diagnostics", "outputs"]
} as const;