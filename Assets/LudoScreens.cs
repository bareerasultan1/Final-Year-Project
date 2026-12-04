using FourSquare.Core;
using UnityEngine;

public sealed partial class LudoDice
{
    private enum GameScreen { Title, Setup, Match, Result }

    private static readonly int[][] Seats =
    {
        new[] { 0, 2 },
        new[] { 0, 1, 2 },
        new[] { 0, 1, 2, 3 }
    };

    private static readonly Color MenuBackground = new(0.065f, 0.1f, 0.17f);
    private static readonly Color MenuPanel = new(0.105f, 0.16f, 0.25f);
    private static readonly Color Muted = new(0.64f, 0.72f, 0.83f);
    private static readonly Color Cream = new(1f, 0.93f, 0.81f);
    private static readonly Color[] SeatColors =
    {
        new(0.87f, 0.31f, 0.34f), new(0.22f, 0.66f, 0.42f),
        new(0.93f, 0.75f, 0.31f), new(0.26f, 0.53f, 0.85f)
    };

    private const float MenuWidth = 480;
    private const float MenuHeight = 650;
    private Rect StartButton => WideMenu ? new(35, 322, 340, 67) : new(34, 555, 412, 68);
    private Rect BackButton => WideMenu ? new(28, 374, 90, 44) : new(94, 604, 88, 44);
    private Rect PlayButton => WideMenu ? new(600, 374, 152, 44) : new(194, 604, 192, 44);
    private static readonly Rect AgainButton = new(42, 327, 396, 60);
    private static readonly Rect SetupButton = new(42, 401, 396, 53);

    private GameScreen screen = GameScreen.Title;
    private int playerCount = 4;
    private int durationMinutes = 10;
    private int diceCount = 1;
    private double matchDeadline;
    private int winner;
    private bool timedOut;
    private GUIStyle menuText;
    private Texture2D menuBackdrop;
    private bool drawingMenu;

    private void OnDestroy()
    {
        if (menuBackdrop != null)
            Destroy(menuBackdrop);
        if (levelBadge != null)
            Destroy(levelBadge);
        if (arrowIcon != null)
            Destroy(arrowIcon);
    }

    private int[] ActiveSeats => Seats[playerCount - 2];

    private void BeginGame()
    {
        board.gameObject.SetActive(true);
        for (int i = 0; i < PlayerColors.Length; i++)
        {
            bool active = System.Array.IndexOf(ActiveSeats, i) >= 0;
            if (playerProfiles[i] != null)
                playerProfiles[i].gameObject.SetActive(active);
            for (int j = 0; j < TokensPerPlayer; j++)
                tokenObjects[i * TokensPerPlayer + j].gameObject.SetActive(active);
        }
        ResetMatch();
        matchDeadline = Time.unscaledTimeAsDouble + durationMinutes * 60;
        screen = GameScreen.Match;
        lastCountdownCue = 0;
        PlayCue(Cue.Start);
    }

    private void EndGame(int winningSeat, bool expired)
    {
        StopAllCoroutines();
        rolling = false;
        phase = MatchPhase.Won;
        winner = winningSeat;
        timedOut = expired;
        RefreshTokens();
        screen = GameScreen.Result;
        PlayCue(winningSeat < 0 ? Cue.Draw : Cue.Win);
    }

    private int DetermineTimedWinner()
    {
        // One finished token outweighs any possible difference in total progress.
        const int finishWeight = 100000;
        int highest = -1;
        int highestPoints = -1;
        int leader = -1;
        foreach (int seat in ActiveSeats)
        {
            int score = 0;
            for (int i = seat * TokensPerPlayer; i < (seat + 1) * TokensPerPlayer; i++)
            {
                TokenState token = state.Tokens[i];
                if (token.Zone != Zone.Base)
                    score += token.Travelled + 1;
                if (token.Zone == Zone.Finished)
                    score += finishWeight;
            }

            int points = scores[seat];
            if (points > highestPoints || (points == highestPoints && score > highest))
            {
                highest = score;
                highestPoints = points;
                leader = seat;
            }
            else if (points == highestPoints && score == highest)
            {
                leader = -1;
            }
        }

        return leader;
    }

