using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class ClassicRulesTests
    {
        private const int Red = 0, Green = 1, Yellow = 2;
        private const int RedA = 0, RedB = 1;
        private const int GreenA = 4, GreenB = 5, GreenC = 6;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
        }

        // Puts a token on the track, `relative` squares after its own start.
        private void PlaceOnTrack(int token, int relative) =>
            state.Tokens[token] = TokenState.OnTrack(Board.StartSquare(Board.Owner(token)) + relative, relative);

        private void PlaceAt(int token, int square) => state.Tokens[token] = TokenState.OnTrack(square, 10);

        private static int RedSquare(int relative) => Board.Wrap(Board.StartSquare(Red) + relative);

        private Move Forward(int token, int die) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == MoveKind.Forward);

        [Test]
        public void BoardMatchesTheBoardPicture()
        {
            Assert.AreEqual(new BoardCell(1, 6), Board.TrackCell(Board.StartSquare(Red)));
            Assert.AreEqual(new BoardCell(8, 1), Board.TrackCell(Board.StartSquare(Green)));
            Assert.AreEqual(new BoardCell(0, 7), Board.TrackCell(Board.EntranceSquare(Red)));
            Assert.AreEqual(new BoardCell(1, 7), Board.LaneCell(Red, 0));
            Assert.AreEqual(new BoardCell(6, 7), Board.FinishCell(Red));
            Assert.IsTrue(Board.IsStarSquare(8));
            Assert.AreEqual(new BoardCell(6, 2), Board.TrackCell(8));
            Assert.AreEqual(8, Enumerable.Range(0, Board.TrackLength).Count(Board.IsSafeSquare));
        }

        [Test]
        public void OnlyASixReleasesAToken()
        {
            for (int die = 1; die <= 5; die++)
                Assert.IsFalse(rules.CanMove(state, RedA, die), $"die {die}");

            Move move = Forward(RedA, 6);
            Assert.AreEqual(TokenState.OnTrack(Board.StartSquare(Red), 0), move.To);
        }

        [Test]
        public void TokenMovesForwardAndCountsSquares()
        {
            PlaceOnTrack(RedA, 3);
            Move move = Forward(RedA, 4);
            Assert.AreEqual(TokenState.OnTrack(RedSquare(7), 7), move.To);
            Assert.AreEqual(4, move.Path.Count);
        }

        [Test]
        public void TokenTurnsIntoItsLaneAtTheEntrance()
        {
            PlaceOnTrack(RedA, 48);
            Move move = Forward(RedA, 4);
            Assert.IsTrue(move.EntersLane);
            Assert.AreEqual(TokenState.InLane(Red, 1, 52), move.To);
        }

        [Test]
        public void FinishingNeedsTheExactRoll()
        {
            state.Tokens[RedA] = TokenState.InLane(Red, 3, 54);
            Assert.AreEqual(Zone.Finished, Forward(RedA, 2).To.Zone);
            Assert.IsFalse(rules.CanMove(state, RedA, 3));
        }

        [Test]
        public void FinishedTokenCannotMove()
        {
            state.Tokens[RedA] = TokenState.Done(Red, 56);
            for (int die = 1; die <= 6; die++)
                Assert.IsFalse(rules.CanMove(state, RedA, die));
        }

        [Test]
        public void LandingOnAnOpponentKillsIt()
        {
            PlaceOnTrack(RedA, 2);
            PlaceAt(GreenA, RedSquare(5));
            Move move = Forward(RedA, 3);
            CollectionAssert.AreEqual(new[] { GreenA }, move.Kills);

            MoveResult result = rules.Apply(state, move);
            Assert.AreEqual(1, result.Kills);
            Assert.AreEqual(TokenState.AtBase, state.Tokens[GreenA]);
            Assert.IsTrue(result.EarnsExtraRoll);
        }

        [Test]
        public void NoKillOnStarOrStartSquares()
        {
            int star = RedSquare(8);
            Assert.IsTrue(Board.IsStarSquare(star));
            PlaceOnTrack(RedA, 5);
            PlaceAt(GreenA, star);
            Assert.IsEmpty(Forward(RedA, 3).Kills);

            int greenStart = Board.StartSquare(Green);
            PlaceAt(GreenB, greenStart);
            PlaceOnTrack(RedB, Board.Relative(Red, greenStart) - 2);
            Assert.IsEmpty(Forward(RedB, 2).Kills);
        }

        [Test]
        public void ReachingHomeEarnsAnExtraRoll()
        {
            state.Tokens[RedA] = TokenState.InLane(Red, 4, 55);
            MoveResult result = rules.Apply(state, Forward(RedA, 1));
            Assert.IsTrue(result.Finished);
            Assert.IsTrue(result.EarnsExtraRoll);
        }

        [Test]
        public void OpponentsCannotLandOnOrPassABlockade()
        {
            PlaceAt(GreenA, RedSquare(10));
            PlaceAt(GreenB, RedSquare(10));
            PlaceOnTrack(RedA, 7);

            Assert.IsNotNull(Forward(RedA, 2), "may stop in front of it");
            Assert.IsFalse(rules.CanMove(state, RedA, 3), "may not land on it");
            Assert.IsFalse(rules.CanMove(state, RedA, 5), "may not pass it");
        }

        [Test]
        public void OwnBlockadeDoesNotBlockItsOwner()
        {
            PlaceAt(RedA, RedSquare(10));
            PlaceAt(RedB, RedSquare(10));
            state.Tokens[2] = TokenState.OnTrack(RedSquare(8), 8);
            Assert.IsNotNull(Forward(2, 4));
        }

        [Test]
        public void ThreeTokensAreNotABlockade()
        {
            int square = RedSquare(10);
            PlaceAt(GreenA, square);
            PlaceAt(GreenB, square);
            PlaceAt(GreenC, square);
            PlaceOnTrack(RedA, 7);
            Assert.IsFalse(state.IsBlockade(square, Green));
            Assert.IsNotNull(Forward(RedA, 5));
            Assert.AreEqual(3, Forward(RedA, 3).Kills.Count);
        }

        [Test]
        public void NoBlockadeOnStarOrStartSquares()
        {
            int star = RedSquare(8);
            PlaceAt(GreenA, star);
            PlaceAt(GreenB, star);
            Assert.IsFalse(state.IsBlockade(star, Green));
            PlaceOnTrack(RedA, 6);
            Assert.IsNotNull(Forward(RedA, 4), "may pass two tokens on a star");

            int redStart = Board.StartSquare(Red);
            state.Tokens[8] = TokenState.OnTrack(redStart, 40);
            state.Tokens[9] = TokenState.OnTrack(redStart, 40);
            Assert.IsFalse(state.IsBlockade(redStart, Yellow));
            Assert.IsNotNull(Forward(RedB, 6), "may leave base onto two opponents on the start square");
        }

        [Test]
        public void LevelOnePlayerCannotMoveBackward()
        {
            PlaceOnTrack(RedA, 10);
            PlaceAt(GreenA, RedSquare(7));
            Assert.IsTrue(rules.LegalMoves(state, RedA, 3).All(m => m.Kind != MoveKind.Backward));
        }

        [Test]
        public void SixGivesAnotherRoll()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(true));
            Assert.AreEqual(AfterTurn.RollAgain, turn.Finish(false));
            Assert.IsTrue(turn.BeginRoll(false));
            Assert.AreEqual(AfterTurn.NextPlayer, turn.Finish(false));
        }

        [Test]
        public void ThirdSixInARowEndsTheTurn()
        {
            var turn = new Turn();
            Assert.IsTrue(turn.BeginRoll(true));
            Assert.IsTrue(turn.BeginRoll(true));
            Assert.IsFalse(turn.BeginRoll(true));
        }

        [Test]
        public void KillWithTheFirstDieGivesARollAfterTheSecondDie()
        {
            var turn = new Turn();
            turn.BeginRoll(false);
            turn.Record(new MoveResult { Kills = 1 });
            turn.Record(new MoveResult());
            Assert.AreEqual(AfterTurn.RollAgain, turn.Finish(false));
        }

        [Test]
        public void PlayerWhoHasFinishedDoesNotRollAgain()
        {
            var turn = new Turn();
            turn.BeginRoll(true);
            turn.Record(new MoveResult { Finished = true });
            Assert.AreEqual(AfterTurn.NextPlayer, turn.Finish(true));
        }

        [Test]
        public void FinishedPlayersAreSkippedAndTheGameEndsWithOneLeft()
        {
            state.Reset(Red, Green, Yellow);
            for (int i = 0; i < Board.TokensPerPlayer - 1; i++)
                state.Tokens[i] = TokenState.Done(Red, 56);
            state.Tokens[3] = TokenState.InLane(Red, 4, 55);

            MoveResult result = rules.Apply(state, Forward(3, 1));
            Assert.IsTrue(result.PlayerFinished);
            CollectionAssert.AreEqual(new[] { Red }, state.FinishOrder);
            Assert.AreEqual(2, state.PlayersStillPlaying);
            Assert.AreEqual(Green, state.NextPlayer(Yellow));

            for (int i = 4; i < 8; i++)
                state.Tokens[i] = TokenState.Done(Green, 56);
            Assert.AreEqual(1, state.PlayersStillPlaying);
        }
    }
}
