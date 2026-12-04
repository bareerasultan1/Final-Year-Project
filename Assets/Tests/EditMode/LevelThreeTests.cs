using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelThreeTests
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
            state.Levels[RedA] = 3;
        }

        private Move Jump(int token, int die = 1) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == MoveKind.Sideways);

        [Test]
        public void JumpGoesStraightAcrossTheArm()
        {
            // Red's arm: (5,6) on the top row and (5,8) on the bottom row.
            Assert.AreEqual(new BoardCell(5, 6), Board.TrackCell(4));
            Assert.AreEqual(new BoardCell(5, 8), Board.TrackCell(44));
            state.Tokens[RedA] = TokenState.OnTrack(4, 4);
            Assert.AreEqual(44, Jump(RedA).To.Square);
        }

        [Test]
        public void JumpWorksOnAnotherColorsArmInBothDirections()
        {
            // Green's arm: (8,5) on its outgoing row and (6,5) on its incoming row.
            int outgoing = Board.StartSquare(Green) + 4;
            int incoming = 5;
            Assert.AreEqual(new BoardCell(8, 5), Board.TrackCell(outgoing));
            Assert.AreEqual(new BoardCell(6, 5), Board.TrackCell(incoming));

            state.Tokens[RedA] = TokenState.OnTrack(incoming, 5);
            Assert.AreEqual(outgoing, Jump(RedA).To.Square);
            state.Tokens[RedA] = TokenState.OnTrack(outgoing, 17);
            Assert.AreEqual(incoming, Jump(RedA).To.Square);
        }

        [Test]
        public void JumpNeedsExactlyOne()
        {
            state.Tokens[RedA] = TokenState.OnTrack(4, 4);
            Assert.IsNull(Jump(RedA, 2));
        }

        [Test]
        public void LevelTwoCannotJump()
        {
            state.Levels[RedA] = 2;
            state.Tokens[RedA] = TokenState.OnTrack(4, 4);
            Assert.IsNull(Jump(RedA));
        }

        [Test]
        public void NoJumpFromTheOutermostRow()
        {
            // Green's outermost row: (6,0), (7,0), (8,0).
            for (int square = 10; square <= 12; square++)
            {
                state.Tokens[RedA] = TokenState.OnTrack(square, square);
                Assert.IsNull(Jump(RedA), $"square {square}");
            }
        }

        [Test]
        public void JumpMayCrossOverABlockadeAndKills()
        {
            // A blockade on the track between the two squares does not stop the jump.
            int outgoing = Board.StartSquare(Green) + 4;
            state.Tokens[GreenA] = TokenState.OnTrack(6, 30);
            state.Tokens[GreenB] = TokenState.OnTrack(6, 30);
            state.Tokens[RedA] = TokenState.OnTrack(outgoing, 17);
            state.Tokens[8] = TokenState.OnTrack(5, 20);

            // The landing square, Green's incoming row at (6,5), holds a lone Yellow token.
            Move jump = Jump(RedA);
            Assert.AreEqual(5, jump.To.Square);
            CollectionAssert.AreEqual(new[] { 8 }, jump.Kills);
        }

        [Test]
        public void CannotLandOnABlockade()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(44, 30);
            state.Tokens[GreenB] = TokenState.OnTrack(44, 30);
            state.Tokens[RedA] = TokenState.OnTrack(4, 4);
            Assert.IsNull(Jump(RedA));
        }

        [Test]
        public void SkippedSquaresDoNotCountTowardTheLap()
        {
            state.Tokens[RedA] = TokenState.OnTrack(4, 4);
            Assert.AreEqual(5, Jump(RedA).To.Travelled);
        }

        [Test]
        public void JumpPastOwnLaneEntranceNeedsACompletedLap()
        {
            // From Red's incoming row the jump skips Red's own lane entrance.
            state.Tokens[RedA] = TokenState.OnTrack(46, 30);
            Assert.IsNull(Jump(RedA), "lap not complete");

            state.Tokens[RedA] = TokenState.OnTrack(46, 60);
            Assert.AreEqual(2, Jump(RedA).To.Square);
        }

        [Test]
        public void ShortcutTowardOwnLaneStillNeedsTheFullLap()
        {
            // Jumping from just after the start to the row before the lane: the lane stays shut
            // because the skipped squares did not count.
            state.Tokens[RedA] = TokenState.OnTrack(1, 1);
            Move jump = Jump(RedA);
            Assert.AreEqual(47, jump.To.Square);
            rules.Apply(state, jump);

            Move forward = rules.LegalMoves(state, RedA, 5).Single(m => m.Kind == MoveKind.Forward);
            Assert.IsFalse(forward.EntersLane);
        }
    }
}
