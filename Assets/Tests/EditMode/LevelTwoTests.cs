using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelTwoTests
    {
        private const int Red = 0, Green = 1;
        private const int RedA = 0, GreenA = 4, GreenB = 5;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            state.Levels[RedA] = 2;
        }

        private static int RedSquare(int relative) => Board.Wrap(Board.StartSquare(Red) + relative);

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == kind);

        [Test]
        public void GoingRoundAgainRaisesTheTokenToLevelTwo()
        {
            state.Levels[RedA] = 1;
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(48), 48);

            Move round = Find(RedA, 4, MoveKind.NextLevel);
            Assert.AreEqual(TokenState.OnTrack(RedSquare(52), 52), round.To);

            rules.Apply(state, round);
            Assert.AreEqual(2, state.Levels[RedA]);
        }

        [Test]
        public void LevelTwoMayMoveBackwardWithoutKilling()
        {
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(20), 20);
            Move back = Find(RedA, 3, MoveKind.Backward);
            Assert.AreEqual(TokenState.OnTrack(RedSquare(17), 23), back.To, "backward squares add to the count");
            Assert.IsEmpty(back.Kills);
        }

        [Test]
        public void LevelOneMayNotMoveBackward()
        {
            state.Levels[RedA] = 1;
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(20), 20);
            Assert.IsNull(Find(RedA, 3, MoveKind.Backward));
        }

        [Test]
        public void MovingBackOntoAnOpponentKillsIt()
        {
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(20), 20);
            state.Tokens[GreenA] = TokenState.OnTrack(RedSquare(17), 30);
            CollectionAssert.AreEqual(new[] { GreenA }, Find(RedA, 3, MoveKind.Backward).Kills);
        }

        [Test]
        public void NoBackwardKillOnASafeSquare()
        {
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(11), 11);
            state.Tokens[GreenA] = TokenState.OnTrack(RedSquare(8), 30);
            Assert.IsEmpty(Find(RedA, 3, MoveKind.Backward).Kills);
        }

        [Test]
        public void MayNotGoBackPastOwnStartButMayStopOnIt()
        {
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(3), 3);
            Assert.IsNotNull(Find(RedA, 3, MoveKind.Backward));
            Assert.IsNull(Find(RedA, 4, MoveKind.Backward));
        }

        [Test]
        public void NoBackwardMoveInsideALane()
        {
            state.Tokens[RedA] = TokenState.InLane(Red, 2, 53);
            Assert.IsNull(Find(RedA, 1, MoveKind.Backward));
        }

        [Test]
        public void BackwardMayLandOnABlockadeButNotPassIt()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(RedSquare(17), 30);
            state.Tokens[GreenB] = TokenState.OnTrack(RedSquare(17), 30);
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(20), 20);

            Assert.IsNull(Find(RedA, 4, MoveKind.Backward), "may not pass it");
            Move onto = Find(RedA, 3, MoveKind.Backward);
            Assert.IsNotNull(onto, "may land on it with the exact number");
            Assert.IsEmpty(onto.Kills, "the blockade just shares the square");

            rules.Apply(state, onto);
            Assert.IsTrue(state.IsBlockade(RedSquare(17), Green));
        }

        [Test]
        public void AfterMovingBackOverTheEntranceTheLaneStaysClosedThisPass()
        {
            // The square just behind the start, reached by going round again.
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(51), 51);
            Move back = Find(RedA, 3, MoveKind.Backward);
            Assert.IsTrue(back.To.LaneClosed);
            rules.Apply(state, back);

            // Forward again past the entrance: no lane and no level-up prompt, it carries on round.
            var moves = rules.LegalMoves(state, RedA, 5);
            Move forward = moves.Single(m => m.Kind == MoveKind.Forward);
            Assert.IsFalse(forward.EntersLane);
            Assert.AreEqual(RedSquare(1), forward.To.Square);
            Assert.IsFalse(forward.To.LaneClosed, "going past the entrance opens the lane for next time");
            Assert.IsFalse(moves.Any(m => m.Kind == MoveKind.NextLevel));
        }

        [Test]
        public void LaneNeedsAFullLapOfTravel()
        {
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(49), 40);
            Move forward = Find(RedA, 3, MoveKind.Forward);
            Assert.IsFalse(forward.EntersLane);
            Assert.AreEqual(Zone.Track, forward.To.Zone);

            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(49), 49);
            Assert.IsTrue(Find(RedA, 3, MoveKind.Forward).EntersLane);
        }
    }
}
