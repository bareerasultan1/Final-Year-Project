using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelFourTests
    {
        private const int RedA = 0, GreenA = 4, GreenB = 5, YellowA = 8;
        private const int Star = 8;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            state.Levels[RedA] = 4;
        }

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == kind);

        [Test]
        public void LevelFourKillsOnAStar()
        {
            Assert.IsTrue(Board.IsStarSquare(Star));
            state.Tokens[GreenA] = TokenState.OnTrack(Star, 30);
            state.Tokens[RedA] = TokenState.OnTrack(5, 5);
            CollectionAssert.AreEqual(new[] { GreenA }, Find(RedA, 3, MoveKind.Forward).Kills);
        }

        [Test]
        public void LevelFourKillsBothTokensSharingAStar()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(Star, 30);
            state.Tokens[GreenB] = TokenState.OnTrack(Star, 30);
            state.Tokens[YellowA] = TokenState.OnTrack(Star, 30);
            state.Tokens[RedA] = TokenState.OnTrack(5, 5);

            Move move = Find(RedA, 3, MoveKind.Forward);
            CollectionAssert.AreEquivalent(new[] { GreenA, GreenB, YellowA }, move.Kills);
            Assert.AreEqual(3, rules.Apply(state, move).Kills);
        }

        [Test]
        public void LevelThreeStillCannotKillOnAStar()
        {
            state.Levels[RedA] = 3;
            state.Tokens[GreenA] = TokenState.OnTrack(Star, 30);
            state.Tokens[RedA] = TokenState.OnTrack(5, 5);
            Assert.IsEmpty(Find(RedA, 3, MoveKind.Forward).Kills);
        }

        [Test]
        public void StartSquaresStaySafe()
        {
            int greenStart = Board.StartSquare(1);
            state.Tokens[GreenA] = TokenState.OnTrack(greenStart, 0);
            state.Tokens[RedA] = TokenState.OnTrack(greenStart - 2, 11);
            Assert.IsEmpty(Find(RedA, 2, MoveKind.Forward).Kills);
        }

        [Test]
        public void BackwardMoveOntoAStarAlsoKills()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(Star, 30);
            state.Tokens[RedA] = TokenState.OnTrack(Star + 3, 11);
            CollectionAssert.AreEqual(new[] { GreenA }, Find(RedA, 3, MoveKind.Backward).Kills);
        }

        [Test]
        public void HigherLevelsKeepTheStarKill()
        {
            state.Levels[RedA] = 7;
            state.Tokens[GreenA] = TokenState.OnTrack(Star, 30);
            state.Tokens[RedA] = TokenState.OnTrack(5, 5);
            Assert.AreEqual(1, Find(RedA, 3, MoveKind.Forward).Kills.Count);
        }
    }
}
