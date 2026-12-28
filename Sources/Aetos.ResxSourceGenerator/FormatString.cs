using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Microsoft.CodeAnalysis.CSharp;

namespace Aetos.ResxSourceGenerator;

/// <summary>The arguments of a composite format string.</summary>
/// <param name="NumberedCount">The number of parameters for the numbered arguments.</param>
/// <param name="Names">The named arguments, in order of appearance. They follow the numbered arguments.</param>
internal sealed record FormatString(int NumberedCount, IReadOnlyList<string> Names)
{
    // string.Format が受け付ける番号の上限。
    private const int MaxIndex = 999_999;

    /// <summary>Returns <see langword="null"/> if the string has no arguments or is not a valid composite format string.</summary>
    public static FormatString? Parse(string value)
    {
        var numberedCount = 0;
        var names = new List<string>();

        // 名前つきの引数の番号は、番号つきの引数の数が決まるまで分からないので、先に区間だけを集める。
        var arguments = new List<(int Start, int End, string? Name)>();

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c is not ('{' or '}'))
            {
                continue;
            }

            if (i + 1 < value.Length && value[i + 1] == c)
            {
                i++;
                continue;
            }

            var close = value.IndexOf('}', i);
            if (c == '}' || close < 0)
            {
                return null;
            }

            var start = i + 1;
            var end = value.IndexOfAny([',', ':', '}'], start);
            var argument = value.Substring(start, end - start);

            if (int.TryParse(argument, NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var index))
            {
                if (index > MaxIndex)
                {
                    return null;
                }

                numberedCount = Math.Max(numberedCount, index + 1);
                arguments.Add((start, end, null));
            }
            else if (SyntaxFacts.IsValidIdentifier(argument))
            {
                if (!names.Contains(argument))
                {
                    names.Add(argument);
                }

                arguments.Add((start, end, argument));
            }
            else
            {
                return null;
            }

            i = close;
        }

        if (arguments.Count == 0)
        {
            return null;
        }

        for (var i = 0; i < numberedCount && names.Count != 0; i++)
        {
            // {0} と {p0} のように、番号つきの引数の名前と重なるものは区別できない。
            if (names.Contains(GetNumberedName(i)))
            {
                return null;
            }
        }

        return IsValid(value, arguments, numberedCount, names) ? new FormatString(numberedCount, names) : null;
    }

    /// <summary>Returns the name of the parameter for a numbered argument.</summary>
    public static string GetNumberedName(int index)
    {
        return "p" + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Checks the rest of the syntax, such as alignment, by formatting the string.</summary>
    private static bool IsValid(string value, List<(int Start, int End, string? Name)> arguments, int numberedCount, List<string> names)
    {
        var builder = new StringBuilder();
        var position = 0;

        foreach (var (start, end, name) in arguments)
        {
            if (name is not null)
            {
                builder.Append(value, position, start - position);
                builder.Append((numberedCount + names.IndexOf(name)).ToString(CultureInfo.InvariantCulture));
                position = end;
            }
        }

        builder.Append(value, position, value.Length - position);

        try
        {
            _ = string.Format(CultureInfo.InvariantCulture, builder.ToString(), new object?[numberedCount + names.Count]);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
