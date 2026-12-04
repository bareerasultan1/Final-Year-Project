using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    // When too many 6s in a row cancel a roll, with one die and with two dice.
    public sealed class SixesTests
    {
        [Test]
        public void OneDieThirdSixInARowIsCancelled()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(1, 1));
            Assert.IsTrue(turn.BeginRoll(1, 1));
            Assert.IsFalse(turn.BeginRoll(1, 1));
        }

        [Test]
        public void TwoDiceDoubleSixThenSixAndOtherIsCancelled()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(2, 2), "(6,6) is fine");
            Assert.IsFalse(turn.BeginRoll(1, 2), "(6,N) makes three 6s");
        }

        [Test]
        public void TwoDiceSixAndOtherThenDoubleSixIsCancelled()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(1, 2), "(6,N) is fine");
            Assert.IsFalse(turn.BeginRoll(2, 2), "(6,6) makes three 6s");
        }

        [Test]
        public void TwoDiceSixAndOtherThreeTimesIsNotCancelled()
        {
            var turn = new Turn();
            for (int roll = 0; roll < 5; roll++)
            {
                Assert.IsTrue(turn.BeginRoll(1, 2), $"(6,N) roll {roll + 1}");
                Assert.IsTrue(turn.ExtraRoll);
            }
        }

        [Test]
        public void TwoDiceDoubleSixAfterAnExtraRollWithoutSixIsFine()
        {
            // A kill earned the extra roll, so the roll before had no 6.
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(0, 2));
            Assert.IsTrue(turn.BeginRoll(2, 2));
        }

        [Test]
        public void TwoDiceDoubleSixTwiceIsCancelled()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(2, 2));
            Assert.IsFalse(turn.BeginRoll(2, 2));
        }

        [Test]
        public void ANewTurnStartsCountingAgain()
        {
            var turn = new Turn();
            turn.BeginRoll(2, 2);
            turn.Reset();
            Assert.IsTrue(turn.BeginRoll(1, 2));
        }
    }
}
