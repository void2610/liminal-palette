using System;

namespace Void2610.LiminalPalette
{
    /// <summary>
    /// テスト実行中に利用者の永続データ (EditorPrefs / PlayerPrefs の本番キー) を
    /// 書き換えようとしたら止めるための門番。
    ///
    /// EditMode テストは Editor と同じプロセス / 同じ EditorPrefs を共有するため、
    /// 本番キーに書くテストを 1 つ書くだけで利用者の履歴が実際に消える。
    /// 過去に 2 度これをやっており、レビューでは止められなかったので仕組みで落とす。
    ///
    /// 読み取りは許可する (パレットウィンドウの生成等で正当に読むため)。止めるのは書き込みと削除だけ。
    /// </summary>
    public static class ProductionStateGuard
    {
        /// <summary>
        /// テスト実行中か。Test Runner のコールバックから設定する
        /// (Test Runner ウィンドウ / HTTP API のどちらから起動されても効く)。
        /// 利用側がテスト中だけ保存先を切り替える判定にも使える。
        /// </summary>
#if UNITY_EDITOR
        // PlayMode に入る DomainReload を跨ぎ、RuntimeInitializeOnLoadMethod の時点でも読めるよう SessionState に持つ
        public static bool TestRunInProgress
        {
            get => UnityEditor.SessionState.GetBool(TestRunInProgressKey, false);
            set => UnityEditor.SessionState.SetBool(TestRunInProgressKey, value);
        }

        private const string TestRunInProgressKey = "LiminalPalette.ProductionStateGuard.TestRunInProgress";
#else
        public static bool TestRunInProgress { get; set; }
#endif

        /// <summary>
        /// CLI やエージェントが確認のために入った Play か (Editor/Playmode/Enter が立て、編集モードへ戻ると下ろす)。
        /// 利用側はシーンの読み込み前 (BeforeSceneLoad) にこれを見て、本番の保存先を切り離す。
        /// </summary>
#if UNITY_EDITOR
        public static bool VerificationPlay
        {
            get => UnityEditor.SessionState.GetBool(VerificationPlayKey, false);
            set => UnityEditor.SessionState.SetBool(VerificationPlayKey, value);
        }

        private const string VerificationPlayKey = "LiminalPalette.ProductionStateGuard.VerificationPlay";
#else
        public static bool VerificationPlay => false;
#endif

        /// <summary>テスト実行中なら例外を投げる。<paramref name="what"/> は診断用の対象名。</summary>
        public static void ThrowIfTestRun(string what)
        {
            if (!TestRunInProgress) return;
            throw new ProductionStateViolationException(
                $"テスト実行中に本番の永続データ ({what}) を書き換えようとしました。" +
                "テストは専用キー / 専用インスタンスを使ってください " +
                "(EditorCommandHistory / PlayerPrefsCommandHistory / EditorPrefsInvocationStorage は " +
                "internal コンストラクタでキーを差し替えられます)。");
        }
    }

    /// <summary>テスト実行中に本番の永続データを書き換えようとしたときに投げる。</summary>
    public sealed class ProductionStateViolationException : Exception
    {
        public ProductionStateViolationException(string message) : base(message)
        {
        }
    }
}
