using System.Collections.Generic;
using FourSquare.Core;
using UnityEngine;

// When a token has more than one legal move for the chosen die (enter the lane or go round again,
// move back, or jump across), the player picks one here.
public sealed partial class LudoDice
{
    private int decidingToken = -1;
    private List<Move> decidingMoves = new();

    // Human moves come through here. AI makes the same choices in LudoAi.cs.
    private void RequestMove(int token)
    {
        List<Move> moves = rules.LegalMoves(state, token, MoveValue);
        if (moves.Count == 0)
            return;
        if (moves.Count == 1)
        {
            StartCoroutine(MoveToken(moves[0]));
            return;
        }

        pickingForToken = -1;
        decidingToken = token;
        decidingMoves = moves;
        PlayCue(Cue.Select);
    }

    private string DecisionLabel(Move move) => move.Kind switch
    {
        MoveKind.NextLevel => state.Levels[move.Token] < Rules.MaxLevel ? "Next Level" : "Continue",
        MoveKind.Backward => move.Kills.Count > 0 ? "Move Back & Capture" : "Move Back",
        MoveKind.Sideways => move.Kills.Count > 0 ? "Jump Across & Capture" : "Jump Across",
        MoveKind.OtherLane => $"Enter {PlayerColors[move.To.LaneColor]} Lane",
        _ when move.EntersLane => "Go Home",
        _ => decidingMoves.Exists(m => m.Kind == MoveKind.OtherLane) ? "Keep Going" : "Move Forward"
    };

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
        Rect panel = DecisionPanel(decidingMoves.Count);
        if (!panel.Contains(pointer))
        {
            // Tapping outside closes the prompt so another token can be picked.
            decidingToken = -1;
            return;
        }

        for (int i = 0; i < decidingMoves.Count; i++)
        {
            if (!DecisionButton(panel, i).Contains(pointer))
                continue;

            decidingToken = -1;
            StartCoroutine(MoveToken(decidingMoves[i]));
            return;
        }
    }

    private void DrawDecision()
    {
        if (decidingToken < 0)
            return;

        Rect panel = DecisionPanel(decidingMoves.Count);
        Panel(panel, MenuBackground, 14);
        DrawText(new Rect(panel.x, panel.y + 6 * DecisionScale, panel.width, 36 * DecisionScale),
            $"{PlayerColors[player]} Lv {state.Levels[decidingToken]}: move {MoveValue}",
            Mathf.RoundToInt(22 * DecisionScale), Cream);
        for (int i = 0; i < decidingMoves.Count; i++)
        {
            Rect button = DecisionButton(panel, i);
            Panel(button, i == 0 ? Cream : new Color(0.20f, 0.29f, 0.48f), 13);
            DrawText(button, DecisionLabel(decidingMoves[i]), Mathf.RoundToInt(21 * DecisionScale),
                i == 0 ? MenuBackground : Color.white);
        }
    }
}
