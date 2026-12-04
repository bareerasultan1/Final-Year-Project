using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed partial class LudoDice : MonoBehaviour
{
    private const float RollDuration = 0.72f;
    private const float FaceInterval = 0.075f;
    private const float BoardHalfWidth = 4.5f;
    private const float MinimumCameraSize = 5.86f;

    [SerializeField] private Texture2D faces;
    [SerializeField] private Transform board;
    [SerializeField] private Transform[] tokenObjects;

    private readonly Transform[] playerProfiles = new Transform[PlayerColors.Length];
    private Camera boardCamera;
    private float rollStart = float.NegativeInfinity;
    private bool rolling;
    private readonly int[] targetFaces = new int[2];
    private readonly int[] visibleFaces = { 1, 1 };
    private bool rolledSix;
    private int result;
    private int animationStep;

    public int Result => result;

    private void Awake()
    {
        boardCamera = GetComponent<Camera>();
        InitializeAudio();
        InitializeMatch();
        for (int i = 0; i < playerProfiles.Length; i++)
            playerProfiles[i] = board?.Find($"{PlayerColors[i]} Player Profile");
        if (enabled)
            board.gameObject.SetActive(false);
    }

    private void Update()
    {
        boardCamera.orthographicSize = Mathf.Max(MinimumCameraSize, BoardHalfWidth / boardCamera.aspect);
        if (screen != GameScreen.Match)
        {
            if (TryGetPointer(out Vector2 menuPointer))
                HandleMenuPointer(menuPointer);
            return;
        }

        if (Time.unscaledTimeAsDouble >= matchDeadline)
        {
            EndGame(DetermineTimedWinner(), true);
            return;
        }

        UpdateCountdownCue();
        if (rolling)
        {
            float elapsed = Time.unscaledTime - rollStart;
            if (elapsed >= RollDuration)
            {
                rolling = false;
                result = 0;
                rolledSix = false;
                for (int i = 0; i < diceCount; i++)
                {
                    visibleFaces[i] = targetFaces[i];
                    result += targetFaces[i];
                    rolledSix |= targetFaces[i] == 6;
                }
                PlayCue(Cue.Land);
                ResolveRoll();
                return;
            }

            int step = Mathf.FloorToInt(elapsed / FaceInterval);
            if (step != animationStep)
            {
                animationStep = step;
                for (int i = 0; i < diceCount; i++)
                    visibleFaces[i] = 1 + (visibleFaces[i] + Random.Range(0, 5)) % 6;
            }

            return;
        }

        if (aiSeats[player])
        {
            UpdateAiTurn();
            return;
        }

        if (decidingToken >= 0)
        {
            if (TryGetPointer(out Vector2 choice))
                HandleDecision(choice);
            return;
        }

        if (phase == MatchPhase.Choose && TryAutoMove())
            return;

        if (!TryGetPointer(out Vector2 pointer))
            return;

        if (phase == MatchPhase.Choose)
        {
            if (TryPickNumber(pointer))
                return;
            if (diceCount == 2 && DiceRect().Contains(pointer))
            {
                for (int i = 0; i < diceCount; i++)
                    if (DieFaceRect(i).Contains(pointer) && i != selectedDie && SelectLegalDie(i))
                        PlayCue(Cue.Select);
            }
            else
            {
                ChooseToken(pointer);
            }
            return;
        }

        if (phase == MatchPhase.Roll && DiceRect().Contains(pointer))
            StartRoll();
    }

    private void StartRoll()
    {
        for (int i = 0; i < diceCount; i++)
            targetFaces[i] = Random.Range(1, 7);
        animationStep = -1;
        rollStart = Time.unscaledTime;
        rolling = true;
        PlayCue(Cue.Roll);
    }

    private static bool TryGetPointer(out Vector2 pointer)
    {
        var touch = Touchscreen.current?.primaryTouch;
        if (touch != null && touch.press.wasPressedThisFrame)
        {
            pointer = ToGuiPoint(touch.position.ReadValue());
            return true;
        }

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            pointer = ToGuiPoint(mouse.position.ReadValue());
            return true;
        }

        pointer = default;
        return false;
    }

    private Rect DiceRect()
    {
        Transform profile = playerProfiles[player];
        Vector3 anchor = profile != null
            ? profile.TransformPoint(new Vector3(diceCount == 1 ? 1.49f : 1.18f, 0, 0))
            : new Vector3(-2.55f, -5.68f, 0);
        Vector3 center = boardCamera.WorldToScreenPoint(anchor);
        float size = boardCamera.pixelHeight / (2 * boardCamera.orthographicSize) * 0.86f;
        float width = diceCount == 1 ? size : size * 1.76f;
        return new Rect(center.x - width / 2, Screen.height - center.y - size / 2, width, size);
    }

    private Rect DieFaceRect(int index)
    {
        Rect group = DiceRect();
        float size = diceCount == 1 ? group.height : group.height * 0.83f;
        float gap = group.width - size * diceCount;
        return new Rect(group.x + index * (size + gap), group.center.y - size / 2, size, size);
    }

    private static Vector2 ToGuiPoint(Vector2 screenPoint)
    {
        return new Vector2(screenPoint.x, Screen.height - screenPoint.y);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint)
            return;
        if (screen != GameScreen.Match)
        {
            DrawMenu();
            return;
        }

        DrawTimer();
        DrawScores();
        DrawHomePop();
        DrawTokenLevels();
        if (faces == null)
            return;

        for (int i = 0; i < diceCount; i++)
        {
            Rect face = DieFaceRect(i);
            Color previousColor = GUI.color;
            if (diceCount == 2 && phase == MatchPhase.Choose)
            {
                if (i == selectedDie)
                    Panel(new Rect(face.x - 2, face.y - 2, face.width + 4, face.height + 4), Cream, 5);
                else if ((pendingDice & (1 << i)) == 0)
                    GUI.color = new Color(1, 1, 1, 0.35f);
            }
            Matrix4x4 matrix = GUI.matrix;
            if (rolling)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - rollStart) / RollDuration);
                face.y -= Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 2)) * face.height * 0.22f;
                GUIUtility.RotateAroundPivot(progress * (i == 0 ? 360f : -360f), face.center);
            }

            GUI.DrawTextureWithTexCoords(face, faces, new Rect((visibleFaces[i] - 1) / 6f, 0, 1 / 6f, 1));
            GUI.matrix = matrix;
            GUI.color = previousColor;
        }
        DrawTokenHighlights();
        DrawNumberPicker();
        DrawDecision();
    }
}
