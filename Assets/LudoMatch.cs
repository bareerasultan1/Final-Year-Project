using System.Collections;
using FourSquare.Core;
using UnityEngine;

// Turn flow, input and drawing for a match. The rules themselves live in Assets/Scripts/Core.
public sealed partial class LudoDice
{
    private const int TokensPerPlayer = Board.TokensPerPlayer;

    private static readonly string[] PlayerColors = { "Red", "Green", "Yellow", "Blue" };

    private enum MatchPhase { Roll, Choose, Move, Pass, Won }

    private readonly GameState state = new();
    private Rules rules = new();
    private readonly Turn turn = new();
    private readonly Vector3[] homePositions = new Vector3[Board.TokenCount];
    private readonly Vector3[] tokenScales = new Vector3[Board.TokenCount];
    private readonly SpriteRenderer[] tokenSprites = new SpriteRenderer[Board.TokenCount];
    private int pickingForToken = -1;
    private const float HomePopDuration = 0.52f;
    private float homePopStart = float.NegativeInfinity;
    private Vector3 homePopPosition;
    private MatchPhase phase;
    private int player;
    private int pendingDice;
    private int selectedDie;
    private float captureNoticeUntil;

    private int[] scores => state.Scores;
    private readonly float[] shownScores = new float[Board.Colors];
    private readonly int[] scorePopAmount = new int[Board.Colors];
    private readonly float[] scorePopStart = { -99f, -99f, -99f, -99f };
    private int MoveValue => visibleFaces[selectedDie];

