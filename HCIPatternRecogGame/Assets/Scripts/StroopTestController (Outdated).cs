using System;
using System.Collections.Concurrent;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class StroopTestController : MonoBehaviour
{
    [Header("Round settings")]
    [Min(1)] public int questionsPerRound = 10;
    [Min(0.5f)] public float secondsPerQuestion = 5f;
    [Range(1, 6)] public int speedBars = 3;
    public bool allowKeyboardTesting = true;

    private readonly string[] words = { "RED", "BLUE", "GREEN", "YELLOW" };
    private readonly Color[] inkColors = {
        new Color(0.98f, 0.31f, 0.35f),
        new Color(0.34f, 0.68f, 1.00f),
        new Color(0.38f, 0.90f, 0.51f),
        new Color(1.00f, 0.87f, 0.28f)
    };
    private int correctInk, question, correct, incorrect, missed;
    private float timeRemaining;
    private bool playing;
    private int lastWord = -1, lastInk = -1;
    private TMP_Text wordLabel, timeLabel, questionLabel, roundLabel, scoreLabel, feedbackLabel, instructionLabel;
    private Image[] bars;
    private GameObject resultsOverlay;
    private readonly ConcurrentQueue<string> recognizedWords = new ConcurrentQueue<string>();

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private KeywordRecognizer recognizer;
#endif

    private void Start()
    {
        BuildUI();
        BeginRound();
        StartListening();
    }

    private void Update()
    {
        if (KeyDown("escape")) ReturnToMenu();

        if (!playing) return;

        // Read words recognized by the speech engine on the Unity main thread.
        while (recognizedWords.TryDequeue(out string heard))
        {
            if (playing) SubmitAnswer(heard);
        }

        if (allowKeyboardTesting)
        {
            if (KeyDown("r")) SubmitAnswer("red");
            else if (KeyDown("b")) SubmitAnswer("blue");
            else if (KeyDown("g")) SubmitAnswer("green");
            else if (KeyDown("y")) SubmitAnswer("yellow");
        }

        if (!playing) return;
        timeRemaining -= Time.deltaTime;
        timeLabel.text = $"{Mathf.Max(0f, timeRemaining):0.0}s";
        if (timeRemaining <= 0f)
        {
            missed++;
            Debug.Log($"Stroop: time expired. Correct ink: {words[correctInk]}");
            NextQuestion("Time's up!");
        }
    }

    private bool KeyDown(string key)
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        if (keyboard == null) return false;
        switch (key)
        {
            case "escape": return keyboard.escapeKey.wasPressedThisFrame;
            case "r": return keyboard.rKey.wasPressedThisFrame;
            case "b": return keyboard.bKey.wasPressedThisFrame;
            case "g": return keyboard.gKey.wasPressedThisFrame;
            case "y": return keyboard.yKey.wasPressedThisFrame;
        }
        return false;
#else
        switch (key)
        {
            case "escape": return Input.GetKeyDown(KeyCode.Escape);
            case "r": return Input.GetKeyDown(KeyCode.R);
            case "b": return Input.GetKeyDown(KeyCode.B);
            case "g": return Input.GetKeyDown(KeyCode.G);
            case "y": return Input.GetKeyDown(KeyCode.Y);
        }
        return false;
#endif
    }

    private void StartListening()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            recognizer = new KeywordRecognizer(new[] { "red", "blue", "green", "yellow" }, ConfidenceLevel.Medium);
            recognizer.OnPhraseRecognized += HeardWord;
            recognizer.Start();
            Debug.Log("Stroop voice input active: red, blue, green, yellow.");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not start Windows voice recognition: " + ex.Message);
            if (feedbackLabel != null) feedbackLabel.text = "Microphone unavailable — use R / B / G / Y";
        }
#else
        Debug.LogWarning("KeywordRecognizer works on Windows. Keyboard testing remains available.");
        if (feedbackLabel != null) feedbackLabel.text = "Voice input requires Windows — use R / B / G / Y";
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private void HeardWord(PhraseRecognizedEventArgs args)
    {
        recognizedWords.Enqueue(args.text.ToLowerInvariant().Trim());
    }
