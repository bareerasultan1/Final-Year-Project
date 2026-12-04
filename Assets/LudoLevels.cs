using System.Collections.Generic;
using FourSquare.Core;
using UnityEngine;

// When a token has more than one legal move for the chosen die (go home or go round again, move
// back, jump across, or turn into another lane), each choice is shown on the board itself: its
// landing square is highlighted, the path to it is dotted, and a chip with an arrow names it.
// Tapping a highlighted square or its chip makes that move.
public sealed partial class LudoDice
{
    private static readonly Color HomeColor = new(1f, 0.82f, 0.31f);
    private static readonly Color LevelColor = new(0.66f, 0.5f, 1f);
    private static readonly Color ForwardColor = new(0.3f, 0.86f, 0.66f);
    private static readonly Color BackColor = new(1f, 0.52f, 0.42f);
    private static readonly Color JumpColor = new(0.38f, 0.78f, 1f);
    private static readonly Color KillColor = new(0.9f, 0.2f, 0.22f);
    private static readonly Color[] LaneColors =
    {
        new(0.89f, 0.3f, 0.3f), new(0.27f, 0.68f, 0.38f), new(0.96f, 0.76f, 0.2f), new(0.27f, 0.52f, 0.9f)
    };

    private int decidingToken = -1;
    private List<Move> decidingMoves = new();
    private Texture2D arrowIcon;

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

    private string ChoiceLabel(Move move)
    {
        string label = move.Kind switch
        {
            MoveKind.NextLevel => state.Levels[move.Token] < Rules.MaxLevel
                ? $"Level {state.Levels[move.Token] + 1}"
                : "Continue",
            MoveKind.Backward => "Back",
            MoveKind.Sideways => "Jump",
            MoveKind.OtherLane => $"{PlayerColors[move.To.LaneColor]} lane",
            _ when move.EntersLane => "Home",
            _ => decidingMoves.Exists(m => m.Kind == MoveKind.OtherLane) ? "Keep going" : "Forward"
        };
        return move.Kills.Count > 0 ? $"{label} · Kill" : label;
    }

    private Color ChoiceColor(Move move) => move.Kind switch
    {
        MoveKind.NextLevel => LevelColor,
        MoveKind.Backward => BackColor,
        MoveKind.Sideways => JumpColor,
        MoveKind.OtherLane => LaneColors[move.To.LaneColor],
        _ when move.EntersLane => HomeColor,
        _ => ForwardColor
    };

    private Vector2 CellScreenCenter(BoardCell cell)
    {
        Vector3 screen = boardCamera.WorldToScreenPoint(board.TransformPoint(CellPosition(cell)));
        return ToGuiPoint(new Vector2(screen.x, screen.y));
    }

    private float CellPitch => Vector2.Distance(CellScreenCenter(new BoardCell(7, 7)), CellScreenCenter(new BoardCell(8, 7)));

    private Rect TargetRect(Move move)
    {
        float size = CellPitch;
        Vector2 center = CellScreenCenter(move.To.Cell);
        return new Rect(center.x - size / 2, center.y - size / 2, size, size);
    }

    // Places each choice's chip next to its square: above if there is room, otherwise below,
    // left or right, so chips never cover each other or another choice's square.
    private Rect[] ChipRects(Rect[] targets)
    {
        var chips = new Rect[decidingMoves.Count];
        for (int i = 0; i < chips.Length; i++)
        {
            Rect target = targets[i];
            float height = Mathf.Max(18, target.height * 0.66f);
            float width = height * 1.1f + height * 0.36f * ChoiceLabel(decidingMoves[i]).Length;
            float gap = target.height * 0.12f;
            Rect[] candidates =
            {
                new(target.center.x - width / 2, target.y - height - gap, width, height),
                new(target.center.x - width / 2, target.yMax + gap, width, height),
                new(target.x - width - gap, target.center.y - height / 2, width, height),
                new(target.xMax + gap, target.center.y - height / 2, width, height),
                new(target.center.x - width / 2, target.y - height * 2 - gap * 2, width, height),
                new(target.center.x - width / 2, target.yMax + height + gap * 2, width, height)
            };

            chips[i] = Clamp(candidates[0]);
            foreach (Rect candidate in candidates)
            {
                Rect chip = Clamp(candidate);
                bool clear = true;
                for (int j = 0; j < targets.Length && clear; j++)
                    clear = !chip.Overlaps(targets[j]);
                for (int j = 0; j < i && clear; j++)
                    clear = !chip.Overlaps(chips[j]);
                if (clear)
                {
                    chips[i] = chip;
                    break;
                }
            }
        }
        return chips;

        static Rect Clamp(Rect r) => new(Mathf.Clamp(r.x, 4, Screen.width - r.width - 4),
            Mathf.Clamp(r.y, 4, Screen.height - r.height - 4), r.width, r.height);
    }

    private Rect[] TargetRects()
    {
        var targets = new Rect[decidingMoves.Count];
        for (int i = 0; i < targets.Length; i++)
            targets[i] = TargetRect(decidingMoves[i]);
        return targets;
    }

