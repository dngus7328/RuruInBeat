using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Shared scene handoff. Menu scene changes use a directional
/// opaque color-plane wipe. Gameplay destinations hand off to the existing
/// power-on overlay; no extra opening animation is played over it.</summary>
[DisallowMultipleComponent]
public sealed class SceneLoadingTransition : MonoBehaviour
{
    private static SceneLoadingTransition current;
    private Canvas loadingCanvas;
    private CanvasGroup overlayGroup;
    private RectTransform cover;
    private RectTransform edge;
    private CanvasGroup loadingTextGroup;
    private TMP_Text songTitle;
    private Coroutine running;

    private const float CoverSeconds = .16f;
    private const float RevealSeconds = .18f;
    private const float GameplayHandoffSeconds = .20f;
    private const float LoadingTextDelaySeconds = .12f;
    private const float LoadingTextFadeSeconds = .10f;

    public static bool IsLoading => current != null && current.running != null;

    public static bool Load(string sceneName)
    {
        if (IsLoading) return false;
        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[SceneLoading] Scene is not available in Build Settings: " + sceneName);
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

    private void OnDestroy()
    {
        if (current == this) current = null;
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
        scaler.matchWidthOrHeight = .5f;

        overlayGroup = GetComponent<CanvasGroup>();
        overlayGroup.alpha = 1f;
        overlayGroup.interactable = false;
        overlayGroup.blocksRaycasts = true;

        // The mask moves; the invisible input barrier stays over the whole
        // viewport until the transition finishes, even in the uncovered area.
        var barrier = RuruConsoleUI.Strip(transform,"TransitionInputBarrier",0f,0f,1f,1f,Color.clear);
        barrier.raycastTarget = true;
        cover = AddRect("MatteBackground", transform, Vector2.zero, Vector2.one);
        var bg = cover.gameObject.AddComponent<Image>();
        bg.color = RuruConsoleUI.Ink;
        bg.raycastTarget = false;
        edge = RuruConsoleUI.Strip(cover,"TransitionEdge",.982f,0f,1f,1f,RuruConsoleUI.Lilac).rectTransform;

        // An editorial text-only loading layout; no panel, progress graphic,
        // fake percentage, jacket or metadata beyond the actual selected song.
        var stage = RuruConsoleUI.Stage(cover,"LoadingConsoleStage");
        loadingTextGroup = stage.gameObject.AddComponent<CanvasGroup>();
        loadingTextGroup.interactable = false;
        loadingTextGroup.blocksRaycasts = false;
        var label = RuruConsoleUI.Text(stage,"LoadingTitle","LOADING",.30f,.445f,.70f,.555f,
            48f,RuruConsoleUI.Paper,TextAlignmentOptions.Center);
        label.characterSpacing = 8f;
        songTitle = RuruConsoleUI.Text(stage,"LoadingSongTitle","",.034f,.046f,.67f,.101f,
            30f,RuruConsoleUI.Paper,TextAlignmentOptions.MidlineLeft);
        loadingTextGroup.alpha = 0f;

        foreach (var rt in GetComponentsInChildren<RectTransform>(true))
            RuruEditableUILayout.Apply(rt);
        loadingCanvas.enabled = false;
    }

    private static RectTransform AddRect(string name,Transform parent,Vector2 min,Vector2 max)
    {
        var obj = new GameObject(name,typeof(RectTransform));
        var rt = obj.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        rt.anchorMin=min; rt.anchorMax=max;
        rt.offsetMin=rt.offsetMax=Vector2.zero;
        return rt;
    }

    public static bool IsGameplayDestination(string sceneName)
    {
        return sceneName == "Mouse" || sceneName == "Tutorial" ||
            (sceneName != null && sceneName.StartsWith("Mouse_",System.StringComparison.Ordinal));
    }

    public static int WipeDirection(string from,string to)
    {
        // Returning to the selection or title reverses the visual direction.
        return to == "TitleScene" || (to == "SongSelectScene" && from != "TitleScene") ? -1 : 1;
    }

    public static float WipeOffset(float progress,bool revealing,int direction)
    {
        float t = Mathf.Clamp01(progress);
        float eased = t*t*(3f-2f*t);
        return (revealing ? eased : eased-1f)*(direction<0?-1f:1f);
    }

    private void SetCoverOffset(float offset)
    {
        cover.anchorMin=new Vector2(offset,0f);
        cover.anchorMax=new Vector2(1f+offset,1f);
        cover.offsetMin=cover.offsetMax=Vector2.zero;
    }

    private void SetEdge(int direction,bool revealing)
    {
        bool right = (direction>0) != revealing;
        edge.anchorMin=new Vector2(right?.982f:0f,0f);
        edge.anchorMax=new Vector2(right?1f:.018f,1f);
        edge.offsetMin=edge.offsetMax=Vector2.zero;
    }

    private void SetLoadingTitle(string destination)
    {
        var chart = MouseModeSongSelection.CurrentChart;
        bool show = destination != "Tutorial" && IsGameplayDestination(destination) && chart != null;
        string value = show ? MouseModeSongSelection.DisplayTitle(chart) : "";
        RuruConsoleUI.EnsureGlyphs(songTitle.font,value);
        songTitle.text = value;
        songTitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
    }

    private IEnumerator Wipe(bool revealing,int direction,float seconds)
    {
        float elapsed=0f;
        float initialTextAlpha=loadingTextGroup.alpha;
        SetEdge(direction,revealing);
        edge.gameObject.SetActive(true);
        SetCoverOffset(WipeOffset(0f,revealing,direction));
        while(elapsed<seconds)
        {
            elapsed+=Time.unscaledDeltaTime;
            float t=Mathf.Clamp01(elapsed/seconds);
            SetCoverOffset(WipeOffset(t,revealing,direction));
            if(revealing)loadingTextGroup.alpha=initialTextAlpha*(1f-Mathf.Clamp01(t*3f));
            yield return null;
        }
        SetCoverOffset(WipeOffset(1f,revealing,direction));
    }

    private IEnumerator ChangeScene(string sceneName)
    {
        int direction=WipeDirection(SceneManager.GetActiveScene().name,sceneName);
        bool gameplay=IsGameplayDestination(sceneName);
        overlayGroup.alpha=1f;
        loadingTextGroup.alpha=0f;
        SetLoadingTitle(sceneName);
        SetCoverOffset(WipeOffset(0f,false,direction));
        loadingCanvas.enabled=true;
        yield return Wipe(false,direction,CoverSeconds);
        // The new scene is never activated before the viewport is opaque.
        edge.gameObject.SetActive(false);
        AsyncOperation operation=SceneManager.LoadSceneAsync(sceneName);
        if(operation==null)
        {
            Debug.LogError("[SceneLoading] Could not begin loading: "+sceneName);
            yield return Wipe(true,direction,RevealSeconds);
            loadingCanvas.enabled=false;
            running=null;
            yield break;
        }
        operation.allowSceneActivation=false;

        float waitStart=Time.realtimeSinceStartup;
        while(operation.progress<.9f)
        {
            float elapsed=Time.realtimeSinceStartup-waitStart;
            loadingTextGroup.alpha=Mathf.Clamp01((elapsed-LoadingTextDelaySeconds)/LoadingTextFadeSeconds);
            yield return null;
        }
        // No artificial minimum hold or fake 100% screen.
        operation.allowSceneActivation=true;
        while(!operation.isDone)
        {
            float elapsed=Time.realtimeSinceStartup-waitStart;
            loadingTextGroup.alpha=Mathf.Clamp01((elapsed-LoadingTextDelaySeconds)/LoadingTextFadeSeconds);
            yield return null;
        }

        Time.timeScale=1f;
        AudioListener.pause=false;
        yield return null;

        if(gameplay)
        {
            // The existing MouseBootSequence waits for IsLoading to clear.
            // Fade onto its already-closed black screen, not a second wipe
            // that reveals the board before the power-on sequence.
            float elapsed=0f;
            while(elapsed<GameplayHandoffSeconds)
            {
                elapsed+=Time.unscaledDeltaTime;
                float t=Mathf.Clamp01(elapsed/GameplayHandoffSeconds);
                overlayGroup.alpha=1f-t;
                yield return null;
            }
            overlayGroup.alpha=0f;
        }
        else
            yield return Wipe(true,direction,RevealSeconds);

        loadingCanvas.enabled=false;
        loadingTextGroup.alpha=0f;
        running=null;
    }
}
