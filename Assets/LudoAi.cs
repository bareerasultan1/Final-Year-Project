using FourSquare.Core;
using UnityEngine;

public sealed partial class LudoDice
{
    private const float AiPause = 0.65f;
    private readonly bool[] aiSeats = new bool[PlayerColors.Length];
    private float aiReadyAt = -1;

    private void UpdateAiTurn()
    {
        if (phase != MatchPhase.Roll && phase != MatchPhase.Choose)
            return;

        if (aiReadyAt < 0)
            aiReadyAt = Time.unscaledTime + AiPause;
        if (Time.unscaledTime < aiReadyAt)
            return;

        aiReadyAt = -1;
        if (phase == MatchPhase.Roll)
        {
            StartRoll();
            return;
        }

        if (TryChooseAiMove(out int die, out Move move) && SelectLegalDie(die))
            StartCoroutine(MoveToken(move));
    }

    private bool TryChooseAiMove(out int bestDie, out Move bestMove)
    {
        bestDie = -1;
        bestMove = null;
        int bestScore = int.MinValue;
        for (int die = 0; die < diceCount; die++)
        {
            if ((pendingDice & (1 << die)) == 0)
                continue;

            int value = visibleFaces[die];
            for (int token = player * TokensPerPlayer; token < (player + 1) * TokensPerPlayer; token++)
            {
                foreach (Move move in rules.LegalMoves(state, token, value))
                {
                    int score = ScoreAiMove(move);
                    if (score <= bestScore)
                        continue;

                    bestScore = score;
                    bestDie = die;
                    bestMove = move;
                }
            }
        }
        return bestMove != null;
    }

    // AI takes each token round once to reach level 2, then brings it home. An exact finish is kept.
    private int ScoreAiMove(Move move)
    {
        if (move.Kind == MoveKind.Backward)
            return 75 * move.Kills.Count;
        if (move.To.Zone == Zone.Finished)
            return 200;

        bool wantsNextLevel = state.Levels[move.Token] < 2;
        int score = state.Tokens[move.Token].Zone == Zone.Base ? 35 : move.Die;
        if (move.Kind == MoveKind.NextLevel)
            return wantsNextLevel ? score + 18 : int.MinValue + 1;
        if (move.To.Zone == Zone.Lane)
            return wantsNextLevel ? score + 17 : score + 18;
        if (move.Kills.Count > 0)
            return score + 75 * move.Kills.Count;
        return Board.IsSafeSquare(move.To.Square) ? score + 9 : score;
    }
}
