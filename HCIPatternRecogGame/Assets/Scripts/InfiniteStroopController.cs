using System;
using System.Collections.Concurrent;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class InfiniteStroopController : MonoBehaviour
{
    [Header("Round and time balance")]
    [Min(1)] public int questionsPerRound = 10;
    [Min(1f)] public float firstRoundSeconds = 15f;
    [Min(0.1f)] public float secondsLostPerRound = 0.65f;
    [Min(1f)] public float minimumRoundSeconds = 5f;
    [Min(0f)] public float firstRoundCorrectBonus = 2.8f;
    [Min(0f)] public float bonusLostPerRound = 0.12f;
    [Min(0f)] public float minimumCorrectBonus = 0.35f;
    public bool allowKeyboardTesting = true;
    [Header("Sounds from Assets/Sounds")]
    public AudioClip clickSound;
    public AudioClip correctSound;
    public AudioClip incorrectSound;

    private static readonly string[] Words = { "Red", "Orange", "Yellow", "Green", "Blue", "Purple", "Gray", "White", "Black" };
    private static readonly string[] ColorNames = { "Red", "Orange", "Yellow", "Green", "Blue", "Purple" };
    private static readonly Color[] Colors = {
        new Color(1f, 0.055f, 0.035f),
        new Color(1f, 0.49f, 0.02f),
        new Color(1f, 0.97f, 0.02f),
        new Color(0.02f, 0.94f, 0.18f),
        new Color(0.05f, 0.20f, 1f),
        new Color(0.64f, 0.04f, 0.88f)
    };
    private static readonly Color[] MeterColors = {
        new Color(0.02f, 1f, 0.05f), new Color(0.69f, 1f, 0f),
        new Color(1f, 0.98f, 0f), new Color(1f, 0.48f, 0.01f), new Color(1f, 0.04f, 0.03f)
    };

    private TMP_Text roundText;
    private TMP_Text timeText;
    private TMP_Text questionText;
    private TMP_Text wordText;
    private TMP_Text pointerText;
    private Image colorPanel;
    private GameObject gameOverPanel;
    private AudioSource audioSource;
    private readonly ConcurrentQueue<string> heardWords = new ConcurrentQueue<string>();
    private int round = 1;
    private int answered;
    private int correctTotal;
    private int correctThisRound;
    private int inkIndex;
    private int lastWordIndex = -1;
    private int lastInkIndex = -1;
    private int lastBackgroundIndex = -1;
    private float remaining;
    private float answerLockUntil;
    private bool gameOver;
    private bool listening;
    private bool quitConfirmationOpen;
    private GameObject quitConfirmationPanel;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private KeywordRecognizer recognizer;
#endif

    private void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        BuildInterface();
        BeginGame();
        StartListening();
    }

    private void BeginGame()
    {
        round = 1;
        correctTotal = 0;
        lastWordIndex = -1;
        lastInkIndex = -1;
        lastBackgroundIndex = -1;
        gameOver = false;
        quitConfirmationOpen = false;
        if (quitConfirmationPanel != null) { Destroy(quitConfirmationPanel); quitConfirmationPanel = null; }
        if (gameOverPanel != null) { Destroy(gameOverPanel); gameOverPanel = null; }
        BeginRound();
    }

    private float RoundSeconds()
    {
        return Mathf.Max(minimumRoundSeconds, firstRoundSeconds - (round - 1) * secondsLostPerRound);
    }

    private float CorrectBonus()
    {
        return Mathf.Max(minimumCorrectBonus, firstRoundCorrectBonus - (round - 1) * bonusLostPerRound);
    }

    private void BeginRound()
    {
        answered = 0;
        correctThisRound = 0;
        remaining = RoundSeconds();
        roundText.text = "Round " + round;
        int level = round <= 2 ? 0 : round <= 4 ? 1 : round <= 6 ? 2 : round <= 8 ? 3 : 4;
        pointerText.rectTransform.anchoredPosition = new Vector2(127f + level * 27f, -113f);
        ClearSpeechQueue();
        ShowNewQuestion();
        Play(clickSound);
    }

    private void ShowNewQuestion()
    {
        int word = UnityEngine.Random.Range(0, Words.Length);
        inkIndex = UnityEngine.Random.Range(0, Colors.Length);
        int background = UnityEngine.Random.Range(0, Colors.Length);
        if (background == inkIndex) background = (background + 1) % Colors.Length;
        if (word == lastWordIndex && inkIndex == lastInkIndex && background == lastBackgroundIndex)
            background = (background + 1) % Colors.Length;
        if (background == inkIndex) background = (background + 1) % Colors.Length;
        lastWordIndex = word;
        lastInkIndex = inkIndex;
        lastBackgroundIndex = background;
        wordText.text = Words[word];
        wordText.color = Colors[inkIndex];
        colorPanel.color = Colors[background];
        questionText.text = (answered + 1) + "/" + questionsPerRound;
    }

    private void Update()
    {
        if (Down(KeyCode.Escape)) { if (quitConfirmationOpen) CloseQuitConfirmation(); else OpenQuitConfirmation(); return; }
        if (quitConfirmationOpen) { ClearSpeechQueue(); return; }
        if (gameOver)
        {
            if (Down(KeyCode.Return) || Down(KeyCode.Space)) BeginGame();
            return;
        }

        remaining -= Time.deltaTime;
        if (remaining <= 0f)
        {
            remaining = 0f;
            timeText.text = "0.00s";
            EndGame();
            return;
        }
        timeText.text = remaining.ToString("0.00") + "s";

        if (Time.unscaledTime < answerLockUntil)
        {
            ClearSpeechQueue();
            return;
        }
        while (heardWords.TryDequeue(out string heard))
        {
            if (TryAnswer(heard)) break;
        }
        if (allowKeyboardTesting && !gameOver && Time.unscaledTime >= answerLockUntil)
        {
            if (Down(KeyCode.R)) TryAnswer("red");
            else if (Down(KeyCode.O)) TryAnswer("orange");
            else if (Down(KeyCode.Y)) TryAnswer("yellow");
            else if (Down(KeyCode.G)) TryAnswer("green");
            else if (Down(KeyCode.B)) TryAnswer("blue");
            else if (Down(KeyCode.P)) TryAnswer("purple");
        }
    }

    private bool TryAnswer(string value)
    {
        if (gameOver || Time.unscaledTime < answerLockUntil || string.IsNullOrWhiteSpace(value)) return false;
        int answer = Array.FindIndex(ColorNames, c => string.Equals(c, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (answer < 0) return false;
        bool correct = answer == inkIndex;
        if (correct)
        {
            correctThisRound++;
            correctTotal++;
            remaining += CorrectBonus();
            Play(correctSound);
        }
        else Play(incorrectSound);

        answered++;
        ClearSpeechQueue();
        answerLockUntil = Time.unscaledTime + 0.18f;
        if (answered >= questionsPerRound)
        {
            round++;
            BeginRound();
        }
        else ShowNewQuestion();
        return true;
    }

    private void EndGame()
    {
        if (gameOver) return;
        gameOver = true;
        ClearSpeechQueue();
        Play(incorrectSound);
        Transform root = GameObject.Find("Infinite Stroop Canvas").transform;
        gameOverPanel = MakePanel("Game Over Overlay", root, 0, 0, 780, 440, new Color(0f, 0f, 0f, 0.88f));
        AddText("Game Over Title", gameOverPanel.transform, "GAME OVER", 280, 92, 440, 72, 51, Color.white, FontStyles.Bold);
        AddText("Game Over Details", gameOverPanel.transform,
            "Reached Round " + round + "     |     Correct answers: " + correctTotal + "\n" +
            "Completed questions in final round: " + answered + "/" + questionsPerRound,
            140, 190, 500, 78, 22, Color.white);
        MakeButton("PLAY AGAIN", gameOverPanel.transform, 264, 313, 250, 57, BeginGame);
    }

    private void StartListening()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            recognizer = new KeywordRecognizer(new[] { "red", "orange", "yellow", "green", "blue", "purple" }, ConfidenceLevel.Medium);
            recognizer.OnPhraseRecognized += HeardWord;
            recognizer.Start();
            listening = true;
        }
        catch (Exception ex)
        {
            listening = false;
            Debug.LogWarning("Stroop microphone unavailable. R/O/Y/G/B/P keyboard controls remain available. " + ex.Message);
        }
#else
        Debug.LogWarning("Speech recognition requires Windows; R/O/Y/G/B/P keyboard controls remain available.");
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private void HeardWord(PhraseRecognizedEventArgs args)
    {
        heardWords.Enqueue(args.text);
    }
#endif

    private void ClearSpeechQueue()
    {
        while (heardWords.TryDequeue(out _)) { }
    }

    private bool Down(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return false;
        switch (key)
        {
            case KeyCode.Escape: return keyboard.escapeKey.wasPressedThisFrame;
            case KeyCode.Return: return keyboard.enterKey.wasPressedThisFrame;
            case KeyCode.Space: return keyboard.spaceKey.wasPressedThisFrame;
            case KeyCode.R: return keyboard.rKey.wasPressedThisFrame;
            case KeyCode.O: return keyboard.oKey.wasPressedThisFrame;
            case KeyCode.Y: return keyboard.yKey.wasPressedThisFrame;
            case KeyCode.G: return keyboard.gKey.wasPressedThisFrame;
            case KeyCode.B: return keyboard.bKey.wasPressedThisFrame;
            case KeyCode.P: return keyboard.pKey.wasPressedThisFrame;
            default: return false;
        }
#else
        return Input.GetKeyDown(key);
#endif
    }

    private void Play(AudioClip clip)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip);
    }

    public void ReturnToMenu()
    {
        OpenQuitConfirmation();
    }

    private void OpenQuitConfirmation()
    {
        if (quitConfirmationOpen) return;
        Play(clickSound);
        quitConfirmationOpen = true;
        ClearSpeechQueue();
        Transform root = GameObject.Find("Infinite Stroop Canvas").transform;
        quitConfirmationPanel = MakePanel("Quit Confirmation Overlay", root, 0, 0, 780, 440, new Color(0f, 0f, 0f, 0.8f));
        MakePanel("Confirmation Border", quitConfirmationPanel.transform, 150, 115, 480, 220, Color.white);
        MakePanel("Confirmation Interior", quitConfirmationPanel.transform, 155, 120, 470, 210, new Color(0.075f, 0.075f, 0.075f));
        AddText("Confirmation Header", quitConfirmationPanel.transform, "QUIT STROOP TEST?", 175, 140, 430, 55, 32, Color.white);
        AddText("Confirmation Detail", quitConfirmationPanel.transform, "Your current run will be lost.", 175, 197, 430, 43, 22, Color.white);
        MakeButton("CANCEL", quitConfirmationPanel.transform, 183, 260, 187, 47, CloseQuitConfirmation);
        MakeButton("YES, QUIT", quitConfirmationPanel.transform, 411, 260, 187, 47, ConfirmQuit);
    }

    private void CloseQuitConfirmation()
    {
        Play(clickSound);
        quitConfirmationOpen = false;
        if (quitConfirmationPanel != null) Destroy(quitConfirmationPanel);
        quitConfirmationPanel = null;
        ClearSpeechQueue();
        answerLockUntil = Time.unscaledTime + 0.3f;
    }

    private void ConfirmQuit()
    {
        Play(clickSound);
        if (Application.CanStreamedLevelBeLoaded("PlaySelectionMenu")) SceneManager.LoadScene("PlaySelectionMenu");
        else Debug.LogError("Add PlaySelectionMenu to the Build Profile Scene List.");
    }

    private void BuildInterface()
    {
        GameObject canvasObj = new GameObject("Infinite Stroop Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(780, 440);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasObj.transform;
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject events = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }
        Color frame = new Color(0.16f, 0.16f, 0.16f);
        Color surface = new Color(0.075f, 0.075f, 0.075f);
        MakePanel("Frame", root, 0, 0, 780, 440, frame);
        MakePanel("Top Bar", root, 4, 5, 772, 45, surface);
        AddText("Title", root, "Stroop Test", 295, 12, 220, 34, 29, Color.white);
        MakePanel("Left Sidebar", root, 7, 53, 274, 384, surface);
        MakePanel("Round Border", root, 7, 47, 274, 66, Color.white);
        MakePanel("Round Interior", root, 12, 52, 264, 56, surface);
        roundText = AddText("Round", root, "Round 1", 25, 58, 239, 43, 30, Color.white);
        MakePanel("Speed Border", root, 122, 137, 151, 38, Color.white);
        MakePanel("Speed Background", root, 126, 141, 143, 30, new Color(0.28f, 0.28f, 0.28f));
        AddText("Speed Label", root, "Speed", 15, 139, 99, 39, 29, Color.white, FontStyles.Normal, TextAlignmentOptions.Left);
        for (int i = 0; i < 5; i++) MakePanel("Meter " + (i + 1), root, 130 + i * 27, 145, 22, 23, MeterColors[i]);
        pointerText = AddText("Speed Pointer", root, "▼", 126, 103, 29, 24, 25, Color.white);
        MakePanel("Time Display", root, 122, 181, 151, 36, new Color(0.78f, 0.78f, 0.78f));
        AddText("Time Label", root, "Time", 22, 179, 99, 37, 29, Color.white, FontStyles.Normal, TextAlignmentOptions.Left);
        timeText = AddText("Time Value", root, "15.00s", 125, 181, 143, 35, 29, new Color(0.07f, 0.46f, 0.97f));
        MakePanel("Questions Display", root, 181, 225, 92, 35, new Color(0.78f, 0.78f, 0.78f));
        AddText("Questions Label", root, "Questions", 22, 225, 162, 35, 29, Color.white, FontStyles.Normal, TextAlignmentOptions.Left);
        questionText = AddText("Questions Value", root, "1/10", 184, 225, 86, 35, 29, new Color(0.07f, 0.46f, 0.97f));
        MakeButton("Quit", root, 24, 371, 87, 44, ReturnToMenu);
        MakePanel("Arena White Border", root, 280, 48, 497, 389, Color.white);
        colorPanel = MakePanel("Color Background", root, 286, 53, 490, 383, Color.yellow).GetComponent<Image>();
        MakePanel("Stepped Tab", root, 499, 48, 278, 5, Color.white);
        wordText = AddText("Color Word", root, "Green", 310, 179, 430, 139, 70, Color.blue);
    }

    private GameObject MakePanel(string name, Transform parent, float x, float y, float w, float h, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, w, h);
        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return obj;
    }

    private TMP_Text AddText(string name, Transform parent, string content, float x, float y, float w, float h, float size, Color color,
        FontStyles style = FontStyles.Normal, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, w, h);
        TextMeshProUGUI text = obj.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.enableAutoSizing = true;
        text.fontSizeMin = 17;
        text.fontSizeMax = size;
        text.raycastTarget = false;
        return text;
    }

    private void MakeButton(string title, Transform parent, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
    {
        GameObject background = new GameObject(title + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        background.transform.SetParent(parent, false);
        Place(background.GetComponent<RectTransform>(), x, y, w, h);
        background.GetComponent<Image>().color = Color.white;
        background.GetComponent<Button>().onClick.AddListener(action);
        AddText(title + " Caption", background.transform, title, 0, 0, w, h, 28, new Color(0.07f, 0.07f, 0.07f));
    }

    private void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    private void OnDisable()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (recognizer != null)
        {
            recognizer.OnPhraseRecognized -= HeardWord;
            if (recognizer.IsRunning) recognizer.Stop();
            recognizer.Dispose();
            recognizer = null;
        }
#endif
    }
}
