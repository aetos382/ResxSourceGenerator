# Aetos.ResxSourceGenerator

A source generator that creates C# classes for accessing string resources in .resx files.

It requires a .NET SDK that includes Roslyn 5.9 or later, and C# 8 or later.

## Usage

Add a package reference to your csproj.

```xml
<ItemGroup>
  <PackageReference Include="Aetos.ResxSourceGenerator" Version="<version>" PrivateAssets="all" />
</ItemGroup>
```

If the default settings suit you, this is all you need. The .NET SDK automatically includes the .resx files in the project folder as `EmbeddedResource` items.

To change the settings, use `Update` on `EmbeddedResource` to set [metadata](#metadata) for each file.

When you add a .resx file in Visual Studio, its default generator (`ResXFileCodeGenerator`) may be set on the file, which results in a duplicate class. In that case, set `Generator` to empty, and delete the `LastGenOutput` setting and the generated `Resources.Designer.cs`.

```xml
<ItemGroup>
  <EmbeddedResource Update="Properties/Resources.resx">
    <Generator></Generator>
  </EmbeddedResource>
</ItemGroup>
```

One `internal static partial` class is generated for each `EmbeddedResource` item in the project whose extension is `.resx`. No class is generated for culture-specific files (such as `Resources.ja.resx`).

## Generated classes

### Names

The fully qualified name of the class consists of `RootNamespace`, the folder relative to the project, and the file name. For `Properties/Resources.resx` in a project whose `RootNamespace` is `Contoso`, the generated class is `Contoso.Properties.Resources`. For a file with `Link` set, the folder and file name of `Link` are used. Characters that cannot be used in an identifier are replaced in the same way as in [property names](#members).

Changing the class name with `ClassName` does not change the name of the resource that is loaded.

Files with `LogicalName` set are not supported.

### Members

- `ResourceManager`: The `System.Resources.ResourceManager` that the class uses.
- `Culture`: The culture used to look up resources. If it is `null`, the `CurrentUICulture` of the current thread is used.
- `GetResourceString`: A method that returns the string with the specified name.
- A property for each string: Even if the string contains format arguments (such as `{0}`), the property returns the string before formatting is applied. Its documentation comment contains the string as written in the .resx file.

The name of a property is the name of the resource with each character that cannot be used in an identifier replaced with `_`. If the name starts with a digit, `_` is prepended.

`GetResourceString` and `GetLocalizableResourceString` are `internal`, and the other members are `public`. `Public` changes only the accessibility of the class, not that of its members.

No property is generated for entries that are not strings (`data` elements with a `type` or `mimetype` attribute).

## Metadata

Set the following metadata on `EmbeddedResource`.

| Name | Default | Description |
| --- | --- | --- |
| `GenerateSource` | `false` for culture-specific files, `true` for other files | Whether to generate a class. |
| `ClassName` | As described in [Names](#names) | The fully qualified name of the generated class. |
| `Public` | `false` | If `true`, the class is `public`. Use this to read the strings from other assemblies or with `{x:Static}` in XAML. |
| `EmitFormatMethods` | `false` | If `true`, a `Format<name>` method that returns the formatted string is generated for each string that contains format arguments. |
| `EmitLocalizableResourceStringMethod` | `false` | If `true`, a `GetLocalizableResourceString` method is generated. |

### `EmitFormatMethods`

If the value of `Greeting` is `Hello, {0}!`, `FormatGreeting(object? p0)` is generated. Arguments with a format specifier, such as `{0:N2}`, are also counted. Named arguments such as `{name}` can also be used, in which case the parameter is named `name`. `Culture` is used for formatting.

- Escaped braces such as `{{0}}` are not counted as arguments.
- If there are gaps in the numbering, parameters are generated up to the highest number. For a string that contains only `{1}`, the parameters are `p0` and `p1`.
- If a string contains both numbered and named arguments, the parameters for the numbered arguments come first.
- No method is generated for a string that is not a valid composite format string.

### `EmitLocalizableResourceStringMethod`

Generates a method that returns a `LocalizableResourceString`, for use with types such as `DiagnosticDescriptor` in analyzers. The project must reference `Microsoft.CodeAnalysis`.

```csharp
title: Resources.GetLocalizableResourceString(nameof(Resources.MyRuleTitle)),
```

## Diagnostics

| ID | Severity | Description |
| --- | --- | --- |
| `ARSG0001` | Error | The .resx file cannot be read or is not valid XML. |
| `ARSG0002` | Error | A `data` element has no name or no value. |
| `ARSG0003` | Error | Two resource names result in the same property name, or a resource name results in the same name as a generated member such as `ResourceManager`. |

## Development

To build and test, run `dotnet build` and `dotnet test` in the root of the repository.

The pre-commit hook is defined in `.gitconfig` as a config-based hook (Git 2.54 or later). After cloning, enable it with `git config set --append --local include.path ../.gitconfig`.

### Releasing

1. Move the entries in `AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md` under the version to release.
2. Run the Release workflow in Actions with the version. It creates a draft release with the package attached.
3. Write the release notes, check the draft release, and publish it. The "Stage on nuget.org" workflow [stages](https://devblogs.microsoft.com/dotnet/nuget-staged-publishing/) the package on nuget.org with trusted publishing. Nobody can restore it yet at this point.
4. On nuget.org, check that the validation is complete and the contents are correct, and select Promote. This publishes the package, and it cannot be deleted afterward.

Before the first release, create a trusted publishing policy on nuget.org. Set the repository to `aetos382/ResxSourceGenerator` and the workflow to `publish.yml`, and leave the environment empty. Limit the permission to staging.
