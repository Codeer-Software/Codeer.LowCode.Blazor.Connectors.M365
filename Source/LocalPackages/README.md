# 公開前の Extras の nupkg を置くフォルダー

メンションの通知を Teams に送る部品 (`Codeer.LowCode.Blazor.Connectors.M365.Extras`) は、Extras.Server の届け方の口 (`IPersonalNotifier`) を使います。
その口の入った Extras はまだ公開されていないので (2026-12-14 時点。Extras のブランチ `feature/mention`)、出るまでの間は、手元で作った nupkg をこのフォルダーに置いて参照します。
nupkg は Git に入りません (`.gitignore` の `*.nupkg`)。フォルダーを参照先にしているのは `Source/nuget.config` です。

## 作り方

Extras のリポジトリ (`Codeer.LowCode.Blazor.Extras`。このリポの隣に clone して、`feature/mention` を取り出しておく) で、**手元だけの番号**を付けてビルドします。
ブランチの版の番号は公開済みのもの (Extras 0.38.0・Extras.Server 0.40.0・Extras.Designer 0.38.0) と同じままなので、番号を付けずに作ると、公開版と取り違えます。

PowerShell で、Extras のリポジトリのルートから (`$feed` は、このフォルダーの絶対パス):

```powershell
$feed = (Resolve-Path ..\Codeer.LowCode.Blazor.Connectors.M365\Source\LocalPackages).Path
```

```powershell
dotnet build Source/Codeer.LowCode.Blazor.Extras.Server/Codeer.LowCode.Blazor.Extras.Server.csproj -c Release -m:1 -p:Version=0.41.0-local.1 "-p:PackageOutputPath=$feed"
```

```powershell
dotnet build Source/Codeer.LowCode.Blazor.Extras.Designer/Codeer.LowCode.Blazor.Extras.Designer.csproj -c Release -m:1 -p:Version=0.41.0-local.1 "-p:PackageOutputPath=$feed"
```

- 1 つ目で `Codeer.LowCode.Blazor.Extras` と `Codeer.LowCode.Blazor.Extras.Server`、2 つ目で `Codeer.LowCode.Blazor.Extras.Designer` の nupkg ができます (3 つとも同じ番号になります)
- このリポの csproj が参照している番号 (`0.41.0-local.1`) と同じ番号で作ります
- **Extras のブランチが進んだら、番号を上げて作り直します** (`0.41.0-local.2` など。csproj の番号も合わせる)。同じ番号で作り直しても、NuGet のキャッシュ (`%USERPROFILE%\.nuget\packages`) にある前のものが使われ続けます
- 終わったら `dotnet build-server shutdown`

## Extras が公開されたら

`Source/nuget.config` とこのフォルダーを消し、csproj の `Codeer.LowCode.Blazor.Extras.Server` の版の番号を、公開された番号に直します。
