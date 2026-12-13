using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SceneFader: fades the screen to black, loads the next scene, shows a title card, and fades back in.
// It builds its own black screen in code, so you don't have to add anything to your scenes.
// DontDestroyOnLoad keeps it alive while the next scene loads.
public class SceneFader : MonoBehaviour
{
    public float fadeTime = 0.8f;
    public float titleTime = 1.5f;
    public float irisTime = 0.7f;          // ★ NEW: how long the circle takes to close or open

    static SceneFader instance;

    CanvasGroup group;
    Image background;
    TMPro.TextMeshProUGUI titleText;
    TMPro.TextMeshProUGUI bodyText;
    RectTransform iris;                    // ★ NEW: the round hole (a Mask with the circle sprite)
    RectTransform irisBlack;               // ★ NEW: the black around the hole
    bool busy = false;

    // Finds the fader, or creates one the first time it is needed.
    static SceneFader Get()
    {
        if (instance == null)
        {

            GameObject go = new GameObject("SceneFader");
            instance = go.AddComponent<SceneFader>();
            DontDestroyOnLoad(go);
            instance.BuildScreen();
        }
        return instance;
    }

    public static void FadeToScene(string sceneName, string title)
    {
        SceneFader fader = Get();
        if (!fader.busy)
        {
            fader.StartCoroutine(fader.FadeRoutine(sceneName, title));
        }
    }

    // Shows a big title and text over the game (used by the endings). It stays until a new scene loads.
    public static void ShowCard(string title, string text)
    {
        SceneFader fader = Get();
        fader.StopAllCoroutines();
        fader.busy = false;
        fader.titleText.text = title;
        fader.bodyText.text = text;
        fader.background.color = new Color(0f, 0f, 0f, 0.75f);
        fader.StartCoroutine(fader.Fade(0f, 1f));
    }

    IEnumerator FadeRoutine(string sceneName, string title)
    {
        busy = true;
        titleText.text = "";
        bodyText.text = "";
        background.color = Color.clear;            // ★ CHANGED: the iris does the black now, not the background
        group.alpha = 1f;                          // ★ NEW: show the fader screen at once
        iris.gameObject.SetActive(true);           // ★ NEW

        yield return Iris(true);                   // ★ CHANGED: circle closes to the centre

        background.color = Color.black;            // ★ NEW: fully black while the scene loads
        iris.gameObject.SetActive(false);          // ★ NEW

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
        while (!load.isDone)
        {
            yield return null;                     // wait one frame, then check again
        }

        titleText.text = title;                    // show the title card on the black screen
        yield return new WaitForSecondsRealtime(titleTime);

        titleText.text = "";                       // ★ NEW: hide the title before the circle opens
        background.color = Color.clear;            // ★ NEW
        iris.gameObject.SetActive(true);           // ★ NEW
        yield return Iris(false);                  // ★ CHANGED: circle opens from the centre

        iris.gameObject.SetActive(false);          // ★ NEW: hide the iris again
        group.alpha = 0f;                          // ★ NEW
        background.color = Color.black;            // ★ NEW: put the normal fade back the way it was
        busy = false;
    }

    // ★ NEW: Shrinks (closing = true) or grows the round hole. Uses real time, so it works while paused.
    IEnumerator Iris(bool closing)                                       // ★ NEW
    {                                                                    // ★ NEW
        // The circle must be as wide as the screen's diagonal to cover the corners.
        Vector2 screen = ((RectTransform)transform).rect.size;           // ★ NEW
        float full = screen.magnitude + 20f;                             // ★ NEW: a little extra so no edge shows
        irisBlack.sizeDelta = screen;                                    // ★ NEW: black covers the whole screen

        float t = 0f;                                                    // ★ NEW
        while (t < irisTime)                                             // ★ NEW
        {                                                                // ★ NEW
            t += Time.unscaledDeltaTime;                                 // ★ NEW
            float p = Mathf.Clamp01(t / irisTime);                       // ★ NEW: 0 at the start, 1 at the end
            float size;                                                  // ★ NEW
            if (closing) size = full * (1f - p * p);                     // ★ NEW: ease-in (slow, then fast)
            else size = full * (1f - (1f - p) * (1f - p));               // ★ NEW: ease-out (fast, then slow)
            iris.sizeDelta = new Vector2(size, size);                    // ★ NEW
            yield return null;                                           // ★ NEW
        }                                                                // ★ NEW
    }                                                                    // ★ NEW

    IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        group.alpha = to;
    }

    public static Coroutine FadeOut(string title, string text)
    {
        SceneFader fader = Get();
        fader.titleText.text = title;
        fader.bodyText.text = text;
        fader.background.color = Color.black;
        return fader.StartCoroutine(fader.Fade(0f, 1f));
    }

    public static Coroutine FadeIn()
    {
        return Get().StartCoroutine(Get().FadeInAndClear());
    }

    IEnumerator FadeInAndClear()                                  // ★
    {
        yield return Fade(1f, 0f);
        titleText.text = "";
        bodyText.text = "";
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // If a scene loads some other way (like pressing R), hide any ending card.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!busy && group != null)
        {
            group.alpha = 0f;
        }
    }

    // Makes a Canvas with a full-screen Image and two texts.
    void BuildScreen()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;                 // draw on top of the game UI
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;              // never block clicks on menu buttons

        background = new GameObject("Black").AddComponent<Image>();
        background.transform.SetParent(transform, false);
        Stretch(background.rectTransform, 0f, 1f);

        // ★ NEW: The iris. A Mask shaped like the circle sprite, with black drawn everywhere outside it.
        Image circle = new GameObject("Iris").AddComponent<Image>();     // ★ NEW
        circle.transform.SetParent(transform, false);                    // ★ NEW: added after Black, before the texts
        circle.sprite = Resources.Load<Sprite>("button_round_flat");     // ★ NEW: Kenney circle in Assets/Resources
        Mask mask = circle.gameObject.AddComponent<Mask>();              // ★ NEW
        mask.showMaskGraphic = false;                                    // ★ NEW: the circle itself is never drawn
        iris = circle.rectTransform;                                     // ★ NEW: anchored at the screen centre

        CutoutMaskImage black = new GameObject("IrisBlack").AddComponent<CutoutMaskImage>();  // ★ NEW
        black.transform.SetParent(circle.transform, false);              // ★ NEW
        black.color = Color.black;                                       // ★ NEW
        irisBlack = black.rectTransform;                                 // ★ NEW
        circle.gameObject.SetActive(false);                              // ★ NEW: hidden until a scene change

        titleText = MakeText("Title", 72, 0.5f, 0.75f);
        bodyText = MakeText("Body", 48, 0.35f, 0.6f);
    }

    TMPro.TextMeshProUGUI MakeText(string name, float size, float bottom, float top)
    {
        TMPro.TextMeshProUGUI text = new GameObject(name).AddComponent<TMPro.TextMeshProUGUI>();
        text.transform.SetParent(transform, false);
        Stretch(text.rectTransform, bottom, top);
        text.fontSize = size;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = Color.white;
        text.text = "";
        return text;
    }

    void Stretch(RectTransform rt, float bottom, float top)
    {
        rt.anchorMin = new Vector2(0.1f, bottom);
        rt.anchorMax = new Vector2(0.9f, top);
        if (bottom == 0f && top == 1f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
        }
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
