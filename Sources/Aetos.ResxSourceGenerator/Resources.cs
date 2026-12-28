using System.Resources;

using Microsoft.CodeAnalysis;

namespace Aetos.ResxSourceGenerator;

// このプロジェクト自身のパッケージは参照できない（NU1108 になる）ので、手で書く。
/// <summary>The names of the strings in Resources.resx.</summary>
internal static class Resources
{
    public const string InvalidFileTitle = nameof(InvalidFileTitle);
    public const string InvalidFileMessage = nameof(InvalidFileMessage);
    public const string FileCannotBeOpened = nameof(FileCannotBeOpened);
    public const string IncompleteDataTitle = nameof(IncompleteDataTitle);
    public const string IncompleteDataMessage = nameof(IncompleteDataMessage);
    public const string DuplicateMemberTitle = nameof(DuplicateMemberTitle);
    public const string DuplicateMemberMessage = nameof(DuplicateMemberMessage);

    private static readonly ResourceManager ResourceManager = new(typeof(Resources));

    /// <summary>Returns the string with the specified name as a localizable string.</summary>
    public static LocalizableResourceString GetLocalizableResourceString(string name)
    {
        return new LocalizableResourceString(name, ResourceManager, typeof(Resources));
    }
}
