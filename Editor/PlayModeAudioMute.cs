using UnityEditor;

namespace Void2610.LiminalPalette.Editor
{
    /// <summary>
    /// CLI やエージェントが Play モードで動作確認するあいだだけエディタの音を消し、Play モードを抜けたら必ず戻す。
    /// audioMasterMute はエディタを再起動しても残るため、掛けた側が戻し忘れると利用者のエディタが無音のまま残る。
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeAudioMute
    {
        private const string MutedKey = "LiminalPalette.PlayModeAudioMute.Muted";

        static PlayModeAudioMute()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            // 戻す前にエディタが落ちた・再起動した場合も、次に編集モードで読み込まれた時点で戻す
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            RestoreIfMuted();
            ProductionStateGuard.VerificationPlay = false;
        }

        /// <summary>次に Play モードを抜けるまでエディタの音を消す。利用者が自分で掛けていたミュートには触らない</summary>
        public static void MuteUntilPlayModeEnds()
        {
            if (!EditorUtility.audioMasterMute) EditorPrefs.SetBool(MutedKey, true);
            EditorUtility.audioMasterMute = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            RestoreIfMuted();
            ProductionStateGuard.VerificationPlay = false;
        }

        private static void RestoreIfMuted()
        {
            if (!EditorPrefs.GetBool(MutedKey, false)) return;
            EditorUtility.audioMasterMute = false;
            EditorPrefs.DeleteKey(MutedKey);
        }
    }
}