    private void HandleDecision(Vector2 pointer)
    {
        Rect[] targets = TargetRects();
        Rect[] chips = ChipRects(targets);
        for (int i = 0; i < decidingMoves.Count; i++)
        {
            Move move = decidingMoves[i];
            Rect target = targets[i];
            Rect padded = new(target.x - target.width * 0.15f, target.y - target.height * 0.15f,
                target.width * 1.3f, target.height * 1.3f);
            if (!padded.Contains(pointer) && !chips[i].Contains(pointer))
                continue;

            decidingToken = -1;
            StartCoroutine(MoveToken(move));
            return;
        }

        // Tapping anywhere else closes the choice; if it was another token, pick that one instead.
        decidingToken = -1;
        if (phase == MatchPhase.Choose)
            ChooseToken(pointer);
    }

    private void DrawDecision()
    {
        if (decidingToken < 0)
            return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6);
        Rect[] targets = TargetRects();
        Rect[] chips = ChipRects(targets);
        for (int index = 0; index < decidingMoves.Count; index++)
        {
            Move move = decidingMoves[index];
            Color color = ChoiceColor(move);
            Rect target = targets[index];

            // Dotted path up to the landing square.
            float dot = target.width * 0.2f;
            for (int i = 0; i < move.Path.Count - 1; i++)
            {
                Vector2 c = CellScreenCenter(move.Path[i].Cell);
                Panel(new Rect(c.x - dot / 2, c.y - dot / 2, dot, dot), new Color(color.r, color.g, color.b, 0.75f), dot / 2);
            }

            // Glowing landing square with a solid border.
            float grow = target.width * 0.08f * pulse;
            Rect glow = new(target.x - grow, target.y - grow, target.width + grow * 2, target.height + grow * 2);
            GUI.DrawTexture(glow, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                new Color(color.r, color.g, color.b, 0.28f + 0.2f * pulse), 0, target.width * 0.18f);
            GUI.DrawTexture(glow, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                color, Mathf.Max(2, target.width * 0.09f), target.width * 0.18f);
            if (move.Kills.Count > 0)
                GUI.DrawTexture(target, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                    new Color(KillColor.r, KillColor.g, KillColor.b, 0.35f + 0.25f * pulse), 0, target.width * 0.18f);

            DrawChoiceChip(move, target, chips[index], color);
        }
    }

    private void DrawChoiceChip(Move move, Rect target, Rect chip, Color color)
    {
        Panel(new Rect(chip.x, chip.y + 2, chip.width, chip.height), new Color(0, 0, 0, 0.35f), chip.height / 2);
        Panel(chip, move.Kills.Count > 0 ? KillColor : MenuBackground, chip.height / 2);
        GUI.DrawTexture(chip, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color,
            Mathf.Max(1.5f, chip.height * 0.08f), chip.height / 2);

        // The arrow points the way the token travels on its last step.
        Vector2 from = move.Path.Count >= 2
            ? CellScreenCenter(move.Path[move.Path.Count - 2].Cell)
            : state.Tokens[move.Token].Zone == Zone.Base
                ? ToGuiPoint(boardCamera.WorldToScreenPoint(tokenObjects[move.Token].position))
                : CellScreenCenter(state.Tokens[move.Token].Cell);
        Vector2 to = target.center;
        if (move.Kind == MoveKind.Sideways)
            from = CellScreenCenter(state.Tokens[move.Token].Cell);
        float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;

        float icon = chip.height * 0.78f;
        Rect iconRect = new(chip.x + chip.height * 0.18f, chip.center.y - icon / 2, icon, icon);
        Matrix4x4 matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, iconRect.center);
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(iconRect, ArrowIcon());
        GUI.color = old;
        GUI.matrix = matrix;

        Rect text = new(iconRect.xMax, chip.y, chip.xMax - iconRect.xMax - chip.height * 0.2f, chip.height);
        DrawText(new Rect(text.x - text.width / 2, text.y, text.width * 2, text.height), ChoiceLabel(move),
            Mathf.RoundToInt(chip.height * 0.5f), Color.white);
    }

    // A white arrow pointing right, drawn once and tinted per choice.
    private Texture2D ArrowIcon()
    {
        if (arrowIcon != null)
            return arrowIcon;

        const int size = 64;
        arrowIcon = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Choice arrow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = (x + 0.5f) / size;
                float py = Mathf.Abs((y + 0.5f) / size - 0.5f);
                // Shaft from the left to the head, then a triangle head to the right edge.
                float shaft = px >= 0.1f && px <= 0.58f ? Mathf.Clamp01((0.09f - py) * size / 1.5f) : 0;
                float head = px >= 0.5f && px <= 0.92f ? Mathf.Clamp01(((0.92f - px) * 0.9f - py) * size / 1.5f) : 0;
                pixels[y * size + x] = new Color(1, 1, 1, Mathf.Max(shaft, head));
            }
        }
        arrowIcon.SetPixels(pixels);
        arrowIcon.Apply(false, true);
        return arrowIcon;
    }
}
