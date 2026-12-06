using System.Collections;
using TMPro;
using LuluInBeat.MouseMode.ChartSystem;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach only to GameplayCanvas/PlayArea.
/// Keeps the existing GameDeviceFrame visible, powers on the display,
/// fades READY in, and enables ESC pause only when GO! begins.
/// Includes an optional power-off -> result-panel entry point.
/// </summary>
[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class MouseBootSequenceUI : MonoBehaviour
{
    [Header("Existing game components")]
    [SerializeField] private MouseModeChartPlayer chartPlayer;
    [SerializeField] private PinoMouseCursorUI pinoController;

    [Header("Power-on timing (seconds)")]
    [SerializeField, Min(0f)] private float offHoldSeconds = 0.25f;
    [SerializeField, Min(0.01f)] private float centerLineSeconds = 0.17f;
    [SerializeField, Min(0.05f)] private float screenExpandSeconds = 0.58f;
    [SerializeField, Min(0f)] private float settleSeconds = 0.35f;

    [Header("Pre-song introduction")]
    [SerializeField, Min(0f)] private float songIntroEnterSeconds = .18f;
    [SerializeField, Min(0f)] private float songIntroHoldSeconds = 1.10f;
    [SerializeField, Min(0f)] private float songIntroExitSeconds = .22f;

    [Header("Display alignment")]
    [Tooltip("Horizontal inset from GameDeviceFrame, as a fraction of its width.")]
    [SerializeField, Range(0f, 0.2f)] private float frameHorizontalInset = 0.02f;
    [Tooltip("Vertical inset from GameDeviceFrame, as a fraction of its height.")]
    [SerializeField, Range(0f, 0.2f)] private float frameVerticalInset = 0.06f;

    [Header("Screen light")]
    [SerializeField, Min(1f)] private float centerLineThickness = 3f;
    [SerializeField, Min(1f)] private float openingEdgeThickness = 3f;
    [SerializeField]
    private Color powerLineColor =
        new Color(0.86f, 0.80f, 0.94f, 1f);

    [Header("READY appearance (not countdown timing)")]
    [SerializeField, Min(0.05f)] private float readyFadeSeconds = 0.42f;
    [SerializeField, Range(0.8f, 1f)] private float readyStartScale = 0.95f;

    [Header("Optional result transition - connect later")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField, Min(0.1f)] private float powerOffSeconds = 0.55f;
    [SerializeField, Min(0f)] private float darkHoldBeforeResults = 0.30f;

    [Header("Diagnostics")]
    [SerializeField] private bool logProgress = false;

    private RectTransform playArea;
    private RectTransform deviceFrame;
    private RectTransform noteLayer;
    private RectTransform overlayRoot;
    private RectTransform songIntroRoot;
    private RectTransform blackTop;
    private RectTransform blackBottom;
    private RectTransform centerLine;
    private RectTransform topEdge;
    private RectTransform bottomEdge;

    private Image centerLineImage;
    private Image topEdgeImage;
    private Image bottomEdgeImage;

    private Text countdownText;
    private RectTransform countdownRect;
    private CanvasGroup countdownGroup;
    private Vector3 countdownOriginalScale;
    private float readyElapsed;
    private bool countdownFound;
    private bool chartEnabled;
    private bool gameplayStarted;
    // Separate from gameplayStarted: Pino may move at GO, but pause only after GO disappears.
    private bool initialGoFinished;
    private bool shutdownStarted;
    private bool bootCompleted;
    private bool hudRevealStarted;

    // HUD visibility follows the opening mask, not the gameplay/READY gate.
    public bool IsHudRevealed => (hudRevealStarted || bootCompleted) && !shutdownStarted;
    public bool IsGameplayStarted { get { return gameplayStarted; } }
    public bool IsDisplayPowered { get { return bootCompleted && !shutdownStarted; } }
    public bool IsInitialGoFinished { get { return initialGoFinished; } }

    private void Awake()
    {
        gameplayStarted = false;
        initialGoFinished = false;
        playArea = GetComponent<RectTransform>();
        noteLayer = transform.Find("NoteLayer") as RectTransform;

        if (chartPlayer == null)
            chartPlayer = FindObjectOfType<MouseModeChartPlayer>();

        if (pinoController == null)
            pinoController = FindObjectOfType<PinoMouseCursorUI>();

        if (chartPlayer == null || noteLayer == null)
        {
            Debug.LogError(
                "[MouseBoot] Link Chart Player and check PlayArea/NoteLayer.",
                this);
            enabled = false;
            return;
        }

        // ChartPlayer.Start() must wait for the end of the power-on effect.
        chartPlayer.enabled = false;

        // Keeps ESC and focus-based gameplay pause unavailable before GO!.
        // Existing PinoMouseCursorUI is not modified.
        if (pinoController != null)
            pinoController.ExitGameplay();

        CreateOverlay();
    }

    private void Start()
    {
        if (enabled && overlayRoot != null && !bootCompleted)
            StartCoroutine(PowerOnRoutine());
    }

    private void LateUpdate()
    {
        // Keep the startup overlay inside the actual device screen even if
        // GameDeviceFrame and PlayArea have different offsets or parents.
        if (overlayRoot != null)
        {
            SyncOverlayRect();
            KeepDeviceFrameAboveOverlay();
        }

        if (!chartEnabled || shutdownStarted)
            return;

        FindCountdownIfNeeded();
        UpdateReadyVisual();
        UnlockGameplayAtGo();
        UnlockPauseAfterInitialGoFinishes();
    }

    private IEnumerator PowerOnRoutine()
    {
        // Do not play the opening animation underneath the fading loading UI.
        while (SceneLoadingTransition.IsLoading || !Application.isFocused)
            yield return null;
        SetOpening(0f);
        SetLineAlpha(centerLineImage, 0f);
        SetLineAlpha(topEdgeImage, 0f);
        SetLineAlpha(bottomEdgeImage, 0f);

        // Tutorial-only silent movement and dialogue before the real DSP startup.
        if (gameObject.scene.name == "Tutorial")
        {
            var tutorial = GetComponentInParent<MouseTutorialController>();
            if (tutorial == null)
            {
                Debug.LogError("[Tutorial] Movement prelude controller missing; chart remains disabled.", this);
                yield break;
            }
            // QA being active only isolates saves. It must not bypass the
            // real flow; explicit later-chapter seeks use EditorQAOpenGameplay.
            SetOpening(1f);
            Debug.Log("[Tutorial] Entering silent movement prelude", this);
            yield return tutorial.RunMovementPrelude();
            if (tutorial.IsLeavingPractice) yield break;
            RuruSfx.Play(RuruSfx.Cue.MonitorClose);
            float closeElapsed = 0f;
            while (closeElapsed < .18f)
            {
                if (Application.isFocused) closeElapsed += Time.unscaledDeltaTime;
                SetOpening(1f - Mathf.Clamp01(closeElapsed / .18f));
                yield return null;
            }
            SetOpening(0f);
        }

        // Introduce the actual selected track on the closed display.
        // This is a short authored scene AFTER loading, not fake loading time.
        MouseModeChartAsset introChart = chartPlayer.ActiveChartAsset;
        if (introChart != null && introChart.data != null)
            yield return StartCoroutine(ShowSongIntroduction(introChart));
        else
            yield return WaitUnscaled(offHoldSeconds);

        // Preserve the genuine power-on -> READY -> DSP song-start sequence.
        hudRevealStarted = true;

        // A short, horizontal power line appears in the screen center.
        RuruSfx.Play(RuruSfx.Cue.MonitorOpen);
        float elapsed = 0f;
        while (elapsed < centerLineSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / centerLineSeconds);
            centerLine.localScale = new Vector3(EaseOutCubic(t), 1f, 1f);
            SetLineAlpha(centerLineImage, Mathf.Min(1f, t * 4f));
            yield return null;
        }

        centerLine.localScale = Vector3.one;
        SetLineAlpha(centerLineImage, 1f);

        // The black halves retract upward/downward to reveal the game.
        elapsed = 0f;
        while (elapsed < screenExpandSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / screenExpandSeconds);
            SetOpening(EaseInOutCubic(t));
            SetLineAlpha(centerLineImage,
                1f - Mathf.Clamp01(t / 0.22f));

            float edgeAlpha =
                (1f - SmoothStep(0.48f, 1f, t)) * 0.75f;
            SetLineAlpha(topEdgeImage, edgeAlpha);
            SetLineAlpha(bottomEdgeImage, edgeAlpha);
            yield return null;
        }

        SetOpening(1f);
        SetLineAlpha(centerLineImage, 0f);
        SetLineAlpha(topEdgeImage, 0f);
        SetLineAlpha(bottomEdgeImage, 0f);

        yield return WaitUnscaled(settleSeconds);

        RemoveOverlay();
        bootCompleted = true;

        // On the next frame ChartPlayer.Start() creates StartCountdown.
        // Our LateUpdate sees it that frame and applies READY fade-in.
        chartPlayer.enabled = true;
        chartEnabled = true;

        if (logProgress)
            Debug.Log("[MouseBoot] Power on -> countdown", this);

        // Intentionally no pinoController.EnterGameplay() here.
        // ESC pause only becomes available at GO!.
    }

    // Fades only the introduction, never the gameplay countdown or music.
    public static float SongIntroOpacity(float elapsed, float enter, float hold, float exit)
    {
        enter = Mathf.Max(0f, enter);
        hold = Mathf.Max(0f, hold);
        exit = Mathf.Max(0f, exit);
        if (elapsed < 0f || elapsed >= enter + hold + exit) return 0f;
        if (elapsed < enter)
            return Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.001f, enter));
        if (elapsed < enter + hold) return 1f;
        return 1f - Mathf.SmoothStep(0f, 1f,
            (elapsed - enter - hold) / Mathf.Max(.001f, exit));
    }

    // Start the information after the background, while preserving the total
    // introduction time and the shared exit to the closed display.
    public static float SongIntroForegroundOpacity(float elapsed, float enter, float hold, float exit)
    {
        enter = Mathf.Max(0f, enter);
        hold = Mathf.Max(0f, hold);
        float delay = Mathf.Min(enter * .55f, hold);
        return SongIntroOpacity(elapsed - delay, enter, hold - delay, exit);
    }

    // The fitted stage keeps the same optical center at every aspect ratio.
    // All four slots share one center line; an absent artist leaves no visual gap.
    // The project name is not an artist credit on this short introduction.
    // Keep stored metadata and genuine external artist credits intact.
    public static bool ShouldShowSongIntroArtist(string artist)
    {
        if (string.IsNullOrWhiteSpace(artist)) return false;
        string value = artist.Trim();
        return !string.Equals(value, "Lulu In Beat", System.StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(value, "Ruru In Beat", System.StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(value, "루루 인 비트", System.StringComparison.Ordinal) &&
               !string.Equals(value, "루루인비트", System.StringComparison.Ordinal);
    }

    public static Rect[] SongIntroLayout(bool hasJacket, bool hasArtist)
    {
        float shift = hasArtist ? 0f : 18f;
        return new[]
        {
            hasJacket ? SongIntroSlot(740f, 210f + shift, 440f, 440f) : Rect.zero,
            SongIntroSlot(590f, (hasJacket ? 666f : 474f) + shift, 740f, 70f),
            SongIntroSlot(660f, (hasJacket ? 740f : 548f) + shift, 600f, 42f),
            hasArtist ? SongIntroSlot(610f, hasJacket ? 788f : 594f, 700f, 32f) : Rect.zero
        };
    }

    private static Rect SongIntroSlot(float x, float top, float width, float height)
    {
        return new Rect(x / 1920f, 1f - (top + height) / 1080f,
            width / 1920f, height / 1080f);
    }

    private static void BuildSongIntroJacket(Transform stage,Rect slot,Sprite artwork)
    {
        if(artwork==null)return;
        var well=RuruConsoleUI.Region(stage,"TrackIntroductionJacket",
            slot.xMin,slot.yMin,slot.xMax,slot.yMax);
        var frame=SongSelectAuthoredArt.Layer(well,"JacketFrame",
            Resources.Load<Sprite>("RuruArt/UI/SongSelect/09_Jacket_Normal"),Vector2.zero,Vector2.one);
        if(frame!=null)frame.preserveAspect=true;
        // The neutral 440px frame gives the actual cover a 330px aperture.
        float inset=frame!=null?.125f:0f;
        var jacket=RuruConsoleUI.Region(well,"JacketArtwork",
            inset,inset,1f-inset,1f-inset).gameObject.AddComponent<Image>();
        jacket.sprite=artwork;
        jacket.preserveAspect=true;
        jacket.raycastTarget=false;
    }

    private static void BuildSongIntroCaption(Transform stage,Rect[] layout,bool hasArtist)
    {
        // A single printed caption under the cover, not a selected-card UI.
        // Its opaque light face isolates all text from every song background.
        Rect title=layout[1];
        Rect last=layout[hasArtist?3:2];
        float bottom=last.yMin-12f/1080f,top=title.yMax+12f/1080f;
        var plate=SongSelectAuthoredArt.Layer(stage,"TrackIntroductionCaption",
            Resources.Load<Sprite>("RuruArt/UI/Result/07_Outcome"),
            new Vector2(520f/1920f,bottom),new Vector2(1400f/1920f,top));
        if(plate!=null)plate.color=new Color32(252,242,239,255);
        else RuruConsoleUI.Strip(stage,"TrackIntroductionCaption",
            520f/1920f,bottom,1400f/1920f,top,new Color32(252,242,239,255));
    }

    private static void StyleSongIntroText(TMP_Text label,float minimum)
    {
        // Paperlogy 7Bold already has bold outlines. The opaque caption
        // supplies the contrast, so no synthetic bold, outline or glow.
        label.fontStyle=FontStyles.Normal;
        label.fontWeight=FontWeight.Regular;
        label.enableWordWrapping=false;
        label.fontSizeMin=minimum;
        label.color=new Color32(36,29,52,255);
        var mat=label.fontMaterial;
        if(mat!=null)
        {
            if(mat.HasProperty("_FaceDilate"))mat.SetFloat("_FaceDilate",0f);
            if(mat.HasProperty("_OutlineWidth"))mat.SetFloat("_OutlineWidth",0f);
            if(mat.HasProperty("_OutlineColor"))mat.SetColor("_OutlineColor",new Color32(36,29,52,255));
            mat.DisableKeyword("UNDERLAY_ON");
            mat.DisableKeyword("UNDERLAY_INNER");
            mat.DisableKeyword("GLOW_ON");
            mat.DisableKeyword("OUTLINE_ON");
        }
        label.UpdateMeshPadding();
        label.SetMaterialDirty();
    }

    // Runtime-only multipliers preserve authored Inspector timings while
    // distinguishing a deliberate first viewing from a repeated attempt.
    public static Vector3 SongIntroTiming(float enter,float hold,float exit,bool retry,bool effects)
    {
        enter=Mathf.Max(0f,enter);hold=Mathf.Max(0f,hold);exit=Mathf.Max(0f,exit);
        if(!effects)return new Vector3(Mathf.Min(enter,.10f),hold*(retry?.42f:1f),Mathf.Min(exit,.10f));
        if(retry)return new Vector3(enter,hold*.42f,exit*.70f);
        return new Vector3(enter*1.78f,hold*1.53f,exit*1.36f);
    }

    public static float IntroLayerProgress(float elapsed,float delay,float duration)
        =>Mathf.SmoothStep(0f,1f,Mathf.Clamp01((elapsed-delay)/Mathf.Max(.001f,duration)));

    private IEnumerator ShowSongIntroduction(MouseModeChartAsset chart)
    {
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null) yield break;

        RemoveSongIntroduction();
        songIntroRoot = RuruConsoleUI.Region(parentCanvas.rootCanvas.transform,
            "PreSongIntroduction_Runtime", 0f, 0f, 1f, 1f);
        songIntroRoot.anchorMin = Vector2.zero;
        songIntroRoot.anchorMax = Vector2.one;
        songIntroRoot.offsetMin = songIntroRoot.offsetMax = Vector2.zero;
        songIntroRoot.SetAsLastSibling();
        var canvas = songIntroRoot.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 20; // Above the authored HUD, below the loading cover.
        songIntroRoot.gameObject.AddComponent<GraphicRaycaster>();

        var matte = songIntroRoot.gameObject.AddComponent<Image>();
        matte.color = Color.black;
        matte.raycastTarget = true; // Do not pass clicks into the waiting board.
        // Use the actual song illustration. Keep it behind all information,
        // fill the display without distortion, and dim it instead of recoloring it.
        Image illustration = null;
        if (chart.backgroundImage != null)
        {
            var artRect = RuruConsoleUI.Region(songIntroRoot, "TrackIntroductionIllustration", 0f, 0f, 1f, 1f);
            illustration = artRect.gameObject.AddComponent<Image>();
            illustration.sprite = chart.backgroundImage;
            illustration.raycastTarget = false;
            illustration.color = new Color(1f, 1f, 1f, 0f);
            var cover = artRect.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            Rect spriteRect = chart.backgroundImage.rect;
            cover.aspectRatio = spriteRect.width / Mathf.Max(1f, spriteRect.height);
            var scrim = RuruConsoleUI.Strip(songIntroRoot, "TrackIntroductionDim", 0f, 0f, 1f, 1f,
                new Color(0f, 0f, 0f, .62f));
            scrim.raycastTarget = false;
        }

        var stage = RuruConsoleUI.Stage(songIntroRoot, "TrackIntroductionStage");
        var group = stage.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        Sprite selectedArtwork=MouseModeSongSelection.DisplayJacket(chart);
        bool hasJacket = selectedArtwork != null;
        bool hasArtist = ShouldShowSongIntroArtist(chart.artist);
        Rect[] layout = SongIntroLayout(hasJacket, hasArtist);
        if(hasJacket)BuildSongIntroJacket(stage,layout[0],selectedArtwork);
        BuildSongIntroCaption(stage,layout,hasArtist);

        string title = MouseModeSongSelection.DisplayTitle(chart);
        if (string.IsNullOrWhiteSpace(title)) title = chart.name;
        Rect titleRect = layout[1];
        var titleLabel = RuruConsoleUI.Text(stage, "TrackIntroductionTitle",
            title, titleRect.xMin, titleRect.yMin, titleRect.xMax, titleRect.yMax,
            60f, RuruConsoleUI.Paper, TextAlignmentOptions.Center);
        StyleSongIntroText(titleLabel,32f);
        Rect levelRect = layout[2];
        var levelLabel=RuruConsoleUI.Text(stage, "TrackIntroductionLevel", "Lv. " + chart.data.level,
            levelRect.xMin, levelRect.yMin, levelRect.xMax, levelRect.yMax,
            38f, RuruConsoleUI.Paper, TextAlignmentOptions.Center);
        StyleSongIntroText(levelLabel,28f);
        if (hasArtist)
        {
            Rect artistRect = layout[3];
            var artistLabel=RuruConsoleUI.Text(stage, "TrackIntroductionArtist", chart.artist.Trim(),
                artistRect.xMin, artistRect.yMin, artistRect.xMax, artistRect.yMax,
                28f, RuruConsoleUI.Paper, TextAlignmentOptions.Center);
            StyleSongIntroText(artistLabel,22f);
        }

        bool effects=RuruMenuMotion.Effects;
        bool retry=SceneLoadingTransition.ConsumeGameplayRetry(gameObject.scene.name);
        Vector3 timing=SongIntroTiming(songIntroEnterSeconds,songIntroHoldSeconds,songIntroExitSeconds,retry,effects);
        float enter=timing.x,hold=timing.y,exit=timing.z;
        float total = enter + hold + exit;
        // Every child is decorative; the caption plate and its words fade
        // together. The authored final geometry is not changed.
        var jacketWell=stage.Find("TrackIntroductionJacket") as RectTransform;
        var introLayers=new System.Collections.Generic.List<CanvasGroup>();
        CanvasGroup jacketLayer=null;
        Vector3 jacketScale=jacketWell!=null?jacketWell.localScale:Vector3.one;
        for(int i=0;i<stage.childCount;i++)
        {
            var child=stage.GetChild(i);
            var layer=child.gameObject.AddComponent<CanvasGroup>();
            layer.blocksRaycasts=false;layer.interactable=false;layer.alpha=0f;
            if(child==jacketWell)jacketLayer=layer;
            else introLayers.Add(layer);
        }
        float jacketDelay=effects?Mathf.Min(enter*.45f,hold*.22f):0f;
        float jacketEnter=Mathf.Min(enter*(effects?1.35f:1f),Mathf.Max(.001f,enter+hold-jacketDelay));
        float captionDelay=effects?Mathf.Min(enter*.95f,hold*.45f):0f;
        float captionEnter=Mathf.Min(enter*(effects?1.20f:1f),Mathf.Max(.001f,enter+hold-captionDelay));
        float elapsed = 0f;
        while (elapsed < total && songIntroRoot != null)
        {
            // Give the player the actual viewing time even after alt-tab.
            if (!Application.isFocused)
            {
                yield return null;
                continue;
            }
            float alpha = SongIntroOpacity(elapsed, enter, hold, exit);
            group.alpha=elapsed<enter+hold?1f:1f-IntroLayerProgress(elapsed,enter+hold,exit);
            float captionAlpha=IntroLayerProgress(elapsed,captionDelay,captionEnter);
            foreach(var layer in introLayers)layer.alpha=captionAlpha;
            if(jacketLayer!=null)
            {
                jacketLayer.alpha=IntroLayerProgress(elapsed,jacketDelay,jacketEnter);
                float pose=effects?RuruMenuMotion.LandingProgress((elapsed-jacketDelay)/Mathf.Max(.001f,jacketEnter),.23f):1f;
                jacketWell.localScale=jacketScale*Mathf.LerpUnclamped(.94f,1f,pose);
            }
            if (illustration != null)
                illustration.color = new Color(1f, 1f, 1f, alpha);
            else
                matte.color = Color.Lerp(Color.black, RuruConsoleUI.Ink, alpha);
            yield return null;
            if (Application.isFocused) elapsed += Time.unscaledDeltaTime;
        }
        // Return to the already closed black display before its opening.
        RemoveSongIntroduction();
        while (!Application.isFocused) yield return null;
    }

    private void RemoveSongIntroduction()
    {
        if (songIntroRoot == null) return;
        songIntroRoot.gameObject.SetActive(false);
        Destroy(songIntroRoot.gameObject);
        songIntroRoot = null;
    }

#if UNITY_EDITOR
    public void EditorQAOpenGameplay()
    {
        if (!RuruEditorQARunner.Active) return;
        StopAllCoroutines();
        RemoveOverlay();
        bootCompleted=true;
        hudRevealStarted=true;
        shutdownStarted=false;
        chartEnabled=true;
        gameplayStarted=true;
        initialGoFinished=true;
        chartPlayer.enabled=true;
    }

    public void EditorQAStopForResult()
    {
        if (!RuruEditorQARunner.Active) return;
        StopAllCoroutines();
        RemoveOverlay();
        gameplayStarted=false;
        initialGoFinished=false;
        shutdownStarted=true;
        chartEnabled=false;
        if(pinoController!=null)pinoController.ExitGameplay();
    }
#endif

    private void FindCountdownIfNeeded()
    {
        if (countdownFound || noteLayer == null)
            return;

        Transform found = noteLayer.Find("StartCountdown");
        if (found == null)
            return;

        countdownText = found.GetComponent<Text>();
        countdownRect = found as RectTransform;

        if (countdownText == null || countdownRect == null)
            return;

        countdownGroup = found.GetComponent<CanvasGroup>();
        if (countdownGroup == null)
            countdownGroup = found.gameObject.AddComponent<CanvasGroup>();

        countdownOriginalScale = countdownRect.localScale;
        readyElapsed = 0f;
        countdownFound = true;

        // This changes the appearance of the existing Text and any
        // TMP child created by MouseCountdownPresentationUI.
        countdownGroup.alpha = 0f;
        countdownRect.localScale =
            countdownOriginalScale * readyStartScale;

        if (logProgress)
            Debug.Log("[MouseBoot] READY entrance detected", this);
    }

    private void UpdateReadyVisual()
    {
        if (!countdownFound || countdownText == null ||
            countdownGroup == null || countdownRect == null)
            return;

        if (countdownText.text.Trim() == "READY" &&
            countdownText.gameObject.activeInHierarchy)
        {
            if (Application.isFocused && Time.timeScale > 0f &&
                !AudioListener.pause)
            {
                readyElapsed += Time.unscaledDeltaTime;
            }

            float t = Mathf.Clamp01(readyElapsed / readyFadeSeconds);
            float smooth = t * t * (3f - 2f * t);

            countdownGroup.alpha = smooth;
            countdownRect.localScale = countdownOriginalScale *
                Mathf.Lerp(readyStartScale, 1f, smooth);
        }
        else
        {
            // Subsequent 3,2,1,GO retain their original presentation.
            countdownGroup.alpha = 1f;
            countdownRect.localScale = countdownOriginalScale;
        }
    }

    private void UnlockGameplayAtGo()
    {
        if (gameplayStarted || pinoController == null)
            return;

        if (!Application.isFocused || Time.timeScale <= 0f ||
            AudioListener.pause)
            return;

        // Allow movement during the silent approach at the DSP GO boundary.
        if (chartPlayer == null || !chartPlayer.HasReachedGo)
            return;

        gameplayStarted = true;
        pinoController.EnterGameplay();

        if (logProgress)
            Debug.Log("[MouseBoot] GO! -> Pino control enabled; ESC pause remains locked", this);
    }

    // GO stays up for at most 0.5s, shorter when the first hit is early.
    // Pause unlocks only when that object has naturally disappeared.
    // This is deliberately separate from Pino movement (unlocked at GO).
    private void UnlockPauseAfterInitialGoFinishes()
    {
        if (initialGoFinished || !gameplayStarted || shutdownStarted)
            return;

        if (countdownText != null && countdownText.gameObject.activeSelf)
            return;

        initialGoFinished = true;
        if (logProgress)
            Debug.Log("[MouseBoot] Initial GO finished -> ESC pause enabled", this);
    }

    /// <summary>
    /// Supply a result panel only when the scene has not assigned one already.
    /// This keeps any future hand-designed ResultPanel authoritative.
    /// </summary>
    public void BindResultPanelIfMissing(GameObject panel)
    {
        if (resultPanel == null)
            resultPanel = panel;
    }

    /// <summary>
    /// Call from a future result/game-end controller after score is fixed.
    /// The power-off effect runs, then activates the assigned Result Panel.
    /// No result is triggered automatically while no result system exists.
    /// </summary>
    public void ShowResultsAfterPowerOff()
    {
        if (!bootCompleted || shutdownStarted)
            return;

        if (resultPanel == null)
        {
            Debug.LogWarning(
                "[MouseBoot] Assign Result Panel before calling shutdown.",
                this);
            return;
        }

        StartCoroutine(PowerOffRoutine());
    }

    public bool TryCloseForTutorial(System.Action onClosed)
    {
        if (!bootCompleted || shutdownStarted || onClosed == null || !gameObject.activeInHierarchy)
            return false;
        StartCoroutine(PowerOffRoutine(onClosed));
        return true;
    }

    private IEnumerator PowerOffRoutine(System.Action onClosed = null)
    {
        shutdownStarted = true;
        gameplayStarted = false;
        initialGoFinished = false;

        if (pinoController != null)
            pinoController.ExitGameplay();

        CreateOverlay();
        SetOpening(1f);
        SetLineAlpha(centerLineImage, 0f);
        SetLineAlpha(topEdgeImage, 0.7f);
        SetLineAlpha(bottomEdgeImage, 0.7f);

        // The screen closes toward the center, reversing the startup.
        RuruSfx.StopCombat();
        RuruSfx.Play(RuruSfx.Cue.MonitorClose);
        float elapsed = 0f;
        while (elapsed < powerOffSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / powerOffSeconds);
            SetOpening(1f - EaseInOutCubic(t));
            float alpha = (1f - t) * 0.7f;
            SetLineAlpha(topEdgeImage, alpha);
            SetLineAlpha(bottomEdgeImage, alpha);
            yield return null;
        }

        SetOpening(0f);
        SetLineAlpha(topEdgeImage, 0f);
        SetLineAlpha(bottomEdgeImage, 0f);
        yield return WaitUnscaled(darkHoldBeforeResults);

        if (onClosed != null)
        {
            onClosed();
            yield break;
        }

        // Results render above the dark display and GameDeviceFrame.
        resultPanel.SetActive(true);
        resultPanel.transform.SetAsLastSibling();

        if (logProgress)
            Debug.Log("[MouseBoot] Power off -> result panel", this);
    }

    private void CreateOverlay()
    {
        if (overlayRoot != null)
            return;

        // Clip every part of the power-on/off effect, including the glowing
        // opening edges, to the actual playable screen rectangle.
        GameObject root = new GameObject(
            "ScreenPowerOverlay_Runtime",
            typeof(RectTransform), typeof(RectMask2D));
        overlayRoot = root.GetComponent<RectTransform>();

        // Locate the real frame even if the hierarchy has an extra container.
        // The overlay still follows PlayArea and must not cover the device frame.
        Transform frame = FindGameDeviceFrame();
        deviceFrame = frame as RectTransform;
        Transform parent = frame != null ? frame.parent : transform.parent;

        if (parent != null)
        {
            overlayRoot.SetParent(parent, false);
            SyncOverlayRect();
            if (frame != null)
            {
                // The frame must ALWAYS render above the power-on overlay.
                // Matching the inner rectangle alone cannot protect the frame's
                // irregular decorative borders from black or edge highlights.
                overlayRoot.SetSiblingIndex(frame.GetSiblingIndex());
            }
            else
                overlayRoot.SetAsLastSibling();
        }
        else
        {
            overlayRoot.SetParent(transform, false);
            Stretch(overlayRoot);
            overlayRoot.SetAsLastSibling();
        }

        blackTop = CreateSolid("ScreenBlack_Top", overlayRoot, Color.black);
        blackBottom = CreateSolid("ScreenBlack_Bottom", overlayRoot, Color.black);

        centerLine = CreateSolid("PowerLine", overlayRoot, powerLineColor);
        centerLineImage = centerLine.GetComponent<Image>();
        ConfigureHorizontalLine(centerLine, centerLineThickness);
        centerLine.localScale = new Vector3(0f, 1f, 1f);

        topEdge = CreateSolid("PowerEdge_Top", overlayRoot, powerLineColor);
        topEdgeImage = topEdge.GetComponent<Image>();
        ConfigureHorizontalLine(topEdge, openingEdgeThickness);

        bottomEdge = CreateSolid("PowerEdge_Bottom", overlayRoot, powerLineColor);
        bottomEdgeImage = bottomEdge.GetComponent<Image>();
        ConfigureHorizontalLine(bottomEdge, openingEdgeThickness);

        // Initialize the closed display in Awake, including during loading
        // and the tutorial conversation. No illuminated edges before power-on.
        SetOpening(0f);
        SetLineAlpha(centerLineImage, 0f);
        SetLineAlpha(topEdgeImage, 0f);
        SetLineAlpha(bottomEdgeImage, 0f);
    }

    // Canvas UI siblings render from back to front. Even if another UI script
    // changes HUDLayer's order during gameplay, keep the frame on top.
    private void KeepDeviceFrameAboveOverlay()
    {
        if (overlayRoot == null || deviceFrame == null ||
            overlayRoot.parent != deviceFrame.parent)
            return;

        if (overlayRoot.GetSiblingIndex() >= deviceFrame.GetSiblingIndex())
            overlayRoot.SetSiblingIndex(deviceFrame.GetSiblingIndex());
    }

    private Transform FindGameDeviceFrame()
    {
        // Prefer the canvas that actually owns this PlayArea.
        for (Transform ancestor = transform.parent; ancestor != null; ancestor = ancestor.parent)
        {
            Transform direct = ancestor.Find("GameDeviceFrame");
            if (direct != null) return direct;

            Transform nested = FindChildRecursive(ancestor, "GameDeviceFrame");
            if (nested != null) return nested;
        }
        return null;
    }

    private static Transform FindChildRecursive(Transform root, string target)
    {
        foreach (Transform child in root)
        {
            if (child.name == target) return child;
            Transform found = FindChildRecursive(child, target);
            if (found != null) return found;
        }
        return null;
    }

    private void RemoveOverlay()
    {
        RemoveSongIntroduction();
        if (overlayRoot == null)
            return;

        Destroy(overlayRoot.gameObject);
        overlayRoot = null;
        blackTop = null;
        blackBottom = null;
        centerLine = null;
        topEdge = null;
        bottomEdge = null;
        centerLineImage = null;
        topEdgeImage = null;
        bottomEdgeImage = null;
    }

    private void SetOpening(float progress)
    {
        if (blackTop == null || blackBottom == null)
            return;

        float halfGap = 0.5f * Mathf.Clamp01(progress);
        float upper = 0.5f + halfGap;
        float lower = 0.5f - halfGap;

        blackTop.anchorMin = new Vector2(0f, upper);
        blackTop.anchorMax = Vector2.one;
        blackTop.offsetMin = Vector2.zero;
        blackTop.offsetMax = Vector2.zero;

        blackBottom.anchorMin = Vector2.zero;
        blackBottom.anchorMax = new Vector2(1f, lower);
        blackBottom.offsetMin = Vector2.zero;
        blackBottom.offsetMax = Vector2.zero;

        PositionLine(topEdge, upper);
        PositionLine(bottomEdge, lower);
    }

    private static void PositionLine(RectTransform line, float y)
    {
        if (line == null) return;
        line.anchorMin = new Vector2(0f, y);
        line.anchorMax = new Vector2(1f, y);
        line.anchoredPosition = Vector2.zero;
    }

    private static void ConfigureHorizontalLine(
        RectTransform line, float thickness)
    {
        line.anchorMin = new Vector2(0f, 0.5f);
        line.anchorMax = new Vector2(1f, 0.5f);
        line.pivot = new Vector2(0.5f, 0.5f);
        line.anchoredPosition = Vector2.zero;
        line.sizeDelta = new Vector2(0f, thickness);
    }

    private static RectTransform CreateSolid(
        string objectName, RectTransform parent, Color color)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);

        Image image = obj.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private void SyncOverlayRect()
    {
        if (overlayRoot == null || playArea == null || overlayRoot.parent == null)
            return;

        // The device artwork covers more space than the actual game display.
        // Using its full bounds (even with an inset) can paint on top of its
        // decorative frame. Never let the black screen exceed PlayArea.
        bool visibleFrame = deviceFrame != null &&
            deviceFrame.gameObject.activeInHierarchy &&
            deviceFrame.GetComponent<Image>() != null &&
            deviceFrame.GetComponent<Image>().enabled;
        // Frameless mode covers the entire canvas, not just the authored playfield.
        Canvas canvas = playArea.GetComponentInParent<Canvas>();
        RectTransform canvasRect = canvas != null ? canvas.transform as RectTransform : null;
        Rect playable = RectInOverlayParent(!visibleFrame && canvasRect != null ? canvasRect : playArea);
        if (visibleFrame)
        {
            Rect frame = RectInOverlayParent(deviceFrame);
            float horizontal = frame.width *
                Mathf.Clamp(frameHorizontalInset, 0f, 0.2f);
            float vertical = frame.height *
                Mathf.Clamp(frameVerticalInset, 0f, 0.2f);

            frame.xMin += horizontal;
            frame.xMax -= horizontal;
            frame.yMin += vertical;
            frame.yMax -= vertical;

            playable = Rect.MinMaxRect(
                Mathf.Max(playable.xMin, frame.xMin),
                Mathf.Max(playable.yMin, frame.yMin),
                Mathf.Min(playable.xMax, frame.xMax),
                Mathf.Min(playable.yMax, frame.yMax));
        }

        // A small inner safety margin also protects against subpixel rounding
        // and the opening-edge thickness at different Canvas scale factors.
        // With no decorative frame, cover the entire canvas without edge leaks.
        float safetyMargin = visibleFrame ? 2f : 0f;
        float minX = playable.xMin + safetyMargin;
        float maxX = playable.xMax - safetyMargin;
        float minY = playable.yMin + safetyMargin;
        float maxY = playable.yMax - safetyMargin;
        float centerX = (minX + maxX) * 0.5f;
        float centerY = (minY + maxY) * 0.5f;

        overlayRoot.anchorMin = new Vector2(0.5f, 0.5f);
        overlayRoot.anchorMax = new Vector2(0.5f, 0.5f);
        overlayRoot.pivot = new Vector2(0.5f, 0.5f);
        overlayRoot.localScale = Vector3.one;
        overlayRoot.localRotation = Quaternion.identity;
        overlayRoot.sizeDelta = new Vector2(
            Mathf.Max(0f, maxX - minX),
            Mathf.Max(0f, maxY - minY));
        overlayRoot.localPosition = new Vector3(centerX, centerY, 0f);
    }

    private Rect RectInOverlayParent(RectTransform target)
    {
        // Use all four corners to tolerate parent offsets, anchors, Canvas
        // scaling, and later rotation/size changes.
        Vector3[] corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Transform parent = overlayRoot.parent;

        Vector3 first = parent.InverseTransformPoint(corners[0]);
        float minX = first.x, maxX = first.x;
        float minY = first.y, maxY = first.y;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 point = parent.InverseTransformPoint(corners[i]);
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxY = Mathf.Max(maxY, point.y);
        }

        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    private void SetLineAlpha(Image image, float alpha)
    {
        if (image == null) return;
        Color color = powerLineColor;
        color.a *= Mathf.Clamp01(alpha);
        image.color = color;
    }

    private static IEnumerator WaitUnscaled(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private static float EaseOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - Mathf.Pow(1f - t, 3f);
    }

    private static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f
            ? 4f * t * t * t
            : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }

    private static float SmoothStep(float a, float b, float value)
    {
        float t = Mathf.Clamp01(
            (value - a) / Mathf.Max(0.00001f, b - a));
        return t * t * (3f - 2f * t);
    }

    private void OnDestroy()
    {
        RemoveSongIntroduction();
        if (overlayRoot != null)
            Destroy(overlayRoot.gameObject);
    }
}
