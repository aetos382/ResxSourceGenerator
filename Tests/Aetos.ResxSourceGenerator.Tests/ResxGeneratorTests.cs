using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Aetos.ResxSourceGenerator.Tests;

[TestClass]
public sealed class ResxGeneratorTests
{
    private static readonly (string, string)[] EmitFormatMethods = [("EmitFormatMethods", "true")];

    private readonly CancellationToken _cancellationToken;

    public ResxGeneratorTests(TestContext testContext)
    {
        ArgumentNullException.ThrowIfNull(testContext);
        this._cancellationToken = testContext.CancellationToken;
    }

    [TestMethod]
    [DataRow("Contoso", "Properties/Resources.resx", "Contoso.Properties.Resources")]
    [DataRow("Contoso", "Resources.resx", "Contoso.Resources")]
    [DataRow("", "Resources.resx", "Resources")]
    [DataRow("Contoso", "my-folder/1st file.resx", "Contoso.my_folder._1st_file")]
    [DataRow("Contoso", "class/event.resx", "Contoso.class.event")]
    public void Resxファイルがあるとき_生成すると_名前空間とフォルダーとファイル名をつないだクラスになる(string rootNamespace, string targetPath, string expected)
    {
        var type = new GeneratorHost { RootNamespace = rootNamespace }
            .Add(targetPath, "")
            .Run(this._cancellationToken)
            .LoadType(expected);

        Assert.IsTrue(type.IsNotPublic);
    }

    [TestMethod]
    [DataRow("false", "", true)]
    [DataRow("false", "false", false)]
    [DataRow("true", "", false)]
    [DataRow("true", "true", true)]
    public void カルチャの有無とGenerateSourceに応じて_生成すると_クラスを作るかが決まる(string withCulture, string generateSource, bool expected)
    {
        var assembly = new GeneratorHost()
            .Add("Resources.resx", "", [("WithCulture", withCulture), ("GenerateSource", generateSource)])
            .Run(this._cancellationToken)
            .Load();

        Assert.AreEqual(expected, assembly.GetType("Contoso.Resources") is not null);
    }

    [TestMethod]
    public void ClassNameを指定したとき_文字列を読むと_元の名前のリソースから読む()
    {
        var type = new GeneratorHost()
            .Add("Resources.resx", """<data name="A"><value>a</value></data>""", [("ClassName", "Other.Names.Strings")], [("A", "embedded")])
            .Run(this._cancellationToken)
            .LoadType("Other.Names.Strings");

        Assert.AreEqual("embedded", type.GetValue("A"));
        Assert.AreEqual("embedded", type.Call("GetResourceString", "A"));
        Assert.IsNull(type.Call("GetResourceString", "Missing"));
    }

    [TestMethod]
    public void Publicがtrueのとき_生成すると_クラスだけがpublicになりメンバーの可視性は変わらない()
    {
        const string Data = """<data name="A"><value>{0}</value></data>""";
        (string, string)[] common = [("EmitFormatMethods", "true"), ("EmitLocalizableResourceStringMethod", "true")];

        var assembly = new GeneratorHost()
            .Add("Internal.resx", Data, common)
            .Add("Public.resx", Data, [("Public", "true"), .. common])
            .Run(this._cancellationToken)
            .Load();

        Assert.IsTrue(assembly.GetType("Contoso.Internal")!.IsNotPublic);
        Assert.IsTrue(assembly.GetType("Contoso.Public")!.IsPublic);

        foreach (var type in assembly.GetTypes().Where(static x => x.Namespace == "Contoso"))
        {
            Assert.IsTrue(type.GetProperty("ResourceManager")!.GetMethod!.IsPublic);
            Assert.IsTrue(type.GetProperty("Culture")!.GetMethod!.IsPublic);
            Assert.IsTrue(type.GetProperty("A")!.GetMethod!.IsPublic);
            Assert.IsTrue(type.FindMethod("FormatA")!.IsPublic);
            Assert.IsTrue(type.FindMethod("GetResourceString")!.IsAssembly);
            Assert.IsTrue(type.FindMethod("GetLocalizableResourceString")!.IsAssembly);
        }
    }

