using System.Collections.Generic;

namespace FourSquare.Core
{
    // Every number the AI uses to rank a move, in one place.
    [System.Serializable]
    public sealed class AiWeights
    {
        public int Kill = 40;
        public int Finish = 200;
        public int FinishPerLevel = 5;
        public int LeaveBase = 35;
        public int EnterLane = 30;
        public int NextLevelSafe = 60;

        // The AI only goes round for another level while the token is below this level.
        // Higher keeps tokens on the board longer, so matches run longer.
        public int LevelUpUntil = 7;

        // Once less than this share of the match time is left, the AI stops going round for
        // levels and brings its tokens home, so it can still finish before time runs out.
        public float StopLevellingAt = 0.5f;
        public int NextLevelThreatened = 5;
        public int SafeSquare = 9;
        public int Threatened = -20;
        public int Escape = 15;
        public int BackwardStep = -6;
        public int Jump = 3;
    }

    // Ranks the legal moves for an AI player using every level's rules.
    public sealed class AiPolicy
    {
        public readonly AiWeights Weights;

        public AiPolicy(AiWeights weights = null) => Weights = weights ?? new AiWeights();

        // Share of the match time still left, from 1 at the start to 0 at the end.
        public float TimeLeft = 1f;

        public Move Choose(GameState state, IEnumerable<Move> moves)
        {
            Move best = null;
            int bestScore = int.MinValue;
            foreach (Move move in moves)
            {
                int score = Score(state, move);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = move;
                }
            }
            return best;
        }

        public int Score(GameState state, Move move)
        {
            AiWeights w = Weights;
            TokenState from = state.Tokens[move.Token];
            int color = Board.Owner(move.Token);
            int level = state.Levels[move.Token];
            int score = w.Kill * move.Kills.Count;

            if (move.To.Zone == Zone.Finished)
                return score + w.Finish + w.FinishPerLevel * level;

            switch (move.Kind)
            {
                case MoveKind.NextLevel:
                    // Climb a level when the landing square is safe. Past its target level (and
                    // always at level 7, where "Continue" only delays finishing) the AI goes home.
                    if (level >= w.LevelUpUntil || level >= Rules.MaxLevel || TimeLeft < w.StopLevellingAt)
                        return int.MinValue + 1;
                    return score + (IsThreatened(state, color, move.To, move) ? w.NextLevelThreatened : w.NextLevelSafe);
                case MoveKind.Backward:
                    score += w.BackwardStep * move.Die;
                    break;
                case MoveKind.Sideways:
                    score += w.Jump;
                    break;
                default:
                    score += from.Zone == Zone.Base ? w.LeaveBase : move.Die;
                    break;
            }

            if (move.EntersLane)
                score += w.EnterLane;

            if (move.To.Zone == Zone.Track)
            {
                if (Board.IsSafeSquare(move.To.Square) && move.Kills.Count == 0)
                    score += w.SafeSquare;
                bool dangerAfter = IsThreatened(state, color, move.To, move);
                if (dangerAfter)
                    score += w.Threatened;
                else if (from.Zone == Zone.Track && IsThreatened(state, color, from, move))
                    score += w.Escape;
            }
            return score;
        }

        // True when an opponent token on the track could land on this square with one die:
        // from up to 6 squares behind, or from up to 6 ahead if it may move backward (level 2+).
        // Stars only count for opponents on level 4+, and start squares never do.
        public static bool IsThreatened(GameState state, int color, TokenState at, Move ignoring = null)
        {
            if (at.Zone != Zone.Track || Board.IsStartSquare(at.Square))
                return false;
            bool star = Board.IsStarSquare(at.Square);
            for (int i = 0; i < state.Tokens.Length; i++)
            {
                if (Board.Owner(i) == color || state.Tokens[i].Zone != Zone.Track)
                    continue;
                if (ignoring != null && ignoring.Kills.Contains(i))
                    continue;
                if (star && state.Levels[i] < StarKillRules.Level)
                    continue;
                int behind = Board.Wrap(at.Square - state.Tokens[i].Square);
                int ahead = Board.Wrap(state.Tokens[i].Square - at.Square);
                if ((behind >= 1 && behind <= 6) || (state.Levels[i] >= 2 && ahead >= 1 && ahead <= 6))
                    return true;
            }
            return false;
        }
    }
}
