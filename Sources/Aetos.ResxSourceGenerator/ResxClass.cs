using System;

namespace Aetos.ResxSourceGenerator;

/// <summary>A class to generate. The names are not escaped.</summary>
internal sealed record ResxClass(ResxFile File, string Namespace, string Name, string HintName)
{
    /// <summary>Determines the name of the class. The hint name is assigned later.</summary>
    public static ResxClass Create(ResxFile file, string rootNamespace)
    {
        var fullName = file.ClassName;

        if (fullName.Length == 0)
        {
            var path = file.TargetPath.Replace('\\', '/');
            path = path.Substring(0, path.Length - ".resx".Length);
            fullName = rootNamespace + "." + path.Replace('/', '.');
        }

        fullName = Identifiers.CreateQualified(fullName);

        var index = fullName.LastIndexOf(".", StringComparison.Ordinal);
        return index < 0
            ? new ResxClass(file, "", fullName, fullName)
            : new ResxClass(file, fullName.Substring(0, index), fullName.Substring(index + 1), fullName);
    }
}
