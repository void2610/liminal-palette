using UnityEngine;
using UnityEngine.InputSystem;

namespace Void2610.LiminalPalette.Runtime.InputSystemImpl
{
    /// <summary>
    /// パレット表示中だけゲーム側 InputSystem ActionMap を一括停止／復元するブートストラップ。
    /// Runtime のホットキー検出自体は EventPaletteInput (IMGUI) に一本化した。
    /// 本 asmdef が開閉に関わるのはタッチ端末向けの 4 本指タップ (<see cref="TouchPaletteToggle"/>) だけで、
    /// このクラスの責務はパレット展開中にゲーム入力をブロックするための ActionMap 停止のみ。
    ///
    /// 本 asmdef は LIMINAL_PALETTE_INPUTSYSTEM が立っている環境でのみリンクされるため、
    /// InputSystem 未導入プロジェクトでは Hook が呼ばれず ActionMap の自動停止も発生しない (パレットは普通に開閉する)。
    /// </summary>
    internal static class InputSystemBootstrap
    {
        // Configurable Enter Play Mode で "Reload Domain" がオフだと、
        // static event 購読 (OnEngage / OnDisengage) と _stash が Play Mode 間で持ち越される。
        // Play Mode 2 回目以降で OnEngage に DisableAllActionMaps が多重登録され、
        // _stash には前回の (破棄済み) ActionMap 参照が残るのを避けるためのリセット。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PaletteInputBlocker.OnEngage -= DisableAllActionMaps;
            PaletteInputBlocker.OnDisengage -= RestoreActionMaps;
            InputSystem.onEvent -= TypeFromKeyboardEvent;
            _stash.Clear();
        }

        // BeforeSplashScreen で登録 (LiminalPaletteRuntime の BeforeSceneLoad より前)。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Hook()
        {
            // 二重登録防止のため一度外してから足す (ResetStatics と二重保険)。
            PaletteInputBlocker.OnEngage -= DisableAllActionMaps;
            PaletteInputBlocker.OnEngage += DisableAllActionMaps;
            PaletteInputBlocker.OnDisengage -= RestoreActionMaps;
            PaletteInputBlocker.OnDisengage += RestoreActionMaps;
            LiminalPaletteRuntime.TypesFromKeys = true;
        }

        // Engage 時点で enabled だった ActionMap を覚えておくスタッシュ。
        private static readonly System.Collections.Generic.List<InputActionMap> _stash =
            new System.Collections.Generic.List<InputActionMap>();

        private static void DisableAllActionMaps()
        {
            // Input System 経由の IME も切る (日本語入力のままだと打った文字が変換中の文字になり、検索欄に英字が入らないため)
            Keyboard.current?.SetIMEEnabled(false);
            InputSystem.onEvent -= TypeFromKeyboardEvent;
            InputSystem.onEvent += TypeFromKeyboardEvent;
            _stash.Clear();
            var assets = Object.FindObjectsByType<InputActionAsset>(FindObjectsSortMode.None);
            foreach (var asset in assets)
            {
                if (asset == null) continue;
                foreach (var map in asset.actionMaps)
                {
                    if (map == null || !map.enabled) continue;
                    _stash.Add(map);
                    map.Disable();
                }
            }
        }

        // 押した瞬間のキーを文字にしてパレットの入力欄へ入れる。OS の文字入力 (日本語入力・ゲームの UI 操作) を通さない
        private static void TypeFromKeyboardEvent(UnityEngine.InputSystem.LowLevel.InputEventPtr eventPtr, InputDevice device)
        {
            if (!(device is Keyboard keyboard)) return;
            if (!eventPtr.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>() && !eventPtr.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>()) return;
            if (IsHeld(keyboard.ctrlKey, eventPtr) || IsHeld(keyboard.leftCommandKey, eventPtr) || IsHeld(keyboard.rightCommandKey, eventPtr) || IsHeld(keyboard.altKey, eventPtr)) return;
            var shift = IsHeld(keyboard.shiftKey, eventPtr);
            for (var i = 0; i < TypedKeys.Length; i++)
            {
                var key = keyboard[TypedKeys[i]];
                if (key.isPressed || !IsHeld(key, eventPtr)) continue;
                var text = ToText(TypedKeys[i], shift);
                if (text != null) LiminalPaletteRuntime.Instance?.TypeText(text);
            }
        }

        private static bool IsHeld(UnityEngine.InputSystem.Controls.ButtonControl control, UnityEngine.InputSystem.LowLevel.InputEventPtr eventPtr)
            => control.ReadValueFromEventAsObject(eventPtr) is float value && value > 0.5f;

        private static readonly Key[] TypedKeys = BuildTypedKeys();

        private static Key[] BuildTypedKeys()
        {
            var keys = new System.Collections.Generic.List<Key> { Key.Space, Key.Slash, Key.Minus, Key.Period, Key.Comma };
            for (var k = Key.A; k <= Key.Z; k++) keys.Add(k);
            for (var k = Key.Digit1; k <= Key.Digit0; k++) keys.Add(k);
            return keys.ToArray();
        }

        // コマンドのパスと引数を打てればよいので、英字・数字とパスに使う記号だけを US 配列で文字にする
        private static string ToText(Key key, bool shift)
        {
            if (key >= Key.A && key <= Key.Z)
            {
                var c = (char)('a' + (key - Key.A));
                return (shift ? char.ToUpperInvariant(c) : c).ToString();
            }
            if (key >= Key.Digit1 && key <= Key.Digit9) return shift ? null : ((char)('1' + (key - Key.Digit1))).ToString();
            switch (key)
            {
                case Key.Digit0: return shift ? null : "0";
                case Key.Space: return " ";
                case Key.Slash: return shift ? "?" : "/";
                case Key.Minus: return shift ? "_" : "-";
                case Key.Period: return shift ? null : ".";
                case Key.Comma: return shift ? null : ",";
            }
            return null;
        }

        private static void RestoreActionMaps()
        {
            InputSystem.onEvent -= TypeFromKeyboardEvent;
            for (var i = 0; i < _stash.Count; i++)
            {
                var map = _stash[i];
                if (map == null) continue;
                map.Enable();
            }
            _stash.Clear();
        }
    }
}
