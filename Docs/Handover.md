# 引き継ぎ (はじめに読む文書)

Codeer.LowCode.Blazor.Connectors.M365 の作業 (機能の追加・不具合の修正・実物での確認) に初めて取り組む人が、最初に読む文書です。
ここには今の状態だけを書きます。作ってきた経過は [Details/WorkLog.md](Details/WorkLog.md) にあります (読まなくても作業できます)。

## これは何か

Elaphos (旧称 Codeer.LowCode.Blazor・略称 CLB) を Microsoft 365 につなぐパッケージです。機能は 2 つで、片方だけでも使えます。

| 機能 | 内容 | 使い方の文書 |
|---|---|---|
| SharePoint リスト | SharePoint Online のリストを、CLB のモジュールのデータソースにする | [SharePoint.md](SharePoint.md) |
| Teams の通知 | Teams の利用者 1 人の「アクティビティ」に通知を送る部品。Extras の RichTextField のメンションを Teams に出す届け方もある | [Teams.md](Teams.md) |

どちらも Microsoft Graph v1.0 を、Microsoft Entra ID のアプリの登録 (クライアント資格情報フロー) で呼びます。MSAL・Graph SDK は使っていません。
作りは先行のコネクター (Pleasanter 版) と同じ構成です。

## いまの状態

コードは一通りできていて、偽物を相手にした自動テストと、実物の Microsoft 365 のテナント (検証用のサンドボックス) を相手にした自動テストが全部通ります。3 つのパッケージは、版 0.1.0 を nuget.org に公開しています (`Codeer.LowCode.Blazor.Connectors.M365.Server` / `.Designer` / `.Extras`)。

| パッケージ (プロジェクト) | 内容 | 依存 |
|---|---|---|
| `.Server` | SharePoint のコネクター (`SharePointConnector`) と Teams の通知 (`TeamsNotifier`) | 本体 (`Codeer.LowCode.Blazor` 1.4.1) だけ |
| `.Designer` | デザイナ用。メニュー「Tools > SharePoint のメタ情報を更新」・デザインチェックの案内・AI 用の仕様 | `.Server` (WPF) |
| `.Extras` | メンションの通知を Teams に出す届け方 (`TeamsMentionNotifier`) | `.Server` と Extras.Server 0.42.0 |

| テスト | 件数と時間 | 要るもの |
|---|---|---|
| 偽物のテスト (`.Test`) | 145 件・1 秒ほど | 何も要らない |
| 実物を相手にしたテスト (`.Test` の `Live/`) | 33 件・1 分半 | 検証用のテナントの接続情報 (環境変数)。無ければ飛ばされる |
| 5,100 行のリストのテスト (`.Test` の `LiveBig/`) | 4 件・14 分ほど | 同じ。名指ししたときだけ流れる |
| デザイナの GUI テスト (`.DesignerTest`) | 5 件・30 秒ほど | Visual Studio の MSBuild。デザイナの画面が実際に立ち上がる |

- 偽物のテストが確かめているのは「送る要求の形」と「エラーの扱い」です。実物の SharePoint・Teams がその要求にどう答えるかは、`Live/` のテストと、[VerifiedBehavior.md](VerifiedBehavior.md) の記録で確かめてあります
- `Source/Example` は、コネクターを組み込んだサンプルのアプリです (Web アプリ・デザイナ・デザイン・見本のリストを作るスクリプト)。ブラウザの画面での読み書き・集計・メンションの通知まで、実物で確かめてあります ([Example.md](Example.md))
- できないこと・制限は、[SharePoint.md](SharePoint.md) の「動き」(「使えないもの」を含む) と [TODO.md](TODO.md) の 3 にあります

## 文書の地図

| 知りたいこと | 文書 |
|---|---|
| 利用者から見た使い方と制限 | [README.md](../README.md)・[SharePoint.md](SharePoint.md)・[Teams.md](Teams.md) |
| サンプルのアプリの動かし方 | [Example.md](Example.md) |
| 設計と決まり (どのファイルが何をするか・なぜそうしたか・ビルドの手順・守ること) | [CLAUDE.md](../CLAUDE.md)。Claude Code 用の文書ですが、人が読む設計書でもあります |
| 実物の Microsoft Graph がどう答えるか (章別) | [VerifiedBehavior.md](VerifiedBehavior.md) |
| 残っていること・決めて見送ったこと | [TODO.md](TODO.md) |
| 検証用のテナントの作り方・接続情報の置き方・実物のテストの流し方 | [TestEnvironment.md](TestEnvironment.md)・[Details/TestTenantSetup.md](Details/TestTenantSetup.md) |
| デザイナの AI に渡す仕様 (SharePoint のモジュールの設計のしかた) | `Source/Codeer.LowCode.Blazor.Connectors.M365.Designer/SpecDocs/SharePoint.md` |
| Google Workspace のコネクターとの違いと使い分け | [ComparisonWithGoogleWorkspace.md](ComparisonWithGoogleWorkspace.md) |
| 次のコネクターを作る人への注意 (想定と違っていたこと・判断したこと) | [Retrospective.md](Retrospective.md) |

