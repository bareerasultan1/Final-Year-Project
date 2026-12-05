using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class ScoringTests
    {
        private const int Red = 0, Green = 1, Yellow = 2;
        private const int RedA = 0, GreenA = 4, GreenB = 5, YellowA = 8;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
        }

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).Single(m => m.Kind == kind);

        private int Play(int token, int die, MoveKind kind) => rules.Apply(state, Find(token, die, kind)).Points;

        [Test]
        public void NormalKillScoresTen()
        {
            state.Tokens[GreenA] = TokenState.OnTrack(10, 30);
            state.Tokens[RedA] = TokenState.OnTrack(7, 7);
            Assert.AreEqual(10, Play(RedA, 3, MoveKind.Forward));
            Assert.AreEqual(10, state.Scores[Red]);
            Assert.AreEqual(0, state.Scores[Green], "being killed costs nothing");
        }

        [Test]
        public void StarKillScoresFifteenPerToken()
        {
            state.Levels[RedA] = 4;
            state.Tokens[GreenA] = TokenState.OnTrack(8, 30);
            state.Tokens[GreenB] = TokenState.OnTrack(8, 30);
            state.Tokens[RedA] = TokenState.OnTrack(5, 5);
            Assert.AreEqual(30, Play(RedA, 3, MoveKind.Forward));
        }

        [Test]
        public void LaneKillScoresTwentyFive()
        {
            state.Levels[RedA] = 7;
            state.Tokens[YellowA] = TokenState.InLane(Yellow, 3, 53);
            state.Tokens[RedA] = TokenState.InLane(Yellow, 1, 30);
            Assert.AreEqual(25, Play(RedA, 2, MoveKind.Forward));
        }

        [TestCase(1, 20)]
        [TestCase(3, 40)]
        [TestCase(6, 70)]
        public void LevelUpScoresTenTimesTheNewLevel(int from, int points)
        {
            state.Levels[RedA] = from;
            state.Tokens[RedA] = TokenState.OnTrack(48, 100);
            Assert.AreEqual(points, Play(RedA, 4, MoveKind.NextLevel));
        }

        [Test]
        public void EachExtraLapAtLevelSevenScoresFifteen()
        {
            state.Levels[RedA] = 7;
            state.Tokens[RedA] = TokenState.OnTrack(48, 100);
            MoveResult result = rules.Apply(state, Find(RedA, 4, MoveKind.NextLevel));
            Assert.IsTrue(result.ExtraLap);
            Assert.AreEqual(15, result.Points);
        }

        [TestCase(1, 10)]
        [TestCase(2, 15)]
        [TestCase(3, 25)]
        [TestCase(4, 35)]
        [TestCase(5, 50)]
        [TestCase(6, 65)]
        [TestCase(7, 85)]
        public void FinishScoresByTheTokensLevel(int level, int points)
        {
            state.Levels[RedA] = level;
            state.Tokens[RedA] = TokenState.InLane(Red, 4, 55);
            Assert.AreEqual(points, Play(RedA, 1, MoveKind.Forward));
        }

        [Test]
        public void FirstPlayerWithAllFourHomeGetsAHundred()
        {
            for (int i = 1; i < 4; i++)
                state.Tokens[i] = TokenState.Done(Red, 56);
            state.Tokens[RedA] = TokenState.InLane(Red, 4, 55);
            Assert.AreEqual(10 + 100, Play(RedA, 1, MoveKind.Forward));
        }

        [Test]
        public void SecondPlayerHomeGetsNoBonus()
        {
            state.FinishOrder.Add(Green);
            for (int i = 1; i < 4; i++)
                state.Tokens[i] = TokenState.Done(Red, 56);
            state.Tokens[RedA] = TokenState.InLane(Red, 4, 55);
            Assert.AreEqual(10, Play(RedA, 1, MoveKind.Forward));
        }

        [Test]
        public void PointsComeFromTheScoreTable()
        {
            rules = new Rules(new ScoreTable { Kill = 7 });
            state.Tokens[GreenA] = TokenState.OnTrack(10, 30);
            state.Tokens[RedA] = TokenState.OnTrack(7, 7);
            Assert.AreEqual(7, Play(RedA, 3, MoveKind.Forward));
        }
    }
}
