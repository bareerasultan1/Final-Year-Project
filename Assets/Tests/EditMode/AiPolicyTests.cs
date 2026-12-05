using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    // Checks which move the AI picks in typical positions.
    public sealed class AiPolicyTests
    {
        private const int Yellow = 2;
        private const int RedA = 0, RedB = 1, GreenA = 4;

        private GameState state;
        private Rules rules;
        private AiPolicy ai;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            ai = new AiPolicy();
        }

        private Move Pick(int token, int die) => ai.Choose(state, rules.LegalMoves(state, token, die));

        [Test]
        public void TakesTheNextLevelWhenTheLandingIsSafe()
        {
            state.Tokens[RedA] = TokenState.OnTrack(48, 48);
            Assert.AreEqual(MoveKind.NextLevel, Pick(RedA, 4).Kind);
        }

        [Test]
        public void GoesHomeWhenTheNextLevelLandingIsThreatened()
        {
            // Going round would land 4 squares in front of a Green token.
            state.Tokens[RedA] = TokenState.OnTrack(49, 49);
            state.Tokens[GreenA] = TokenState.OnTrack(50, 30);
            Move move = Pick(RedA, 5);
            Assert.AreEqual(MoveKind.Forward, move.Kind);
            Assert.IsTrue(move.EntersLane);
        }

        [Test]
        public void StopsGoingRoundInTheSecondHalfOfTheMatch()
        {
            state.Tokens[RedA] = TokenState.OnTrack(48, 48);
            ai.TimeLeft = 0.4f;
            Move move = Pick(RedA, 4);
            Assert.AreEqual(MoveKind.Forward, move.Kind);
            Assert.IsTrue(move.EntersLane);
        }

        [Test]
        public void GoesHomeAtLevelSeven()
        {
            state.Levels[RedA] = Rules.MaxLevel;
            state.Tokens[RedA] = TokenState.OnTrack(48, 100);
            Move move = Pick(RedA, 4);
            Assert.AreEqual(MoveKind.Forward, move.Kind);
            Assert.IsTrue(move.EntersLane);
        }

        [Test]
        public void PrefersAnExactFinishOverGoingRound()
        {
            state.Tokens[RedA] = TokenState.OnTrack(50, 50);
            Assert.AreEqual(Zone.Finished, Pick(RedA, 6).To.Zone);
        }

        [Test]
        public void PrefersAKill()
        {
            state.Tokens[RedA] = TokenState.OnTrack(10, 10);
            state.Tokens[RedB] = TokenState.OnTrack(20, 20);
            state.Tokens[GreenA] = TokenState.OnTrack(23, 30);
            Assert.AreEqual(RedB, ai.Choose(state, AllMoves(3)).Token);
        }

        [Test]
        public void UsesBackwardMovesToKillAtLevelTwo()
        {
            state.Levels[RedA] = 2;
            state.Tokens[RedA] = TokenState.OnTrack(20, 20);
            state.Tokens[GreenA] = TokenState.OnTrack(17, 30);
            Assert.AreEqual(MoveKind.Backward, Pick(RedA, 3).Kind);
        }

        [Test]
        public void UsesTheSidewaysJumpToKillAtLevelThree()
        {
            state.Levels[RedA] = 3;
            state.Tokens[RedA] = TokenState.OnTrack(17, 17);
            state.Tokens[8] = TokenState.OnTrack(5, 20);
            Move move = Pick(RedA, 1);
            Assert.AreEqual(MoveKind.Sideways, move.Kind);
            Assert.AreEqual(1, move.Kills.Count);
        }

        [Test]
        public void TakesAnotherColorsLaneAtLevelFive()
        {
            state.Levels[RedA] = 5;
            state.Tokens[RedA] = TokenState.OnTrack(Board.EntranceSquare(Yellow) - 2, 22);
            Assert.AreEqual(MoveKind.OtherLane, Pick(RedA, 4).Kind);
        }

        [Test]
        public void AvoidsLandingInFrontOfAnOpponent()
        {
            // Both tokens can move 2; RedA would land 3 squares ahead of Green, RedB lands clear.
            state.Tokens[GreenA] = TokenState.OnTrack(15, 30);
            state.Tokens[RedA] = TokenState.OnTrack(16, 16);
            state.Tokens[RedB] = TokenState.OnTrack(30, 30);
            Assert.AreEqual(RedB, ai.Choose(state, AllMoves(2)).Token);
        }

        private System.Collections.Generic.List<Move> AllMoves(int die)
        {
            var moves = new System.Collections.Generic.List<Move>();
            for (int token = 0; token < Board.TokensPerPlayer; token++)
                moves.AddRange(rules.LegalMoves(state, token, die));
            return moves;
        }
    }
}
