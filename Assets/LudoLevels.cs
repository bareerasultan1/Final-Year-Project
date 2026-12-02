using UnityEngine;

// Level 2: instead of entering the colored path, a player may send the token round the board
// again. From then on that player's tokens may also move backwards, but only to capture.
public sealed partial class LudoDice
{
    private enum MoveKind { Forward, NextLevel, Backward }

    private const int MaxLevel = 2;

    private readonly int[] levels = new int[4];
    private int decidingToken = -1;

    private void ResetLevels()
    {
        for (int i = 0; i < levels.Length; i++)
            levels[i] = 1;
    }

    private static bool OnTrack(int step) => step == LoopSquare || (step >= 0 && step <= LastTrackStep);

    // Where a token is after `hop` squares of a move that began at `origin`.
    private int StepAlong(int origin, int hop, MoveKind kind)
    {
        if (origin == Home)
            return 0;
        int from = origin == LoopSquare ? TrackLength - 1 : origin;
        if (kind == MoveKind.Backward)
            return from - hop;
        if (origin != LoopSquare && kind != MoveKind.NextLevel)
            return origin + hop;

        int raw = from + hop;
        if (raw >= TrackLength)
            return raw - TrackLength;
        return raw == TrackLength - 1 ? LoopSquare : raw;
    }

    // True when this move would take the token off the shared track into its colored path.
    private bool EntersHomeColumn(int token, int value) =>
        steps[token] >= 0 && steps[token] <= LastTrackStep && steps[token] + value > LastTrackStep;

    private bool CanCaptureBackward(int token, int value)
    {
        if (levels[player] < MaxLevel || !OnTrack(steps[token]))
            return false;

        // A token may not go back past its own start, which would be a shortcut to home.
        int from = steps[token] == LoopSquare ? TrackLength - 1 : steps[token];
        if (from - value < 0)
            return false;

        Vector2Int cell = Cell(player, from - value);
        if (IsSafeCell(cell))
            return false;

        for (int i = 0; i < steps.Length; i++)
            if (CanCapture(i, player, cell))
                return true;
        return false;
    }

    // Human moves come through here. AI makes the same choices in LudoAi.cs.
    private void RequestMove(int token)
    {
        if (EntersHomeColumn(token, MoveValue) || CanCaptureBackward(token, MoveValue))
        {
            pickingForToken = -1;
            decidingToken = token;
            PlayCue(Cue.Select);
            return;
        }
        StartCoroutine(MoveToken(token));
    }

    private int DecisionOptions(MoveKind[] kinds, string[] labels)
    {
        bool entering = EntersHomeColumn(decidingToken, MoveValue);
        int count = 0;
        kinds[count] = MoveKind.Forward;
        labels[count++] = entering ? "Go Home" : "Move Forward";
        if (entering)
        {
            kinds[count] = MoveKind.NextLevel;
            labels[count++] = levels[player] < MaxLevel ? "Start Level 2" : "Go Round Again";
        }
        if (CanCaptureBackward(decidingToken, MoveValue))
        {
            kinds[count] = MoveKind.Backward;
            labels[count++] = "Move Back & Capture";
        }
        return count;
    }

    // Grows the prompt on high-resolution phone screens.
    private static float DecisionScale => Mathf.Max(1, Mathf.Min(Screen.width / 360f, Screen.height / 640f));

    private static Rect DecisionPanel(int count)
    {
        float width = Mathf.Min(320 * DecisionScale, Screen.width - 24);
        float height = (52 + count * 52) * DecisionScale;
        return new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
    }

    private static Rect DecisionButton(Rect panel, int index) =>
        new(panel.x + 12 * DecisionScale, panel.y + (48 + index * 52) * DecisionScale,
            panel.width - 24 * DecisionScale, 44 * DecisionScale);

    private void HandleDecision(Vector2 pointer)
    {
        var kinds = new MoveKind[3];
        var labels = new string[3];
        int count = DecisionOptions(kinds, labels);
        Rect panel = DecisionPanel(count);
        if (!panel.Contains(pointer))
        {
            // Tapping outside closes the prompt so another token can be picked.
            decidingToken = -1;
            return;
        }

        for (int i = 0; i < count; i++)
        {
            if (!DecisionButton(panel, i).Contains(pointer))
                continue;

            int token = decidingToken;
            decidingToken = -1;
            if (kinds[i] == MoveKind.NextLevel)
                levels[player] = MaxLevel;
            StartCoroutine(MoveToken(token, kinds[i]));
            return;
        }
    }

    private void DrawDecision()
    {
        if (decidingToken < 0)
            return;

        var kinds = new MoveKind[3];
        var labels = new string[3];
        int count = DecisionOptions(kinds, labels);
        Rect panel = DecisionPanel(count);
        Panel(panel, MenuBackground, 14);
        DrawText(new Rect(panel.x, panel.y + 6 * DecisionScale, panel.width, 36 * DecisionScale),
            $"{PlayerColors[player]}: move {MoveValue}", Mathf.RoundToInt(22 * DecisionScale), Cream);
        for (int i = 0; i < count; i++)
        {
            Rect button = DecisionButton(panel, i);
            Panel(button, i == 0 ? Cream : new Color(0.20f, 0.29f, 0.48f), 13);
            DrawText(button, labels[i], Mathf.RoundToInt(21 * DecisionScale), i == 0 ? MenuBackground : Color.white);
        }
    }
}