    [TestMethod]
    [DataRow("Plain.Dot-x", "Plain_Dot_x")]
    [DataRow("1st", "_1st")]
    [DataRow("class", "class")]
    [DataRow("あ い", "あ_い")]
    [DataRow("Equals", "Equals")]
    public void 識別子に使えない名前のリソースがあるとき_生成すると_置き換えた名前のプロパティになる(string name, string property)
    {
        var type = new GeneratorHost()
            .Add("Resources.resx", $"""<data name="{name}"><value>a</value></data>""", strings: [(name, "embedded")])
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        Assert.AreEqual("embedded", type.GetValue(property));
    }

    [TestMethod]
    public void 書式の引数や改行やXMLの記号を含むとき_プロパティは書式を適用せずドキュメントコメントに元の文字列を載せる()
    {
        var result = new GeneratorHost()
            .Add(
                "Resources.resx",
                "<data name=\"A\"><value>&lt;b&gt; &amp; {0}\nnext</value></data>",
                strings: [("A", "<b> & {0}\nnext")])
            .Run(this._cancellationToken);

        Assert.AreEqual("<b> & {0}\nnext", result.LoadType("Contoso.Resources").GetValue("A"));

        var comment = result.Compilation.GetTypeByMetadataName("Contoso.Resources")!.GetMembers("A").Single()
            .GetDocumentationCommentXml(CultureInfo.InvariantCulture, cancellationToken: this._cancellationToken);
        Assert.Contains("&lt;b&gt; &amp; {0}", comment!);
        Assert.Contains("next", comment!);
    }

    [TestMethod]
    public void 文字列でない項目があるとき_生成すると_プロパティにならない()
    {
        var type = new GeneratorHost()
            .Add(
                "Resources.resx",
                """
                <data name="Typed" type="System.Int32, mscorlib"><value>1</value></data>
                <data name="Binary" mimetype="application/x-microsoft.net.object.binary.base64"><value>AAEA</value></data>
                <data name="Text"><value>a</value></data>
                """)
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        Assert.AreEqual(
            "Culture, ResourceManager, Text",
            string.Join(", ", type.GetProperties().Select(static x => x.Name).Order(StringComparer.Ordinal)));
    }

    [TestMethod]
    [DataRow("Hello, {0}!", new[] { "p0" }, "Hello, 1!")]
    [DataRow("{0:N2}", new[] { "p0" }, "1,00")]
    [DataRow("{0,3}|", new[] { "p0" }, "  1|")]
    [DataRow("{1}", new[] { "p0", "p1" }, "2")]
    [DataRow("{{0}} {0}", new[] { "p0" }, "{0} 1")]
    [DataRow("{name} {other:N1} {name}", new[] { "name", "other" }, "1 2,0 1")]
    [DataRow("{{name}} {name}", new[] { "name" }, "{name} 1")]
    [DataRow("{name} {0}", new[] { "p0", "name" }, "2 1")]
    [DataRow("{class} {Culture}", new[] { "class", "Culture" }, "1 2")]
    public void 書式の引数を含むとき_Formatメソッドを呼ぶと_Cultureで書式を適用した文字列になる(string value, string[] parameters, string expected)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var type = new GeneratorHost()
            .Add("Resources.resx", $"""<data name="A"><value>{value}</value></data>""", EmitFormatMethods, [("A", value)])
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");
        type.SetCulture("de-DE");

