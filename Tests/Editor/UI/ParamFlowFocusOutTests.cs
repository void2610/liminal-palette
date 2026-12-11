using NUnit.Framework;
using UnityEngine.UIElements;
using Void2610.LiminalPalette.UI;

namespace Void2610.LiminalPalette.Tests.UI
{
    /// <summary>
    /// 引数入力フローの blur 確定フックの対象判定テスト。
    /// ドロップダウンを開くエディタまでフックすると、選択する前に次のステップへ進んでしまう
    /// (enum 引数が既定値でしか実行できなくなる) ため、対象をテキスト入力欄に限る。
    /// </summary>
    public sealed class ParamFlowFocusOutTests
    {
        [Test]
        public void TextInputFields_AreHooked()
        {
            Assert.IsTrue(PaletteView.IsTextInputField(new TextField()));
            Assert.IsTrue(PaletteView.IsTextInputField(new IntegerField()));
            Assert.IsTrue(PaletteView.IsTextInputField(new FloatField()));
        }

        [Test]
        public void DropdownAndToggleFields_AreNotHooked()
        {
            // EnumField はドロップダウンをパネル外のレイヤーに開き、フィールド自体は blur する。
            Assert.IsFalse(PaletteView.IsTextInputField(new EnumField(TestFlow.A)));
            Assert.IsFalse(PaletteView.IsTextInputField(new Toggle()));
            Assert.IsFalse(PaletteView.IsTextInputField(new VisualElement()));
        }

        [Test]
        public void Null_IsNotHooked()
        {
            Assert.IsFalse(PaletteView.IsTextInputField(null));
        }

        [Test]
        public void EditorRemovedByStepAdvance_DoesNotAdvance()
        {
            var (panel, host) = CreateFlowPanel();
            var removed = new IntegerField();
            host.Add(removed);
            host.Clear();
            host.Add(new IntegerField());

            Assert.IsFalse(PaletteView.ShouldAdvanceOnEditorFocusOut(removed, null, host, panel));
        }

        [Test]
        public void EditorBlurredOutsidePanel_Advances()
        {
            var (panel, host) = CreateFlowPanel();
            var editor = new IntegerField();
            host.Add(editor);

            Assert.IsTrue(PaletteView.ShouldAdvanceOnEditorFocusOut(editor, null, host, panel));
            Assert.IsTrue(PaletteView.ShouldAdvanceOnEditorFocusOut(editor, new Button(), host, panel));
        }

        [Test]
        public void FocusMovedWithinPanel_DoesNotAdvance()
        {
            var (panel, host) = CreateFlowPanel();
            var editor = new IntegerField();
            host.Add(editor);
            var submit = new Button();
            panel.Add(submit);

            Assert.IsFalse(PaletteView.ShouldAdvanceOnEditorFocusOut(editor, submit, host, panel));
        }

        private static (VisualElement panel, VisualElement host) CreateFlowPanel()
        {
            var panel = new VisualElement();
            var host = new VisualElement();
            panel.Add(host);
            return (panel, host);
        }

        private enum TestFlow { A, B }
    }
}
