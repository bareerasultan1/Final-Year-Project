using System.Collections;
using UnityEngine;

public sealed partial class LudoDice
{
    private const int Home = -1;
    private const int LastTrackStep = 50;
    private const int Finish = 56;
    private const int TokensPerPlayer = 4;

    // The other three track segments are clockwise rotations of this one.
    private static readonly Vector2Int[] RedSegment =
    {
        new(1, 6), new(2, 6), new(3, 6), new(4, 6), new(5, 6),
        new(6, 5), new(6, 4), new(6, 3), new(6, 2), new(6, 1),
        new(6, 0), new(7, 0), new(8, 0)
    };

    private static readonly string[] PlayerColors = { "Red", "Green", "Yellow", "Blue" };

    private enum MatchPhase { Roll, Choose, Move, Pass, Won }

    private readonly int[] steps = new int[16];
    private readonly Vector3[] homePositions = new Vector3[16];
    private readonly Vector3[] tokenScales = new Vector3[16];
    private readonly SpriteRenderer[] tokenSprites = new SpriteRenderer[16];
    private MatchPhase phase;
    private int player;
    private int consecutiveSixes;
    private int pendingDice;
    private int selectedDie;
    private float captureNoticeUntil;

    private int MoveValue => visibleFaces[selectedDie];

    private void InitializeMatch()
    {
        if (board == null)
            board = GameObject.Find("Ludo Board")?.transform;

        if (tokenObjects == null || tokenObjects.Length != steps.Length)
        {
            tokenObjects = new Transform[steps.Length];
            for (int i = 0; i < tokenObjects.Length; i++)
            {
                string color = PlayerColors[i / TokensPerPlayer];
                tokenObjects[i] = board?.Find($"{color} Goti {i % TokensPerPlayer + 1}");
            }
        }

        for (int i = 0; i < tokenObjects.Length; i++)
        {
            if (tokenObjects[i] == null || !tokenObjects[i].TryGetComponent(out tokenSprites[i]))
            {
                Debug.LogError($"Ludo token {i + 1} needs a Transform and SpriteRenderer.", this);
                enabled = false;
                return;
            }

            homePositions[i] = tokenObjects[i].localPosition;
            tokenScales[i] = tokenObjects[i].localScale;
        }

        ResetMatch();
    }

    private void ResetMatch()
    {
        player = ActiveSeats[0];
        rolling = false;
        consecutiveSixes = 0;
        result = 0;
        pendingDice = selectedDie = 0;
        captureNoticeUntil = 0;
        visibleFaces[0] = visibleFaces[1] = 1;
        rolledSix = false;
        phase = MatchPhase.Roll;
        for (int i = 0; i < steps.Length; i++)
            steps[i] = Home;
        RefreshTokens();
    }

    private void ResolveRoll()
    {
        consecutiveSixes = rolledSix ? consecutiveSixes + 1 : 0;
        if (consecutiveSixes == 3)
        {
            StartCoroutine(PassAfterDelay());
            return;
        }

        pendingDice = (1 << diceCount) - 1;
        int preferred = diceCount == 2 && visibleFaces[1] == 6 ? 1 : 0;
        if (SelectLegalDie(preferred) || (diceCount == 2 && SelectLegalDie(1 - preferred)))
            return;

        pendingDice = 0;
        if (!rolledSix)
            StartCoroutine(PassAfterDelay());
    }

    private bool SelectLegalDie(int die)
    {
        if ((pendingDice & (1 << die)) == 0)
            return false;

        for (int i = player * TokensPerPlayer; i < (player + 1) * TokensPerPlayer; i++)
        {
            if (!CanMove(i, visibleFaces[die]))
                continue;

            selectedDie = die;
            phase = MatchPhase.Choose;
            RefreshTokens();
            return true;
        }
        return false;
    }

    private IEnumerator PassAfterDelay()
    {
        phase = MatchPhase.Pass;
        yield return new WaitForSecondsRealtime(1.15f);
        NextPlayer();
    }

    private bool CanMove(int token, int value)
    {
        int step = steps[token];
        return step == Home ? value == 6 : step < Finish && step + value <= Finish;
    }

    private void ChooseToken(Vector2 pointer)
    {
        int selected = -1;
        float closest = Mathf.Pow(DiceRect().height * 0.44f, 2);
        for (int i = player * TokensPerPlayer; i < (player + 1) * TokensPerPlayer; i++)
        {
            if (!CanMove(i, MoveValue))
                continue;
            Vector3 screen = boardCamera.WorldToScreenPoint(tokenObjects[i].position);
            float distance = (ToGuiPoint(new Vector2(screen.x, screen.y)) - pointer).sqrMagnitude;
            if (distance < closest)
            {
                closest = distance;
                selected = i;
            }
        }

        if (selected >= 0)
            StartCoroutine(MoveToken(selected));
    }