次の文書は記録です。作業を始めるだけなら、読まなくて構いません。

| 文書 | 内容 |
|---|---|
| [Details/WorkLog.md](Details/WorkLog.md) | 2026-12-07〜16 の作業の経過 (いつ・何を確かめ・何を決めたか) |
| [M365-API.md](M365-API.md)・[M365-Design.md](M365-Design.md) | 作り始める前の、外部の調査者の資料。提案であって決定ではありません (食い違う所は CLAUDE.md が正) |
| [M365-ResearchRequest.md](M365-ResearchRequest.md)・[M365-REQ-01.md](M365-REQ-01.md)・`M365-REQ-01-検証キット.zip` | Microsoft Graph の挙動の調査の依頼と回答 (番号が対応)。回答は公開資料だけで、テナントでの実測はありません。実測は VerifiedBehavior.md にあり、食い違う所は実測が正です |
| [ExtrasNotifierRequest.md](ExtrasNotifierRequest.md)・[ExtrasNotifierReview.md](ExtrasNotifierReview.md) | Extras に届け方の口を足してもらったときの依頼書と、レビューのやり取り (どちらも対応済み) |
| [GoogleWorkspace-to-M365.md](GoogleWorkspace-to-M365.md) | GoogleWorkspace のコネクターの側から届いた、Example のホストのログの直しの依頼書と、こちらの回答 (対応済み) |
| [Details/ClbTestRows.md](Details/ClbTestRows.md) | 検証用のリストに画面で入れた行の値の表 |
| [Details/ExampleMentionCases.md](Details/ExampleMentionCases.md) | サンプルのメンションの通知で、届かない場合・複数の人などを確かめたときの表 (操作・見込み・結果) |

## 準備

- Visual Studio (2022 以降。.NET デスクトップ開発。`.Designer`・Example のデザイナ・`.DesignerTest` が WPF のため) と .NET 8 SDK
- 参照するパッケージ (`Codeer.LowCode.Blazor` 1.4.1・Extras など) は nuget.org から取れます

### 手元に置くリポジトリ

| リポジトリ | 要るとき |
|---|---|
| このリポジトリ | いつも。ビルドとテストはこれだけでできます (ほかのリポジトリのコードは参照していません) |
| Pleasanter 版 https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.Pleasanter | 作りを揃えるとき (プロジェクトの分け方・テストのハーネス・Example・デザイナの GUI テストの手本)。読み出しの組み立ての元でもあります |
| マニュアル https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual | 読み出し・集計・書き込みの組み立てを変えるとき。本体がコネクターに渡すものの約束が [データソースのコネクターを作る](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md) にあります (Web で読めるので、取ってこなくても構いません) |
| CLB の本体 `Codeer.LowCode.Blazor` (社内のリポジトリ。公開していません) | 無くても作業できます。マニュアルに書いていない細かい所を確かめたいときだけ (本体のソースのコメントが正本です) |
| Starter https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter | Example のホストを新しい版に合わせるとき (Example の元になったホストのテンプレート) |
| Extras `Codeer.LowCode.Blazor.Extras` | メンションの届け方 (`.Extras`) を変えるとき。届け方の口の約束は Extras の `docs/RichTextField.md` の「届け方を作る」にあります |

### ビルドとテスト

Visual Studio なら `Source/Codeer.LowCode.Blazor.Connectors.M365.slnx` を開いて、ビルドとテスト エクスプローラーでの実行ができます。

コマンドなら次のとおりです (`.Designer`・`.DesignerTest`・Example のデザイナは WPF なので、dotnet CLI ではビルドしません。Visual Studio か、その MSBuild を使います。コマンドの全部は CLAUDE.md の「ビルド・テスト」)。

```bash
cd Source
dotnet test Codeer.LowCode.Blazor.Connectors.M365.Test -m:1
```

