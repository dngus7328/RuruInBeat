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
    [SerializeField] private TMP_FontAsset preferredFont;
    [Header("HUD objects (separate editable children)")]
    [SerializeField] private TMP_Text comboValue;
    [SerializeField] private TMP_Text scoreValue;
    [SerializeField] private TMP_Text songTitle;
    [SerializeField] private Image songCover;
    private MouseModeChartAsset displayedChart;
    private int displayedScore = -1, displayedCombo = -1;
    private float comboPulseElapsed = .12f;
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

    public static float ComboPulseScale(float seconds)
    {
        float t=Mathf.Clamp(seconds,0f,.12f);
        return t<.04f ? Mathf.Lerp(1f,1.05f,t/.04f) :
            Mathf.Lerp(1.05f,1f,Mathf.SmoothStep(0f,1f,(t-.04f)/.08f));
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
        RefreshValues(false);
        RefreshSongReadout();
        if (centerComboVisibility != null)
        {
            var save=SaveManager.Instance;
            float opacity=save!=null && save.Data!=null ? save.Data.comboOpacity : .25f;
            centerComboVisibility.alpha=ComboAlpha(displayedCombo,opacity,bootSequence==null||bootSequence.IsHudRevealed);
            comboPulseElapsed=displayedCombo>0 ? Mathf.Min(.12f,comboPulseElapsed+Time.unscaledDeltaTime) : .12f;
            centerCombo.localScale=Vector3.one*ComboPulseScale(comboPulseElapsed);
            perfectTintElapsed=Mathf.Min(.22f,perfectTintElapsed+Time.unscaledDeltaTime);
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

    private void RefreshValues(bool force)
    {
        if (comboValue == null || scoreValue == null) return;
        int combo = chartPlayer != null ? chartPlayer.Combo : 0;
        int score = chartPlayer != null ? chartPlayer.Score : 0;
        int perfect=chartPlayer!=null?chartPlayer.PerfectCount:0;
        if (force || score != displayedScore)
        {
            displayedScore = score;
            scoreValue.text = Mathf.Max(0,score).ToString("D7");
        }
        if (force || combo != displayedCombo)
        {
            if(displayedCombo>=0&&combo>displayedCombo)
            {
                comboPulseElapsed=0f;
                perfectTintElapsed=displayedPerfect>=0&&perfect-displayedPerfect==combo-displayedCombo?0f:.22f;
            }
            if(combo<=0)perfectTintElapsed=.22f;
            if (combo <= 0) comboPulseElapsed=.12f;
            displayedCombo = combo;
            comboValue.text = Mathf.Max(0,combo).ToString();
            if (combo <= 0 && centerComboVisibility != null) centerComboVisibility.alpha=0f;
        }
        displayedPerfect=perfect;
    }
}
