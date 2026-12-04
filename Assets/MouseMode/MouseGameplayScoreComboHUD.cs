using LuluInBeat.MouseMode.ChartSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Reads the editable HUD objects already saved in Mouse and Tutorial.
/// Only live song, combo and score values are written by this component.</summary>
[DisallowMultipleComponent]
public sealed class MouseGameplayScoreComboHUD : MonoBehaviour
{
    [SerializeField] private MouseModeChartPlayer chartPlayer;
    private MouseModeBulletDirector bulletDirector;
    private int displayedHitCount = -1;
    [SerializeField] private TMP_FontAsset preferredFont;
    [Header("HUD objects (separate editable children)")]
    [SerializeField] private TMP_Text comboValue;
    [SerializeField] private TMP_Text scoreValue;
    [SerializeField] private TMP_Text songTitle;
    [SerializeField] private Image songCover;
    private MouseModeChartAsset displayedChart;
    private const float ScoreRollDuration = .18f;
    private const float ComboBounceDuration = .18f;
    private int displayedScore = -1, displayedCombo = -1;
    private int scoreRollFrom, scoreRollTarget = -1;
    private float scoreRollElapsed = ScoreRollDuration;
    private float comboPulseElapsed = ComboBounceDuration;
    private float comboPulseFrom = 1f;
    private float comboVisualScale = 1f;
    private float perfectTintElapsed=.22f;
    private int displayedPerfect=-1;
    private RectTransform centerCombo;
    private CanvasGroup centerComboVisibility;
    private MouseBootSequenceUI bootSequence;
    private CanvasGroup readoutVisibility;

    private void Awake()
    {
        if (gameObject.scene.name != "Mouse" && gameObject.scene.name != "Tutorial") return;
        ResolveChartPlayer();
        ResolveBattleDirector();
        RectTransform root = GetOrCreateReadoutRoot(transform);
        bootSequence = FindObjectOfType<MouseBootSequenceUI>(true);
        readoutVisibility = root.GetComponent<CanvasGroup>();
        if (readoutVisibility == null) readoutVisibility = root.gameObject.AddComponent<CanvasGroup>();
        readoutVisibility.interactable = false;
        readoutVisibility.blocksRaycasts = false;
        readoutVisibility.alpha = bootSequence == null || bootSequence.IsHudRevealed ? 1f : 0f;

        // Never rebuild an authored object or overwrite its Inspector layout.
        var comboLabel = GetText(root, "Combo_Label", "COMBO", .69f,.60f,.80f,.92f,17,TextAlignmentOptions.Center);
        GetText(root, "Score_Label", "SCORE", .815f,.60f,.987f,.92f,17,TextAlignmentOptions.MidlineRight);
        if (comboValue == null) comboValue = GetText(root,"Combo_Value","0",.69f,.08f,.80f,.65f,40,TextAlignmentOptions.Center);
        if (scoreValue == null) scoreValue = GetText(root,"Score_Value","0000000",.815f,.08f,.987f,.65f,42,TextAlignmentOptions.MidlineRight);
        if (songTitle == null) songTitle = GetText(root,"SongTitle","",.063f,.10f,.289f,.90f,30,TextAlignmentOptions.MidlineLeft);
        if (songCover == null)
        {
            Transform existing = root.Find("SongJacketReadout");
            songCover = existing != null ? existing.GetComponent<Image>() :
                RuruConsoleUI.Region(root,"SongJacketReadout",.012f,.1f,.048f,.9f).gameObject.AddComponent<Image>();
        }
        songCover.raycastTarget = false;
        songCover.preserveAspect = true;
        MoveComboToCenter(comboLabel);
        RefreshValues(true);
        RefreshSongReadout();
    }

    private void MoveComboToCenter(TMP_Text label)
    {
        var stage = transform.parent != null ? transform.parent.Find("PlayArea") as RectTransform : null;
        if (stage == null || label == null || comboValue == null) return;
        var holder = new GameObject("CenterCombo", typeof(RectTransform), typeof(CanvasGroup));
        holder.layer = stage.gameObject.layer;
        centerCombo = holder.GetComponent<RectTransform>();
        centerCombo.SetParent(stage, false);
        var background = stage.Find("Background");
        centerCombo.SetSiblingIndex(background != null ? background.GetSiblingIndex()+1 : 0);
        centerCombo.anchorMin = centerCombo.anchorMax = centerCombo.pivot = new Vector2(.5f,.5f);
        centerCombo.anchoredPosition = Vector2.zero;
        centerCombo.sizeDelta = new Vector2(520f,252f);
        centerComboVisibility = holder.GetComponent<CanvasGroup>();
        centerComboVisibility.alpha = 0f;
        centerComboVisibility.interactable = false;
        centerComboVisibility.blocksRaycasts = false;
        PlaceCenterText(comboValue, .20f, 1f, 176f);
        PlaceCenterText(label, 0f, .23f, 36f);
    }

