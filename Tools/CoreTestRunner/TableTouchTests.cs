using ColdHer.Presentation;

namespace CoreTestRunner
{
    internal static partial class Program
    {
        private static void TableTouchTap_RejectsUiDragAndInterruptedGestures()
        {
            var tap = new TableTouchTap();
            tap.Begin(3, 50, 100, 12, blocked: false);
            Assert.IsTrue(tap.End(3, 54, 104, blocked: false));
            Assert.IsFalse(tap.End(3, 54, 104, blocked: false), "一次触摸只能提交一次");

            tap.Begin(3, 50, 100, 12, blocked: true);
            Assert.IsFalse(tap.End(3, 50, 100, blocked: false), "从界面滑向牌桌不能出牌");
            tap.Begin(3, 50, 100, 12, blocked: false);
            Assert.IsFalse(tap.End(3, 50, 100, blocked: true), "在界面上抬手不能出牌");

            tap.Begin(3, 50, 100, 12, blocked: false);
            tap.Move(3, 67, 100);
            Assert.IsFalse(tap.End(3, 50, 100, blocked: false), "滑开后回到原处也不是轻点");
            tap.Begin(3, 50, 100, 12, blocked: false);
            Assert.IsFalse(tap.End(3, 67, 100, blocked: false), "抬手时仍须检查位移");

            tap.Begin(3, 50, 100, 12, blocked: false);
            Assert.IsFalse(tap.End(4, 50, 100, blocked: false), "另一根手指不能完成轻点");
            tap.Begin(3, 50, 100, 12, blocked: false);
            tap.Cancel();
            Assert.IsFalse(tap.End(3, 50, 100, blocked: false), "手势中断后不能出牌");
        }
    }
}
