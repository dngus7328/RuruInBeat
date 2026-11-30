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
    private float comboPop = 1f;
    private Vector3 comboBaseScale = Vector3.one;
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
        readoutVisibility.alpha = bootSequence == null || bootSequence.IsDisplayPowered ? 1f : 0f;

        // Never rebuild an authored object or overwrite its Inspector layout.
        GetText(root, "Combo_Label", "COMBO", .69f,.60f,.80f,.92f,17,TextAlignmentOptions.Center);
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
        if (comboValue != null) comboBaseScale = comboValue.rectTransform.localScale;
        RefreshValues(true);
        RefreshSongReadout();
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
            readoutVisibility.alpha = bootSequence == null || bootSequence.IsDisplayPowered ? 1f : 0f;
        RefreshValues(false);
        RefreshSongReadout();
        if (Mathf.Abs(comboPop - 1f) > .001f)
        {
            comboPop = Mathf.MoveTowards(comboPop,1f,Time.unscaledDeltaTime*1.8f);
            comboValue.rectTransform.localScale = comboBaseScale * comboPop;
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
        songTitle.text = chart != null ? chart.displayTitle : "";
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
        if (force || score != displayedScore)
        {
            displayedScore = score;
            scoreValue.text = Mathf.Max(0,score).ToString("D7");
        }
        if (force || combo != displayedCombo)
        {
            if (displayedCombo >= 0 && combo > displayedCombo)
            {
                comboBaseScale = comboValue.rectTransform.localScale / Mathf.Max(.001f,comboPop);
                comboPop = 1.055f;
                comboValue.rectTransform.localScale = comboBaseScale * comboPop;
            }
            displayedCombo = combo;
            comboValue.text = Mathf.Max(0,combo).ToString();
        }
    }
}
