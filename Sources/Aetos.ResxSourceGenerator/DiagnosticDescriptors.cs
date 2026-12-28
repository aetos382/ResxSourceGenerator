using Microsoft.CodeAnalysis;

namespace Aetos.ResxSourceGenerator;

/// <summary>The diagnostics that the generator reports.</summary>
internal static class DiagnosticDescriptors
{
    private const string Category = "ResxSourceGenerator";
    private const string HelpLinkUri = "https://github.com/aetos382/ResxSourceGenerator/blob/main/README.md#diagnostics";

    /// <summary>The file cannot be read or is not valid XML.</summary>
    public static readonly DiagnosticDescriptor InvalidFile = new(
        "ARSG0001",
        Resources.GetLocalizableResourceString(nameof(Resources.InvalidFileTitle)),
        Resources.GetLocalizableResourceString(nameof(Resources.InvalidFileMessage)),
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkUri);

    /// <summary>A data element has no name or no value.</summary>
    public static readonly DiagnosticDescriptor IncompleteData = new(
        "ARSG0002",
        Resources.GetLocalizableResourceString(nameof(Resources.IncompleteDataTitle)),
        Resources.GetLocalizableResourceString(nameof(Resources.IncompleteDataMessage)),
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkUri);

    /// <summary>The name of a member is already used.</summary>
    public static readonly DiagnosticDescriptor DuplicateMember = new(
        "ARSG0003",
        Resources.GetLocalizableResourceString(nameof(Resources.DuplicateMemberTitle)),
        Resources.GetLocalizableResourceString(nameof(Resources.DuplicateMemberMessage)),
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkUri);
}
