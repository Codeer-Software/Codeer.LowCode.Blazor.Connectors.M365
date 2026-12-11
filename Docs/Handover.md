# 引き継ぎ

Codeer.LowCode.Blazor.Connectors.M365 の作業を引き継ぐ人が、最初に読む文書です (2026-12-07 時点)。

## これは何か

Codeer.LowCode.Blazor (CLB) を Microsoft 365 につなぐパッケージです。機能は 2 つで、片方だけでも使えます。

| 機能 | 内容 | 使い方の文書 |
|---|---|---|
| SharePoint リスト | SharePoint Online のリストを、CLB のモジュールのデータソースにする | [SharePoint.md](SharePoint.md) |
| Teams の通知 | Teams の利用者 1 人の「アクティビティ」に通知を送る部品 | [Teams.md](Teams.md) |

どちらも Microsoft Graph v1.0 を、Microsoft Entra ID のアプリの登録 (クライアント資格情報フロー) で呼びます。
作りは先行のコネクター (Pleasanter 版) と同じ構成です。

## いまの状態

**コードは一通り書いてあり、偽物を相手にした自動テストと、実物の Microsoft 365 のテナント (検証用のサンドボックス) を相手にした自動テストが通ります (2026-12-11)。まだ公開していません (版は 0.1.0 のまま)。**

| 項目 | 状態 |
|---|---|
| `.Server` (SharePoint のコネクター・Teams の通知) | 実装済み |
| `.Designer` (メニュー「Tools > SharePoint のメタ情報を更新」・デザインチェック・AI 用の仕様) | 実装済み。ビルドは通る。デザイナの画面では動かしていない |
| `.Test` | 119 件成功。相手は偽物の Microsoft Graph (応答の形は公開資料から作ったもの) |
| 実物のテナントでの確認 | Microsoft Graph の挙動の実測 (CLAUDE.md の「実物のテナントで確かめたこと」) と、実物を相手にしたテスト (`Live/`) 27 件と、5,100 行のリストのテスト (`LiveBig/`。名指しで流す) 4 件が成功 |
| Example (組み込みのサンプル) | 作成済み (`Docs/Example.md`)。ブラウザの画面での読み書き・集計まで確認 |
| デザイナの GUI テスト (`.DesignerTest`) | 作成済み (5 件が成功) |
| NuGet への公開 | していない |

偽物のテストが確かめているのは「送る要求の形」と「エラーの扱い」です。実物の SharePoint・Teams がその要求にどう答えるかは、`Live/` のテスト (接続情報の環境変数が無い環境では飛ばされます。[TestEnvironment.md](TestEnvironment.md) の 4 章) で確かめます。

## 準備

- Visual Studio 2022 (.NET デスクトップ開発。`.Designer` が WPF のため) と .NET 8 SDK
- 参照するパッケージ (`Codeer.LowCode.Blazor` 1.3.76 など) は nuget.org から取れます

### 手元に置くリポジトリ

| リポジトリ | 要るとき |
|---|---|
| このリポジトリ | いつも。ビルドとテストはこれだけでできます (ほかのリポジトリのコードは参照していません) |
| Pleasanter 版 https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Pleasanter | 実物を相手にしたテスト・Example・デザイナの GUI テストを作るとき (このリポジトリにまだ無いものの手本)。読み出しの組み立ての元でもあります |
| マニュアル https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual | 読み出し・集計・書き込みの組み立てを変えるとき。本体がコネクターに渡すものの約束が [データソースのコネクターを作る](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md) にあります (Web で読めるので、取ってこなくても構いません) |
| CLB の本体 `Codeer.LowCode.Blazor` (社内のリポジトリ。公開していません) | 無くても作業できます。マニュアルに書いていない細かい所を確かめたいときだけ (本体のソースのコメントが正本です) |
| Starter https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter | Example を作るとき (サンプルのアプリの元になるホストのテンプレート) |
| Extras `Codeer.LowCode.Blazor.Extras` | メンションから Teams への結線に進むとき |

実物のテナントで確かめて、値の形や要求の書き方を直すだけなら、このリポジトリだけで足ります。

### ビルドとテスト

Visual Studio なら `Source/Codeer.LowCode.Blazor.Connectors.M365.slnx` を開いて、ビルドとテスト エクスプローラーでの実行ができます。

コマンドなら次のとおりです (`.Designer` は WPF なので dotnet CLI ではビルドしません。Visual Studio か、その MSBuild を使います)。

```bash
cd Source
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test -m:1
```

テストは 1 秒ほどで終わり、Microsoft 365 の環境は要りません。

## 読む順

1. この文書
2. [README.md](../README.md) と [SharePoint.md](SharePoint.md)・[Teams.md](Teams.md) — 利用者から見た使い方と制限
3. [CLAUDE.md](../CLAUDE.md) — 設計の全部 (なぜそうしたか・確認済みと未確認の一覧)。Claude Code 用ですが、人が読む設計書でもあります
4. [TODO.md](TODO.md) — 残っている作業
5. [M365-REQ-01.md](M365-REQ-01.md) — Microsoft Graph の挙動の調査の回答 (質問は [M365-ResearchRequest.md](M365-ResearchRequest.md)。番号が対応しています)

