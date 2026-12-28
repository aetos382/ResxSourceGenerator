using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Aetos.ResxSourceGenerator;

/// <summary>Generates classes for accessing the string resources in .resx files.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class ResxGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var rootNamespace = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) =>
            provider.GlobalOptions.TryGetValue("build_property.RootNamespace", out var value) ? value : "");

        var classes = context.AdditionalTextsProvider
            .Where(static text => text.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, cancellationToken) => ResxFile.Create(pair.Left, pair.Right.GetOptions(pair.Left), cancellationToken))
            .Where(static file => file is not null)
            .Combine(rootNamespace)
            .Select(static (pair, _) => ResxClass.Create(pair.Left!, pair.Right))
            .Collect()
            .SelectMany(static (classes, _) => AssignHintNames(classes));

        context.RegisterSourceOutput(classes, static (context, resxClass) => Generate(context, resxClass));
    }

    /// <summary>
    /// Makes the hint names unique. A duplicate hint name would stop the generator, and the classes of the other files would be lost.
    /// </summary>
    private static ImmutableArray<ResxClass> AssignHintNames(ImmutableArray<ResxClass> classes)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var builder = ImmutableArray.CreateBuilder<ResxClass>(classes.Length);

        foreach (var resxClass in classes)
        {
            var hintName = resxClass.HintName;

            for (var i = 2; !used.Add(hintName); i++)
            {
                hintName = resxClass.HintName + "." + i.ToString(CultureInfo.InvariantCulture);
            }

            builder.Add(resxClass with { HintName = hintName });
        }

        return builder.MoveToImmutable();
    }

    private static void Generate(SourceProductionContext context, ResxClass resxClass)
    {
        var entries = ResxReader.Read(resxClass.File, context.ReportDiagnostic);
        if (entries is null)
        {
            return;
        }

        var source = ClassWriter.Write(resxClass, entries, context.ReportDiagnostic, context.CancellationToken);
        context.AddSource(resxClass.HintName + ".g.cs", SourceText.From(source, Encoding.UTF8));
    }
}
