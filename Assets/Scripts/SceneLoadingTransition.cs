using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Reusable console loading overlay shared by Title, Song Select and Mouse.
/// Does not create another scene or modify any scene's authored UI.
/// </summary>
[DisallowMultipleComponent]
public sealed class SceneLoadingTransition : MonoBehaviour
{
    private static SceneLoadingTransition current;

    private Canvas loadingCanvas;
    private CanvasGroup overlayGroup;
    private RectTransform barFill;
    private TMP_Text progressText;
    private Coroutine running;

    private const float MinimumVisibleSeconds = 0.8f;
    private const float FadeSeconds = 0.2f;

    public static bool IsLoading => current != null && current.running != null;

    /// <summary>Begin a scene change with a reusable loading screen.</summary>
    public static bool Load(string sceneName)
    {
        if (IsLoading)
            return false;

        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneLoading] Scene is not available in Build Settings: " +
                sceneName);
            return false;
        }

        EnsureInstance();

        current.running = current.StartCoroutine(current.ChangeScene(sceneName));
        return true;
    }

    private static void EnsureInstance()
    {
        if (current != null) return;
        GameObject root = new GameObject("SceneLoadingTransition",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(CanvasGroup));
        current = root.AddComponent<SceneLoadingTransition>();
    }

#if UNITY_EDITOR
    public static Canvas PrepareLayoutForEditor()
    {
        if (!Application.isPlaying) return null;
        EnsureInstance();
        return current.loadingCanvas;
    }
#endif

    private void Awake()
    {
        if (current != null && current != this)
        {
            Destroy(gameObject);
            return;
        }

        current = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    private void BuildOverlay()
    {
        loadingCanvas = GetComponent<Canvas>();
        loadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        loadingCanvas.sortingOrder = 30000;

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        overlayGroup = GetComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = true;

        RectTransform background = AddRect("MatteBackground", transform,
            Vector2.zero, Vector2.one);
        Image bg = background.gameObject.AddComponent<Image>();
        bg.color = new Color(0.085f, 0.075f, 0.118f, 1f);
        bg.raycastTarget = true;

        var stage=RuruConsoleUI.Stage(transform,"LoadingConsoleStage");
        // Compact 400px indicator at the 1920x1080 reference resolution.
        var panel=RuruConsoleUI.Region(stage,"LoadingConsole",.395833f,.445f,.604167f,.555f);
        RuruConsoleUI.Text(panel,"LoadingTitle","LOADING",0,.56f,.76f,.91f,28,RuruConsoleUI.Paper,display:true);
        progressText=RuruConsoleUI.Text(panel,"LoadingPercent","00%",.76f,.56f,1,.91f,24,RuruConsoleUI.Mint,TextAlignmentOptions.MidlineRight,true);
        var track=RuruConsoleUI.Strip(panel,"LoadingTrack",0,.36f,1,.46101f,new Color32(93,79,120,255)).rectTransform;
        barFill=RuruConsoleUI.Strip(track,"LoadingFill",0,0,0,1,RuruConsoleUI.Lilac).rectTransform;
        foreach (var rt in GetComponentsInChildren<RectTransform>(true))
            RuruEditableUILayout.Apply(rt);
        loadingCanvas.enabled = false;
    }

    private static RectTransform AddRect(string name, Transform parent,
        Vector2 min, Vector2 max)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void DisplayProgress(float progress)
    {
        float amount = Mathf.Clamp01(progress);
        barFill.anchorMax = new Vector2(amount, 1f);
        progressText.text = Mathf.RoundToInt(amount * 100f).ToString("00") + "%";
    }

    private IEnumerator ChangeScene(string sceneName)
    {
        loadingCanvas.enabled = true;
        overlayGroup.alpha = 0f;
        DisplayProgress(0f);

        float begin = Time.realtimeSinceStartup;
        float fade = 0f;
        while (fade < FadeSeconds)
        {
            fade += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Clamp01(fade / FadeSeconds);
            yield return null;
        }
        overlayGroup.alpha = 1f;

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            Debug.LogError("[SceneLoading] Could not begin loading: " + sceneName);
            loadingCanvas.enabled = false;
            running = null;
            yield break;
        }

        operation.allowSceneActivation = false;

        while (operation.progress < .9f ||
            Time.realtimeSinceStartup - begin < MinimumVisibleSeconds)
        {
            DisplayProgress(Mathf.Clamp01(operation.progress / .9f));
            yield return null;
        }

        DisplayProgress(1f);
        yield return new WaitForSecondsRealtime(.1f);
        operation.allowSceneActivation = true;
        while (!operation.isDone)
            yield return null;

        // A paused Mouse scene must never leave the next scene frozen.
        Time.timeScale = 1f;
        AudioListener.pause = false;
        yield return null;

        fade = FadeSeconds;
        while (fade > 0f)
        {
            fade -= Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Clamp01(fade / FadeSeconds);
            yield return null;
        }

        loadingCanvas.enabled = false;
        running = null;
    }
}
