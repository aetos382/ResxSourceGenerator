using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.ResxSourceGenerator.Tests;

/// <summary>パッケージに入れる props と targets を使って、実際のプロジェクトをビルドする。</summary>
[TestClass]
public sealed class PackageTests
{
    private readonly TestContext _testContext;

    public PackageTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    /// <summary>MSBuild が決めるリソースの名前と、生成したクラスが読む名前が一致することも、実行して確かめる。</summary>
    [TestMethod]
    public async Task フォルダーやLinkやカルチャやメタデータを使うプロジェクトのとき_実行すると_それぞれの文字列を読める()
    {
        var root = Directory.CreateTempSubdirectory("aetos-resx-").FullName;

        try
        {
            var build = Path.Combine(FindRepositoryRoot(), "Sources", "Aetos.ResxSourceGenerator", "build");
            Write(root, "Directory.Build.props", "<Project />");
            Write(root, "Directory.Build.targets", "<Project />");
            Write(root, "Directory.Packages.props", "<Project />");
            Write(root, "App/App.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <Import Project="{build}/Aetos.ResxSourceGenerator.props" />
                  <PropertyGroup>
                    <TargetFramework>net11.0</TargetFramework>
                    <OutputType>Exe</OutputType>
                    <RootNamespace>Contoso</RootNamespace>
                    <Nullable>enable</Nullable>
                    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
                  </PropertyGroup>
                  <ItemGroup>
                    <Analyzer Include="{typeof(ResxGenerator).Assembly.Location}" />
                    <EmbeddedResource Update="my-folder/Renamed.resx" ClassName="Other.Strings" EmitFormatMethods="true" />
                    <EmbeddedResource Update="Skipped.resx" GenerateSource="false" />
                    <EmbeddedResource Include="../Shared/Shared.resx" Link="Linked/Moved.resx" />
                  </ItemGroup>
                  <Import Project="{build}/Aetos.ResxSourceGenerator.targets" />
                </Project>
                """);
            Write(root, "App/Program.cs", """
                using System.Globalization;

                Contoso.Properties.Resources.Culture = CultureInfo.InvariantCulture;
                System.Console.WriteLine(Contoso.Properties.Resources.Text);
                Contoso.Properties.Resources.Culture = CultureInfo.GetCultureInfo("ja");
                System.Console.WriteLine(Contoso.Properties.Resources.Text);
                System.Console.WriteLine(Other.Strings.FormatText(1));
                System.Console.WriteLine(Contoso.Linked.Moved.Text);
                """);
            WriteResx(root, "App/Properties/Resources.resx", "neutral");
            WriteResx(root, "App/Properties/Resources.ja.resx", "japanese");
            WriteResx(root, "App/my-folder/Renamed.resx", "renamed {0}");
            WriteResx(root, "Shared/Shared.resx", "linked");

            // クラスを生成すると、名前が重なってコンパイル エラーになる。
            WriteResx(root, "App/Skipped.resx", "skipped");
            Write(root, "App/Skipped.cs", "namespace Contoso { internal static class Skipped { } }");

            var (exitCode, output) = await this.RunAsync(Path.Combine(root, "App"), "run");

            Assert.AreEqual(0, exitCode, output);
            Assert.AreEqual("neutral\njapanese\nrenamed 1\nlinked", output.ReplaceLineEndings("\n").Trim());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // dotnet test が子プロセスに渡す変数が残っていると、別の .NET SDK の MSBuild が使われる。
        foreach (var name in new[] { "MSBuildSDKsPath", "MSBuildExtensionsPath", "MSBUILD_EXE_PATH", "MSBuildLoadMicrosoftTargetsReadOnly", "DOTNET_HOST_PATH" })
        {
            startInfo.Environment.Remove(name);
        }

        startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start dotnet.");
        var cancellationToken = this._testContext.CancellationToken;

        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return (process.ExitCode, await output + await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static void WriteResx(string root, string relativePath, string text)
    {
        Write(root, relativePath, $"""
            <root>
              <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
              <resheader name="version"><value>2.0</value></resheader>
              <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms</value></resheader>
              <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms</value></resheader>
              <data name="Text"><value>{text}</value></data>
            </root>
            """);
    }

    private static void Write(string root, string relativePath, string content)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content + "\n");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = AppContext.BaseDirectory; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            if (File.Exists(Path.Combine(directory, "ResxSourceGenerator.slnx")))
            {
                return directory;
            }
        }

        throw new InvalidOperationException("Could not find the root of the repository.");
    }
}
