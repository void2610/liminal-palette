# Changelog

このプロジェクトは [Keep a Changelog](https://keepachangelog.com/ja/1.1.0/) に従い、[Semantic Versioning](https://semver.org/lang/ja/) を採用する。

## [Unreleased]

### Added
- **完了を待つコマンドの締め切りに使う `PollDeadline` を公開した。** シナリオの `AssertEventually` と同じ数え方で、機械が数秒固まった 1 フレームで時間切れにならない。利用側のコマンドが `Time.realtimeSinceStartup` で待つと、混んだ CI で固まった直後に打ち切ってしまう。
- **実行中のシナリオのいまのステップを `ScenarioExecutor.CurrentProgress` で読めるようにした。** 実行していなければ null。シナリオが止まったまま打ち切るとき、どのステップで止まったかを、進捗イベントを購読して自分で覚えておかなくても読める。
- **`Time/Advance` を足した。** 止めた時間を、1 フレームの進みを固定してフレーム数で決まった秒数だけ進め、再び止める。実時間で待つと遅い環境ではフレームが飛んで観測したい時刻を越えるため、演出の途中をシナリオで決まった時点に止めて確かめるのに使う。
- **`Editor/Playmode/Enter` で入る Play を「確認用の Play」にした。** 入るときに音を消し (`PlayModeAudioMute`、編集モードへ戻ると戻る)、`ProductionStateGuard.VerificationPlay` を立てる。利用側はシーンの読み込み前にこれを見て本番の保存先を切り離せる。CLI やエージェントの確認プレイで、ミュートや隔離を呼び出し側が毎回掛ける必要が無くなる。
- **Play モードで動作確認するあいだだけエディタの音を消す `PlayModeAudioMute.MuteUntilPlayModeEnds()` (Editor) を足した。** 掛けたことを EditorPrefs に記録し、Play モードを抜けた時点で必ずミュートを戻す。戻す前にエディタが落ちても、次に編集モードで読み込まれた時点で戻す。`audioMasterMute` はエディタを再起動しても残るため、CLI やエージェントが確認のたびに直接ミュートを掛けると、戻し忘れで利用者のエディタが無音のまま残っていた。利用者が自分で掛けていたミュートには触らない。
- **タッチ端末では 4 本指を同時に置くとパレットを開閉できるようにした。** キーボードの無いスマホの WebGL 等では `Cmd/Ctrl + K` を押せず、パレットを開く手段が無かった。揃った瞬間に 1 回だけ切り替え、指がすべて離れるまで再発火しない。3 本以下は通常のゲーム操作 (ピンチや複数ボタンの同時押し) と衝突しうるため 4 本にした。Input System 導入時のみ有効で、`ProductionGuard` でパレットが起動しない環境では検出も置かない。
- **テスト実行の開始前に前提条件を確かめ、満たさなければ `412` で理由を返すようにした。** 未保存のシーンがあると Test Runner が保存確認のモーダルを出し、CLI 駆動の `liminal test` が応答なしで止まっていた。勝手に保存 / 破棄すると人の作業を壊すため、開始せずに理由を返して呼び出し側に判断させる。以前はこの種の失敗も「実行中」(409) として返っており、CLI が前回の結果を今回の結果のように表示していた。`ITestRunnerService.CheckPreconditions` (既定実装あり) で判定する。
- **シナリオ実行の起点 (`ScenarioRunOrigin`: Palette / Api / TestRunner / Unknown) を `ScenarioProgress.Origin` で渡すようにした。** パレット UI・HTTP API・`LiminalPaletteTestRunner` の各入口が自分の起点を `RunScenarioAsync` に渡す。利用側は開始イベントで「人が手で押した確認」と「自動テスト」を見分け、自動テストのときだけセーブの隔離などを掛けられる。起点を渡さない呼び出しは `Unknown` になる。

### Changed
- **キャンセルで打ち切ったシナリオも、`ScenarioRunFinished` に結果を渡すようにした。** これまでは null を渡しており、購読者は null を調べないと `Steps` を読んだ時点で例外になっていた。結果は `WasCancelled` が立ち、`Steps` は実行中だったステップ (エラー `cancelled`) まで、`FailedAtStep` はその index になる。`RunScenarioAsync` の呼び出し元へは従来どおり `OperationCanceledException` で伝える。
- **enum / [Flags] enum の引数を、既存の文字列候補と同じ「打って絞り込み → Enter で確定」に統一した。** `EnumField` のドロップダウンも `EnumFlagsField` も Toggle 列も、いずれもマウス無しでは操作できず、キーボードのホームポジションから手を離さずに操作するというパレット全体の前提から外れていた。矢印キーでの選択移動は足さない (選択の移動は絞り込みで代替するのが既存の規約)。
  - `[Flags]` はカンマ区切りで複数値を打つ (`Fire, Ice`)。絞り込みと確定は「最後の区画」に対して行い、確定した Enter は消費して次のステップへ進まない (1 回目の Enter で進むと 2 つ目を選べないため)。もう一度 Enter を押すと次へ進む。単一値の enum / string は従来どおり確定と同時に次へ進む。
  - 確定時に文字列を enum に戻すので、型付き実行経路はそのまま使える。打ちかけの文字列は値として通知しない。

### Fixed
- **機械が数秒固まると、`AssertEventually` / `AssertCommandEventually` が条件を満たす直前に時間切れになっていた不具合を直した。** 締め切りを実時間で測っていたため、固まった直後に一度確かめただけで打ち切っていた。ゲームの時間は 1 フレームに `Time.maximumDeltaTime` までしか進まないので、待ちの秒数も同じ上限で数える。シーン読み込み直後のコマンドの再試行も同じ数え方にした。
- **HTTP で送った ad-hoc シナリオで、文字列以外の引数を取るコマンドがすべて失敗していた不具合を直した。** 引数は文字列で送る決まりだが、シナリオの実行だけは型の付いた値しか受け取らず、`value of type String is not assignable` で止まっていた。文字列で届いた値は、単発の実行と同じ変換でパラメータの型にする。
- **引数が 2 つ以上あるコマンドで、1 つ目を Enter で確定すると 2 つ目を飛ばして実行していた不具合を直した。** 次のステップへ進むときに取り除かれた前の入力欄の blur を、ソフトキーボードの「完了」と同じ確定とみなしてもう一度進めていた。2 つ目以降の引数は既定値のまま実行されていた (例: `Battle/DamageEnemy` が damage=0 で走る)。blur で確定するのは、いま表示しているステップの入力欄に限る。
- **`liminal test` の実行がテスト中の Play 停止等で中断されたときも、エディタのミュートと実行中の状態を戻すようにした。** 中断では `RunFinished` が来ず、ミュートが掛かったまま「実行中」の印も残るため、読み込み時の復元も効かず次の `liminal test` までエディタが無音のままだった。`IErrorCallbacks.OnError` で走行状態とミュートを巻き戻し、結果は `Aborted` として中断理由を失敗一覧に入れる。
- **テストが終わってもエディタのミュートが外れないことがある問題を修正。** 前の実行の後片付けが走らずミュートが残ったまま次の実行を始めると、ミュート中の値を「実行前の値」として退避し、完了時にミュートへ「戻して」いた。すでに自分でミュートしている最中なら、前の実行が退避した元の値を引き継ぐ。
- **リクエストボディの日本語が `?` に化けていた問題を修正。** Mono の `HttpListenerRequest.ContentEncoding` は `Content-Type` の `charset` を見ずに `Encoding.Default` (Unity では us-ascii) を返すため、CLI が `charset=utf-8` を付けて送っても UTF-8 の日本語が 1 バイトずつ `?` になっていた (`liminal test --filter "全StringTable"` が `???StringTable` になる)。`charset` を自前で解釈し、無ければ JSON の規定どおり UTF-8 で読む。
- **テスト実行が始まらないまま `running` が 5 分残る問題を修正。** Execute を受け付けても Test Runner が実行を始めない場合 (不正な正規表現のフィルタ、Play Mode から抜けた直後の要求など)、`RunStarted` が来ないまま既存の 300 秒の猶予を待つしかなく、その間の実行要求はすべて「実行中」で弾かれていた。
  - `filter` が不正な正規表現なら、受け付けずに `400` を返す。
  - 受け付けてから 90 秒 `RunStarted` (または `TestStarted`) が来なければ、実行は始まらなかったと見なして解除する。始まった実行は従来どおり 300 秒の猶予を保つ。
  - 判定を `TestRunWatchdog` (Ipc 層の純粋関数) に切り出し、test-framework に依存せず単体テストできるようにした。
- **「本番キーを汚さない」ことを確かめるテスト自身が本番キーを消していた問題を修正。** `EditorPrefs.SetString(本番キー, "USER-DATA")` してから `finally` で `DeleteKey` しており、テストを 1 回回すだけで利用者の「最近使ったコマンド」と Log / History の保存が消えていた。本番キーには**書き込みも削除もせず、前後で値が変化しないことを観測するだけ**に変更 (`EditorCommandHistory` / `PlayerPrefsCommandHistory` / `EditorPrefsInvocationStorage` の 3 箇所)。
- `PaletteControllerTests` のダミー実行が `InvocationStore.Instance` (Editor の Log / History タブが参照する実ストア) に手動実行として記録され、保存領域に混入していた問題を修正。`PaletteController.UseInvocationStoreForTest` で書き出し先を差し替えられるようにし、テストは専用インスタンスを使う。

### Added
- **Log / History タブの記録が Editor 再起動を跨いで残るようになった。** `InvocationStore` は永続化を持たない static シングルトンだったため、Unity の domain reload (スクリプト再コンパイル / Play Mode の出入り / テスト実行) のたびに中身が消えていた。E2E を回すと履歴が消えるのも、再起動すると空になるのも根本原因はこれ。`IInvocationStorage` を追加して保存先を注入できるようにし、Editor では `EditorPrefs` に保存する (`EditorPrefsInvocationStorage`、`[InitializeOnLoad]` で domain reload のたびに繋ぎ直す)。
  - 保存するのは **手動実行 (`InvocationOrigin.User`) のみ**。自動化由来を混ぜると E2E を 1 回回すだけで保存先が埋まる。
  - 保存するのは path / 引数 / 時刻 / 成否 / 所要時間 / エラー文だけで、ログ本文とスタックトレースは捨てる (肥大するうえ再実行に要らない)。
  - 保存件数は `InvocationStore.PersistedCapacity` (100) まで。保持上限 (200) より小さくして EditorPrefs を膨らませない。
  - 復元したエントリは引数が文字列に落ちるため、型付きバインド (`ExecuteWithTypedArgsAsync`) では弾かれる。`CommandInvocation.IsRestored` で識別し、再実行は文字列経路 (`ExecuteAsync` + TypeConverter) を通す。

### Fixed
- **テストスイートが利用者の実データを消していた問題を修正。** EditMode テストは Editor と同じプロセス / 同じ `EditorPrefs` を共有するため、`CommandHistoryTests` の `SetUp` / `TearDown` が `EditorPrefs.DeleteKey(EditorCommandHistory.PrefsKey)` で**本番キーそのもの**を消していた。E2E (テスト実行) の後に Editor を再起動すると「最近使ったコマンド」が空になるのはこれが原因。`PlayerPrefs` 側 (Runtime の履歴) も同様。`EditorCommandHistory` / `PlayerPrefsCommandHistory` にキーを差し替える internal コンストラクタを足し、テストは毎回ユニークなテスト専用キーを使うようにした (`TokenStore.OverrideDirectoryForTest` と同じ流儀)。本番キーを汚さないことを確かめる回帰テストも追加。
- 同じ理由で、テストが `InvocationStore.Instance` (Editor の Log / History タブが参照している実ストア) を `Clear()` しており、テスト実行のたびに利用者の実行記録が消えていた。`InvocationStore` に internal コンストラクタを足してテストは専用インスタンスを使うようにし、`ScenarioInvocationRecorder.Record` にも書き出し先を差し替える internal オーバーロードを追加。エンドポイント経由のテストは実ストアに書かざるを得ないため、`Clear()` をやめて差分だけを検証する形に変えた。

## [0.5.0] - 2026-09-22

### Fixed
- テスト実行が中断されると `SessionState` の `LiminalPalette.TestRunner.Running` が true のまま残り、以降 `POST /api/v1/tests/run` が「既に実行中」で弾かれ続ける問題を修正。Test Runner ウィンドウでのキャンセルや Editor のクラッシュで `RunFinished` が来なかった場合、手動で SessionState を書き換えるまで復旧できなかった。実行中は各コールバック (`RunStarted` / `TestStarted` / `TestFinished`) でハートビートを打ち、`Running=true` なのに 300 秒どれも来ていなければ「中断された残骸」と見なして自動で倒す (実測 PlayMode 53 件 155 秒に対し十分な余裕を取り、単体で長いテストを誤検知しない)。倒した際は警告ログを出す。

### Added
- `POST /api/v1/tests/run` の body に `force` (bool、既定 false) を追加。ハートビートの猶予を待たずに残骸を無視して開始できる。CLI からは `liminal test editmode --force`。

### Changed
- **Breaking**: `ITestRunnerService.TryStartRun` のシグネチャに `bool force` を追加した (`TryStartRun(string mode, string filter, bool force, out string error)`)。本インターフェースの実装は `com.unity.test-framework` 導入時のみコンパイルされる Editor サブ asmdef 内に限られるため、影響は同梱実装のみ。

## [0.4.0] - 2026-09-22

### Removed
- **同梱の Python 製 CLI (`Tools~/liminal/liminal`, 1469 行) を削除した。** 後継は [liminal-cli](https://github.com/void2610/liminal-cli) (Rust 実装の単体バイナリ)。外から見える振る舞い (引数 / 出力 / ファイル形式 / exit code) は揃えてあるが、3 点だけ変わる: 引数エラーの exit code が 2 → 1 (2 は「サーバには届いたが失敗」専用)、HTTP エラーにサーバ側のメッセージが付く、`--json` がレスポンスを型に落とさず中継するので新しいフィールドが落ちない。`Tools~/liminal/README.md` は移行案内として残してあり、旧手順で張った symlink が壊れた場合の直し方もそこに書いた。

### Added
- `Documentation~/troubleshooting.md` に「CLI (`liminal`) 系」節を追加。CLI は別リポジトリにあるため、症状ごとに「サーバ側か CLI 側か」を切り分ける表と、curl で切り分ける手順、報告先の対応表を置いた。
- CLI を使う AI Skill 7 個 (`liminal-execute` / `find-port` / `get-logs` / `get-state` / `list-commands` / `list-scenarios` / `run-scenario`) の末尾に、CLI 自体の不具合の報告先を追記。`liminal-overview` にしか導線が無く、個別 Skill から辿れなかったため。

### Changed
- `liminal-execute/references/error-handling.md` の報告先を「curl でも再現するなら liminal-palette、`liminal` 経由だけなら liminal-cli」に切り分けた。CLI 由来の不具合まで本リポジトリに誘導していたため。
- AI Skill 内の CLI タイムアウトの記述を Rust 版の実値に更新 (本体 10 秒 / discovery の probe のみ 0.4 秒)。削除済みファイルの定数名を参照していた。

## [0.3.0] - 2026-09-22

### Added
- Editor メニュー `Tools > LiminalPalette > Install CLI... / Uninstall CLI` を追加 (`Editor/CliInstaller.cs`)。Rust 実装の [liminal-cli](https://github.com/void2610/liminal-cli) のビルド済みバイナリを GitHub Releases から取得し、プラットフォームを判定して `~/.local/bin/liminal` に配置する。パッケージに同梱しないのは、プラットフォーム別に 3MB 強あり、git URL 配布の本パッケージに入れると全利用者が全履歴を clone することになるため (AI Skills が同梱ファイルのコピーなのとは対照的に、こちらはネットワークが要る)。`~/.local/bin` が PATH に無ければダイアログで設定方法を案内する。

### Deprecated
- 同梱の Python 製 CLI (`Tools~/liminal/liminal`) を非推奨にした。**次のリリースで削除する**。後継は liminal-cli で、外から見える振る舞い (引数 / 出力 / ファイル形式 / exit code) は揃えてある。移行で変わるのは 3 点: 引数エラーの exit code が 2 → 1 (2 は「サーバには届いたが失敗」専用になった)、HTTP エラーがサーバのメッセージ付きで表示される、`--json` がレスポンスを型に落とさず中継するため新しいフィールドが落ちない。README / `Documentation~/ipc.md` / AI Skill `liminal-overview` の案内も Rust 版に向けた。

## [0.2.0] - 2026-09-22

0.1.0 に続く最初の正式リリース。これまで `package.json` の version だけが 0.6.0 まで進み、git タグ・GitHub Release・CHANGELOG の節がいずれも作られていなかったため、**採番を 0.2.0 に是正**したうえで 0.1.0 以降の変更をすべて本節に確定させる。以降は各リリースでタグを切る。

### Added
- `GET /api/v1/tests/result` の completed レスポンスに `failures` 配列 (失敗テストの full name + メッセージ、先頭 30 件・メッセージ 2000 字上限) を追加。`liminal test` も失敗一覧を表示する。外部 MCP ブリッジの run-tests を置き換えるのに必要な「どのテストがなぜ落ちたか」を polling API だけで取得できる
- `POST /api/v1/tests/run` で開始したテスト実行中は `EditorUtility.audioMasterMute` を立て、完了時に元値へ復元する (DomainReload 跨ぎは SessionState で保持)。CLI 駆動のテストで音を鳴らさない処理を利用側プロジェクトが書かなくてよくなった。Test Runner ウィンドウ等の外部実行では触らない
- `LiminalScenarioAttribute` の `sealed` を外し、継承可能にした。コンストラクタで `Scene` / `ReadyWhen` / `ReuseScene` / `Setup` 等の既定値を固定するプリセット派生属性 (例: `MainSceneScenarioAttribute`) をプロジェクト側で定義でき、全 E2E シナリオで同じ 4 プロパティを繰り返すボイラープレートが消える。`ScenarioScanner` は `GetCustomAttribute<LiminalScenarioAttribute>()` で基底型取得しているため派生属性もそのまま拾われる (回帰テスト: `ScenarioScannerTests.Scan_FindsDerivedAttributeScenario_WithPresetValues`)。
- `[LiminalScenario(ReuseScene = true, Setup = "Run/StartNew")]` 宣言的属性を追加。`ReuseScene` は `Scene` が既にアクティブなら自動前置きの `LoadScene` を省略し (内部 `LoadSceneStep.SkipIfActive`、`ScenarioStep.LoadScene(name, description, skipIfActive)` にも露出)、`Setup` は `ReadyWhen` 成立後・本体前に引数なしのコマンドを 1 回実行する。シーンを毎シナリオ再ロードする代わりに、ゲーム側の初期化コマンド (新規ラン開始等) で各シナリオを既知の状態から始められるようにするためのもの。自動挿入順は実ロード時 `LoadScene` → `ReadyWhen` → `Setup` → 本体、ロード省略時 `Setup` → `ReadyWhen` → 本体 (前シナリオの終了状態では `ReadyWhen` が成立しないため Setup を先に走らせる)。`ScenarioDescriptor.ReuseScene` / `Setup` にも露出。
- Unity Test Runner を起動する専用 HTTP エンドポイント `POST /api/v1/tests/run` / `GET /api/v1/tests/result` を追加 (`Ipc/Endpoints/RunTestsEndpoint.cs` / `TestResultEndpoint.cs`)。`[LiminalCommand]` + `/execute` 経由ではなく、`/health` のような専用機能として実装する。`run` は `{"mode":"playmode"|"editmode","filter":"<regex>"}` を受けて `TestRunnerApi` で即リターン起動し、`result` を polling して `idle` / `running` / `completed`(`result` + `passed`/`failed`/`skipped`/`inconclusive`/`durationSeconds`) を取得する。結果は `SessionState` に保存し PlayMode の DomainReload を跨いでも読める。狙いは、外部 MCP ブリッジ (uLoopMCP 等) の run-tests が PlayMode 実行時に `EditorSettings.enterPlayModeOptions` を書き換えて `ProjectSettings/EditorSettings.asset` を汚す (git churn) 問題の回避で、本機能は enterPlayModeOptions を一切触らない。`UnityEditor.TestTools.TestRunner.Api` 依存は独立サブ asmdef `Void2610.LiminalPalette.Editor.TestRunner` に隔離し (`com.unity.test-framework` 導入時に `LIMINAL_PALETTE_TEST_FRAMEWORK` define が立つときのみコンパイル、LitMotion 統合と同じ optional 方式)、実装は `ITestRunnerService` として `TestRunnerBridge` に登録する。未導入 / Runtime では両エンドポイントは `501` を返し、lp 本体には影響しない。CLI にも `liminal test playmode|editmode [--filter Regex]` (start → 完了まで polling) / `liminal test result` を追加。旧コマンド版 (`Editor/Test/RunPlayMode` 等 / `TestRunnerCommands.cs`) は本エンドポイントで置き換えたため削除。
- `[LiminalScenario(ReadyWhen = "Game/State=WorldMap")]` 宣言的属性を追加。指定すると `ScenarioExecutor` が Scene ロード後・本体ステップ前に `AssertEventually` を自動で 1 つ差し込み、観測フィールドが期待値になるまでシナリオ開始を遅延する ("観測パス=期待値" 形式、最初の `=` で分割)。全シナリオ冒頭の「初期化完了を待つ」定型ステップが属性 1 行で済む。形式不正はステップ実行前に構成エラーとして失敗する。`ScenarioDescriptor.ReadyWhen` にも露出。
- `[LiminalScenario(TimeScale = 20f)]` 宣言的属性を追加。0 より大きい値を指定すると、シナリオ実行中だけ `Time.timeScale` をその値へ上書きし、終了時 (成功 / 失敗 / キャンセル問わず) に元の値へ復元する。ステップとして挿入せず `ScenarioExecutor` が実行全体を wrap するため、途中失敗でも復元漏れしない (シナリオ内の `Time/SetScale` + `Time/Reset` ペアはこの点で劣るため置き換え推奨)。PlayMode 専用 (`Application.isPlaying` ガード)。`ScenarioDescriptor.TimeScale` にも露出。
- `CommandExecutor` が `UniTask` / `UniTask<T>` 戻り値の `[LiminalCommand]` を await して結果を取得できるようになった (#24)。従来は unwrap 対象外で `UniTask<T>.ToString()` (`(Pending)`) が結果文字列として返り、`AssertCommandReturns` / HTTP API から async コマンドの完了と戻り値を検証できなかった。`AsTask` が `UniTaskExtensions` の拡張メソッドであるため、ジェネリック定義を `MakeGenericMethod` で閉じて `Task<T>` へ正規化してから既存の await 経路に合流させる (定義は static キャッシュ)。本体 asmdef が UniTask を直接参照するようになったため、利用側プロジェクトには UniTask のインストールが必須 (R3 / VContainer と同じ扱い、README の動作要件に明記)。
- 組み込みランタイムコマンド `Anim/CompleteAll` / `Anim/CancelAll` を追加 (`Runtime/Anim/LitMotion/LitMotionCommands.cs`)。`Anim/CompleteAll` はアクティブな LitMotion tween 全てを最終値まで即座に進め、bound property 反映と OnComplete 発火を同フレーム内に完了させる (`AssertEquals` を直後の行に書ける)。Sequence 内 tween / 無限ループ tween は仕様上 Complete できないので残り、`Anim/CancelAll` (OnCancel を同フレーム発火) を逃げ道として併設。E2E シナリオでの演出待機 (`WaitSeconds` / `AssertEventually`) を撲滅してテスト実行時間を短縮するのが目的。実装は LitMotion internal (`MotionManager.list` / `MotionStorage<>.sparseIndexLookup` / `SparseIndex`) にリフレクションで到達しており、独立サブ asmdef `Void2610.LiminalPalette.Runtime.LitMotion` に隔離した (`com.annulusgames.lit-motion >= 1.0` が導入されていて `LIMINAL_PALETTE_LITMOTION` define が立っているときのみコンパイル)。LitMotion 未導入プロジェクトでは lp 本体に一切影響しない。連鎖 OnComplete で新 tween が生えるケースは最大 8 iterations の bounded loop で snapshot 更新しつつ吸収、進捗ゼロで早期打ち切り。戻り文字列は `completed=N skipped=M iterations=I` (skipped は最終スナップショット時点の残数で、イテレーション毎に加算する水増し方式ではない)、上限打ち切り時は末尾に ` truncated=true` を付与する。
- `ScenarioStep.AssertEventually(observableFieldPath, expected, timeoutSeconds = 5f)` を first-class ステップ種別として追加 (新 `ScenarioStepKind.AssertEventually` + internal `AssertEventuallyStep`)。`AssertEquals` が即時 1 回評価なのに対し、本 step は `timeoutSeconds` 以内で field の現在値が `expected` と一致するまで毎フレーム再評価し、一致したら成功・超過したら最後の不一致内容を添えて失敗する。LitMotion / UniTask 演出の完了後に確定する値を、固定待ち (`WaitSeconds`) なしで検証するためのもの。比較規則は `AssertEquals` と同じ (expected が string なら field の型へ変換)。ObservableField 未登録 / 読取例外 / 型変換失敗は「待っても解決しない構成エラー」として即時失敗する。ad-hoc IPC のシリアライズ (`observableFieldPath` / `expected` / `timeoutSeconds`) にも露出。
- `ScenarioStep.AssertCommandReturns(commandPath, args, expected)` を first-class ステップ種別として追加 (新 `ScenarioStepKind.AssertCommandReturns` + internal `AssertCommandReturnsStep`)。内部でコマンドを実行して戻り値文字列が `expected` と ordinal 一致するかを検証する。`expected=null` の場合は「コマンドが成功すれば OK」モード。ad-hoc IPC からは `"type": "assert_command_returns"` で利用可能 (`path` / `args` / `expected`)。これにより利用側が `Foo/Assert/*` のような domain-specific Assert コマンドを書く必要が無くなり、観測コマンド (戻り値が string) + 本 step で済む。
- `Void2610.LiminalPalette.TestSupport` asmdef を新設し、`LiminalPaletteTestRunner` ヘルパを提供 (`TestSupport/LiminalPaletteTestRunner.cs`)。`GetScenariosWithPrefix(prefix)` で Registry から prefix 一致シナリオを列挙し、`RunScenario(path)` が `[UnityTest]` 互換の `IEnumerator` を返す。利用側は `[UnityTest] IEnumerator Run([ValueSource(nameof(Paths))] string path) => LiminalPaletteTestRunner.RunScenario(path)` の 1 メソッドで全シナリオを parametrized test 化でき、シナリオ毎に `[UnityTest]` を書くボイラープレートが消える。NUnit 依存のため `UNITY_INCLUDE_TESTS` 制約付き、`autoReferenced=false` で利用側 test asmdef が明示参照する形。
- 組み込みランタイムコマンド `Scene/Current` / `Scene/Load(sceneName)` を追加 (`Runtime/Scene/SceneCommands.cs`)。`Time/*` と同じ流儀で ad-hoc CLI (`liminal exec Scene/Load sceneName=Foo`) から即時シーン切替・現在シーン取得が可能。シナリオから使う場合は `ScenarioStep.LoadScene` / `[LiminalScenario(Scene=...)]` が引き続き推奨。
- `ScenarioStep.LoadScene(sceneName)` を first-class ステップ種別として追加 (新 `ScenarioStepKind.LoadScene` + 内部 `LoadSceneStep`)。`SceneManager.LoadSceneAsync(name, Single)` を呼んで完了まで `Task.Yield` で待機。PlayMode 専用 (Edit Mode では `Application.isPlaying=false` で fail 扱い)。
- `[LiminalScenario(Scene = "TestScene")]` 宣言的属性を追加。指定するとシナリオ本体ステップの前に `LoadScene` ステップを `ScenarioExecutor` が自動で 1 つ前置きする。「各テストを専用シーンで実行したい」「テスト間で状態を漏らさない」用途のボイラープレートが 1 行で済む。復帰 (元シーンへ戻す) はしない仕様 — 最後にロードされたシーンが残る。`ScenarioDescriptor.Scene` プロパティと `GET /api/v1/scenarios` の JSON `scene` フィールドにも露出。
- 組み込みランタイムコマンド `Time/SetScale` / `Time/Reset` / `Time/Pause` / `Time/Resume` + 観測フィールド `Time/Scale` (静的 `ReactiveProperty<float>`) を追加 (`Runtime/Time/TimeCommands.cs`)。`Editor/` prefix ではないので Editor / PlayMode / Player ビルドの 3 経路すべてから呼べる。`AssertEquals("Time/Scale", 5f)` でシナリオから検証可能。`Time.timeScale` 変更通知 API が無いため、`TimeScalePoller` (HideAndDontSave な常駐 GameObject) で 1 フレームごとにポーリングして外部書き換えも追従させる。
- `ObservableFieldDescriptor.IsStatic` を追加: `static` プロパティ / フィールドに `[LiminalObservableField]` を付けた場合、UI / IPC / Scenario の各経路が `IInstanceResolver` を経由せずに値を読めるようになった。組み込み `Time/Scale` のような static utility 用途を VContainer 登録なしで成立させるため。
- `liminal init` サブコマンド: cwd→Unity プロジェクト検出 / `ProjectSettings/LiminalPalette.json` 状態 / token / `.claude/skills/` の AI Skills / live probe を 1 コマンドで一覧。`--port` / `--runtime-port` を渡すとその場で固定ポートも書き込む。新規プロジェクトの onboarding 用。
- `ProjectSettings/LiminalPalette.json` の JSON Schema (`Documentation~/schemas/LiminalPalette.schema.json`) を同梱。CLI が書き出すファイルに `$schema` 参照を自動付与するので、VS Code / JetBrains 系 IDE で `port` / `runtimePort` の autocomplete と範囲チェックが効く。`JsonUtility` は未知フィールドを無視するため `ProjectConfig` 側に影響なし (`Tests/Editor/Ipc/ProjectConfigTests.cs:GetPreferredPortAt_TolerantToUnknownFields` で回帰テスト)。
- `liminal run` がシナリオパスの glob (例: `liminal run 'Battle/*'`) に対応。`/api/v1/scenarios` を引いて `fnmatch` で一致するシナリオを順次実行し、最後にサマリ (`N scenarios, X passed, Y failed`) を表示する。1 つでも失敗すれば exit code 2。
- `liminal run --report PATH` で JUnit XML レポートを書き出し可能に。CI システム (GitHub Actions の test reporter / Jenkins JUnit Plugin 等) でそのまま読める形式。`<testcase>` ごとに失敗時は `<failure message="...">` + 失敗ステップの詳細を含む。`--json` と併用すると aggregate 形式 (`{scenarios:[...], total, passed, failed}`) も同時に得られる。
- AI Agent 用の Claude Code Skills を 8 個同梱 (`AISkills~/liminal-*/SKILL.md`): liminal-overview / liminal-find-port / liminal-list-commands / liminal-execute / liminal-get-state / liminal-get-logs / liminal-list-scenarios / liminal-run-scenario。
- Editor メニュー `Tools > LiminalPalette > Install AI Skills... / Uninstall AI Skills` を追加 (`Editor/AISkillsInstaller.cs`)。利用側プロジェクトの `.claude/skills/` への配布 / 削除に対応 (旧 `lp-*` skill ディレクトリも legacy として一掃)。
- `/api/v1/health` レスポンスに `projectName` / `projectPath` / `mode` を追加。`mode` は `"editor"` か `"runtime"` で、同一プロジェクト内で Editor IpcServer と Play Mode / Player の Runtime IpcServer を区別する。
- プロジェクト固定ポート設定 `<project>/ProjectSettings/LiminalPalette.json` を追加。`port` は Editor 用、`runtimePort` は Play Mode / Runtime 用 (省略時は `port` にフォールバック)。`Void2610.LiminalPalette.Ipc.ProjectConfig.GetPreferredPort()` / `GetPreferredRuntimePort()` から読む。複数 Unity プロジェクト + 同プロジェクト内 Editor/Play Mode を衝突なく同時起動できる。
- `liminal` CLI: 上記 preferred port を cwd / `--project` から読み、最優先候補として probe する。さらに `~/.liminal-palette/ports.json` (v2) に mode 別ポートをキャッシュして次回起動を高速化。
- `liminal` CLI: 複数 listener 同時起動時のターゲット指定として `--mode editor|runtime` フラグ、`--project` フラグ、`$LP_PROJECT` 環境変数、cwd からの Unity プロジェクト自動検出 (`ProjectSettings/ProjectVersion.txt`) を追加。
- `liminal doctor`: トークン / cwd 検出 / preferred port / キャッシュ / 生存ポート / 解決結果 を一覧表示する診断コマンド。`--prune-stale` で probe しても応答が無かった cache エントリを削除。
- `liminal project show` / `liminal project set-port [--runtime] <N>` / `liminal project unset-port [--runtime]`: cwd 配下のプロジェクト固定ポート設定を表示 / 編集するコマンド。`show` はライブ probe で listener の現在位置も表示する。

### Changed
- ランタイム asmdef を `Void2610.LiminalPalette.Player` → `Void2610.LiminalPalette.Runtime` にリネーム (フォルダも `Player/` → `Runtime/`)。サブ asmdef も `Runtime.Ipc` / `Runtime.InputSystem` に追従。Unity Package Manager の標準慣習 (`Runtime/`) に合わせると同時に、利用側ゲームの「プレイヤー (キャラクター)」ドメインと名前衝突を回避するため。**Breaking**: 利用側 asmdef の references で `Void2610.LiminalPalette.Player` を参照していた箇所は `Void2610.LiminalPalette.Runtime` に書き換え必須。
- CLI コマンド名を `lp` から `liminal` に変更 (`lp` は macOS の line printer ユーティリティと衝突するため)。`Tools~/lp/` → `Tools~/liminal/`、AI Skill 名も `lp-*` → `liminal-*` にリネーム。AISkillsInstaller の Uninstall は legacy `lp-*` ディレクトリも自動的に掃除する。

### Fixed
- `/api/v1/health` が `package.json` と無関係な固定文字列 `"0.4.0"` を返していたのを修正。`LiminalPalette.Version` 定数を参照するようにした (Runtime から package.json を読む手段が無いため、リリース時は定数と package.json を揃える)。
- インストール手順が存在しないリポジトリ (`void2610-org/liminal-palette`) と存在しないタグ (`v0.5.0`) を案内していたのを修正。
- enum を引数に取る `[LiminalCommand]` が、パレットの引数入力フローで既定値でしか実行できなかったバグを修正。引数フローはモバイル WebGL のソフトキーボード「完了」を拾うためエディタ内の全要素に `FocusOutEvent` を仕掛けていたが、`EnumField` はドロップダウンをパネル外のレイヤーに開くためフィールド自体が blur し、選択肢をタップする前に「次へ / 実行」まで進んでいた。blur による確定をテキスト入力欄 (`TextInputBaseField<T>` 派生) に限定し、ドロップダウンや Toggle を開いても確定しないようにした。
- enum 引数の `Choices` が `[LiminalParam]` で明示したときしか埋まらず、`GET /api/v1/commands` / `liminal commands` に取りうる値が出ていなかったのを修正。未指定の enum は `Enum.GetNames` で自動補完する (明示した場合は上書きしない)。あわせて `liminal commands` の表示を `type:ReportResultType` から `type:CorrectUp|RawUp|Nonsense|Failure` のように候補入りにした (候補 7 件以上は従来どおり型名)。
- シナリオ / E2E 実行でユーザーがパレットから手で打ったコマンド履歴が押し出されて消えるバグを修正。`InvocationStore` は容量 200 の単一 FIFO を全経路で共有しており、History タブは表示時に `IsFromScenario` を除外していたものの保持枠は共有だったため、ステップ数の多いシナリオを数回回すだけで手打ちのエントリが古い側から捨てられていた。実行経路を表す `InvocationOrigin` (`User` / `Ipc` / `Scenario`) を導入し、手動実行 (`Capacity`) と自動化由来 (`AutomatedCapacity`) を独立した枠で trim するように変更。あわせて `ExecuteCommandEndpoint` (HTTP `/execute`) が手動実行として記録していたのを `InvocationOrigin.Ipc` に是正し、CLI / MCP / E2E ランナーからの実行が History タブに混入しないようにした。`CommandInvocation.IsFromScenario` / `Record(..., bool isFromScenario)` / `CommandInvocation(..., bool isFromScenario)` は互換のため残している (History タブの除外条件は新しい `IsAutomated`)。あわせて `GET /api/v1/logs` の `limit` 上限を新しい合計保持上限 `InvocationStore.MaxRetained` (400) に引き上げ、レスポンスに実行経路 `invocations[].origin` (`user` / `ipc` / `scenario`) を追加した。AI Skill `liminal-get-logs` のドキュメントが存在しない `isFromScenario` フィールドでのフィルタを案内していたのもあわせて修正。
- `/api/v1/health` が HTTP ワーカースレッドから `Application.productName` / `Application.dataPath` を呼び 500 になるバグを修正 (#5)。Editor / Runtime bootstrap がメインスレッドで取得済みの値を `HealthEndpoint` のコンストラクタに渡すように変更。

## [0.1.0] - 2026-05-06

### Added
- 初回リリース。`apocalyptic-apartment-hunting` リポジトリの `Assets/Plugins/LiminalPalette/` から UPM パッケージとして切り出し。
- Phase 1〜5b 相当の機能を同梱:
  - Core: `[LiminalCommand]` / Registry / Executor / TypeConverter
  - UI Toolkit ベースの Editor Window + Runtime overlay
  - HTTP API (`/api/v1/{health, commands, execute, logs, scenarios}`)
  - インスタンスメソッドコマンド対応 (R3 / VContainer 必須化)
  - Scenarios (`[LiminalScenario]` / Scenario タブ / 2 endpoint)
