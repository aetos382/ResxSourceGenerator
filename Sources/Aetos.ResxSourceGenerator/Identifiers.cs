using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis.CSharp;

namespace Aetos.ResxSourceGenerator;

/// <summary>Converts names to C# identifiers.</summary>
internal static class Identifiers
{
    /// <summary>Replaces the characters that cannot be used in an identifier with an underscore.</summary>
    public static string Create(string name)
    {
        var builder = new StringBuilder(name.Length + 1);

        foreach (var c in name)
        {
            builder.Append(SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_');
        }

        if (builder.Length == 0 || !SyntaxFacts.IsIdentifierStartCharacter(builder[0]))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    /// <summary>Converts each part of a dotted name to an identifier.</summary>
    public static string CreateQualified(string name)
    {
        return string.Join(".", name.Split('.').Where(static x => x.Length != 0).Select(Create));
    }

    /// <summary>Prefixes a keyword with <c>@</c>.</summary>
    public static string Escape(string identifier)
    {
        return SyntaxFacts.GetKeywordKind(identifier) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(identifier) != SyntaxKind.None
            ? "@" + identifier
            : identifier;
    }

    /// <summary>Prefixes the keywords in a dotted name with <c>@</c>.</summary>
    public static string EscapeQualified(string name)
    {
        return string.Join(".", name.Split('.').Select(Escape));
    }
}