        CollectionAssert.AreEqual(parameters, type.FindMethod("FormatA")!.GetParameters().Select(static x => x.Name).ToArray());
        Assert.AreEqual(expected, type.Call("FormatA", [.. Enumerable.Range(1, parameters.Length).Cast<object>()]));
    }

    /// <summary>名前つきの引数は、翻訳で順序が変わっても対応が保たれる。</summary>
    [TestMethod]
    public void 名前つきの引数の順序が翻訳で変わるとき_Formatメソッドを呼ぶと_名前で対応づけられる()
    {
        var type = new GeneratorHost()
            .Add("Resources.resx", """<data name="A"><value>{first} {second}</value></data>""", EmitFormatMethods, [("A", "{second} {first}")])
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        Assert.AreEqual("2 1", type.Call("FormatA", 1, 2));
    }

    [TestMethod]
    [DataRow("no arguments")]
    [DataRow("{{0}}")]
    [DataRow("{")]
    [DataRow("{0} }")]
    [DataRow("{ a: 1 } {0}")]
    [DataRow("{0,x}")]
    public void 引数が無いか書式として正しくないとき_生成すると_Formatメソッドは作られない(string value)
    {
        var type = new GeneratorHost()
            .Add("Resources.resx", $"""<data name="A"><value>{value}</value></data>""", EmitFormatMethods)
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        Assert.IsNotNull(type.GetProperty("A"));
        Assert.IsNull(type.FindMethod("FormatA"));
    }

    [TestMethod]
    public void 既定の設定のとき_生成すると_追加のメソッドは作られない()
    {
        var type = new GeneratorHost()
            .Add("Resources.resx", """<data name="A"><value>{0}</value></data>""")
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        Assert.IsNull(type.FindMethod("FormatA"));
        Assert.IsNull(type.FindMethod("GetLocalizableResourceString"));
    }

    [TestMethod]
    public void EmitLocalizableResourceStringMethodがtrueのとき_呼ぶと_リソースを読むLocalizableResourceStringを返す()
    {
        var type = new GeneratorHost()
            .Add(
                "Resources.resx",
                """<data name="A"><value>a</value></data>""",
                [("EmitLocalizableResourceStringMethod", "true")],
                [("A", "embedded")])
            .Run(this._cancellationToken)
            .LoadType("Contoso.Resources");

        var value = (LocalizableString)type.Call("GetLocalizableResourceString", "A")!;
        Assert.AreEqual("embedded", value.ToString(CultureInfo.InvariantCulture));
    }

    [TestMethod]
    [DataRow("<data", "ARSG0001", 2)]
    [DataRow(null, "ARSG0001", 0)]
    [DataRow("\n<data><value>a</value></data>", "ARSG0002", 2)]
    [DataRow("<data name=\"A\" />", "ARSG0002", 1)]
    [DataRow("<data name=\"A.B\"><value>a</value></data>\n<data name=\"A-B\"><value>b</value></data>", "ARSG0003", 2)]
    [DataRow("<data name=\"ResourceManager\"><value>a</value></data>", "ARSG0003", 1)]
    [DataRow("<data name=\"Resources\"><value>a</value></data>", "ARSG0003", 1)]
    [DataRow("<data name=\"A\"><value>{0}</value></data>\n<data name=\"FormatA\"><value>b</value></data>", "ARSG0003", 2)]
    public void 誤りのあるresxファイルのとき_生成すると_その行を示すエラーになる(string? data, string id, int line)
    {
        var result = new GeneratorHost()
            .Add("Resources.resx", data, EmitFormatMethods)
            .Run(this._cancellationToken);

        var diagnostic = Assert.ContainsSingle(result.Diagnostics);
        Assert.AreEqual(id, diagnostic.Id);
        Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.AreEqual("/project/Resources.resx", diagnostic.Location.GetLineSpan().Path);
        Assert.AreEqual(line, diagnostic.Location.GetLineSpan().StartLinePosition.Line);
        Assert.IsEmpty(result.Compilation.GetDiagnostics(this._cancellationToken).Where(static x => x.Severity == DiagnosticSeverity.Error));
    }
}