    private bool WideMenu => screen != GameScreen.Result && Screen.width >= Screen.height * 1.28f;
    private float LayoutWidth => WideMenu ? 780 : MenuWidth;
    private float LayoutHeight => WideMenu ? 450 : MenuHeight;
    private float MenuScale => Mathf.Min(Screen.width / (LayoutWidth + 20), Screen.height / (LayoutHeight + 20));
    private Vector2 MenuOrigin => new((Screen.width - LayoutWidth * MenuScale) / 2,
        (Screen.height - LayoutHeight * MenuScale) / 2);

    private Rect CountOption(int index) => WideMenu
        ? new Rect(28 + 72 * index, 103, 60, 40)
        : new Rect(24 + 74 * index, 119, 64, 41);

    private Rect DurationOption(int index) => WideMenu
        ? new Rect(486 + 94 * (index % 2), 130 + 58 * (index / 2), 80, 42)
        : new Rect(24 + 90 * (index % 3), 445 + 49 * (index / 3), 78, 40);

    private Rect DiceOption(int index) => WideMenu
        ? new Rect(551 + 86 * index, 305, 76, 38)
        : new Rect(103 + 87 * index, 546, 76, 38);

    private Rect SeatCard(int seat)
    {
        int col = seat is 1 or 2 ? 1 : 0;
        int row = seat >= 2 ? 1 : 0;
        return WideMenu
            ? new Rect(28 + col * 214, 165 + row * 86, 204, 76)
            : new Rect(24 + col * 220, 191 + row * 99, 212, 90);
    }

    private Rect MenuPixels(Rect area)
    {
        if (!drawingMenu)
            return area;
        Vector2 origin = MenuOrigin;
        float scale = MenuScale;
        return Rect.MinMaxRect(
            Mathf.Round(origin.x + area.xMin * scale),
            Mathf.Round(origin.y + area.yMin * scale),
            Mathf.Round(origin.x + area.xMax * scale),
            Mathf.Round(origin.y + area.yMax * scale));
    }

    private void HandleMenuPointer(Vector2 pointer)
    {
        Vector2 local = (pointer - MenuOrigin) / MenuScale;
        switch (screen)
        {
            case GameScreen.Title:
                if (StartButton.Contains(local))
                {
                    PlayCue(Cue.Select);
                    screen = GameScreen.Setup;
                }
                break;
            case GameScreen.Setup:
                foreach (int seat in ActiveSeats)
                {
                    if (!SeatCard(seat).Contains(local))
                        continue;
                    aiSeats[seat] = !aiSeats[seat];
                    PlayCue(Cue.Select);
                    return;
                }
                for (int i = 0; i < Seats.Length; i++)
                    if (CountOption(i).Contains(local))
                    {
                        playerCount = i + 2;
                        PlayCue(Cue.Select);
                    }
                for (int i = 0; i < 6; i++)
                    if (DurationOption(i).Contains(local))
                    {
                        durationMinutes = (i + 1) * 5;
                        PlayCue(Cue.Select);
                    }
                for (int i = 0; i < 2; i++)
                    if (DiceOption(i).Contains(local))
                    {
                        diceCount = i + 1;
                        PlayCue(Cue.Select);
                    }
                if (BackButton.Contains(local))
                {
                    PlayCue(Cue.Select);
                    screen = GameScreen.Title;
                }
                if (PlayButton.Contains(local))
                    BeginGame();
                break;
            case GameScreen.Result:
                if (AgainButton.Contains(local))
                    BeginGame();
                if (SetupButton.Contains(local))
                {
                    PlayCue(Cue.Select);
                    board.gameObject.SetActive(false);
                    screen = GameScreen.Setup;
                }
                break;
        }
    }