#endif

    private void BeginRound()
    {
        question = 0;
        correct = incorrect = missed = 0;
        lastWord = lastInk = -1;
        playing = true;
        if (resultsOverlay != null) Destroy(resultsOverlay);
        roundLabel.text = "ROUND 1";
        ShowQuestion();
    }

    private void ShowQuestion()
    {
        if (question >= questionsPerRound) { FinishRound(); return; }

        int wordIndex = UnityEngine.Random.Range(0, words.Length);
        int inkIndex = UnityEngine.Random.Range(0, inkColors.Length);
        // Ensure the previous combination does not repeat immediately.
        if (wordIndex == lastWord && inkIndex == lastInk)
            inkIndex = (inkIndex + 1) % inkColors.Length;
        lastWord = wordIndex;
        lastInk = inkIndex;
        correctInk = inkIndex;
        wordLabel.text = words[wordIndex];
        wordLabel.color = inkColors[inkIndex];
        timeRemaining = secondsPerQuestion;
        timeLabel.text = $"{timeRemaining:0.0}s";
        questionLabel.text = $"{question + 1}/{questionsPerRound}";
        scoreLabel.text = $"CORRECT  {correct}";
        instructionLabel.text = "SAY THE COLOR OF THE LETTERS";
        feedbackLabel.text = "Listening...  (R / B / G / Y to test)";
    }

    private void SubmitAnswer(string response)
    {
        if (!playing) return;
        string answer = response.Trim().ToUpperInvariant();
        if (Array.IndexOf(words, answer) < 0) return;
        bool isCorrect = answer == words[correctInk];
        if (isCorrect) correct++;
        else incorrect++;
        Debug.Log($"Stroop: said {answer}; ink {words[correctInk]}; {(isCorrect ? "correct" : "incorrect")}");
        NextQuestion(isCorrect ? "Correct!" : "Incorrect!");
    }

    private void NextQuestion(string feedback)
    {
        question++;
        feedbackLabel.text = feedback;
        // Clear queued speech from the previous question so it cannot answer the next one.
        while (recognizedWords.TryDequeue(out _)) { }
        if (question >= questionsPerRound) FinishRound();
        else ShowQuestion();
    }

    private void FinishRound()
    {
        playing = false;
        wordLabel.text = "DONE!";
        wordLabel.color = Color.white;
        timeLabel.text = "0.0s";
        questionLabel.text = $"{questionsPerRound}/{questionsPerRound}";
        scoreLabel.text = $"CORRECT  {correct}";
        feedbackLabel.text = "Round complete";
        resultsOverlay = Panel("Results", new Color(0.11f, 0.14f, 0.20f, 0.97f),
            new Vector2(0.27f, 0.22f), new Vector2(0.91f, 0.79f), transformRoot);
        Label("ResultTitle", "ROUND COMPLETE", 50, Color.white, resultsOverlay.transform,
            new Vector2(0.05f, 0.69f), new Vector2(0.95f, 0.9f), FontStyles.Bold);
        Label("ResultStats", $"Correct: {correct}     Incorrect: {incorrect}     Timed out: {missed}",
            28, Color.white, resultsOverlay.transform, new Vector2(0.05f, 0.43f), new Vector2(0.95f, 0.65f));
        MakeButton("Try Again", resultsOverlay.transform, new Vector2(0.15f, 0.12f),
            new Vector2(0.47f, 0.32f), BeginRound);
        MakeButton("Main Menu", resultsOverlay.transform, new Vector2(0.53f, 0.12f),
            new Vector2(0.85f, 0.32f), ReturnToMenu);
    }

    private Transform transformRoot;

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("Stroop Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        transformRoot = canvasObj.transform;

        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var eventObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            eventObj.AddComponent<InputSystemUIInputModule>();
#else
            eventObj.AddComponent<StandaloneInputModule>();
#endif
        }

        Panel("Background", new Color(0.09f, 0.11f, 0.16f), Vector2.zero, Vector2.one, transformRoot);
        Transform sidebar = Panel("Sidebar", new Color(0.16f, 0.19f, 0.26f),
            new Vector2(0.02f, 0.04f), new Vector2(0.29f, 0.96f), transformRoot).transform;
        Transform center = Panel("Word Area", new Color(0.24f, 0.19f, 0.23f),
            new Vector2(0.31f, 0.04f), new Vector2(0.98f, 0.96f), transformRoot).transform;
        roundLabel = Label("Round", "ROUND 1", 42, Color.white, sidebar,
            new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.97f), FontStyles.Bold);
        Label("Speed caption", "SPEED", 30, Color.white, sidebar,
            new Vector2(0.09f, 0.70f), new Vector2(0.92f, 0.77f));
        bars = new Image[6];
        for (int i = 0; i < bars.Length; i++)
        {
            GameObject bar = Panel("Speed " + i, i < speedBars ? new Color(0.35f, 0.72f, 1f) :
                new Color(0.32f, 0.35f, 0.41f), new Vector2(0.10f + i * 0.135f, 0.64f),
                new Vector2(0.21f + i * 0.135f, 0.685f), sidebar);
            bars[i] = bar.GetComponent<Image>();
        }
        Label("Time caption", "TIME", 30, Color.white, sidebar,
            new Vector2(0.09f, 0.51f), new Vector2(0.58f, 0.57f));
        timeLabel = Label("Timer", "5.0s", 33, Color.white, sidebar,
            new Vector2(0.55f, 0.51f), new Vector2(0.92f, 0.57f), FontStyles.Bold);
        Label("Question caption", "QUESTIONS", 28, Color.white, sidebar,
            new Vector2(0.09f, 0.40f), new Vector2(0.68f, 0.46f));
        questionLabel = Label("Progress", "1/10", 28, Color.white, sidebar,
            new Vector2(0.65f, 0.40f), new Vector2(0.94f, 0.46f), FontStyles.Bold);
        scoreLabel = Label("Score", "CORRECT  0", 29, new Color(0.62f, 0.90f, 0.71f), sidebar,
            new Vector2(0.07f, 0.29f), new Vector2(0.93f, 0.36f), FontStyles.Bold);
        MakeButton("QUIT", sidebar, new Vector2(0.08f, 0.055f), new Vector2(0.56f, 0.15f), ReturnToMenu);
        instructionLabel = Label("Instructions", "SAY THE COLOR OF THE LETTERS", 31, Color.white, center,
            new Vector2(0.05f, 0.85f), new Vector2(0.95f, 0.96f), FontStyles.Bold);
        wordLabel = Label("Stroop Word", "BLUE", 154, Color.yellow, center,
            new Vector2(0.04f, 0.21f), new Vector2(0.96f, 0.79f), FontStyles.Bold);
        feedbackLabel = Label("Feedback", "Listening...", 27, new Color(0.88f, 0.87f, 0.90f), center,
            new Vector2(0.07f, 0.065f), new Vector2(0.93f, 0.18f));
    }

    private GameObject Panel(string name, Color color, Vector2 min, Vector2 max, Transform parent)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        var rect = (RectTransform)obj.transform;
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return obj;
    }

    private TMP_Text Label(string name, string content, float size, Color color, Transform parent,
        Vector2 min, Vector2 max, FontStyles style = FontStyles.Normal)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var rect = (RectTransform)obj.transform;
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var label = obj.GetComponent<TextMeshProUGUI>();
        label.text = content;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = Mathf.Min(18, size);
        label.fontSizeMax = size;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private void MakeButton(string title, Transform parent, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction click)
    {
        var obj = new GameObject(title + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);
        var rect = (RectTransform)obj.transform;
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        obj.GetComponent<Image>().color = new Color(0.34f, 0.41f, 0.56f);
        obj.GetComponent<Button>().onClick.AddListener(click);
        Label(title + " Label", title, 27, Color.white, obj.transform,
            new Vector2(0.02f, 0.05f), new Vector2(0.98f, 0.95f), FontStyles.Bold);
    }

    public void ReturnToMenu()
    {
        if (Application.CanStreamedLevelBeLoaded("MainMenu"))
            SceneManager.LoadScene("MainMenu");
        else
            Debug.LogWarning("Add the MainMenu scene to your build's scene list to enable Quit.");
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
