namespace FourSquare.Core
{
    public enum AfterTurn { RollAgain, NextPlayer }

    // Extra rolls and the three-sixes rule for the player whose turn it is.
    public sealed class Turn
    {
        public const int SixesThatForfeit = 3;

        public int ConsecutiveSixes { get; private set; }
        public bool ExtraRoll { get; private set; }

        public void Reset()
        {
            ConsecutiveSixes = 0;
            ExtraRoll = false;
        }

        // Call once per roll. Returns false when this roll is the third in a row with a 6, which ends the turn.
        public bool BeginRoll(bool rolledSix)
        {
            ConsecutiveSixes = rolledSix ? ConsecutiveSixes + 1 : 0;
            ExtraRoll = rolledSix;
            return ConsecutiveSixes < SixesThatForfeit;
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
