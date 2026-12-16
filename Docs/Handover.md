# 引き継ぎ

Codeer.LowCode.Blazor.Connectors.M365 の作業を引き継ぐ人が、最初に読む文書です (2026-12-16 時点)。

## これは何か

Elaphos (旧称 Codeer.LowCode.Blazor・略称 CLB) を Microsoft 365 につなぐパッケージです。機能は 2 つで、片方だけでも使えます。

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
| `.Designer` (メニュー「Tools > SharePoint のメタ情報を更新」・デザインチェック・AI 用の仕様) | 実装済み。デザイナの画面で、メニューの更新が実物から取って成功し、デザインチェックに指摘が出ないことを確認 |
| `.Extras` (Extras のメンションの通知を Teams に出す届け方 `TeamsMentionNotifier`) | 実装済み (2026-12-15 に main へ入れた)。届け方の口の入った Extras (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0) を参照している。Example への結線は済み (2026-12-15)。実物では、HTML の文字が複数行のプレーン テキストの列にそのまま保存されること・見本のリストへの連絡の列の追加・メタ情報の更新・デプロイ・起動と、画面でメンションして保存 → Teams に届く → クリックで案件の画面、までを確認 (2026-12-15)。この版の組み合わせでの `Live/` の通しも済み (2026-12-16。[TODO.md](TODO.md) の 3) |
| `.Test` の偽物のテスト | 145 件成功。相手は偽物の Microsoft Graph (応答の形は公開資料から作ったもの) |
| 実物のテナントでの確認 | Microsoft Graph の挙動の実測 (CLAUDE.md の「実物のテナントで確かめたこと」) と、実物を相手にしたテスト (`Live/`) 33 件 (2026-12-16 に、公開版の Extras と本体 1.4.1 の main で通しで流して全部成功・スキップなし) と、5,100 行のリストのテスト (`LiveBig/`。名指しで流す。2026-12-16 に同じ main でも流した) 4 件が成功 |
| Example (組み込みのサンプル) | 作成済み (`Docs/Example.md`)。ブラウザの画面での読み書き・集計まで確認 |
| デザイナの GUI テスト (`.DesignerTest`) | 作成済み (5 件が成功) |
| NuGet への公開 | していない |

偽物のテストが確かめているのは「送る要求の形」と「エラーの扱い」です。実物の SharePoint・Teams がその要求にどう答えるかは、`Live/` のテスト (接続情報の環境変数が無い環境では飛ばされます。[TestEnvironment.md](TestEnvironment.md) の 4 章) で確かめます。

## 準備

- Visual Studio (2022 以降。.NET デスクトップ開発。`.Designer`・Example のデザイナ・`.DesignerTest` が WPF のため) と .NET 8 SDK
- 参照するパッケージ (`Codeer.LowCode.Blazor` 1.3.76 など) は nuget.org から取れます

### 手元に置くリポジトリ

| リポジトリ | 要るとき |
|---|---|
| このリポジトリ | いつも。ビルドとテストはこれだけでできます (ほかのリポジトリのコードは参照していません) |
| Pleasanter 版 https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Pleasanter | 作りを揃えるとき (プロジェクトの分け方・テストのハーネス・Example・デザイナの GUI テストの手本)。読み出しの組み立ての元でもあります |
| マニュアル https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual | 読み出し・集計・書き込みの組み立てを変えるとき。本体がコネクターに渡すものの約束が [データソースのコネクターを作る](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md) にあります (Web で読めるので、取ってこなくても構いません) |
| CLB の本体 `Codeer.LowCode.Blazor` (社内のリポジトリ。公開していません) | 無くても作業できます。マニュアルに書いていない細かい所を確かめたいときだけ (本体のソースのコメントが正本です) |
| Starter https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter | Example のホストを新しい版に合わせるとき (Example の元になったホストのテンプレート) |
| Extras `Codeer.LowCode.Blazor.Extras` | メンションから Teams への結線に進むとき |

実物のテナントで確かめて、値の形や要求の書き方を直すだけなら、このリポジトリだけで足ります。

### ビルドとテスト

Visual Studio なら `Source/Codeer.LowCode.Blazor.Connectors.M365.slnx` を開いて、ビルドとテスト エクスプローラーでの実行ができます。

コマンドなら次のとおりです (`.Designer` は WPF なので dotnet CLI ではビルドしません。Visual Studio か、その MSBuild を使います)。

```bash
cd Source
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test -m:1
```

偽物のテストは 1 秒ほどで終わり、Microsoft 365 の環境は要りません。接続情報の環境変数があるときだけ、実物を相手にしたテスト (`Live/`。1 分強) も一緒に流れます。
5,100 行のリストのテスト (`LiveBig/`。14 分ほど) は、名指ししたときだけ流れます。流し方は [TestEnvironment.md](TestEnvironment.md) の 3 章の終わりにあります。

## 読む順

1. この文書
2. [README.md](../README.md) と [SharePoint.md](SharePoint.md)・[Teams.md](Teams.md) — 利用者から見た使い方と制限
3. [CLAUDE.md](../CLAUDE.md) — 設計の全部 (なぜそうしたか・確認済みと未確認の一覧)。Claude Code 用ですが、人が読む設計書でもあります
4. [TODO.md](TODO.md) — 残っている作業
5. [Example.md](Example.md) — サンプルのアプリの動かし方。[TestEnvironment.md](TestEnvironment.md) — 検証用のテナントの作り方と接続情報の置き方
6. [M365-REQ-01.md](M365-REQ-01.md) — Microsoft Graph の挙動の調査の回答 (質問は [M365-ResearchRequest.md](M365-ResearchRequest.md)。番号が対応しています)
7. [Retrospective.md](Retrospective.md) — 検証のふりかえり (想定と違っていたこと・予定から変えたこと・判断したこと)。次のコネクターを作る人は、これを先に読むと早いです

