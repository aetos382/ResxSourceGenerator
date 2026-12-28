using System;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Aetos.ResxSourceGenerator;

/// <summary>A .resx file and the settings that apply to it.</summary>
/// <param name="Path">The path of the file.</param>
/// <param name="Content">The content of the file, or <see langword="null"/> if it could not be read.</param>
/// <param name="TargetPath">The path relative to the project, with <c>Link</c> taken into account.</param>
/// <param name="ManifestResourceName">The name of the embedded resource without the extension.</param>
/// <param name="ClassName">The class name specified by the user, or an empty string.</param>
/// <param name="IsPublic">Whether the class is public.</param>
/// <param name="EmitFormatMethods">Whether to generate the format methods.</param>
/// <param name="EmitLocalizableResourceStringMethod">Whether to generate <c>GetLocalizableResourceString</c>.</param>
internal sealed record ResxFile(
    string Path,
    string? Content,
    string TargetPath,
    string ManifestResourceName,
    string ClassName,
    bool IsPublic,
    bool EmitFormatMethods,
    bool EmitLocalizableResourceStringMethod)
{
    /// <summary>Reads the settings. Returns <see langword="null"/> if the file was not added by the targets of this package.</summary>
    public static ResxFile? Create(AdditionalText text, AnalyzerConfigOptions options, System.Threading.CancellationToken cancellationToken)
    {
        var targetPath = GetMetadata(options, "ResxTargetPath");
        if (targetPath.Length == 0)
        {
            return null;
        }

        return new ResxFile(
            text.Path,
            text.GetText(cancellationToken)?.ToString(),
            targetPath,
            GetMetadata(options, "ResxManifestResourceName"),
            GetMetadata(options, "ClassName"),
            IsTrue(options, "Public"),
            IsTrue(options, "EmitFormatMethods"),
            IsTrue(options, "EmitLocalizableResourceStringMethod"));
    }

    private static string GetMetadata(AnalyzerConfigOptions options, string name)
    {
        return options.TryGetValue("build_metadata.AdditionalFiles." + name, out var value) ? value.Trim() : "";
    }

    private static bool IsTrue(AnalyzerConfigOptions options, string name)
    {
        return string.Equals(GetMetadata(options, name), "true", StringComparison.OrdinalIgnoreCase);
    }
}