偽物のテストは Microsoft 365 の環境が無くても流れます。接続情報の環境変数があるときだけ、実物を相手にしたテスト (`Live/`) も一緒に流れます。
実物のテストの流し方と、5,100 行のリストのテスト (`LiveBig/`) は、[TestEnvironment.md](TestEnvironment.md) の 3 章の終わりにあります。

## 機能を足す・直すときの進め方

1. **変える所の設計を読む。** CLAUDE.md の「設計」に、どのファイルが何をして、なぜそうなっているかがあります。読み出し・集計・書き込みの組み立てを変えるときは、マニュアルの「データソースのコネクターを作る」(本体との約束) も読みます
2. **Microsoft Graph の答え方を確かめる。** 送りたい要求が [VerifiedBehavior.md](VerifiedBehavior.md) にあれば、その結果を前提にします。無ければ、検証用のテナントに直接送って応答を見ます ([TestEnvironment.md](TestEnvironment.md) の 4 章の `Invoke-M365Graph`)。公開資料の読みだけで作りません (前提と違っていたことが何度もありました。[Retrospective.md](Retrospective.md))
3. **偽物のテストを書いて、実装する。** `.Test` の `Harness/FakeGraph` (HTTP の偽物) と `Harness/FakeHarness` (偽物 + 本物のコネクター + 本体の `ModuleDataIO`) で、送る要求の形とエラーの扱いを確かめます
4. **実物のテストを足す。** `.Test` の `Live/` に、接続情報が無ければ飛ばす形 (`Assert.Ignore`) で足します。絞り込みを SharePoint に渡す形を足したときは、「渡す道と全部たどる道 (`SharePointConnection.ForceFullScan`) の結果が同じ」ことを確かめます
5. **文書を直す。** 下の表のとおりです

| 変わったこと・分かったこと | 書く所 |
|---|---|
| 作り (ファイルの役割・要求の組み立て・値の変換・公開の型) | CLAUDE.md の「設計」・「リポジトリ構成」 |
| 実物の Microsoft Graph の答え方 | VerifiedBehavior.md の当てはまる章 (TODO.md の 1 にあった項目なら、そこから消す) |
| 利用者に見える動き・制限・設定の項目 | SharePoint.md・Teams.md・README.md。デザインのしかたに関わることは `SpecDocs/SharePoint.md` にも |
| テストの件数・ビルドの手順 | CLAUDE.md の「ビルド・テスト」と、この文書の「いまの状態」 |
| 残したこと・決めて見送ったこと | TODO.md |
| 人が手でやった手順 (テナント・アプリの登録・Teams の画面の操作など) | TestEnvironment.md。本題から外れる細かい手順は `Docs/Details/` |
| 画面の図 (スクリーンショット) | `Docs/Images/` (`Admin/` = 管理センターとデザイナの画面・`Users/` = 利用者の Teams の画面)。SharePoint.md・Teams.md・Example.md の手順の所に入れる。実物の ID・テナント名・アカウント名・シークレットの値が写っていれば、伏せた写しを作って入れる (伏せる前の画像はリポジトリに置かない)。README.md には入れない (NuGet のパッケージの説明にもなり、そこでは相対パスの画像が出ない) |
| 利用者が読む手順書の内容を、いつ・どこまで確かめたか | SharePoint.md・Teams.md・Example.md の終わりの「確認の履歴」 (確かめたことの表と、確かめていないことの箇条書き)。本文には、日付・作業の経過・「確かめました」を書かない (手順と動きだけを書く) |
| 残す価値のある経過 (決めた理由・うまくいかなかった道) | Details/WorkLog.md の末尾 |

CLB の本体・Extras に足りない口があるときは、このリポジトリから直接は変えません。依頼書を書いて、それぞれの担当に渡します (例: [ExtrasNotifierRequest.md](ExtrasNotifierRequest.md))。

## 知っておくこと

### SharePoint に任せる絞り込みは、実物で確かめた範囲だけ

SharePoint に任せている絞り込みは、次の 2 つです。

- 行の ID の指定
- インデックス付きの列 1 つの条件 (テキスト / 数値 / 参照の ID の一致と値のどれか (20 個まで)、数値 / 日付 / 日時の範囲)

それ以外の条件・並び・ページ・件数・集計は、読んだ行をメモリで処理します。絞れない問い合わせはリストの行を全部読み、1 回に読む行が `MaxRows` (既定 5,000) を超えたらエラーにします (切り捨てません)。

