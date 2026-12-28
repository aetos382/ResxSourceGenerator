# Aetos.ResxSourceGenerator

resx ファイルから、文字列リソースを読むための C# のクラスを生成するソース ジェネレーター。

Roslyn 5.9 以降を含む .NET SDK と、C# 8 以降が要る。

## 使い方

csproj にパッケージ参照を足す。

```xml
<ItemGroup>
  <PackageReference Include="Aetos.ResxSourceGenerator" Version="<バージョン>" PrivateAssets="all" />
</ItemGroup>
```

既定の設定でよければ、これだけでクラスが生成される。.NET SDK が、プロジェクトのフォルダーにある resx ファイルを自動で `EmbeddedResource` に含めるためである。

設定を変えるときは、`EmbeddedResource` の `Update` で、ファイルごとに[メタデータ](#メタデータ)を指定する。

```xml
<ItemGroup>
  <EmbeddedResource Update="Properties/Resources.resx">
    <EmitFormatMethods>true</EmitFormatMethods>
  </EmbeddedResource>
</ItemGroup>
```

Visual Studio で resx ファイルを追加すると、既定のジェネレーター（`ResXFileCodeGenerator`）が設定され、生成されるクラスが重複することがある。そのときは、`Generator` を空にし、`LastGenOutput` の指定と、作られた `Resources.Designer.cs` を消す。

```xml
<ItemGroup>
  <EmbeddedResource Update="Properties/Resources.resx">
    <Generator></Generator>
  </EmbeddedResource>
</ItemGroup>
```

プロジェクトの `EmbeddedResource` のうち、拡張子が `.resx` のファイルごとに、`internal static partial` のクラスを 1 つ生成する。カルチャつきのファイル（`Resources.ja.resx` など）からは生成しない。

## 生成するクラス

### 名前

クラスの完全修飾名は、`RootNamespace`、プロジェクトからの相対フォルダー、ファイル名をつないだものになる。`RootNamespace` が `Contoso` のプロジェクトの `Properties/Resources.resx` からは、`Contoso.Properties.Resources` を生成する。`Link` を設定したファイルでは、`Link` のフォルダーとファイル名を使う。

`ClassName` でクラスの名前を変えても、読み込むリソースの名前は変わらない。

`LogicalName` を設定したファイルには対応しない。

### メンバー

- `ResourceManager`：クラスが使う `System.Resources.ResourceManager`。
- `Culture`：リソースを引くときのカルチャ。`null` なら、現在のスレッドの `CurrentUICulture` を使う。
- `GetResourceString`：名前を指定して文字列を返すメソッド。
- 文字列ごとのプロパティ：書式の引数（`{0}` など）を含む文字列でも、書式を適用する前の文字列を返す。ドキュメント コメントには、resx に書かれた文字列を載せる。

プロパティの名前は、リソースの名前のうち、識別子に使えない文字を `_` に置き換えたものになる。先頭が数字なら、前に `_` を付ける。

`GetResourceString` と `GetLocalizableResourceString` は `internal`、ほかのメンバーは `public` にする。`Public` で変わるのはクラスの可視性だけで、メンバーの可視性は変わらない。

文字列でない項目（`type` か `mimetype` を持つ `data` 要素）からは、プロパティを生成しない。

## メタデータ

`EmbeddedResource` に設定する。

| 名前 | 既定値 | 内容 |
| --- | --- | --- |
| `GenerateSource` | カルチャつきのファイルは `false`、ほかは `true` | クラスを生成するか。 |
| `ClassName` | 上の「名前」のとおり | 生成するクラスの完全修飾名。 |
| `Public` | `false` | `true` なら、クラスを `public` にする。リソースの文字列を、ほかのアセンブリや XAML の `{x:Static}` から読むときに使う。 |
| `EmitFormatMethods` | `false` | `true` なら、書式の引数を含む文字列ごとに、書式を適用した文字列を返す `Format<名前>` メソッドを生成する。 |
| `EmitLocalizableResourceStringMethod` | `false` | `true` なら、`GetLocalizableResourceString` メソッドを生成する。 |

### `EmitFormatMethods`

`Greeting` の値が `Hello, {0}!` なら、`FormatGreeting(object? p0)` を生成する。`{0:N2}` のような書式指定つきの引数も数える。`{name}` のような名前つきの引数も使え、引数の名前は `name` になる。書式の適用には `Culture` を使う。

- `{{0}}` のようにエスケープした波かっこは、引数として数えない。
- 番号が飛んでいるときは、最大の番号まで引数を作る。`{1}` だけを含む文字列なら、引数は `p0` と `p1` になる。

### `EmitLocalizableResourceStringMethod`

アナライザーの `DiagnosticDescriptor` などに渡す `LocalizableResourceString` を返すメソッドを生成する。プロジェクトは `Microsoft.CodeAnalysis` を参照している必要がある。

```csharp
title: Resources.GetLocalizableResourceString(nameof(Resources.MyRuleTitle)),
```

## 診断

| ID | 重大度 | 内容 |
| --- | --- | --- |
| `ARSG0001` | エラー | resx ファイルを読み込めないか、XML として正しくない。 |
| `ARSG0002` | エラー | `data` 要素に、名前か値が無い。 |
| `ARSG0003` | エラー | 2 つのリソースの名前が同じプロパティの名前になるか、リソースの名前が `ResourceManager` などの生成するメンバーと同じ名前になる。 |

## 開発

ビルドとテストは、直下で `dotnet build` と `dotnet test` を実行する。

コミット時に動く pre-commit フックは、Config-based hooks として `.gitconfig` に定義している（Git 2.54 以降）。clone したら、`git config set --append --local include.path ../.gitconfig` で有効にする。
