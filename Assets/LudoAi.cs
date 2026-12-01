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

        if (TryChooseAiMove(out int die, out int token) && SelectLegalDie(die))
            StartCoroutine(MoveToken(token));
    }

    private bool TryChooseAiMove(out int bestDie, out int bestToken)
    {
        bestDie = bestToken = -1;
        int bestScore = int.MinValue;
        for (int die = 0; die < diceCount; die++)
        {
            if ((pendingDice & (1 << die)) == 0)
                continue;

            int value = visibleFaces[die];
            for (int token = player * TokensPerPlayer; token < (player + 1) * TokensPerPlayer; token++)
            {
                if (!CanMove(token, value))
                    continue;

                int score = ScoreAiMove(token, value);
                if (score <= bestScore)
                    continue;

                bestScore = score;
                bestDie = die;
                bestToken = token;
            }
        }
        return bestToken >= 0;
    }

    private int ScoreAiMove(int token, int value)
    {
        int destination = MoveDestination(token, value);
        if (destination == Finish)
            return 200;

        int score = steps[token] == Home ? 35 : value;
        if (destination > LastTrackStep)
            return score + 18;

        Vector2Int cell = Cell(player, destination);
        if (IsSafeCell(cell))
            return score + 9;

        for (int i = 0; i < steps.Length; i++)
            if (CanCapture(i, player, cell))
                score += 75;

        return score;
    }
}
