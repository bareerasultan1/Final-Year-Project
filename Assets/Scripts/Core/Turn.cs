namespace FourSquare.Core
{
    public enum AfterTurn { RollAgain, NextPlayer }

    // Extra rolls and the three-sixes rule for the player whose turn it is.
    public sealed class Turn
    {
        public const int SixesThatForfeit = 3;

        public int ConsecutiveSixes { get; private set; }
        public bool ExtraRoll { get; private set; }

        // How many 6s the previous roll of this turn showed.
        private int previousSixes;

        public void Reset()
        {
            ConsecutiveSixes = 0;
            previousSixes = 0;
            ExtraRoll = false;
        }

        // One die: call once per roll. Returns false when this is the third 6 in a row, which ends the turn.
        public bool BeginRoll(bool rolledSix) => BeginRoll(rolledSix ? 1 : 0, 1);

        // Call once per roll with how many dice show a 6. Returns false when the roll is cancelled,
        // which ends the turn:
        // - one die: the third 6 in a row;
        // - two dice: this roll and the previous one together show three or more 6s, such as
        //   (6,6) then (6,N), or (6,N) then (6,6). A run of (6,N) rolls is never cancelled.
        public bool BeginRoll(int sixes, int diceCount)
        {
            ConsecutiveSixes = sixes > 0 ? ConsecutiveSixes + 1 : 0;
            ExtraRoll = sixes > 0;
            bool cancelled = diceCount == 1
                ? ConsecutiveSixes >= SixesThatForfeit
                : previousSixes + sixes >= SixesThatForfeit;
            previousSixes = sixes;
            return !cancelled;
        }

        public void Record(MoveResult result)
        {
            if (result.EarnsExtraRoll)
                ExtraRoll = true;
        }

        // Once every die of the roll is used or cannot be used.
        public AfterTurn Finish(bool playerFinished) =>
            ExtraRoll && !playerFinished ? AfterTurn.RollAgain : AfterTurn.NextPlayer;
    }
}
