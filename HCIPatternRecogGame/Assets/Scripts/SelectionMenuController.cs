using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class SelectionMenuController : MonoBehaviour
{
    public AudioClip clickSound;
    private AudioSource audioSource;
    private Transform root;
    private GameObject rulesOverlay;
    private Texture2D blurredTexture;
    private bool transitioning;
    private readonly Color dark = new Color(0.075f, 0.075f, 0.075f);
    private readonly Color blue = new Color(0.19f, 0.31f, 0.47f);

    private void Start()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        foreach (Canvas oldCanvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) oldCanvas.gameObject.SetActive(false);
        foreach (SpriteRenderer sprite in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)) sprite.enabled = false;
        BuildMenu();
    }

    private void BuildMenu()
    {
        GameObject canvasObject = new GameObject("Game Selection Interface", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(780, 440);
        scaler.matchWidthOrHeight = 0.5f;
        root = canvasObject.transform;
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject eventObject = new GameObject("Selection EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            eventObject.AddComponent<InputSystemUIInputModule>();
#else
            eventObject.AddComponent<StandaloneInputModule>();
#endif
        }
        Panel("Outer Frame", root, 0, 0, 780, 440, new Color(0.15f, 0.15f, 0.15f));
        Panel("Header", root, 6, 5, 768, 45, dark);
        Panel("Left Border", root, 6, 47, 386, 389, Color.white);
        Panel("Right Border", root, 388, 47, 387, 389, Color.white);
        Panel("Left Base", root, 7, 51, 380, 385, blue);
        Panel("Right Base", root, 393, 51, 380, 385, blue);
        Panel("Header Cap", root, 261, 46, 263, 28, dark);
        Text("Heading", root, "Game Selection", 250, 11, 282, 44, 31, Color.white);

        Panel("Stroop Art Backing", root, 26, 104, 344, 173, new Color(0.11f, 0.19f, 0.29f));
        Color[] artColors = {new Color(1f, 0.12f, 0.08f), new Color(1f, 0.88f, 0.05f), new Color(0.06f, 0.93f, 0.27f), new Color(0.27f, 0.49f, 1f), new Color(0.75f, 0.17f, 0.94f)};
        string[] artWords = {"RED", "BLUE", "GREEN", "YELLOW", "PURPLE"};
        int[] xpos = {38, 156, 81, 199, 44};
        int[] ypos = {116, 120, 173, 176, 226};
        for (int i = 0; i < 5; i++) Text("Stroop Art " + i, root, artWords[i], xpos[i], ypos[i], i == 3 ? 159 : 140, 44, i == 3 ? 29 : 33, artColors[i], FontStyles.Bold);
        Panel("Stroop Art Tint", root, 27, 104, 344, 173, new Color(0.06f, 0.1f, 0.17f, 0.18f));
        Text("Stroop Test Label", root, "Stroop Test", 45, 277, 306, 40, 30, Color.white);
        Text("Object Game Label", root, "Object Recognition", 411, 210, 342, 51, 29, Color.white);
        Text("Object Coming Soon", root, "COMING SOON", 447, 271, 285, 31, 15, new Color(0.78f, 0.86f, 0.96f));

        GameObject stroopHotspot = Button("Play Stroop Test", root, 8, 76, 379, 353, "", () => GoTo("StroopTest (Finished)"), new Color(1f, 1f, 1f, 0f), 18);
        Text("Stroop Hint", root, "CLICK TO PLAY", 127, 352, 154, 29, 15, Color.white, FontStyles.Bold);
        Button("Stroop Rules", root, 180, 309, 34, 34, "?", () => ShowRules(true), Color.white, 27);
        Button("Object Rules", root, 569, 309, 34, 34, "?", () => ShowRules(false), Color.white, 27);
        Button("Back", root, 24, 371, 86, 45, "Back", () => GoTo("MainMenu"), Color.white, 28);
    }

    private void ShowRules(bool stroop)
    {
        if (rulesOverlay != null || transitioning) return;
        Click();
        StartCoroutine(ShowBlurredRules(stroop));
    }

    private IEnumerator ShowBlurredRules(bool stroop)
    {
        yield return new WaitForEndOfFrame();
        Texture2D screenshot = ScreenCapture.CaptureScreenshotAsTexture();
        int width = 130;
        int height = Mathf.Max(1, Mathf.RoundToInt(width * (float)screenshot.height / screenshot.width));
        blurredTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        blurredTexture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color combined = Color.clear;
                for (int sy = -2; sy <= 2; sy++)
                    for (int sx = -2; sx <= 2; sx++)
                        combined += screenshot.GetPixelBilinear(Mathf.Clamp01((x + 0.5f + sx) / width), Mathf.Clamp01((y + 0.5f + sy) / height));
                blurredTexture.SetPixel(x, y, combined / 25f);
            }
        blurredTexture.Apply();
        Destroy(screenshot);
        rulesOverlay = new GameObject("Blurred Rules Overlay", typeof(RectTransform), typeof(RawImage));
        rulesOverlay.transform.SetParent(root, false);
        Place(rulesOverlay.GetComponent<RectTransform>(), 0, 0, 780, 440);
        RawImage screenImage = rulesOverlay.GetComponent<RawImage>();
        screenImage.texture = blurredTexture;
        screenImage.color = new Color(0.73f, 0.78f, 0.86f, 1f);
        Panel("Rules Shade", rulesOverlay.transform, 0, 0, 780, 440, new Color(0f, 0f, 0f, 0.48f));
        Panel("Rules Outline", rulesOverlay.transform, 115, 65, 550, 314, Color.white);
        Panel("Rules Dialog", rulesOverlay.transform, 120, 70, 540, 304, new Color(0.09f, 0.11f, 0.17f));
        Text("Rules Title", rulesOverlay.transform, stroop ? "HOW TO PLAY: STROOP TEST" : "HOW TO PLAY: OBJECT RECOGNITION", 148, 87, 487, 48, 25, Color.white, FontStyles.Bold);
        string description = stroop
            ? "Say the COLOR of the letters, not the word itself.\n\nEach round has 10 questions. Answer all 10 to reach the next round. Correct answers add time. The timer resets at the start of each round, but later rounds give you less time and smaller bonuses. A wrong answer earns no bonus. Running out of time ends the game.\n\nVoice: red, orange, yellow, green, blue, purple.\nKeyboard testing: R, O, Y, G, B, P."
            : "The Object Recognition game asks you to identify objects shown on screen.\n\nRecognize the object and give the requested answer. This game is still being developed; gameplay and final scoring rules have not been implemented yet.";
        Text("Rules Body", rulesOverlay.transform, description, 151, 146, 476, 164, 18, Color.white, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Button("Close Rules", rulesOverlay.transform, 308, 322, 165, 39, "CLOSE", CloseRules, Color.white, 24);
    }

    private void CloseRules()
    {
        Click();
        if (rulesOverlay != null) Destroy(rulesOverlay);
        rulesOverlay = null;
        if (blurredTexture != null) Destroy(blurredTexture);
        blurredTexture = null;
    }

    private void GoTo(string scene)
    {
        if (transitioning) return;
        transitioning = true;
        Click();
        StartCoroutine(LoadScene(scene));
    }

    private IEnumerator LoadScene(string scene)
    {
        yield return new WaitForSecondsRealtime(0.12f);
        if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
        else { Debug.LogError("Scene is not in the Build Profile Scene List: " + scene); transitioning = false; }
    }

    private void Click() { if (audioSource != null && clickSound != null) audioSource.PlayOneShot(clickSound); }

    private GameObject Panel(string name, Transform parent, float x, float y, float w, float h, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, w, h);
        Image img = obj.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return obj;
    }

    private TMP_Text Text(string name, Transform parent, string value, float x, float y, float w, float h, float size, Color color, FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, w, h);
        TextMeshProUGUI label = obj.GetComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.fontStyle = style;
        label.color = color;
        label.alignment = align;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }

    private GameObject Button(string name, Transform parent, float x, float y, float w, float h, string title, UnityEngine.Events.UnityAction action, Color background, float fontSize)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        obj.transform.SetParent(parent, false);
        Place(obj.GetComponent<RectTransform>(), x, y, w, h);
        obj.GetComponent<Image>().color = background;
        Button button = obj.GetComponent<Button>();
        button.onClick.AddListener(action);
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.86f, 0.9f, 1f, 1f);
        colors.pressedColor = new Color(0.7f, 0.79f, 0.95f, 1f);
        button.colors = colors;
        if (!string.IsNullOrEmpty(title)) Text(name + " Text", obj.transform, title, 0, 0, w, h, fontSize, Color.black);
        return obj;
    }

    private void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }
}
