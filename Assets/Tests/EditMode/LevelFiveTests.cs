using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelFiveTests
    {
        private const int Green = 1, Yellow = 2;
        private const int RedA = 0, GreenA = 4, GreenB = 5;

        private GameState state;
        private Rules rules;
        private int yellowEntrance;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
            state.Levels[RedA] = 5;
            yellowEntrance = Board.EntranceSquare(Yellow);
        }

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == kind);

        [Test]
        public void RedMayTurnIntoYellowsLaneHalfwayRound()
        {
            Assert.AreEqual(24, yellowEntrance);
            state.Tokens[RedA] = TokenState.OnTrack(yellowEntrance - 2, 22);

            Move enter = Find(RedA, 4, MoveKind.OtherLane);
            Assert.IsNotNull(enter, "no full lap is needed");
            Assert.AreEqual(TokenState.InLane(Yellow, 1, 26), enter.To);
            Assert.AreEqual(Board.LaneCell(Yellow, 1), enter.To.Cell);
        }

        [Test]
        public void KeepGoingStaysOnTheTrackWithoutALevelUp()
        {
            state.Tokens[RedA] = TokenState.OnTrack(yellowEntrance - 2, 22);
            Move keepGoing = Find(RedA, 4, MoveKind.Forward);
            Assert.AreEqual(Zone.Track, keepGoing.To.Zone);
            Assert.IsNull(Find(RedA, 4, MoveKind.NextLevel));

            MoveResult result = rules.Apply(state, keepGoing);
            Assert.IsFalse(result.LevelledUp);
            Assert.AreEqual(5, state.Levels[RedA]);
        }

        [Test]
        public void LaneIsOfferedOnlyWhenTheRollCarriesIntoIt()
        {
            state.Tokens[RedA] = TokenState.OnTrack(yellowEntrance - 2, 22);
            Assert.IsNull(Find(RedA, 2, MoveKind.OtherLane), "a 2 only reaches the entrance");
        }

        [Test]
        public void LevelFourCannotUseTheOppositeLane()
        {
            state.Levels[RedA] = 4;
            state.Tokens[RedA] = TokenState.OnTrack(yellowEntrance - 2, 22);
            Assert.IsNull(Find(RedA, 4, MoveKind.OtherLane));
        }

        [Test]
        public void OnlyTheDiagonallyOppositeLaneAtLevelFive()
        {
            int greenEntrance = Board.EntranceSquare(Green);
            state.Tokens[RedA] = TokenState.OnTrack(greenEntrance - 2, 9);
            Assert.IsNull(Find(RedA, 4, MoveKind.OtherLane));
        }

        [Test]
        public void TokenFinishesThroughTheOtherLaneWithTheExactRoll()
        {
            state.Tokens[RedA] = TokenState.InLane(Yellow, 3, 30);
            Assert.IsFalse(rules.CanMove(state, RedA, 3));

            Move finish = Find(RedA, 2, MoveKind.Forward);
            Assert.AreEqual(Zone.Finished, finish.To.Zone);
            Assert.AreEqual(Board.FinishCell(Yellow), finish.To.Cell);
            Assert.IsTrue(rules.Apply(state, finish).Finished);
        }

        [Test]
        public void ABlockadeBeforeTheEntranceStillBlocks()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(yellowEntrance - 1, 30);
            state.Tokens[GreenB] = TokenState.OnTrack(yellowEntrance - 1, 30);
            state.Tokens[RedA] = TokenState.OnTrack(yellowEntrance - 2, 22);
            Assert.IsNull(Find(RedA, 4, MoveKind.OtherLane));
        }
    }
}