- 読んだ行には、いつも条件の全体をメモリで評価し直します。SharePoint の文字の比較は、大文字・小文字・全角・半角・かなの種類を区別しないなど、メモリの比較より広く同じとみなすためです
- 並び (`$orderby`) は SharePoint に渡さないと決めてあります。SharePoint の文字の順と空の値の位置がメモリの並びと違い、インデックスの無い列は 5,000 行を超えると断られるためです ([TODO.md](TODO.md) の 5)
- インデックスの無い列だけで絞る問い合わせは、行の多いリストで遅くなります。よく絞る列には SharePoint の画面でインデックスを付けてもらいます ([SharePoint.md](SharePoint.md))
- 広げる候補は [TODO.md](TODO.md) の 2 にあります

### SharePoint は、API からの保存を確かめない

Microsoft Graph からの保存では、必須の列が空でも・選択肢に無い値でも・相手の無い参照の ID でも、そのまま保存されます (列の検証と一意の値は効きます)。
必須はコネクターでも確かめないと決めてあります。デザインのフィールドの必須 (`IsRequired`) で止めます。

### 日付のみの列には、サイトのタイムゾーンが要る

日付のみの列の値は、サイトのタイムゾーンのその日の 0 時を UTC にした時刻で返ります。だから、接続文字列の `TimeZone` がサイトの設定と合っていないと、日付が 1 日ずれることがあります。
コネクターは、ずれを見つける検査をしていません (理由は [TODO.md](TODO.md) の 5)。確かめたのは、タイムゾーンが東京のサイトだけです。

### Teams の通知は、宛先の人に Teams アプリが入っていることが要る

通知は、通知を受け取るための Teams アプリを入れている利用者にだけ届きます (入れていない人へは 403。テナント全体の許可を足しても同じ)。
通知のクリックで開くのは Teams アプリのタブで、そこからアプリの画面へ進む形 (ブラウザに開く・タブの中に出す) は、ホストの側で用意します ([Teams.md](Teams.md)・[Example.md](Example.md))。

メンション (Extras の RichTextField) から Teams へは、Extras の届け方の口 (`IPersonalNotifier`。Extras 0.40.0 / Extras.Server 0.42.0 / Extras.Designer 0.40.0 から) に、`.Extras` の `TeamsMentionNotifier` を差し込む形でつないであります。
`.Server` が Extras に依存しないように、パッケージを分けてあります (SharePoint だけ使う人に、Extras.Server の依存が付いてこないようにするため)。

### 検証用のテナント

実物での確認は、開発者プログラムのサンドボックスのテナントでしています。接続情報は、リポジトリの外 (担当者の PC のファイルと、PowerShell のセッションの環境変数) にあります。
テナントを別に作り直すときは、[TestEnvironment.md](TestEnvironment.md) の手順を Claude Code に読ませて、一緒に進められます。業務のデータのあるサイトは使いません。

## 守ること

- **公開リポジトリです。** テナント名・ID・シークレット・証明書・接続文字列・利用者名の実物を、コード・テスト・文書・コミットに入れません (例は `contoso` と作り物の GUID)。
  検証の接続情報は、リポジトリの外 (ユーザー シークレット・環境変数) に置きます。実測の応答を文書に書くときは ID と名前を伏せます
- 実物で確かめていないことを「確認済み」と書かない
- CLB の本体・Extras は、それぞれのリポジトリで変えます (このリポジトリの都合で直接は変えません)
- 文書は日本語。会社名の表記は Codeer

## Claude Code で作業するとき

このリポジトリのフォルダで Claude Code を開けば、[CLAUDE.md](../CLAUDE.md) が自動で読み込まれ、設計・ビルドの手順・守ることが伝わります。準備は要りません。

- 最初の依頼は「`Docs/Handover.md` と `Docs/TODO.md` を読んで、現在地を教えて」で通じます
- 設計を変えた・実物で何かが分かったときは、上の「文書を直す」の表のとおりに、文書も一緒に直させてください (次に開いたときの前提になります)
- 実物のテナントに送る作業は、接続情報の環境変数を入れた PowerShell から起動した Claude Code でします ([TestEnvironment.md](TestEnvironment.md) の 4 章)
- 個人の設定 (`.claude/settings.local.json`・`CLAUDE.local.md`) は Git に入りません。チームで共有したい設定ができたら `.claude/settings.json` に置いてコミットします
