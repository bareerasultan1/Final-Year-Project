using System.Linq;
using FourSquare.Core;
using NUnit.Framework;

namespace FourSquare.Tests
{
    public sealed class LevelUpTests
    {
        private const int Red = 0, RedA = 0, RedB = 1, GreenA = 4;

        private GameState state;
        private Rules rules;

        [SetUp]
        public void SetUp()
        {
            state = new GameState();
            rules = new Rules();
        }

        private static int RedSquare(int relative) => Board.Wrap(Board.StartSquare(Red) + relative);

        private Move Find(int token, int die, MoveKind kind) =>
            rules.LegalMoves(state, token, die).SingleOrDefault(m => m.Kind == kind);

        // Puts the token 2 squares before its lane entrance and takes it round again.
        private MoveResult GoRound(int token)
        {
            state.Tokens[token] = TokenState.OnTrack(RedSquare(48), 100);
            return rules.Apply(state, Find(token, 4, MoveKind.NextLevel));
        }

        [Test]
        public void EveryTokenStartsOnLevelOne()
        {
            for (int i = 0; i < Board.TokenCount; i++)
                Assert.AreEqual(1, state.Levels[i]);
        }

        [Test]
        public void LevelUpRaisesOnlyThatToken()
        {
            Assert.IsTrue(GoRound(RedA).LevelledUp);
            Assert.AreEqual(2, state.Levels[RedA]);
            Assert.AreEqual(1, state.Levels[RedB]);
            Assert.AreEqual(2, state.HighestLevel(Red));
        }

        [Test]
        public void TokenOnLevelOneCannotUseItsTeammatesLevel()
        {
            state.Levels[RedA] = 2;
            state.Tokens[RedB] = TokenState.OnTrack(RedSquare(20), 20);
            Assert.IsNull(Find(RedB, 3, MoveKind.Backward));
        }

        [Test]
        public void LevelsStackOneLapAtATimeUpToSeven()
        {
            for (int expected = 2; expected <= Rules.MaxLevel; expected++)
            {
                GoRound(RedA);
                Assert.AreEqual(expected, state.Levels[RedA]);
            }
        }

        [Test]
        public void AtLevelSevenTheTokenCanStillContinueRound()
        {
            state.Levels[RedA] = Rules.MaxLevel;
            MoveResult result = GoRound(RedA);
            Assert.IsFalse(result.LevelledUp);
            Assert.AreEqual(Rules.MaxLevel, state.Levels[RedA]);
            Assert.AreEqual(Zone.Track, state.Tokens[RedA].Zone);
        }

        [Test]
        public void LevelUpIsOfferedWheneverTheRollWouldEnterTheLane()
        {
            // From 5 squares before the entrance, a 6 would carry the token into its lane.
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(45), 45);
            Assert.IsNotNull(Find(RedA, 6, MoveKind.NextLevel));
            Assert.IsNull(Find(RedA, 5, MoveKind.NextLevel), "a 5 only reaches the entrance");
        }

        [Test]
        public void KilledTokenGoesBackToLevelOne()
        {
            state.Levels[GreenA] = 4;
            state.Tokens[GreenA] = TokenState.OnTrack(RedSquare(10), 30);
            state.Tokens[RedA] = TokenState.OnTrack(RedSquare(7), 7);
            rules.Apply(state, Find(RedA, 3, MoveKind.Forward));
            Assert.AreEqual(TokenState.AtBase, state.Tokens[GreenA]);
            Assert.AreEqual(1, state.Levels[GreenA]);
        }
    }
}
