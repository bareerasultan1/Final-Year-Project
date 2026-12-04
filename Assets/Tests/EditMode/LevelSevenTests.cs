using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelSevenTests
    {
        private const int Yellow = 2;
        private const int RedA = 0, YellowA = 8, YellowB = 9;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            state.Levels[RedA] = 7;
        }

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == kind);

        [Test]
        public void LevelSevenKillsInsideAnotherColorsLane()
        {
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 3, 53);
            state.Tokens[RedA] = TokenState.InLane(Yellow, 1, 30);
            CollectionAssert.AreEqual(new[] { YellowA }, Find(RedA, 2, MoveKind.Forward).Kills);
        }

        [Test]
        public void LevelSevenKillsWhenTurningIntoALane()
        {
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 1, 52);
            state.Tokens[RedA] = TokenState.OnTrack(Board.EntranceSquare(Yellow) - 2, 22);
            CollectionAssert.AreEqual(new[] { YellowA }, Find(RedA, 4, MoveKind.OtherLane).Kills);
        }

        [Test]
        public void OnlyAnExactLandingKills()
        {
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 2, 52);
            state.Tokens[RedA] = TokenState.InLane(Yellow, 1, 30);
            Assert.IsEmpty(Find(RedA, 2, MoveKind.Forward).Kills, "passing over does not kill");
        }

        [Test]
        public void LevelSixCannotKillInsideALane()
        {
            state.Levels[RedA] = 6;
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 3, 53);
            state.Tokens[RedA] = TokenState.InLane(Yellow, 1, 30);
            Assert.IsEmpty(Find(RedA, 2, MoveKind.Forward).Kills);
        }

        [Test]
        public void LaneOwnerKillsAVisitorInItsOwnLane()
        {
            state.Tokens[RedA] = TokenState.InLane(Yellow, 2, 30);
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 0, 51);

            Move move = Find(YellowA, 2, MoveKind.Forward);
            CollectionAssert.AreEqual(new[] { RedA }, move.Kills);
            rules.Apply(state, move);
            Assert.AreEqual(TokenState.AtBase, state.Tokens[RedA]);
            Assert.AreEqual(1, state.Levels[RedA], "the killed token drops to level 1");
        }

        [Test]
        public void FinishedTokensAreNeverKilled()
        {
            state.Tokens[YellowA] = TokenState.Done(Yellow, 56);
            state.Tokens[YellowB] = TokenState.Done(Yellow, 56);
            state.Tokens[RedA] = TokenState.InLane(Yellow, 3, 30);

            Move finish = Find(RedA, 2, MoveKind.Forward);
            Assert.AreEqual(Zone.Finished, finish.To.Zone);
            Assert.IsEmpty(finish.Kills);
        }
    }
}
