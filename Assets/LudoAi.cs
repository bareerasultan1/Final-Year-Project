using FourSquare.Core;
using UnityEngine;

public sealed partial class LudoDice
{
    private const float AiPause = 0.65f;
    private readonly bool[] aiSeats = new bool[PlayerColors.Length];
    private float aiReadyAt = -1;
    private readonly AiPolicy aiPolicy = new();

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

    // The AI's choices are made by AiPolicy in the rules core, which knows every level's moves.
    private bool TryChooseAiMove(out int bestDie, out Move bestMove)
    {
        bestDie = -1;
        bestMove = null;
        int bestScore = int.MinValue;
        aiPolicy.TimeLeft = Mathf.Clamp01((float)((matchDeadline - Time.unscaledTimeAsDouble) / (durationMinutes * 60)));
        for (int die = 0; die < diceCount; die++)
        {
            if ((pendingDice & (1 << die)) == 0)
                continue;

            int value = visibleFaces[die];
            for (int token = player * TokensPerPlayer; token < (player + 1) * TokensPerPlayer; token++)
            {
                foreach (Move move in rules.LegalMoves(state, token, value))
                {
                    int score = aiPolicy.Score(state, move);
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
}
