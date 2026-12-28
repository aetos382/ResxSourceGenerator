using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.ResxSourceGenerator.Tests;

/// <summary>ジェネレーターを実行し、生成されたクラスをコンパイルして読み込む。</summary>
internal sealed class GeneratorHost
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(static path => MetadataReference.CreateFromFile(path)),
    ];

    private readonly List<AdditionalText> _texts = [];
    private readonly Dictionary<string, Dictionary<string, string>> _metadata = [];
    private readonly Dictionary<string, byte[]> _resources = [];

    public string RootNamespace { get; init; } = "Contoso";

    public LanguageVersion LanguageVersion { get; init; } = LanguageVersion.CSharp8;

    /// <summary>resx ファイルを足す。</summary>
    /// <param name="targetPath">プロジェクトからの相対パス。</param>
    /// <param name="data"><c>root</c> 要素の中身。<see langword="null"/> なら、読み込めないファイルにする。</param>
    /// <param name="metadata"><c>EmbeddedResource</c> のメタデータ。</param>
    /// <param name="strings">埋め込むリソース。</param>
    public GeneratorHost Add(
        string targetPath,
        string? data,
        (string Name, string Value)[]? metadata = null,
        (string Name, string Value)[]? strings = null)
    {
        var path = "/project/" + targetPath;
        var manifestResourceName = this.RootNamespace + "." + Path.ChangeExtension(targetPath, null).Replace('/', '.');

        this._texts.Add(new InMemoryText(path, data is null ? null : "<root>\n" + data + "\n</root>"));

        var options = new Dictionary<string, string>
        {
            ["build_metadata.AdditionalFiles.ResxTargetPath"] = targetPath,
            ["build_metadata.AdditionalFiles.ResxManifestResourceName"] = manifestResourceName,
        };

        foreach (var (name, value) in metadata ?? [])
        {
            options["build_metadata.AdditionalFiles." + name] = value;
        }

        this._metadata[path] = options;

        using var stream = new MemoryStream();

        using (var writer = new ResourceWriter(stream))
        {
            foreach (var (name, value) in strings ?? [])
            {
                writer.AddResource(name, value);
            }
        }

        this._resources[manifestResourceName + ".resources"] = stream.ToArray();

        return this;
    }

    public GeneratorResult Run(CancellationToken cancellationToken)
    {
        var parseOptions = new CSharpParseOptions(this.LanguageVersion);
        var compilation = CSharpCompilation.Create(
            "Generated" + Guid.NewGuid().ToString("N"),
            references: References,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, warningLevel: 9999));

        var driver = CSharpGeneratorDriver
            .Create([new ResxGenerator().AsSourceGenerator()], this._texts, parseOptions, new OptionsProvider(this.RootNamespace, this._metadata))
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, cancellationToken);

        return new GeneratorResult(output, diagnostics, driver.GetRunResult(), this._resources);
    }

    private sealed class InMemoryText(string path, string? content) : AdditionalText
    {
        public override string Path => path;

        public override SourceText? GetText(CancellationToken cancellationToken = default)
        {
            return content is null ? null : SourceText.From(content);
        }
    }

    private sealed class OptionsProvider(string rootNamespace, Dictionary<string, Dictionary<string, string>> metadata) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } =
            new Options(new Dictionary<string, string> { ["build_property.RootNamespace"] = rootNamespace });

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        {
            return new Options([]);
        }

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return new Options(metadata[textFile.Path]);
        }
    }

    private sealed class Options(Dictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
        {
            return values.TryGetValue(key, out value);
        }
    }
}

internal sealed record GeneratorResult(
    Compilation Compilation,
    ImmutableArray<Diagnostic> Diagnostics,
    GeneratorDriverRunResult RunResult,
    Dictionary<string, byte[]> Resources)
{
    /// <summary>診断と、生成したコードのコンパイル エラーや警告が無いことを確かめ、アセンブリを読み込む。</summary>
    public Assembly Load()
    {
        Assert.IsEmpty(this.Diagnostics);

        using var stream = new MemoryStream();
        var result = this.Compilation.Emit(
            stream,
            manifestResources: this.Resources.Select(static x => new ResourceDescription(x.Key, () => new MemoryStream(x.Value), isPublic: true)));

        Assert.IsEmpty(
            result.Diagnostics.Where(static x => x.Severity >= DiagnosticSeverity.Warning),
            string.Join("\n", this.Compilation.SyntaxTrees));

        return Assembly.Load(stream.ToArray());
    }

    public Type LoadType(string name)
    {
        return this.Load().GetType(name, throwOnError: true)!;
    }
}

internal static class TypeExtensions
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static object? GetValue(this Type type, string property)
    {
        return type.GetProperty(property, Flags)!.GetValue(null);
    }

    public static void SetCulture(this Type type, string name)
    {
        type.GetProperty("Culture", Flags)!.SetValue(null, CultureInfo.GetCultureInfo(name));
    }

    public static MethodInfo? FindMethod(this Type type, string name)
    {
        return type.GetMethod(name, Flags);
    }

    public static object? Call(this Type type, string method, params object?[] arguments)
    {
        return type.GetMethod(method, Flags)!.Invoke(null, arguments);
    }
}