    private void PlaceCenterText(TMP_Text text, float bottom, float top, float size)
    {
        var rt=text.rectTransform;
        rt.SetParent(centerCombo,false);
        rt.anchorMin=new Vector2(0f,bottom); rt.anchorMax=new Vector2(1f,top);
        rt.pivot=new Vector2(.5f,.5f); rt.offsetMin=rt.offsetMax=Vector2.zero;
        rt.localScale=Vector3.one;
        text.alignment=TextAlignmentOptions.Center;
        text.enableWordWrapping=false; text.enableAutoSizing=true;
        text.fontSize=size; text.fontSizeMin=size*.60f; text.fontSizeMax=size;
        text.margin=Vector4.zero; text.color=RuruConsoleUI.Paper;
        text.raycastTarget=false;
    }

    public static float ComboAlpha(int combo, float opacity, bool hudRevealed)
    {
        return combo>0 && hudRevealed ? Mathf.Clamp01(opacity) : 0f;
    }

    // Display-only interpolation. The director's FinalScore combines
    // rhythm score and actual hits, just as the result flow does.
    public static int ScoreRollValue(int from, int target, float seconds)
    {
        from = Mathf.Max(0, from);
        target = Mathf.Max(0, target);
        if (target <= from || seconds >= ScoreRollDuration) return target;
        float t = Mathf.Clamp01(seconds / ScoreRollDuration);
        float rest = 1f - t;
        return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(from, target,
            1f - rest * rest * rest)), from, target);
    }

    public static float ComboPulseScale(float seconds)
    {
        return ComboBounceScale(seconds, 1f);
    }

    // Three bounded phases: quick expansion, elastic recoil, soft settle.
    // Retrigger from the current visible scale; never multiply pulses.
    public static float ComboBounceScale(float seconds, float fromScale)
    {
        float t = Mathf.Clamp(seconds, 0f, ComboBounceDuration);
        float start = Mathf.Clamp(fromScale, .975f, 1.13f);
        if (t < .035f)
            return Mathf.Lerp(start, 1.13f, Mathf.SmoothStep(0f, 1f, t / .035f));
        if (t < .11f)
            return Mathf.Lerp(1.13f, .975f,
                Mathf.SmoothStep(0f, 1f, (t - .035f) / .075f));
        return Mathf.Lerp(.975f, 1f,
            Mathf.SmoothStep(0f, 1f, (t - .11f) / .07f));
    }

    private void ResetComboPulse()
    {
        comboPulseElapsed = ComboBounceDuration;
        comboPulseFrom = comboVisualScale = 1f;
        if (centerCombo != null && comboValue != null)
            comboValue.rectTransform.localScale = Vector3.one;
    }

    private TMP_Text GetText(RectTransform root,string name,string value,float l,float b,float r,float t,float size,TextAlignmentOptions align)
    {
        var child = root.Find(name);
        if (child != null && child.TryGetComponent<TMP_Text>(out var label)) return label;
        label = RuruConsoleUI.Text(root,name,value,l,b,r,t,size,RuruConsoleUI.Paper,align);
        if (preferredFont != null) label.font = preferredFont;
        return label;
    }

    public static RectTransform GetOrCreateReadoutRoot(Transform hud)
    {
        var existing = hud.Find("HUD_Readouts") as RectTransform;
        if (existing != null) return existing;
        var root = RuruConsoleUI.Region(hud,"HUD_Readouts",0,1,1,1);
        root.SetAsFirstSibling();
        root.offsetMin = new Vector2(64,-104);
        root.offsetMax = new Vector2(-64,-24);
        var face = root.gameObject.AddComponent<Image>();
        face.color = new Color32(24,19,36,204);
        face.raycastTarget = false;
        var old = hud.Find("TopHUD");
        if (old != null) old.gameObject.SetActive(false);
        return root;
    }

    private void LateUpdate()
    {
        if (comboValue == null || scoreValue == null) return;
        if (chartPlayer == null) ResolveChartPlayer();
        if (readoutVisibility != null)
            readoutVisibility.alpha = bootSequence == null || bootSequence.IsHudRevealed ? 1f : 0f;
        var save = SaveManager.Instance;
        bool effects = save == null || save.Data == null || save.Data.effectDisplay;
        bool revealed = bootSequence == null || bootSequence.IsHudRevealed;
        bool paused = Time.timeScale <= 0f || AudioListener.pause ||
            (chartPlayer != null && chartPlayer.IsChartPaused);
        float dt = paused ? 0f : Time.unscaledDeltaTime;
        bool chartChanged = chartPlayer != null && chartPlayer.ActiveChartAsset != displayedChart;
        bool animate = effects && revealed && chartPlayer != null && chartPlayer.IsChartPlaying;
        RefreshValues(chartChanged, dt, animate);
        RefreshSongReadout();
        if (centerComboVisibility != null)
        {
            float opacity=save!=null && save.Data!=null ? save.Data.comboOpacity : .25f;
            centerComboVisibility.alpha=ComboAlpha(displayedCombo,opacity,revealed);
            if (animate && displayedCombo > 0 && opacity > 0f)
            {
                comboPulseElapsed = Mathf.Min(ComboBounceDuration, comboPulseElapsed + dt);
                comboVisualScale = ComboBounceScale(comboPulseElapsed, comboPulseFrom);
                // Keep the COMBO label and holder still; only digits bounce.
                comboValue.rectTransform.localScale = Vector3.one * comboVisualScale;
            }
            else ResetComboPulse();
            perfectTintElapsed=Mathf.Min(.22f,perfectTintElapsed+dt);
            float accent=displayedCombo>0?1f-Mathf.SmoothStep(0f,1f,perfectTintElapsed/.22f):0f;
            comboValue.color=Color.white;
            comboValue.enableVertexGradient=accent>0f;
            // One clean vertical gradient: both sides of each digit share
            // the same color, avoiding the previous muddy diagonal gold tint.
            Color top=Color.Lerp(RuruConsoleUI.Paper,new Color32(255,253,255,255),accent);
            Color bottom=Color.Lerp(RuruConsoleUI.Paper,new Color32(196,172,244,255),accent);
            comboValue.colorGradient=new VertexGradient(top,top,bottom,bottom);
            if(accent<=0f)comboValue.color=RuruConsoleUI.Paper;
        }
    }

    private void ResolveChartPlayer()
    {
        if (chartPlayer != null) return;
        foreach (var candidate in FindObjectsOfType<MouseModeChartPlayer>(true))
            if (candidate.gameObject.scene == gameObject.scene) { chartPlayer = candidate; break; }
    }

    private void Start()
    {
        ResolveBattleDirector();
    }

    private void ResolveBattleDirector()
    {
        if (bulletDirector != null) return;
        foreach (var candidate in FindObjectsOfType<MouseModeBulletDirector>(true))
            if (candidate.gameObject.scene == gameObject.scene)
            { bulletDirector = candidate; break; }
    }

    private int ReadBattleScore()
    {
        return bulletDirector != null ? bulletDirector.FinalScore :
            chartPlayer != null ? chartPlayer.Score : 0;
    }

    public static bool SnapScoreRoll(int score, int visible, int oldTarget, int hits, int oldHits)
    {
        // A hit must cancel a pending roll even if its new target is still
        // above the visible number or a note scored in the same frame.
        return score < visible || score < oldTarget || hits > oldHits;
    }

    private void RefreshSongReadout()
    {
        if (songTitle == null || chartPlayer == null) return;
        var chart = chartPlayer.ActiveChartAsset;
        if (chart == displayedChart) return;
        displayedChart = chart;
        songTitle.text = MouseModeSongSelection.DisplayTitle(chart);
        if (songCover != null)
        {
            songCover.sprite = chart != null ? chart.songSelectJacket : null;
            songCover.enabled = songCover.sprite != null;
        }
    }

    private void RefreshValues(bool force, float dt = 0f, bool animate = false)
    {
        if (comboValue == null || scoreValue == null) return;
        int combo = chartPlayer != null ? chartPlayer.Combo : 0;
        int score = ReadBattleScore();
        int hits = bulletDirector != null ? bulletDirector.HitCount : 0;
        int perfect=chartPlayer!=null?chartPlayer.PerfectCount:0;
        // Start each new target at the last visible integer. Rapid notes
        // interrupt the roll without a queue, jump or accumulated delay.
        // Deductions and new hits cancel the pending roll immediately.
        if (force || !animate || displayedScore < 0 ||
            SnapScoreRoll(score, displayedScore, scoreRollTarget, hits, displayedHitCount))
        {
            scoreRollFrom = scoreRollTarget = score;
            scoreRollElapsed = ScoreRollDuration;
        }
        else if (score != scoreRollTarget)
        {
            scoreRollFrom = displayedScore;
            scoreRollTarget = score;
            scoreRollElapsed = 0f;
        }
        scoreRollElapsed = Mathf.Min(ScoreRollDuration, scoreRollElapsed + dt);
        int nextScore = ScoreRollValue(scoreRollFrom, scoreRollTarget, scoreRollElapsed);
        if (force || nextScore != displayedScore)
        {
            displayedScore = nextScore;
            scoreValue.text = displayedScore.ToString("D7");
        }
        if (force || combo != displayedCombo)
        {
            if (!force && displayedCombo >= 0 && combo > displayedCombo)
            {
                comboPulseFrom = comboVisualScale;
                comboPulseElapsed = 0f;
                perfectTintElapsed=displayedPerfect>=0&&perfect-displayedPerfect==combo-displayedCombo?0f:.22f;
            }
            if (force || combo <= 0)
            {
                perfectTintElapsed=.22f;
                ResetComboPulse();
            }
            displayedCombo = combo;
            comboValue.text = Mathf.Max(0,combo).ToString();
            if (combo <= 0 && centerComboVisibility != null) centerComboVisibility.alpha=0f;
        }
        displayedPerfect=perfect;
        displayedHitCount=hits;
    }
}