    private void InitializeMatch()
    {
        LudoConfig config = LudoConfig.Load();
        rules = new Rules(config.Scores);
        aiPolicy = new AiPolicy(config.Ai);

        if (board == null)
            board = GameObject.Find("Ludo Board")?.transform;

        if (tokenObjects == null || tokenObjects.Length != Board.TokenCount)
        {
            tokenObjects = new Transform[Board.TokenCount];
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
        state.Reset(ActiveSeats);
        for (int i = 0; i < Board.Colors; i++)
        {
            shownScores[i] = 0;
            scorePopStart[i] = -99f;
        }
        turn.Reset();
        player = ActiveSeats[0];
        rolling = false;
        aiReadyAt = -1;
        result = 0;
        pendingDice = selectedDie = 0;
        captureNoticeUntil = 0;
        visibleFaces[0] = visibleFaces[1] = 1;
        rolledSix = false;
        phase = MatchPhase.Roll;
        RefreshTokens();
    }

    private void ResolveRoll()
    {
        int sixes = 0;
        for (int i = 0; i < diceCount; i++)
            if (visibleFaces[i] == 6)
                sixes++;
        if (!turn.BeginRoll(sixes, diceCount))
        {
            StartCoroutine(PassAfterDelay());
            return;
        }

        pendingDice = (1 << diceCount) - 1;
        int preferred = diceCount == 2 && visibleFaces[1] == 6 ? 1 : 0;
        if (SelectLegalDie(preferred) || (diceCount == 2 && SelectLegalDie(1 - preferred)))
            return;

        // No die can be used. A 6 still earns another roll.
        pendingDice = 0;
        if (!turn.ExtraRoll)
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

    private bool CanMove(int token, int value) => rules.CanMove(state, token, value);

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

    private IEnumerator MoveToken(Move move)
    {
        pickingForToken = -1;
        phase = MatchPhase.Move;
        RefreshTokens();
        Transform piece = tokenObjects[move.Token];
        foreach (TokenState square in move.Path)
        {
            Vector3 from = piece.localPosition;
            Vector3 to = CellPosition(square.Cell);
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

        pendingDice &= ~(1 << selectedDie);
        MoveResult outcome = rules.Apply(state, move);
        turn.Record(outcome);
        if (outcome.Points > 0)
        {
            scorePopAmount[player] = outcome.Points;
            scorePopStart[player] = Time.unscaledTime;
        }
        if (outcome.Finished)
        {
            homePopPosition = piece.position;
            homePopStart = Time.unscaledTime;
            PlayCue(Cue.Home);
        }
        if (outcome.Kills > 0)
        {
            PlayCue(Cue.Capture);
            captureNoticeUntil = Time.unscaledTime + 1.4f;
        }

        // The match ends once only one player still has tokens to bring home.
        if (state.PlayersStillPlaying <= 1)
        {
            EndGame(DetermineTimedWinner(), false);
            yield break;
        }

        bool finished = state.HasFinished(player);
        if (!finished && diceCount == 2 && SelectLegalDie(1 - selectedDie))
            yield break;

        pendingDice = 0;
        RefreshTokens();
        if (turn.Finish(finished) == AfterTurn.RollAgain)
            phase = MatchPhase.Roll;
        else
            NextPlayer();
    }

    private void NextPlayer()
    {
        player = state.NextPlayer(player);
        PlayCue(Cue.Pass);
        phase = MatchPhase.Roll;
        turn.Reset();
        result = 0;
    }

    private static Vector3 CellPosition(BoardCell cell)
    {
        const float pitch = 60f / 110f;
        const float centerOffset = -0.5f / 110f;
        return new Vector3((cell.X - 7) * pitch + centerOffset, (7 - cell.Y) * pitch - centerOffset, 0);
    }

    private void RefreshTokens()
    {
        for (int i = 0; i < Board.TokenCount; i++)
        {
            Transform piece = tokenObjects[i];
            bool selectable = phase == MatchPhase.Choose && i / TokensPerPlayer == player && LegalDiceForToken(i) != 0;
            tokenSprites[i].sortingOrder = selectable ? 4 : 2;
            if (state.Tokens[i].Zone == Zone.Base)
            {
                piece.localPosition = homePositions[i];
                piece.localScale = tokenScales[i] * (selectable ? 1.15f : 1f);
                continue;
            }

            BoardCell cell = state.Tokens[i].Cell;
            int stackCount = 0;
            int stackIndex = 0;
            for (int j = 0; j < Board.TokenCount; j++)
            {
                if (state.Tokens[j].Zone == Zone.Base || !state.Tokens[j].Cell.Equals(cell))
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

    private static readonly Color BadgeGold = new(1f, 0.82f, 0.31f);
    private Texture2D levelBadge;

    // A hexagon badge on every token on the board showing that token's level.
    private void DrawTokenLevels()
    {
        float size = Mathf.Max(18, DiceRect().height * 0.42f);
        Texture2D hexagon = LevelBadge();
        for (int i = 0; i < Board.TokenCount; i++)
        {
            if (state.Tokens[i].Zone == Zone.Base || !tokenObjects[i].gameObject.activeInHierarchy)
                continue;
            Vector3 screen = boardCamera.WorldToScreenPoint(tokenObjects[i].position);
            Vector2 center = ToGuiPoint(new Vector2(screen.x, screen.y));
            var badge = new Rect(center.x + size * 0.05f, center.y - size * 1.2f, size, size);
            GUI.DrawTexture(badge, hexagon);

            // The text area is wider than the badge so the number is never shrunk to fit.
            var text = new Rect(badge.x - size / 2, badge.y, size * 2, size);
            int fontSize = Mathf.RoundToInt(size * 0.6f);
            string level = state.Levels[i].ToString();
            DrawText(new Rect(text.x, text.y + Mathf.Max(1, size * 0.05f), text.width, text.height),
                level, fontSize, new Color(0, 0, 0, 0.6f));
            DrawText(text, level, fontSize, Color.white);
        }
    }

    // Navy hexagon with a soft top highlight, a thin gold ring and a faint dark halo, drawn once.
    private Texture2D LevelBadge()
    {
        if (levelBadge != null)
            return levelBadge;

        const int size = 96;
        levelBadge = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Level badge",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[size * size];
        const float aa = 2.2f / size;
        Color navyTop = new(0.17f, 0.26f, 0.45f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Pointy-top hexagon: m is 1 on the outline, 0 at the center.
                float px = Mathf.Abs((x + 0.5f) / size * 2 - 1);
                float py = Mathf.Abs((y + 0.5f) / size * 2 - 1);
                float m = Mathf.Max(px, 0.5f * px + 0.866f * py) / 0.866f;

                float halo = Mathf.Clamp01((1f - m) / 0.1f) * 0.35f;
                float ring = Mathf.Clamp01((0.92f - m) / aa);
                float fill = Mathf.Clamp01((0.8f - m) / aa);
                float shade = (y + 0.5f) / size;
                Color inner = Color.Lerp(MenuBackground, navyTop, shade);

                Color c = new(0, 0, 0, halo);
                c = Color.Lerp(c, BadgeGold, ring);
                c = Color.Lerp(c, inner, fill);
                pixels[y * size + x] = c;
            }
        }
        levelBadge.SetPixels(pixels);
        levelBadge.Apply(false, true);
        return levelBadge;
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