    private IEnumerator MoveToken(int token)
    {
        phase = MatchPhase.Move;
        RefreshTokens();
        int destination = steps[token] == Home ? 0 : steps[token] + MoveValue;
        Transform piece = tokenObjects[token];
        for (int step = steps[token] + 1; step <= destination; step++)
        {
            Vector3 from = piece.localPosition;
            Vector3 to = CellPosition(Cell(player, step));
            float start = Time.unscaledTime;
            const float hopTime = 0.13f;
            while (Time.unscaledTime - start < hopTime)
            {
                float t = (Time.unscaledTime - start) / hopTime;
                piece.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t))
                    + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.12f);
                yield return null;
            }
            piece.localPosition = to;
            PlayCue(Cue.Hop);
        }

        steps[token] = destination;
        pendingDice &= ~(1 << selectedDie);
        bool captured = CaptureAt(token);
        if (captured)
        {
            PlayCue(Cue.Capture);
            captureNoticeUntil = Time.unscaledTime + 1.4f;
        }
        bool won = HasWon();
        if (destination == Finish && !won)
            PlayCue(Cue.Home);

        if (won)
        {
            EndGame(player, false);
            yield break;
        }

        if (diceCount == 2 && SelectLegalDie(1 - selectedDie))
            yield break;

        pendingDice = 0;
        RefreshTokens();
        if (rolledSix)
            phase = MatchPhase.Roll;
        else if (captured)
            yield return PassAfterDelay();
        else
            NextPlayer();
    }

    private bool CaptureAt(int moved)
    {
        if (steps[moved] > LastTrackStep)
            return false;

        int mover = moved / TokensPerPlayer;
        Vector2Int cell = Cell(mover, steps[moved]);
        for (int rotation = 0; rotation < 4; rotation++)
        {
            if (cell == Rotate(new Vector2Int(1, 6), rotation) ||
                cell == Rotate(new Vector2Int(6, 2), rotation))
                return false;
        }

        bool captured = false;
        for (int i = 0; i < steps.Length; i++)
        {
            int owner = i / TokensPerPlayer;
            if (owner == mover || steps[i] < 0 || steps[i] > LastTrackStep || Cell(owner, steps[i]) != cell)
                continue;
            steps[i] = Home;
            captured = true;
        }
        return captured;
    }

    private bool HasWon()
    {
        for (int i = player * TokensPerPlayer; i < (player + 1) * TokensPerPlayer; i++)
        {
            if (steps[i] != Finish)
                return false;
        }
        return true;
    }

    private void NextPlayer()
    {
        int seatIndex = System.Array.IndexOf(ActiveSeats, player);
        player = ActiveSeats[(seatIndex + 1) % ActiveSeats.Length];
        PlayCue(Cue.Pass);
        phase = MatchPhase.Roll;
        consecutiveSixes = 0;
        result = 0;
    }

    private static Vector2Int Rotate(Vector2Int cell, int turns)
    {
        for (int i = 0; i < turns; i++)
            cell = new Vector2Int(14 - cell.y, cell.x);
        return cell;
    }

    private static Vector2Int Cell(int owner, int step)
    {
        if (step > LastTrackStep)
            return Rotate(new Vector2Int(step - LastTrackStep, 7), owner);

        int trackIndex = owner * RedSegment.Length + step;
        return Rotate(RedSegment[trackIndex % RedSegment.Length], (trackIndex / RedSegment.Length) % 4);
    }

    private static Vector3 CellPosition(Vector2Int cell)
    {
        const float pitch = 60f / 110f;
        const float centerOffset = -0.5f / 110f;
        return new Vector3((cell.x - 7) * pitch + centerOffset, (7 - cell.y) * pitch - centerOffset, 0);
    }

    private void RefreshTokens()
    {
        for (int i = 0; i < steps.Length; i++)
        {
            Transform piece = tokenObjects[i];
            bool selectable = phase == MatchPhase.Choose && i / TokensPerPlayer == player && CanMove(i, MoveValue);
            tokenSprites[i].sortingOrder = selectable ? 4 : 2;
            if (steps[i] == Home)
            {
                piece.localPosition = homePositions[i];
                piece.localScale = tokenScales[i] * (selectable ? 1.15f : 1f);
                continue;
            }

            Vector2Int cell = Cell(i / TokensPerPlayer, steps[i]);
            int stackCount = 0;
            int stackIndex = 0;
            for (int j = 0; j < steps.Length; j++)
            {
                if (steps[j] < 0 || Cell(j / TokensPerPlayer, steps[j]) != cell)
                    continue;
                stackCount++;
                if (j < i)
                    stackIndex++;
            }

            float spread = Mathf.Min(0.2f, 0.62f / stackCount);
            Vector3 offset = new Vector3((stackIndex - (stackCount - 1) * 0.5f) * spread, 0, 0);
            piece.localPosition = CellPosition(cell) + offset;
            piece.localScale = tokenScales[i] * (stackCount > 1 ? 0.72f : 0.94f) *
                (selectable ? 1.13f : 1f);
        }
    }

    private void DrawTokenHighlights()
    {
        if (phase != MatchPhase.Choose)
            return;
        float size = DiceRect().height * 0.72f;
        Color original = GUI.color;
        GUI.color = new Color(1f, 0.86f, 0.45f, 0.77f + Mathf.Sin(Time.unscaledTime * 7) * 0.2f);
        for (int i = player * TokensPerPlayer; i < (player + 1) * TokensPerPlayer; i++)
        {
            if (!CanMove(i, MoveValue))
                continue;
            Vector3 world = board.TransformPoint(tokenObjects[i].localPosition);
            Vector3 screen = boardCamera.WorldToScreenPoint(world);
            Vector2 center = ToGuiPoint(new Vector2(screen.x, screen.y));
            GUI.DrawTexture(new Rect(center.x - size / 2, center.y + size * 0.42f, size, 2), Texture2D.whiteTexture);
        }
        GUI.color = original;
    }
}
