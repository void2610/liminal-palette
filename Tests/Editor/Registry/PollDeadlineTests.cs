using NUnit.Framework;

namespace Void2610.LiminalPalette.Tests
{
    public sealed class PollDeadlineTests
    {
        [Test]
        public void Count_NormalFrames_PassesAfterTimeout()
        {
            var deadline = new PollDeadline(1.0, 0.33);

            Assert.IsFalse(deadline.Count(0.25));
            Assert.IsFalse(deadline.Count(0.25));
            Assert.IsFalse(deadline.Count(0.25));
            Assert.IsTrue(deadline.Count(0.25));
        }

        [Test]
        public void Count_StalledFrame_CountsUpToMaxFrame()
        {
            var deadline = new PollDeadline(8.0, 0.33);

            Assert.IsFalse(deadline.Count(30.0));
        }

        [Test]
        public void Count_InfiniteTimeout_NeverPasses()
        {
            var deadline = new PollDeadline(double.PositiveInfinity, 0.33);

            Assert.IsFalse(deadline.Count(1e6));
        }
    }
}
