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

        if (!TryChooseAiMove(out int die, out int token, out MoveKind kind) || !SelectLegalDie(die))
            return;

        // SelectLegalDie picks the die; the level changes only once the move is really made.
        if (kind == MoveKind.NextLevel)
            levels[player] = MaxLevel;
        StartCoroutine(MoveToken(token, kind));
    }

    private bool TryChooseAiMove(out int bestDie, out int bestToken, out MoveKind bestKind)
    {
        bestDie = bestToken = -1;
        bestKind = MoveKind.Forward;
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

                MoveKind kind = AiForwardKind(token, value);
                int score = ScoreAiMove(token, value);
                if (CanCaptureBackward(token, value))
                {
                    int backward = ScoreAiBackwardCapture(token, value);
                    if (backward > score)
                    {
                        score = backward;
                        kind = MoveKind.Backward;
                    }
                }
                if (score <= bestScore)
                    continue;

                bestScore = score;
                bestDie = die;
                bestToken = token;
                bestKind = kind;
            }
        }
        return bestToken >= 0;
    }

    // AI goes round once to reach level 2, then brings its tokens home. An exact finish is kept.
    private MoveKind AiForwardKind(int token, int value) =>
        levels[player] < MaxLevel && EntersHomeColumn(token, value) && MoveDestination(token, value) != Finish
            ? MoveKind.NextLevel
            : MoveKind.Forward;

    private int ScoreAiBackwardCapture(int token, int value)
    {
        int from = steps[token] == LoopSquare ? TrackLength - 1 : steps[token];
        Vector2Int cell = Cell(player, from - value);
        int score = 0;
        for (int i = 0; i < steps.Length; i++)
            if (CanCapture(i, player, cell))
                score += 75;
        return score;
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