`M365-API.md`・`M365-Design.md` は、作り始める前の外部の調査資料です。提案であって決定ではありません (食い違う所は CLAUDE.md が正)。

## 知っておくこと

### SharePoint に任せる絞り込みは、実物で確かめた範囲だけ

SharePoint に任せている絞り込みは、次の 2 つです。

- 行の ID の指定
- インデックス付きの列 1 つの条件 (テキスト / 数値 / 参照の ID の一致と値のどれか (20 個まで)、数値 / 日付 / 日時の範囲)

それ以外の条件・並び・ページ・件数・集計は、読んだ行をメモリで処理します。絞れない問い合わせはリストの行を全部読み、1 回に読む行が `MaxRows` (既定 5,000) を超えたらエラーにします (切り捨てません)。

- 読んだ行には、いつも条件の全体をメモリで評価し直します。SharePoint の文字の比較は、大文字・小文字・全角・半角・かなの種類を区別しないなど、メモリの比較より広く同じとみなすためです
- 広げるときは、実物で「絞る道と全部たどる道の結果が同じ」ことを `Live/` のテストで確かめてからにします (`SharePointConnection.ForceFullScan`)
- **並び (`$orderby`) は SharePoint に渡さないと決めました。** SharePoint の文字の順と空の値の位置がメモリの並びと違い、インデックスの無い列は 5,000 行を超えると断られるためです ([TODO.md](TODO.md) の 2)
- インデックスの無い列だけで絞る問い合わせは、行の多いリストで遅くなります。よく絞る列には SharePoint の画面でインデックスを付けてもらいます ([SharePoint.md](SharePoint.md))

### SharePoint は、API からの保存を確かめない

Microsoft Graph からの保存では、必須の列が空でも・選択肢に無い値でも・相手の無い参照の ID でも、そのまま保存されます (実物で確認)。
必須はコネクターでも確かめないと決めました。デザインのフィールドの必須 (`IsRequired`) で止めます。

### 調査の回答は、公開資料だけ

[M365-REQ-01.md](M365-REQ-01.md) は Microsoft の公開資料と Q&A からの回答で、テナントでの実測はありません。
実測は、その後にこのリポジトリの側で検証用のテナントを使って進めました。結果は CLAUDE.md の「実物のテナントで確かめたこと」に、REQ-01 の項目の番号つきで入っています。回答と実測が食い違う所は、実測が正です。
まだ実物で見ていないものは、CLAUDE.md の「未確認」にあります。

### メンションから Teams へは、`.Extras` の届け方でつないである (実物で確認済み)

`TeamsNotifier` は、ホストのコードから呼んで通知を 1 つ送る部品です。
CLB のメンション (Extras の RichTextField) から Teams へ送る結線は、Extras の届け方の口 (Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0 から) に、
パッケージ `.Extras` の `TeamsMentionNotifier` を差し込む形で、Example にも組み込んであります ([Example.md](Example.md) の「メンションの通知を Teams に送る」)。
2026-12-15 に、Example の画面でメンションして保存 → Teams に届く → クリックで案件の画面、まで実物で通りました (そのときの Extras は、公開前のブランチから手元で作ったもの)。2026-12-15 に main へ入れました。公開版の Extras に変えた後の `Live/` の通し (33 件) も、2026-12-16 に成功しました ([TODO.md](TODO.md) の 3)。

## 済んだこと

- 検証用のテナント (開発者プログラムのサンドボックス)・アプリの登録・検証用のサイトとリスト・Teams アプリの準備。手順は [TestEnvironment.md](TestEnvironment.md) と [Details/TestTenantSetup.md](Details/TestTenantSetup.md)
- Microsoft Graph の挙動の実測と、前提と違った所の修正
- 実物を相手にしたテスト (`Live/`・`LiveBig/`)
- Example (サンプルのアプリ) と、デザイナの GUI テスト
- Teams の通知から Example の目的の行の画面まで進む確認 (タブのページの「アプリで開く」ボタンから、手元で動かしている Example をブラウザで開く形と、Example を Teams のタブの中に出す形。どちらも Web 版の Teams・同じ PC の localhost)
- 絞り込みを SharePoint に任せる範囲の拡大 (上の「知っておくこと」)

## 次にやること

残りは [TODO.md](TODO.md) にあります。主なものは次のとおりです。

1. **書き込みの側は決着済み** (2026-12-14)。ユーザーの列 (1 人) は書けるようにしました。複数選択・複数の参照・書式つきの複数行は、Microsoft Graph では書けると確かめてありますが、見送りです (理由は [TODO.md](TODO.md) の 2)
2. **残りの実測**。デスクトップ版の Teams でタブの中に出す形・東京以外のタイムゾーンのサイトでの日付のみの列・リストの検証など (CLAUDE.md の「未確認」)。モバイル版の Teams は確かめないと決めました (2026-12-15)
3. **メンションの結線**。実物での通しは済みで、main にも入れました (2026-12-15)。この版の組み合わせでの `Live/` の通しも済みました (2026-12-16。上の「知っておくこと」・[TODO.md](TODO.md) の 3)
4. **NuGet への公開**。版は 0.1.0 のままで、まだ公開していません

検証用のテナントを別に作り直すときは、[TestEnvironment.md](TestEnvironment.md) の手順を Claude Code に読ませて一緒に進められます。業務のデータのあるサイトは使いません。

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
