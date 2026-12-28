using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Aetos.ResxSourceGenerator;

/// <summary>A string resource.</summary>
internal sealed record ResxEntry(string Name, string Value, Location Location);

/// <summary>Reads the string resources from the content of a .resx file.</summary>
internal static class ResxReader
{
    /// <summary>Returns the string resources, or <see langword="null"/> if the file cannot be read.</summary>
    public static IReadOnlyList<ResxEntry>? Read(ResxFile file, Action<Diagnostic> reportDiagnostic)
    {
        if (file.Content is null)
        {
            reportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.InvalidFile,
                CreateLocation(file, 0, 0),
                Resources.GetLocalizableResourceString(nameof(Resources.FileCannotBeOpened))));
            return null;
        }

        XDocument document;

        try
        {
            using var stringReader = new StringReader(file.Content);
            using var xmlReader = XmlReader.Create(stringReader, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            document = XDocument.Load(xmlReader, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            reportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.InvalidFile,
                CreateLocation(file, exception.LineNumber, exception.LinePosition),
                exception.Message));
            return null;
        }

        var entries = new List<ResxEntry>();

        foreach (var data in document.Root.Elements("data"))
        {
            var lineInfo = (IXmlLineInfo)data;
            var location = CreateLocation(file, lineInfo.LineNumber, lineInfo.LinePosition);

            if (data.Attribute("name")?.Value is not { Length: > 0 } name)
            {
                reportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.IncompleteData, location, "name"));
                continue;
            }

            if (data.Element("value")?.Value is not { } value)
            {
                reportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.IncompleteData, location, "value"));
                continue;
            }

            if (data.Attribute("type") is null && data.Attribute("mimetype") is null)
            {
                entries.Add(new ResxEntry(name, value, location));
            }
        }

        return entries;
    }

    /// <param name="file">The file.</param>
    /// <param name="line">The one-based line number, or zero if it is unknown.</param>
    /// <param name="column">The one-based column number, or zero if it is unknown.</param>
    private static Location CreateLocation(ResxFile file, int line, int column)
    {
        var position = new LinePosition(Math.Max(line - 1, 0), Math.Max(column - 1, 0));
        return Location.Create(file.Path, default, new LinePositionSpan(position, position));
    }
}