`M365-API.md`・`M365-Design.md` は、作り始める前の外部の調査資料です。提案であって決定ではありません (食い違う所は CLAUDE.md が正)。

## 知っておくこと

### 絞り込みは、わざと控えめにしてある

SharePoint に任せている絞り込みは「行の ID の指定」と「インデックス付きの列 1 つ (テキスト / 数値 / 参照の ID の一致と値のどれか、数値 / 日付 / 日時の範囲)」だけです。
それ以外の条件・並び・ページ・件数・集計は、リストの行を全部読んでからメモリで処理します (1 回に読む行が `MaxRows`、既定 5,000 を超えたらエラー)。

実物の `$filter`・`$orderby` の挙動を確かめていないためです (公開資料には「200 が返るが結果が正しくない」という報告もあります)。
そのため、行の多いリストは遅くなります (親子の一覧は、参照の列にインデックスがあれば 2026-12-11 から SharePoint に絞らせています。無ければ子のリストを全部読みます)。広げるのは、実物で「全部読んだ結果と同じ行が返る」と確かめてからにしてください ([TODO.md](TODO.md) の 2)。

### 調査の回答は、公開資料だけ

[M365-REQ-01.md](M365-REQ-01.md) は Microsoft の公開資料と Q&A からの回答で、テナントでの実測はありません。
公開資料で前提と違うと分かった所 (Teams の 4 点) は直してあります。「確認できず」「条件による」の項目は、そのまま残っています。

### メンションから Teams へは、まだつながっていない

`TeamsNotifier` は、ホストのコードから呼んで通知を 1 つ送る部品です。
CLB のメンション (Extras の機能) が起きたら自動で Teams に送る、という結線はありません。Extras の側に通知先を足す口が要り、メンションの機能がまだ公開されていないためです。
進め方は Extras の担当と決める必要があります。

## 次にやること

順番に進めます。くわしくは [TODO.md](TODO.md)。

1. **検証用のテナントを用意する**。SharePoint Online と Teams が使えるもの (管理者 1 人・利用者 2 人以上)。業務のデータのあるサイトは使いません。
   Microsoft 365 開発者プログラムのサンドボックスは資格のある会員だけなので、無ければ検証用の契約を使います。
   アプリの登録・サイトとリスト・Teams の準備までの手順は [TestEnvironment.md](TestEnvironment.md) (Claude Code に読ませて一緒に進められます)。
   テナントの作り方 (開発者プログラムのサンドボックス) と進み具合は [Details/TestTenantSetup.md](Details/TestTenantSetup.md) (テナントは 2026-12-07 に作成済み。環境の構築は 2026-12-11 までに済み)
2. **実物で確かめる**。`M365-REQ-01-検証キット.zip` の `M365-REQ-01.http` (VS Code の REST Client で開く) に、項目の番号つきの要求が入っています。
   リストの作り方は [M365-REQ-01.md](M365-REQ-01.md) の「実測の準備と記録方法」。先に確かめる項目は [TODO.md](TODO.md) の 1
3. **前提と違った所を直す**。コード・偽物のテストの応答の形・文書 (CLAUDE.md の「未確認」を「確かめたこと」へ)
4. **実物を相手にしたテスト (`Live/`)** — 2026-12-11 に足しました (25 件)。1〜3 もここまでに済んでいます (残りの実測は [TODO.md](TODO.md) と CLAUDE.md の「未確認」)。次は 5 です
5. **Example とデザイナでの確認**。サンプルのアプリに組み込み、メニュー「SharePoint のメタ情報を更新」からモジュールを作って動かします
6. 絞り込みを広げる・メンションの結線・公開は、その後

## 守ること

- **公開リポジトリです。** テナント名・ID・シークレット・証明書・接続文字列・利用者名の実物を、コード・テスト・文書・コミットに入れません (例は `contoso` と作り物の GUID)。
  検証の接続情報は、リポジトリの外 (ユーザー シークレット・環境変数) に置きます。実測の応答を文書に貼るときは ID と名前を伏せます
- 実物で確かめていないことを「確認済み」と書かない
- CLB の本体・Extras は、それぞれのリポジトリで変えます (このリポジトリの都合で直接は変えません)
- 文書は日本語。会社名の表記は Codeer

## Claude Code で作業するとき

このリポジトリのフォルダで Claude Code を開けば、[CLAUDE.md](../CLAUDE.md) が自動で読み込まれ、設計・ビルドの手順・守ることが伝わります。準備は要りません。

- 最初の依頼は「`Docs/Handover.md` と `Docs/TODO.md` を読んで、現在地を教えて」で通じます
- 設計を変えた・実物で何かが分かったときは、CLAUDE.md も一緒に直させてください (次に開いたときの前提になります)
- 個人の設定 (`.claude/settings.local.json`・`CLAUDE.local.md`) は Git に入りません。チームで共有したい設定ができたら `.claude/settings.json` に置いてコミットします
