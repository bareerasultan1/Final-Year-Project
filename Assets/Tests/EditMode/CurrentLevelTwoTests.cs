using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    // The level 2 behaviour that is already in the game. Step 2 changes it to match the spec.
    public sealed class CurrentLevelTwoTests
    {
        private const int Red = 0, RedA = 0, GreenA = 4;

        [Test]
        public void GoingRoundAgainRaisesThePlayerToLevelTwo()
        {
            var state = new GameState();
            var rules = new Rules();
            state.Tokens[RedA] = TokenState.OnTrack(Board.StartSquare(Red) + 48, 48);

            Move round = rules.LegalMoves(state, RedA, 4).Single(m => m.Kind == MoveKind.NextLevel);
            Assert.AreEqual(TokenState.OnTrack(Board.StartSquare(Red) + 52, 52), round.To);

            rules.Apply(state, round);
            Assert.AreEqual(2, state.Levels[Red]);

            // The token is back on its start square and carries on round the board.
            Move next = rules.LegalMoves(state, RedA, 3).Single(m => m.Kind == MoveKind.Forward);
            Assert.AreEqual(TokenState.OnTrack(Board.StartSquare(Red) + 3, 55), next.To);
        }

        [Test]
        public void LevelTwoMovesBackOnlyToKill()
        {
            var state = new GameState();
            var rules = new Rules();
            state.Levels[Red] = 2;
            state.Tokens[RedA] = TokenState.OnTrack(10, 10);
            Assert.IsFalse(rules.LegalMoves(state, RedA, 3).Any(m => m.Kind == MoveKind.Backward));

            state.Tokens[GreenA] = TokenState.OnTrack(7, 30);
            Move back = rules.LegalMoves(state, RedA, 3).Single(m => m.Kind == MoveKind.Backward);
            CollectionAssert.AreEqual(new[] { GreenA }, back.Kills);

            state.Tokens[RedA] = TokenState.OnTrack(2, 2);
            Assert.IsFalse(rules.LegalMoves(state, RedA, 3).Any(m => m.Kind == MoveKind.Backward),
                "may not go back past its own start");
        }
    }
}