    private void DrawMenu()
    {
        Rect screenArea = new(0, 0, Screen.width, Screen.height);
        if (screen == GameScreen.Result)
            Fill(screenArea, new Color(0.035f, 0.06f, 0.105f, 0.82f));
        else
            GUI.DrawTexture(screenArea, MenuBackdrop(), ScaleMode.StretchToFill);

        drawingMenu = true;
        switch (screen)
        {
            case GameScreen.Title:
                DrawTitle();
                break;
            case GameScreen.Setup:
                DrawSetup();
                break;
            case GameScreen.Result:
                Panel(new Rect(12, 93, 456, 402), MenuPanel, 24);
                string heading = winner < 0 ? "Draw" : $"{PlayerColors[winner]} wins!";
                DrawText(new Rect(20, 125, 440, 68), heading, 55, Cream);
                DrawText(new Rect(23, 207, 434, 50),
                    timedOut ? "Time is up" : "Only one player is left", 26, Muted);
                DrawMenuButton(AgainButton, "Play Again", true);
                DrawMenuButton(SetupButton, "Match Setup", false);
                break;
        }

        drawingMenu = false;
    }

    private void DrawTitle()
    {
        Rect title = WideMenu ? new(21, 107, 370, 90) : new(8, 50, 464, 90);
        Rect subtitle = WideMenu ? new(137, 208, 136, 42) : new(172, 150, 136, 42);
        Rect shadow = new(title.x, title.y + 4, title.width, title.height);
        DrawText(shadow, "The 4 Square", 71, MenuBackground);
        DrawText(title, "The 4 Square", 71, Cream);
        Panel(subtitle, MenuBackground, 21);
        DrawText(subtitle, "LUDO", 26, Color.white);

        Rect boardArea = WideMenu ? new(443, 63, 310, 310) : new(104, 217, 272, 272);
        Panel(new Rect(boardArea.x - 10, boardArea.y - 2, boardArea.width + 20, boardArea.height + 22),
            new Color(0.035f, 0.08f, 0.2f, 0.65f), 24);
        Panel(new Rect(boardArea.x - 10, boardArea.y - 10, boardArea.width + 20, boardArea.height + 20),
            Cream, 24);
        if (board.TryGetComponent(out SpriteRenderer boardArt) && boardArt.sprite != null)
            GUI.DrawTexture(MenuPixels(boardArea), boardArt.sprite.texture);
        DrawTitleDie(new Rect(boardArea.x - 37, boardArea.y + boardArea.height - 95, 90, 90), 3, -15);
        DrawTitleDie(new Rect(boardArea.x + boardArea.width - (WideMenu ? 74 : 43), boardArea.y + 12, 83, 83), 5, 14);
        DrawMenuButton(StartButton, "Let's Start", true);
    }

