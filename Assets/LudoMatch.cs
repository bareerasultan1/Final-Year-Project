using System.Collections;
using UnityEngine;

public sealed partial class LudoDice
{
    private const int Home = -1;
    private const int LastTrackStep = 50;
    private const int Finish = 56;
    private const int TokensPerPlayer = 4;
    private const int TrackLength = 52;
    // The one track square behind a color's start. Only a token going round again can stand on it.
    private const int LoopSquare = Finish + 1;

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
    private const int CapturePoints = 3;
    private const int FinishPoints = 5;
    private readonly int[] scores = new int[PlayerColors.Length];
    private int pickingForToken = -1;
    private const float HomePopDuration = 0.52f;
    private float homePopStart = float.NegativeInfinity;
    private Vector3 homePopPosition;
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
        pickingForToken = -1;
        decidingToken = -1;
        homePopStart = float.NegativeInfinity;
        System.Array.Clear(scores, 0, scores.Length);
        ResetLevels();
        player = ActiveSeats[0];
        rolling = false;
        aiReadyAt = -1;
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
        if (step == LoopSquare)
            return true;
        return step == Home ? value == 6 : step < Finish && step + value <= Finish;
    }

    private int MoveDestination(int token, int value)
    {
        if (steps[token] == LoopSquare)
            return value - 1;
        return steps[token] == Home ? 0 : steps[token] + value;
    }

    private bool TryAutoMove()
    {
        int onlyToken = -1;
        int onlyDie = -1;
        for (int die = 0; die < diceCount; die++)
        {
            if ((pendingDice & (1 << die)) == 0)
                continue;
            int value = visibleFaces[die];
            for (int token = player * TokensPerPlayer; token < (player + 1) * TokensPerPlayer; token++)
            {
                if (!CanMove(token, value))
                    continue;
                if (onlyToken >= 0)
                    return false;
                onlyToken = token;
                onlyDie = die;
            }
        }

        if (onlyToken < 0)
            return false;

        selectedDie = onlyDie;
        RequestMove(onlyToken);
        return true;
    }

    private int LegalDiceForToken(int token)
    {
        int legal = 0;
        for (int die = 0; die < diceCount; die++)
            if ((pendingDice & (1 << die)) != 0 && CanMove(token, visibleFaces[die]))
                legal |= 1 << die;
        return legal;
    }

    private Rect NumberPicker()
    {
        Vector3 screen = boardCamera.WorldToScreenPoint(tokenObjects[pickingForToken].position);
        float size = Mathf.Clamp(DiceRect().height * 0.64f, 19, 32);
        float width = size * 2 + 12;
        float x = Mathf.Clamp(screen.x - width / 2, 4, Screen.width - width - 4);
        float y = Mathf.Clamp(Screen.height - screen.y - size * 1.55f, 4, Screen.height - size - 12);
        return new Rect(x, y, width, size + 8);
    }

    private static Rect NumberOption(Rect box, int die)
    {
        float size = box.height - 8;
        return new Rect(box.x + 4 + die * (size + 4), box.y + 4, size, size);
    }

    private bool TryPickNumber(Vector2 pointer)
    {
        if (pickingForToken < 0)
            return false;
        Rect box = NumberPicker();
        if (!box.Contains(pointer))
        {
            pickingForToken = -1;
            return false;
        }
        for (int die = 0; die < diceCount; die++)
        {
            if (!NumberOption(box, die).Contains(pointer))
                continue;
            int token = pickingForToken;
            pickingForToken = -1;
            selectedDie = die;
            RequestMove(token);
            break;
        }
        return true;
    }

    private void DrawNumberPicker()
    {
        if (phase != MatchPhase.Choose || pickingForToken < 0)
            return;
        Rect box = NumberPicker();
        Panel(box, MenuBackground, 8);
        for (int die = 0; die < diceCount; die++)
        {
            Rect option = NumberOption(box, die);
            Panel(option, Cream, 5);
            DrawText(option, visibleFaces[die].ToString(), Mathf.RoundToInt(option.height * 0.51f), MenuBackground);
        }
    }

    private void ChooseToken(Vector2 pointer)
    {
        int selected = -1;
        float closest = Mathf.Pow(DiceRect().height * 0.44f, 2);
        for (int i = player * TokensPerPlayer; i < (player + 1) * TokensPerPlayer; i++)
        {
            if (LegalDiceForToken(i) == 0)
                continue;
            Vector3 screen = boardCamera.WorldToScreenPoint(tokenObjects[i].position);
            float distance = (ToGuiPoint(new Vector2(screen.x, screen.y)) - pointer).sqrMagnitude;
            if (distance < closest)
            {
                closest = distance;
                selected = i;
            }
        }

        if (selected < 0)
            return;
        int legal = LegalDiceForToken(selected);
        if (legal == 3)
        {
            pickingForToken = selected;
            PlayCue(Cue.Select);
            return;
        }
        selectedDie = legal == 1 ? 0 : 1;
        RequestMove(selected);
    }

    private IEnumerator MoveToken(int token, MoveKind kind = MoveKind.Forward)
    {
        pickingForToken = -1;
        phase = MatchPhase.Move;
        RefreshTokens();
        int origin = steps[token];
        int hops = origin == Home ? 1 : MoveValue;
        int destination = origin;
        Transform piece = tokenObjects[token];
        for (int hop = 1; hop <= hops; hop++)
        {
            destination = StepAlong(origin, hop, kind);
            Vector3 from = piece.localPosition;
            Vector3 to = CellPosition(Cell(player, destination));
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
        int capturedCount = CaptureAt(token);
        bool captured = capturedCount > 0;
        scores[player] += capturedCount * CapturePoints;
        if (destination == Finish)
        {
            scores[player] += FinishPoints;
            homePopPosition = piece.position;
            homePopStart = Time.unscaledTime;
            PlayCue(Cue.Home);
        }
        if (captured)
        {
            PlayCue(Cue.Capture);
            captureNoticeUntil = Time.unscaledTime + 1.4f;
        }
        bool won = HasWon();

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

    private int CaptureAt(int moved)
    {
        if (!OnTrack(steps[moved]))
            return 0;

        int mover = moved / TokensPerPlayer;
        Vector2Int cell = Cell(mover, steps[moved]);
        if (IsSafeCell(cell))
            return 0;

        int captured = 0;
        for (int i = 0; i < steps.Length; i++)
        {
            if (!CanCapture(i, mover, cell))
                continue;

            steps[i] = Home;
            captured++;
        }
        return captured;
    }

    private static bool IsSafeCell(Vector2Int cell)
    {
        for (int rotation = 0; rotation < PlayerColors.Length; rotation++)
            if (cell == Rotate(new Vector2Int(1, 6), rotation) ||
                cell == Rotate(new Vector2Int(6, 2), rotation))
                return true;
        return false;
    }

    private bool CanCapture(int token, int mover, Vector2Int cell)
    {
        int owner = token / TokensPerPlayer;
        return owner != mover && OnTrack(steps[token]) &&
            Cell(owner, steps[token]) == cell;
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
        if (step > LastTrackStep && step != LoopSquare)
            return Rotate(new Vector2Int(step - LastTrackStep, 7), owner);

        int trackIndex = owner * RedSegment.Length + (step == LoopSquare ? TrackLength - 1 : step);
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
            bool selectable = phase == MatchPhase.Choose && i / TokensPerPlayer == player && LegalDiceForToken(i) != 0;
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

    private void DrawHomePop()
    {
        float t = (Time.unscaledTime - homePopStart) / HomePopDuration;
        if (t >= 1)
            return;

        Vector3 screen = boardCamera.WorldToScreenPoint(homePopPosition);
        Vector2 center = ToGuiPoint(new Vector2(screen.x, screen.y));
        float size = DiceRect().height;
        float radius = size * Mathf.Lerp(0.13f, 0.66f, Mathf.Sqrt(t));
        float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 1, t));
        // Keep the burst anchored to the finished goti as the sparkles rise.
        center.y -= size * 0.34f * t;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * (2 * Mathf.PI / 8) - Mathf.PI / 2;
            float spread = radius * (i % 2 == 0 ? 1 : 0.72f);
            float x = center.x + Mathf.Cos(angle) * spread;
            float y = center.y + Mathf.Sin(angle) * spread;
            float sparkle = Mathf.Max(2, size * (i % 2 == 0 ? 0.19f : 0.11f)) * (1 - 0.38f * t);
            float stroke = Mathf.Max(1, sparkle * 0.27f);
            Color color = i % 2 == 0 ? new Color(1, 0.82f, 0.31f, fade) : new Color(1, 0.98f, 0.83f, fade);
            Panel(new Rect(x - sparkle / 2, y - stroke / 2, sparkle, stroke), color, stroke / 2);
            Panel(new Rect(x - stroke / 2, y - sparkle / 2, stroke, sparkle), color, stroke / 2);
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
            if (LegalDiceForToken(i) == 0)
                continue;
            Vector3 world = board.TransformPoint(tokenObjects[i].localPosition);
            Vector3 screen = boardCamera.WorldToScreenPoint(world);
            Vector2 center = ToGuiPoint(new Vector2(screen.x, screen.y));
            GUI.DrawTexture(new Rect(center.x - size / 2, center.y + size * 0.42f, size, 2), Texture2D.whiteTexture);
        }
        GUI.color = original;
    }
}
