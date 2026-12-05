using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelSixTests
    {
        private const int Green = 1, Yellow = 2, Blue = 3;
        private const int RedA = 0;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            state.Levels[RedA] = 6;
        }

        private Move OtherLane(int die) =>
            rules.LegalMoves(state, RedA, die).SingleOrDefault(m => m.Kind == MoveKind.OtherLane);

        [TestCase(Green)]
        [TestCase(Yellow)]
        [TestCase(Blue)]
        public void LevelSixMayEnterAnyOtherColorsLane(int color)
        {
            int entrance = Board.EntranceSquare(color);
            state.Tokens[RedA] = TokenState.OnTrack(entrance - 2, 10);
            Move enter = OtherLane(4);
            Assert.IsNotNull(enter);
            Assert.AreEqual(TokenState.InLane(color, 1, 14), enter.To);
        }

        [Test]
        public void LevelFiveCannotEnterASideLane()
        {
            state.Levels[RedA] = 5;
            state.Tokens[RedA] = TokenState.OnTrack(Board.EntranceSquare(Green) - 2, 9);
            Assert.IsNull(OtherLane(4));
        }

        [Test]
        public void OwnLaneStillOffersGoHomeOrNextLevel()
        {
            state.Tokens[RedA] = TokenState.OnTrack(48, 48);
            var moves = rules.LegalMoves(state, RedA, 4);
            Assert.IsTrue(moves.Single(m => m.Kind == MoveKind.Forward).EntersLane);
            Assert.IsNotNull(moves.SingleOrDefault(m => m.Kind == MoveKind.NextLevel));
            Assert.IsFalse(moves.Any(m => m.Kind == MoveKind.OtherLane));
        }
    }
}
