using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpScript.Models;
using SharpScript.RoslynAccess;
using SharpScript.RoslynAccess.Models;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CompletionChange = SharpScript.Models.CompletionChange;
using CSharpLanguageVersion = Microsoft.CodeAnalysis.CSharp.LanguageVersion;
using Diagnostic = SharpScript.Models.Diagnostic;
using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace SharpScript.Common
{
    public sealed partial class RoslynCodeSession : ICodeSession
    {
        private static IDictionary<string, string>? _fingerprinting;
        private static string? _baseUrl;

        private readonly Dictionary<string, List<CodeFixProvider>> _providers;
        private readonly ImmutableArray<DiagnosticAnalyzer> _analyzers;
        private readonly GeneratorDriver? _generator;
        private readonly RoslynOptions _options;
        private readonly AsyncLock _lock = new();
        private readonly string _language;
        private readonly bool _isConsole;
        private readonly string _comment;
        private bool _outOfDate;
        private long _sourceVersion;
        private long _preprocessedSourceVersion = -1;
        private MetadataReferenceCollection _addon = [];
        private Dictionary<string, string> _features = [];

        internal readonly ILogger<RoslynCodeSession> _logger;

        public static MetadataReferenceCollection References { get; private set; } = [];

        public CustomWorkspace Workspace { get; private set; }

        public string AssemblyName => _currentDocument.Project.AssemblyName;

        public SourceText SourceCode
        {
            get;
            private set
            {
                if (field != value)
                {
                    field = value;
                    _sourceVersion++;
                }
            }
        }

        public SourceText SourceText
        {
            get;
            private set
            {
                if (field != value)
                {
                    field = value;
                    _outOfDate = true;
                }
            }
        } = SourceText.From(string.Empty);

        private Document _currentDocument;
        public Document CurrentDocument
        {
            get
            {
                EnsureUpToDate();
                return _currentDocument;
            }
        }

        public CompletionService? CompletionService
        {
            get
            {
                EnsureUpToDate();
                field ??= CompletionService.GetService(_currentDocument);

                if (field == null)
                {
                    _logger.LogWarning("Could not find completion service for document '{name}'.", _currentDocument.Name);
                }

                return field;
            }
        }

        public QuickInfoService? QuickInfoService
        {
            get
            {
                EnsureUpToDate();
                field ??= QuickInfoService.GetService(_currentDocument);

                if (field == null)
                {
                    _logger.LogWarning("Could not find quick info service for document '{name}'.", _currentDocument.Name);
                }

                return field;
            }
        }

        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(RuntimeFeature))]
        public RoslynCodeSession(SourceText code, RoslynOptions options, bool isConsole, ILogger<RoslynCodeSession>? logger = null)
        {
            _options = options;
            _isConsole = isConsole;
            _logger = logger ?? NullLogger<RoslynCodeSession>.Instance;
            SourceCode = code;
            Workspace = new CustomWorkspace();
            ProjectId projectId = ProjectId.CreateNewId();
            DocumentId docId = DocumentId.CreateNewId(projectId, "SharpScript.CodeSession");
            options.GetOptions(isConsole, out CompilationOptions compilation, out ParseOptions parse);
            _language = compilation.Language;
            Solution solution = Workspace.CurrentSolution
                .AddProject(projectId, "SharpScript.Project.CodeSession", "SharpScript.Playground", _language)
                .AddMetadataReferences(projectId, References)
                .WithProjectCompilationOptions(projectId, compilation)
                .WithProjectParseOptions(projectId, parse)
                .AddDocument(docId, "Program.cs", code);
            _ = Workspace.SetCurrentSolution(solution);
            Workspace.OpenDocument(docId);
            _currentDocument = Workspace.CurrentSolution.GetDocument(docId)!;
            List<string> assemblyNames = ["Microsoft.CodeAnalysis.NetAnalyzers"];
            switch (_language)
            {
                case LanguageNames.CSharp:
                    _comment = "//";
                    assemblyNames.AddRange(
                        "Microsoft.CodeAnalysis.CSharp.Features",
                        "Microsoft.CodeAnalysis.CSharp.NetAnalyzers",
                        "Microsoft.Interop.ComInterfaceGenerator",
                        "Microsoft.Interop.LibraryImportGenerator",
                        "System.Text.RegularExpressions.Generator");
                    break;
                case LanguageNames.VisualBasic:
                    _comment = "' ";
                    assemblyNames.AddRange(
                        "Microsoft.CodeAnalysis.VisualBasic.Features",
                        "Microsoft.CodeAnalysis.VisualBasic.NetAnalyzers");
                    break;
                default:
                    throw new NotSupportedException($"Language '{_language}' is not supported.");
            }
            GetAnalyzers(assemblyNames, _language, out IEnumerable<DiagnosticAnalyzer> analyzers, out _providers);
            _analyzers = [.. analyzers];
            if (_language == LanguageNames.CSharp)
            {
                _generator = GetCSharpGenerator(
                    "Microsoft.Interop.ComInterfaceGenerator",
                    "Microsoft.Interop.JavaScript.JSImportGenerator",
                    "Microsoft.Interop.LibraryImportGenerator",
                    "Microsoft.Interop.SourceGeneration",
                    "System.Text.Json.SourceGeneration",
                    "System.Text.RegularExpressions.Generator").WithUpdatedParseOptions(parse);
            }
        }

        [MemberNotNull(nameof(_baseUrl), nameof(_fingerprinting))]
        public static async ValueTask InitAsync(string baseUrl, IDictionary<string, string> fingerprinting, ILogger<RoslynCodeSession> logger)
        {
            _baseUrl = baseUrl;
            _fingerprinting = fingerprinting;
            if (References is not { Count: > 0 })
            {
                References = await GetMetadataReferencesAsync(
                    logger,
                    fingerprinting,
                    "Microsoft.CSharp",
                    "Microsoft.VisualBasic.Core",
                    "System.Collections",
                    "System.Collections.Immutable",
                    "System.ComponentModel.Primitives",
                    "System.Console",
                    "System.Linq",
                    "System.Linq.Expressions",
                    "System.Net.Http",
                    "System.Net.Primitives",
                    "System.Private.CoreLib",
                    "System.Private.Uri",
                    "System.Runtime",
                    "System.Runtime.InteropServices.JavaScript",
                    "System.Text.Json",
                    "System.Text.RegularExpressions").ConfigureAwait(false);
            }
        }

        private void EnsureUpToDate()
        {
            if (!_outOfDate) { return; }
            Document document = _currentDocument.WithText(SourceText);
            _currentDocument = Workspace.SetCurrentSolution(document.Project.Solution).GetDocument(_currentDocument.Id)!;
            _outOfDate = false;
        }

        private async ValueTask EnsureUpToDateAsync(CancellationToken cancellationToken = default)
        {
            if (_sourceVersion == _preprocessedSourceVersion) { return; }
            using (await _lock.LockAsync(cancellationToken).ConfigureAwait(false))
            {
                long sourceVersion = _sourceVersion;
                if (sourceVersion == _preprocessedSourceVersion) { return; }
                await PreprocessCodeAsync(SourceCode, cancellationToken).ConfigureAwait(false);
                if (_sourceVersion == sourceVersion) { _preprocessedSourceVersion = sourceVersion; }
            }
        }

        public void ResetCode(string code) => SourceCode = SourceText.From(code, Encoding.Default);

        public void ApplyChanges(params TextChanges[] changes)
        {
            foreach (TextChanges change in changes)
            {
                SourceCode = SourceCode.WithChanges(change);
            }
        }

        public async ValueTask<IList<TextChange>?> FormatCodeAsync(CancellationToken cancellationToken = default)
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            SyntaxNode? node = await CurrentDocument.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            return node != null ? Formatter.GetFormattedTextChanges(node, Workspace, cancellationToken: cancellationToken) : null;
        }

        public async ValueTask<IReadOnlyList<TextChange>> RollbackWorkspaceChangesAsync(CancellationToken cancellationToken = default)
        {
            Project oldProject = _currentDocument.Project;
            Project newProject = Workspace.CurrentSolution.GetProject(oldProject.Id)!;
            if (newProject == oldProject)
            {
                return [];
            }

            SourceText newText = await newProject.GetDocument(_currentDocument.Id)!.GetTextAsync(cancellationToken).ConfigureAwait(false);
            _currentDocument = Workspace.SetCurrentSolution(oldProject.Solution).GetDocument(_currentDocument.Id)!;

            return newText.GetTextChanges(SourceText);
        }

        public async ValueTask<T> GetDiagnosticsAsync<T>(T results, CancellationToken cancellationToken = default) where T : ICollection<Diagnostic>
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            Compilation? compilation = await CurrentDocument.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            ImmutableArray<RoslynDiagnostic> diagnostics = await compilation!.WithGeneratorDriver(_generator, cancellationToken).WithAnalyzers(_analyzers).GetAllDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            IEnumerable<RoslynDiagnostic> filtered = !_isConsole && _options is CSharpInputOptions { LanguageVersion: >= CSharpLanguageVersion.CSharp9 } ? diagnostics.Where(x => x is not { Id: "CS8805", Severity: DiagnosticSeverity.Error }) : diagnostics;
            Diagnostic[] array = await Task.WhenAll(filtered.Select(async diagnostic =>
            {
                List<CodeAction> actions = await GetCodeActionsAsync(diagnostic, cancellationToken).ConfigureAwait(false);
                return new Diagnostic(diagnostic, [.. actions.SelectMany(x => RoslynCodeAction.FlatActions(x, this))]);
            })).ConfigureAwait(false);
            results.AddRange(array);
            return results;
        }

        private async ValueTask<List<CodeAction>> GetCodeActionsAsync(RoslynDiagnostic diagnostic, CancellationToken cancellationToken = default)
        {
            List<CodeAction> codeActions = [];
            CodeFixContext context = new(_currentDocument, diagnostic, (x, _) => codeActions.Add(x), cancellationToken);
            if (_providers.TryGetValue(diagnostic.Id, out List<CodeFixProvider>? providers))
            {
                List<CodeFixProvider> notWork = [];
                await Parallel.ForAsync(0, providers.Count, async (i, ct) =>
                {
                    CodeFixProvider provider = providers[i];
                    try
                    {
                        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
                    }
                    catch (TypeInitializationException ex)
                    {
                        _logger.LogError(ex, "Not supports provider '{provider}' for diagnostic '{diagnosticId}'.", provider.GetType().Name, diagnostic.Id);
                        notWork.Add(provider);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error while registering code fixes for provider '{provider}' with diagnostic '{diagnosticId}'.", provider.GetType().Name, diagnostic.Id);
                    }
                }).ConfigureAwait(false);
                if (notWork.Count > 0) { _ = Parallel.ForEach(notWork, x => providers.Remove(x)); }
            }
            return codeActions;
        }

        private bool ShouldTriggerCompletions(CompletionService service, int position) => ShouldTriggerCompletions(service, position, '\0', CharacterOperation.None);
        private bool ShouldTriggerCompletions(CompletionService service, int position, char @char, CharacterOperation kind = CharacterOperation.Inserted)
        {
            CompletionTrigger None(CharacterOperation operation)
            {
                _logger.LogWarning("Unexpected character operation '{operation}'. Using '{enum}.{member}' instead.", operation, nameof(CharacterOperation), nameof(CharacterOperation.None));
                return CompletionTrigger.Invoke;
            }

            CompletionTrigger trigger = kind switch
            {
                CharacterOperation.None => CompletionTrigger.Invoke,
                CharacterOperation.Inserted => CompletionTrigger.CreateInsertionTrigger(@char),
                CharacterOperation.Deleted => CompletionTrigger.CreateDeletionTrigger(@char),
                _ => None(kind)
            };
            return ShouldTriggerCompletions(service, position, trigger);
        }

        private bool ShouldTriggerCompletions(CompletionService service, int position, CompletionTrigger completionTrigger) =>
            service == null || service.ShouldTriggerCompletion(SourceText, position, completionTrigger);

        public async ValueTask<IEnumerable<RoslynCompletionItem>> GetCompletionsAsync(int position, CancellationToken cancellationToken = default)
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);

            if (CompletionService is not CompletionService service)
            {
                return [];
            }

            if (!ShouldTriggerCompletions(service, position))
            {
                _logger.LogDebug("ShouldTriggerCompletionsAsync false, skipping.");
                return [];
            }

            CompletionList completions = await service.GetCompletionsAsync(_currentDocument, position, cancellationToken: cancellationToken).ConfigureAwait(false);
            TextSpan typedSpan = service.GetDefaultCompletionListSpan(SourceText, position);
            string typedText = SourceText.GetSubText(typedSpan).ToString();

            IReadOnlyList<CompletionItem> filteredItems = typedText.Length != 0
                ? service.FilterItems(_currentDocument, [.. completions.ItemsList], typedText)
                : completions.ItemsList;

            return filteredItems.Select(x => new RoslynCompletionItem(x, this));
        }

        public Task<ImmutableArray<TaggedText>> GetCompletionDescriptionAsync(CompletionItem item, CancellationToken cancellationToken = default) =>
            CompletionService!.GetDescriptionAsync(_currentDocument, item, cancellationToken).ContinueWith(x => x.Result!.TaggedParts, TaskScheduler.Default);

        public Task<CompletionChange> GetCompletionChangeAsync(CompletionItem item, CancellationToken cancellationToken = default) =>
            CompletionService!.GetChangeAsync(_currentDocument, item, cancellationToken: cancellationToken).ContinueWith(x => new CompletionChange(x.Result), TaskScheduler.Default);

        public async ValueTask<QuickInfoItem?> GetInfoTipAsync(int position, CancellationToken cancellationToken = default)
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            return await QuickInfoService!.GetQuickInfoAsync(_currentDocument, position, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask<SignatureHelpItemsData?> GetSignatureHelpAsync(int position, SignatureHelpTriggerReason reason, char? triggerCharacter, CancellationToken cancellationToken = default)
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            return await CurrentDocument.GetSignatureHelpAsync(position, reason, triggerCharacter, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask<CompilationResults?> CompileAsync(ICollection<Diagnostic> results, CancellationToken cancellationToken = default)
        {
            MemoryStream assemblyStream = new();
            MemoryStream symbolStream = new();
            MemoryStream documentationStream = new();
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            Compilation? compilation = await CurrentDocument.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            EmitResult emitResult = compilation!.WithGeneratorDriver(_generator, cancellationToken).Emit(assemblyStream, symbolStream, documentationStream, cancellationToken: cancellationToken);
            if (emitResult.Success)
            {
                _ = assemblyStream.Seek(0, SeekOrigin.Begin);
                _ = symbolStream.Seek(0, SeekOrigin.Begin);
                _ = documentationStream.Seek(0, SeekOrigin.Begin);
                results.AddRange(emitResult.Diagnostics.Select(x => new Diagnostic(x)));
                return new CompilationResults(AssemblyName, assemblyStream, symbolStream, documentationStream, References + _addon);
            }
            else
            {
                if (!_isConsole && _options is CSharpInputOptions { LanguageVersion: >= CSharpLanguageVersion.CSharp9 }
                    && emitResult.Diagnostics.Any(x => x is { Id: "CS8805", Severity: DiagnosticSeverity.Error }))
                {
                    if (_currentDocument.Project.CompilationOptions is CompilationOptions options)
                    {
                        Solution solution = Workspace.CurrentSolution.WithProjectCompilationOptions(_currentDocument.Project.Id, options.WithOutputKind(OutputKind.ConsoleApplication));
                        Document? currentDocument = solution.GetDocument(_currentDocument.Id);
                        await Task.WhenAll(assemblyStream.DisposeAsync().AsTask(), symbolStream.DisposeAsync().AsTask(), documentationStream.DisposeAsync().AsTask()).ConfigureAwait(false);
                        assemblyStream = new();
                        symbolStream = new();
                        documentationStream = new();
                        compilation = await currentDocument!.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
                        emitResult = compilation!.WithGeneratorDriver(_generator, cancellationToken).Emit(assemblyStream, symbolStream, documentationStream, cancellationToken: cancellationToken);
                        if (emitResult.Success)
                        {
                            _ = assemblyStream.Seek(0, SeekOrigin.Begin);
                            _ = symbolStream.Seek(0, SeekOrigin.Begin);
                            _ = documentationStream.Seek(0, SeekOrigin.Begin);
                            results.AddRange(emitResult.Diagnostics.Select(x => new Diagnostic(x)));
                            return new CompilationResults(AssemblyName, assemblyStream, symbolStream, documentationStream, References + _addon);
                        }
                    }
                }
                results.AddRange(emitResult.Diagnostics.Select(x => new Diagnostic(x)));
                return null;
            }
        }

        private static async Task<MetadataReferenceHost?> GetMetadataReferenceAsync(string assembly, IDictionary<string, string> fingerprinting, HttpClient client, ILogger<RoslynCodeSession> logger, CancellationToken cancellationToken = default)
        {
            try
            {
                string fileName = $"{assembly}.dll";
                if (fingerprinting.TryGetValue(fileName, out string? result) && result.Length > 0)
                {
                    Task<XmlDocumentationProvider?> documentTask = CreateDocumentationAsync(client, assembly, logger, cancellationToken);
                    byte[] stream = await client.GetByteArrayAsync(result, cancellationToken).ConfigureAwait(false);
                    await using MemoryStream array = await WebcilConverterUtil.ConvertFromWebcilAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
                    return new MetadataReferenceHost(array, documentation: await documentTask.ConfigureAwait(false), filePath: assembly);
                    static async Task<XmlDocumentationProvider?> CreateDocumentationAsync(HttpClient client, string assembly, ILogger<RoslynCodeSession> logger, CancellationToken cancellationToken = default)
                    {
                        string xml = assembly switch
                        {
                            "System.Private.CoreLib" or "System.Private.Uri" => "System.Runtime.xml",
                            _ => $"{assembly}.xml"
                        };
                        try
                        {
                            byte[] bytes = await client.GetByteArrayAsync(xml, cancellationToken).ConfigureAwait(false);
                            if (bytes?.Length > 0)
                            {
                                return XmlDocumentationProvider.CreateFromBytes(bytes);
                            }
                        }
                        catch (Exception ex)
                        {
                            const string baseUrl = "https://wherewhere.github.io/SharpScript/_framework/";
                            if (_baseUrl != baseUrl)
                            {
                                try
                                {
                                    using HttpClient _client = new() { BaseAddress = new Uri(baseUrl) };
                                    byte[] bytes = await _client.GetByteArrayAsync(xml, cancellationToken).ConfigureAwait(false);
                                    if (bytes?.Length > 0)
                                    {
                                        return XmlDocumentationProvider.CreateFromBytes(bytes);
                                    }
                                }
                                catch (Exception e)
                                {
                                    logger.LogWarning(e, "The documentation for '{assembly}' was not found.", assembly);
                                }
                            }
                            logger.LogWarning(ex, "The documentation for '{assembly}' was not found.", assembly);
                        }
                        return null;
                    }
                }
                else
                {
                    logger.LogWarning("The assembly '{assembly}' was not found.", assembly);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The reference for '{assembly}' was not found.", assembly);
            }
            return null;
        }

        private static async ValueTask<MetadataReferenceCollection> GetMetadataReferencesAsync(ILogger<RoslynCodeSession> logger, IDictionary<string, string> fingerprinting, params string[] assemblies)
        {
            using HttpClient client = new() { BaseAddress = new Uri(_baseUrl!) };
            MetadataReferenceHost?[] results = await Task.WhenAll(assemblies.Select(assembly => GetMetadataReferenceAsync(assembly, fingerprinting, client, logger))).ConfigureAwait(false);
            return [.. results.OfType<MetadataReferenceHost>()];
        }

        private static void GetAnalyzers(List<string> assemblyNames, string language, out IEnumerable<DiagnosticAnalyzer> analyzers, out Dictionary<string, List<CodeFixProvider>> providers)
        {
            Type[] types = [.. assemblyNames.Select(x => Assembly.Load(new AssemblyName(x)).GetTypes()).SelectMany(x => x)];
            analyzers = types.Where(x => x is { IsAbstract: false } && x.IsSubclassOf(typeof(DiagnosticAnalyzer)) && x.GetCustomAttributes<DiagnosticAnalyzerAttribute>(true).Any(x => x.Languages.Contains(language)))
                             .Select(Activator.CreateInstance)
                             .OfType<DiagnosticAnalyzer>();

            IEnumerable<CodeFixProvider> codeFixProvider =
                types.Where(x => x is { IsAbstract: false } && x.IsSubclassOf(typeof(CodeFixProvider)) && x.IsDefined(typeof(ExportCodeFixProviderAttribute)))
                     .Select(Activator.CreateInstance)
                     .OfType<CodeFixProvider>();

            providers = [];
            foreach (CodeFixProvider provider in codeFixProvider)
            {
                foreach (string id in provider.FixableDiagnosticIds)
                {
                    if (!providers.TryGetValue(id, out List<CodeFixProvider>? list))
                    {
                        list = [];
                        providers.Add(id, list);
                    }
                    list.Add(provider);
                }
            }
        }

        private static GeneratorDriver GetCSharpGenerator(params string[] assemblies)
        {
            IEnumerable<Type> types = assemblies.Select(x => Assembly.Load(new AssemblyName(x)).GetTypes()).SelectMany(x => x);

            IEnumerable<IIncrementalGenerator> incrementalGenerators =
                types.Where(x => x is { IsAbstract: false } && x.IsAssignableTo(typeof(IIncrementalGenerator)) && x.GetCustomAttributes<GeneratorAttribute>(true).Any())
                     .Select(Activator.CreateInstance)
                     .OfType<IIncrementalGenerator>();

            CSharpGeneratorDriver generator = CSharpGeneratorDriver.Create(incrementalGenerators.ToArray());

            IEnumerable<ISourceGenerator> generators =
                types.Where(x => x is { IsAbstract: false } && x.IsAssignableTo(typeof(ISourceGenerator)) && x.GetCustomAttributes<GeneratorAttribute>(true).Any())
                     .Select(Activator.CreateInstance)
                     .OfType<ISourceGenerator>();

            return generator.AddGenerators([.. generators]);
        }

        public async ValueTask<AstNodeItem?> GetAstAsync(CancellationToken cancellationToken = default)
        {
            await EnsureUpToDateAsync(cancellationToken).ConfigureAwait(false);
            Document document = CurrentDocument;
            SyntaxNode? syntaxRoot = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (syntaxRoot != null)
            {
                SemanticModel? semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
                if (semanticModel != null)
                {
                    return new AstNodeItem(syntaxRoot, semanticModel);
                }
            }
            return null;
        }

        private async ValueTask PreprocessCodeAsync(SourceText sourceCode, CancellationToken cancellationToken = default)
        {
            FileLevelDirectives result = FileLevelDirectiveParser.Parse(sourceCode, _language, _comment);
            if (result.Assembly != AssemblyName)
            {
                Workspace = new CustomWorkspace();
                ProjectId projectId = ProjectId.CreateNewId();
                DocumentId docId = DocumentId.CreateNewId(projectId, "SharpScript.CodeSession");
                Project oldProject = _currentDocument.Project;
                Solution solution = Workspace.CurrentSolution
                    .AddProject(projectId, oldProject.Name, result.Assembly ?? "SharpScript.Playground", oldProject.Language)
                    .AddMetadataReferences(projectId, oldProject.MetadataReferences)
                    .WithProjectCompilationOptions(projectId, oldProject.CompilationOptions!)
                    .WithProjectParseOptions(projectId, oldProject.ParseOptions!)
                    .AddDocument(docId, "SharpScript.CodeSession.Document", SourceText);
                _ = Workspace.SetCurrentSolution(solution);
                Workspace.OpenDocument(docId);
                _currentDocument = Workspace.CurrentSolution.GetDocument(docId)!;
            }
            if (result.References.Count > 0)
            {
                using HttpClient client = new() { BaseAddress = new Uri(_baseUrl!) };
                MetadataReferenceHost?[] results = await Task.WhenAll(result.References.Select(async path =>
                {
                    if (!string.IsNullOrEmpty(path) && !References.Any(x => path.Equals(x.Display, StringComparison.OrdinalIgnoreCase)))
                    {
                        int index = _addon.FindIndex(x => path.Equals(x.Display, StringComparison.OrdinalIgnoreCase));
                        return index != -1 ? _addon[index] : await GetMetadataReferenceAsync(path, _fingerprinting!, client, _logger, cancellationToken);
                    }
                    return null;
                })).ConfigureAwait(false);
                MetadataReferenceCollection addon = [.. results.OfType<MetadataReferenceHost>()];
                if (!addon.SequenceEqual(_addon))
                {
                    _addon = addon;
                    Solution solution = Workspace.CurrentSolution.WithProjectMetadataReferences(_currentDocument.Project.Id, References.Concat(addon));
                    _currentDocument = Workspace.SetCurrentSolution(solution).GetDocument(_currentDocument.Id)!;
                }
            }
            else if (_addon.Count > 0)
            {
                _addon = [];
                Solution solution = Workspace.CurrentSolution.WithProjectMetadataReferences(_currentDocument.Project.Id, References);
                _currentDocument = Workspace.SetCurrentSolution(solution).GetDocument(_currentDocument.Id)!;
            }
            if (!result.Features.SequenceEqual(_features))
            {
                _features = result.Features;
                if (_currentDocument.Project.ParseOptions is ParseOptions options)
                {
                    Solution solution = Workspace.CurrentSolution.WithProjectParseOptions(_currentDocument.Project.Id, options.WithFeatures(result.Features));
                    _currentDocument = Workspace.SetCurrentSolution(solution).GetDocument(_currentDocument.Id)!;
                }
            }
            SourceText = result.Changes.Count > 0 ? sourceCode.WithChanges(result.Changes) : sourceCode;
        }
    }

    file static class Extensions
    {
        public static Compilation WithGeneratorDriver<T>(this Compilation compilation, T? driver, CancellationToken cancellationToken = default) where T : GeneratorDriver
        {
            if (driver == null)
            {
                return compilation;
            }
            else
            {
                _ = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation updatedCompilation, out _, cancellationToken);
                return updatedCompilation;
            }
        }
    }
}