    private void DrawTitleDie(Rect area, int number, float angle)
    {
        if (faces == null)
            return;
        area = MenuPixels(area);
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, area.center);
        GUI.DrawTextureWithTexCoords(area, faces, new Rect((number - 1) / 6f, 0, 1 / 6f, 1));
        GUI.matrix = old;
    }

    private void DrawSetup()
    {
        Rect panel = WideMenu ? new(10, 11, 760, 344) : new(10, 12, 460, 579);
        Panel(panel, new Color(0.07f, 0.12f, 0.24f, 0.98f), 24);
        Rect heading = WideMenu ? new(26, 14, 726, 50) : new(20, 24, 440, 52);
        DrawText(heading, "Create Match", 45, Cream);
        DrawText(WideMenu ? new Rect(28, 66, 418, 28) : new Rect(24, 82, 432, 27),
            "Players", 23, Color.white, TextAnchor.MiddleLeft);
        for (int i = 0; i < Seats.Length; i++)
            DrawMenuButton(CountOption(i), $"{i + 2}", playerCount == i + 2);

        DrawText(WideMenu ? new Rect(236, 66, 198, 28) : new Rect(240, 82, 214, 27),
            "Tap a seat to switch", 18, Muted, TextAnchor.MiddleRight);
        for (int seat = 0; seat < SeatColors.Length; seat++)
            DrawSeatCard(SeatCard(seat), seat, System.Array.IndexOf(ActiveSeats, seat) >= 0);

        DrawText(WideMenu ? new Rect(486, 78, 260, 38) : new Rect(24, 405, 432, 33),
            "Minutes", 23, Color.white, TextAnchor.MiddleLeft);
        for (int i = 0; i < 6; i++)
        {
            int minutes = (i + 1) * 5;
            DrawMenuButton(DurationOption(i), $"{minutes}", durationMinutes == minutes);
        }
        DrawText(WideMenu ? new Rect(486, 306, 61, 36) : new Rect(24, 546, 70, 38),
            "Dice", 23, Color.white, TextAnchor.MiddleLeft);
        for (int i = 0; i < 2; i++)
        {
            Rect option = DiceOption(i);
            DrawMenuButton(option, string.Empty, diceCount == i + 1);
            if (faces == null)
                continue;
            float center = option.center.x - (i == 0 ? 0 : 14);
            DrawTitleDie(new Rect(center - 15, option.y + 4, 30, 30), 3, 0);
            if (i == 1)
                DrawTitleDie(new Rect(center + 13, option.y + 4, 30, 30), 5, 0);
        }
        DrawMenuButton(BackButton, "Back", false);
        DrawMenuButton(PlayButton, "Play", true);
    }

    private void DrawSeatCard(Rect area, int seat, bool active)
    {
        Color color = SeatColors[seat];
        Panel(area, active ? Color.Lerp(MenuBackground, color, 0.40f) : MenuPanel, 15);
        Panel(new Rect(area.x + 9, area.y + 19, 51, 51), active ? color : Color.Lerp(MenuPanel, color, 0.40f), 25);
        if (active)
        {
            Panel(new Rect(area.x + 28, area.y + 28, 14, 14), MenuBackground, 7);
            Panel(new Rect(area.x + 23, area.y + 44, 24, 15), MenuBackground, 7);
        }
        else
        {
            Fill(MenuPixels(new Rect(area.x + 26, area.y + 43, 17, 3)), Cream);
        }
        DrawText(new Rect(area.x + 71, area.y + area.height / 2 - 26, area.width - 83, 29),
            PlayerColors[seat], 24, active ? Color.white : Muted, TextAnchor.MiddleLeft);
        string role = active ? (aiSeats[seat] ? "AI" : "Human") : "Empty";
        DrawText(new Rect(area.x + 71, area.y + area.height / 2 + 4, area.width - 83, 22),
            role, 17, active && aiSeats[seat] ? Cream : Muted, TextAnchor.MiddleLeft);
    }

    private void DrawMenuButton(Rect area, string label, bool selected)
    {
        Panel(new Rect(area.x, area.y + 3, area.width, area.height), MenuBackground, 13);
        Panel(area, selected ? Cream : new Color(0.20f, 0.29f, 0.48f), 13);
        DrawText(area, label, area.height > 60 ? 29 : 21, selected ? MenuBackground : Color.white);
    }

    private void Panel(Rect area, Color color, float radius)
    {
        GUI.DrawTexture(MenuPixels(area), Texture2D.whiteTexture, ScaleMode.StretchToFill,
            true, 0, color, 0, drawingMenu ? radius * MenuScale : radius);
    }

    private Texture2D MenuBackdrop()
    {
        if (menuBackdrop != null)
            return menuBackdrop;

        const int size = 96;
        menuBackdrop = new Texture2D(size, size, TextureFormat.RGB24, false)
        {
            name = "Ludo menu backdrop",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color[] pixels = new Color[size * size];
        Color indigo = new Color(0.23f, 0.16f, 0.44f);
        Color blue = new Color(0.10f, 0.43f, 0.73f);
        Vector2 glowCenter = new(0.52f, 0.47f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 uv = new(x / (size - 1f), y / (size - 1f));
                float glow = Mathf.Clamp01(1 - Vector2.Distance(uv, glowCenter) * 1.62f);
                Color edge = Color.Lerp(MenuBackground, indigo, uv.y);
                pixels[y * size + x] = Color.Lerp(edge, blue, glow);
            }
        }
        menuBackdrop.SetPixels(pixels);
        menuBackdrop.Apply(false, true);
        return menuBackdrop;
    }

    private static void Fill(Rect area, Color color)
    {
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private void DrawText(Rect area, string label, int fontSize, Color color,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        area = MenuPixels(area);
        if (drawingMenu)
            fontSize = Mathf.Max(1, Mathf.RoundToInt(fontSize * MenuScale));
        menuText ??= new GUIStyle(GUI.skin.label)
        {
            fontStyle = FontStyle.Bold,
            wordWrap = false,
            clipping = TextClipping.Overflow
        };
        menuText.alignment = alignment;
        menuText.fontSize = fontSize;
        GUIContent content = new(label);
        float measuredWidth = menuText.CalcSize(content).x;
        if (measuredWidth > area.width - 8)
            menuText.fontSize = Mathf.Max(1, Mathf.FloorToInt(fontSize * (area.width - 8) / measuredWidth));
        menuText.normal.textColor = color;
        menuText.hover.textColor = color;
        menuText.active.textColor = color;
        menuText.focused.textColor = color;
        GUI.Label(area, content, menuText);
    }

    private void DrawScores()
    {
        float unit = boardCamera.pixelHeight / (2 * boardCamera.orthographicSize);
        foreach (int seat in ActiveSeats)
        {
            Transform profile = playerProfiles[seat];
            if (profile == null)
                continue;
            Vector3 position = boardCamera.WorldToScreenPoint(profile.TransformPoint(new Vector3(-0.94f, -0.31f, 0)));
            Rect label = new(position.x, Screen.height - position.y - unit * 0.11f,
                unit * 1.25f, unit * 0.22f);

            // The shown score counts up to the real one; a change makes it pulse and floats "+N" above.
            shownScores[seat] = Mathf.MoveTowards(shownScores[seat], scores[seat],
                Mathf.Max(30, Mathf.Abs(scores[seat] - shownScores[seat]) * 3) * Time.unscaledDeltaTime);
            float since = Time.unscaledTime - scorePopStart[seat];
            float pulse = since < 0.45f ? Mathf.Sin(since / 0.45f * Mathf.PI) : 0;
            int fontSize = Mathf.Max(9, Mathf.RoundToInt(unit * 0.18f * (1 + 0.35f * pulse)));
            DrawText(label, $"{Mathf.RoundToInt(shownScores[seat])} pts", fontSize,
                Color.Lerp(Cream, HomeColor, pulse), TextAnchor.MiddleLeft);

            if (since < 1.3f)
            {
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.6f, 1.3f, since));
                Rect pop = new(label.x, label.y - unit * (0.2f + 0.35f * since), label.width, label.height);
                DrawText(pop, $"+{scorePopAmount[seat]}", Mathf.Max(10, Mathf.RoundToInt(unit * 0.22f)),
                    new Color(HomeColor.r, HomeColor.g, HomeColor.b, fade), TextAnchor.MiddleLeft);
            }
        }
    }

    private void DrawTimer()
    {
        int seconds = Mathf.Max(0, Mathf.CeilToInt((float)(matchDeadline - Time.unscaledTimeAsDouble)));
        Vector3 center = boardCamera.WorldToScreenPoint(new Vector3(0, 5.75f, 0));
        float unit = boardCamera.pixelHeight / (2 * boardCamera.orthographicSize);
        Rect area = new(center.x - unit * 0.98f, Screen.height - center.y - unit * 0.28f,
            unit * 1.96f, unit * 0.56f);
        Panel(area, MenuBackground, Mathf.Max(4, unit * 0.10f));
        DrawText(area, $"{seconds / 60:00}:{seconds % 60:00}", Mathf.Max(9, Mathf.RoundToInt(unit * 0.42f)),
            seconds <= 30 ? new Color(1f, 0.58f, 0.58f) : Cream);
        int hintSize = Mathf.Max(9, Mathf.RoundToInt(unit * 0.30f));
        if (diceCount == 2 && (phase == MatchPhase.Choose || phase == MatchPhase.Move))
        {
            Rect move = new(area.xMax + unit * 0.08f, area.y, unit * 1.72f, area.height);
            Panel(move, MenuBackground, Mathf.Max(4, unit * 0.10f));
            DrawText(move, $"Move {MoveValue}", hintSize, Cream);
        }
        bool captured = Time.unscaledTime < captureNoticeUntil;
        if (captured || aiSeats[player])
        {
            Rect capture = new(area.xMin - unit * 2.02f, area.y, unit * 1.94f, area.height);
            Panel(capture, MenuBackground, Mathf.Max(4, unit * 0.10f));
            DrawText(capture, captured ? "Captured" : "AI turn", hintSize, Cream);
        }
    }
}
