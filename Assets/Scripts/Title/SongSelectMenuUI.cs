using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LuluInBeat.MouseMode.ChartSystem;

/// <summary>
/// Song selection built from editor-created MouseModeChartAsset files.
/// All existing user-authored RectTransforms, anchors, sizes and hierarchy
/// remain untouched. Only text, colors, sprites and button state are updated.
/// </summary>
[DisallowMultipleComponent]
public sealed class SongSelectMenuUI : MonoBehaviour
{
    // Legacy scene references are retained so a previously generated
    // SongSelectScene still functions without replacing the user's layout.
    [Serializable]
    public sealed class Track
    {
        public string displayTitle;
        public Sprite jacket;
        public Sprite illustration;
        public MouseModeChartAsset[] charts = Array.Empty<MouseModeChartAsset>();
        public string[] sceneNames = Array.Empty<string>();
    }

    [SerializeField, HideInInspector]
    private Track[] tracks = Array.Empty<Track>();

    [Header("Automatic catalog: updated when editor chart .assets change")]
    [SerializeField] private SongSelectChartCatalog catalog;

    [Header("Optional manual chart asset override (empty = auto catalog)")]
    [SerializeField] private MouseModeChartAsset[] chartFiles =
        Array.Empty<MouseModeChartAsset>();

    [Header("Existing editable list slots")]
    [SerializeField] private Button[] trackButtons = Array.Empty<Button>();
    [SerializeField] private Image[] trackRowBackgrounds = Array.Empty<Image>();
    [SerializeField] private TMP_Text[] trackRowLabels = Array.Empty<TMP_Text>();

    [Header("Selected track info")]
    [SerializeField] private TMP_Text selectedTitle;
    [SerializeField] private TMP_Text selectedLevel;
    [SerializeField] private TMP_Text selectedBpm;
    [SerializeField] private TMP_Text selectedDuration;
    [SerializeField] private TMP_Text selectedDifficulty;
    [SerializeField] private TMP_Text previewStatus;
    [SerializeField] private Image jacketImage;
    [SerializeField] private GameObject jacketPlaceholder;

    [Header("Buttons")]
    [SerializeField] private Button previousDifficultyButton;
    [SerializeField] private Button nextDifficultyButton;
    [SerializeField] private Button previewButton;
    [SerializeField] private Button playButton;
    [SerializeField] private Button backButton;
    [SerializeField] private Button storyLibraryButton;
    [SerializeField] private GameObject storyUnreadDot;
    [SerializeField] private AudioSource previewSource;

    [Header("Shared mouse gameplay scene")]
    [SerializeField] private string gameplaySceneName = "Mouse";

    [Header("Selection colors and short preview")]
    [SerializeField] private Color normalRow =
        new Color(.15f, .145f, .22f, 1f);
    [SerializeField] private Color selectedRow =
        new Color(.32f, .27f, .43f, 1f);
    // Reuse the user's original TitleUI selected-category illustration.
    // Only the actually selected song row displays this sprite.
    // Other rows keep their original flat background and click behavior.
    [SerializeField] private Sprite selectedRowArtwork;
    [SerializeField, Range(0f, 1f)] private float previewVolume = .28f;
    [SerializeField, Range(5f, 25f)] private float previewSegmentSeconds = 15f;
    [Header("PC music library / no layout movement")]
    [SerializeField] private bool enableMatteSelectionOutline = true;
    [Header("Arcade-only interface translation")]
    [SerializeField] private bool useArcadeLocalization = false;
    [SerializeField] private SongSelectLanguage interfaceLanguage =
        SongSelectLanguage.Korean;
    private TMP_Text[] rowLevelLabels;
    [Header("Editable scene layout (bake once in Edit Mode)")]
    [SerializeField] private bool sceneLayoutBaked;
    [SerializeField] private Image[] cartridgeFaces, cartridgeCovers;
    [SerializeField] private Image selectedSongBackdrop;
    [SerializeField] private TMP_Text selectedSongOriginalName;
    [SerializeField] private TMP_Text selectedSongLevelCaption;
    [SerializeField] private Image[] selectedRowMarks;
    [SerializeField] private Sprite cartridgeEmpty;
    private Sprite cartridgeNormal, cartridgeActive;
    private MouseModeChartAsset motionChart;
    private bool motionChartKnown;
    [SerializeField] private TMP_Text bestRecord;
    [SerializeField] private Image[] rowRankBadges;
    [SerializeField] private Image bestRankBadge;
    private RuruOriginalUITheme rankTheme;
    [SerializeField] private RectTransform previewMeter;
    [SerializeField] private Color deckNormalColor = new Color32(38,31,49,85);
    [SerializeField] private Color deckSelectedColor = new Color32(252,234,226,255);
    [SerializeField] private Color deckNormalText = new Color32(246,235,240,255);
    [SerializeField] private Color deckSelectedText = new Color32(36,29,52,255);
    [SerializeField] private Color deckNormalLevel = new Color32(192,172,229,255);

    public bool SceneLayoutBaked => sceneLayoutBaked;

    // Language changes display labels only. Chart assets, audio and
    // original song titles remain unchanged.
    public void SetLanguage(SongSelectLanguage next)
    {
        interfaceLanguage = RuruLocale.Normalize((int)next);
        if (Application.isPlaying) RuruLocale.SetLanguage(interfaceLanguage);
        if (useArcadeLocalization) ApplyArcadeLabels();
        else ApplyPrototypeGameConsoleLabels();
        // In title-sort mode, changing the UI language also reorders the
        // displayed Korean/English/Japanese titles consistently.
        SortSongs(true);
        if (browseUI != null) browseUI.SetLanguage(interfaceLanguage);
        BindStoryLibraryButton();
        UpdatePreviewToggleAppearance();
        UpdateSelectionHint();
    }

    public void CycleLanguage()
    {
        SetLanguage((SongSelectLanguage)(((int)interfaceLanguage + 1) % 3));
    }

    private SongSelectLanguage TitleLanguage => interfaceLanguage;

    private string Localized(string key, string original)
    {
        return useArcadeLocalization || interfaceLanguage != SongSelectLanguage.Korean
            ? SongSelectLocalization.Get(interfaceLanguage, key) : original;
    }
    [SerializeField] private Color selectedOutline =
        new Color(.86f, .75f, .90f, .85f);
    [SerializeField, Range(.05f, .4f)] private float previewFadeIn = .22f;
    private enum SortMode { Title, Level, BPM, Rank }
    private SortMode sortMode = SortMode.Title;
    private int rankFilter;
    public int RankFilter => rankFilter;
    // 0 all, 1 SS, 2 S, 3 A, 4 B, 5 C, 6 no clear, 7 not SS.
    public static bool MatchesRankFilter(int filter,int score)
    {
        string rank=MouseModeResultFlow.RankForScore(score);
        switch(filter)
        {
            case 1:return rank=="SS";
            case 2:return rank=="S";
            case 3:return rank=="A";
            case 4:return rank=="B";
            case 5:return rank=="C";
            case 6:return rank=="FAILED";
            case 7:return rank!="SS";
            default:return true;
        }
    }
    public void SetRankFilter(int filter)
    {
        if(gameLaunchInProgress)return;
        filter=Mathf.Clamp(filter,0,7);
        if(rankFilter==filter)return;
        rankFilter=filter;
        ApplyBrowseFilters(CurrentSong!=null?CurrentSong.clip:null);
    }
    private Outline[] rowOutlines;
    private TMP_Text sortLabel;
    private TMP_Text artistLabel;
    private TMP_Text cartridgeLabel;
    private float previewShownVolume;
    private AudioClip previewRequestedClip;
    private bool previewPending;
    private float previewReadyAt;
    private const float PreviewDebounce = .18f;
    private const float PreviewFadeOut = .12f;

    private sealed class SongEntry
    {
        public AudioClip clip;
        public string title;
        public Sprite jacket;
        public Sprite illustration;
        public readonly List<MouseModeChartAsset> charts =
            new List<MouseModeChartAsset>();
    }

    private readonly List<SongEntry> songs = new List<SongEntry>();
    private Sprite fallbackJacket;
    private TMP_Text trackCountLabel;
    private TMP_Text[] rowNumbers;
    private RectTransform listArea;
    private int selectedIndex;
    private int difficultyIndex;
    private bool cartridgeClickArmed;
    private bool gameLaunchInProgress;
    private SongSelectArcadeMotion arcadeMotion;
    private SongSelectBrowseUI browseUI;
    private readonly List<SongEntry> matchedSongs = new List<SongEntry>();
    private string searchQuery = "";
    private int levelMin=1;
    private int levelMax=15;
    // Sentinel bounds always include future songs whose BPM differs from
    // today's six demo tracks.
    private int bpmMin=int.MinValue;
    private int bpmMax=int.MaxValue;
    private int pageIndex;

    public int CurrentPage => pageIndex;
    public int LevelMin => levelMin;
    public int LevelMax => levelMax;
    public int BpmMin => bpmMin==int.MinValue ? BpmBoundMin :
        Mathf.Clamp(bpmMin,BpmBoundMin,BpmBoundMax);
    public int BpmMax => bpmMax==int.MaxValue ? BpmBoundMax :
        Mathf.Clamp(bpmMax,BpmBoundMin,BpmBoundMax);
    public int BpmBoundMin
    {
        get
        {
            if(songs.Count==0)return 60;
            int lowest=int.MaxValue;
            foreach(SongEntry song in songs)
                lowest=Mathf.Min(lowest,
                    Mathf.RoundToInt(song.charts[0].data.bpm));
            return Mathf.Max(1,Mathf.FloorToInt((lowest-10)/10f)*10);
        }
    }
    public int BpmBoundMax
    {
        get
        {
            if(songs.Count==0)return 240;
            int highest=0;
            foreach(SongEntry song in songs)
                highest=Mathf.Max(highest,
                    Mathf.RoundToInt(song.charts[0].data.bpm));
            return Mathf.CeilToInt((highest+10)/10f)*10;
        }
    }
    public int CurrentSortIndex => (int)sortMode;
    public int MatchCount => matchedSongs.Count;
    public int PageCount => Mathf.Max(1,
        Mathf.CeilToInt(matchedSongs.Count / (float)PageSize));

    // Read-only feedback for the dedicated cartridge-scene animator.
    // The original music library scene keeps its current behavior.
    public int ArcadeSelectedIndex =>
        matchedSongs.Count == 0 ? -1 : selectedIndex;
    public int ArcadeDifficultyIndex => difficultyIndex;
    // A cartridge is only visibly lifted after the player's first click.
    public bool ArcadeCartridgeRaised => cartridgeClickArmed;
    public float PreviewProgress
    {
        get
        {
            if (previewSource == null || previewSource.clip == null ||
                previewPending || !previewEnabled || !previewSource.isPlaying)
                return 0f;
            return Mathf.Clamp01((previewSource.time - previewStart) /
                Mathf.Max(.01f, previewEnd - previewStart));
        }
    }

    // The user's ON/OFF choice survives closing the screen and restarting
    // the game. ON loops the selected song preview; OFF stops all preview audio.
    private const string PreviewPreferenceKey =
        "LuluInBeat.SongSelect.AutoplayPreview";
    private bool previewEnabled = true;
    public bool PreviewEnabled => previewEnabled;
    private float previewStart, previewEnd;
    private TMP_Text previewToggleCaption;
    private Image previewToggleBackground;
    private static readonly Color PreviewOnColor =
        new Color(.54f, .38f, .55f, 1f);
    private static readonly Color PreviewOffColor =
        new Color(.21f, .18f, .27f, 1f);

#if UNITY_EDITOR
    /// <summary>First-time wiring only. Never called by runtime.</summary>
    public void ConfigureInitialLayout(
        Button[] buttons, Image[] backgrounds, TMP_Text[] rowTitles,
        TMP_Text title, TMP_Text level, TMP_Text bpm,
        TMP_Text duration, TMP_Text difficulty, TMP_Text status,
        Image cover, GameObject noCover, Button previousDifficulty,
        Button nextDifficulty, Button preview, Button play, Button back,
        AudioSource source)
    {
        trackButtons = buttons;
        trackRowBackgrounds = backgrounds;
        trackRowLabels = rowTitles;
        selectedTitle = title;
        selectedLevel = level;
        selectedBpm = bpm;
        selectedDuration = duration;
        selectedDifficulty = difficulty;
        previewStatus = status;
        jacketImage = cover;
        jacketPlaceholder = noCover;
        previousDifficultyButton = previousDifficulty;
        nextDifficultyButton = nextDifficulty;
        previewButton = preview;
        playButton = play;
        backButton = back;
        previewSource = source;
    }
#endif

    private void Awake()
    {
        interfaceLanguage = RuruLocale.Current;
        // Lookup only; no creation, resizing, reparenting or positioning.
        rankTheme = Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        fallbackJacket = jacketImage != null ? jacketImage.sprite : null;
        previewEnabled = true; // Always preview automatically; ignore obsolete preference.
        arcadeMotion = GetComponent<SongSelectArcadeMotion>();
        if (previewButton != null)
        {
            previewToggleBackground = previewButton.targetGraphic as Image;
            previewToggleCaption = previewButton.GetComponentInChildren<TMP_Text>(
                true);
        }
        listArea = transform.Find("TrackListPanel") as RectTransform;
        trackCountLabel = transform.Find("TrackCount") != null ?
            transform.Find("TrackCount").GetComponent<TMP_Text>() : null;

        // The existing Footnote doubles as a short contextual instruction.
        // It is updated after every selection; no additional HUD is spawned.
        sortLabel = ChildText("Footnote");
        artistLabel = ChildText("SelectedTrackPanel/TrackLabel");
        cartridgeLabel = ChildText("SelectedTrackPanel/" +
            "JacketImage_Replaceable/NoJacketArt_Placeholder/" +
            "JacketPlaceholderLabel");
        rowOutlines = new Outline[trackButtons.Length];
        rowNumbers = new TMP_Text[trackButtons.Length];
        rowLevelLabels = new TMP_Text[trackButtons.Length];
        for (int i = 0; i < trackButtons.Length; i++)
        {
            if (trackButtons[i] == null) continue;
            if (enableMatteSelectionOutline &&
                i < trackRowBackgrounds.Length &&
                trackRowBackgrounds[i] != null)
            {
                Image image = trackRowBackgrounds[i];
                Outline border = image.GetComponent<Outline>();
                if (border == null)
                    border = image.gameObject.AddComponent<Outline>();
                border.effectDistance = new Vector2(1.2f, -1.2f);
                border.useGraphicAlpha = false;
                rowOutlines[i] = border;
            }
            Transform number = trackButtons[i].transform.Find("Index");
            if (number != null)
                rowNumbers[i] = number.GetComponent<TMP_Text>();
            Transform levelBadge = trackButtons[i].transform.Find(
                "Arcade_RowLevel");
            if (levelBadge != null)
                rowLevelLabels[i] = levelBadge.GetComponent<TMP_Text>();

            // Wire the actual cartridge button. Polling mouse-down separately
            // misses some UI events and can double-trigger when Button handles
            // the same gesture. One release = exactly one selection.
            int slot = i;
            trackButtons[i].onClick.AddListener(
                () => OnCartridgeClicked(pageIndex * PageSize + slot));
        }

        // Preview is automatic; the old toggle is not bound.
        if (backButton != null)
            backButton.onClick.AddListener(BackToTitle);
        if(playButton!=null && playButton.onClick.GetPersistentEventCount()==0)
            playButton.onClick.AddListener(PlaySelected);

        if (previewSource != null)
        {
            previewSource.playOnAwake = false;
            previewSource.loop = false;
            previewSource.volume = 0f;
            previewShownVolume = 0f;
        }

        // Compatibility for scenes saved before the one-time editor bake.
        // Once baked, never run the layout constructor in Play Mode again.
        if (!sceneLayoutBaked) BuildBeatDeckLayout();
        else if (arcadeMotion != null) arcadeMotion.enabled = false;
        RuruConsoleUI.ApplyPrintAction(playButton,true);
        if (useArcadeLocalization)
            ApplyArcadeLabels();
        else
            ApplyPrototypeGameConsoleLabels();
        UpdatePreviewToggleAppearance();
        // The empty-jacket visual is now a plain reserved cover slot.
        // Do not spawn a fake spectrum until the real jacket is assigned.
        browseUI = GetComponent<SongSelectBrowseUI>();
        if (browseUI == null)
            browseUI = gameObject.AddComponent<SongSelectBrowseUI>();
        browseUI.Initialize(this,
            selectedTitle != null ? selectedTitle.font :
                TMP_Settings.defaultFontAsset, interfaceLanguage);

        HidePreviewControls();
        BuildCarouselLayout();
        // The bake and the legacy constructor both may have changed targetGraphic.
        if (previewButton != null)
            previewToggleBackground = previewButton.targetGraphic as Image;
        UpdatePreviewToggleAppearance();
        BuildCatalog();
        SortSongs(false);
        BindStoryLibraryButton();
        RuruMenuMotion.AttachTree(transform);
        // Prepare actual authored TMP faces including the search field,
        // without translating arbitrary song titles or player-entered text.
        foreach(var label in GetComponentsInChildren<TMP_Text>(true)) RuruLocale.PrepareFont(label.font,label.text);
    }



#if UNITY_EDITOR
    // The existing visual constructor is used ONCE, outside Play Mode.
    // Saving the scene serializes every child, transform and component reference.
    [ContextMenu("Bake Current Song Select Layout Into Scene")]
    public void BakeCurrentLayoutIntoScene()
    {
        if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play Mode before baking the song-select layout.", this);
            return;
        }
        if (sceneLayoutBaked)
        {
            Debug.Log("Song select layout is already editable. Change its scene objects directly.", this);
            return;
        }
        if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded ||
            transform.Find("TrackListPanel") == null ||
            transform.Find("SelectedTrackPanel") == null)
        {
            Debug.LogError("Open the existing SongSelectScene before baking.", this);
            return;
        }
        if (Resources.Load<Sprite>("RuruArt/UI/StudioRow") == null ||
            Resources.Load<Sprite>("RuruArt/UI/StudioRowFocus") == null ||
            Resources.Load<Sprite>("RuruArt/UI/StudioHero") == null ||
            Resources.Load<Sprite>("RuruArt/UI/PinoWingMark") == null)
        {
            Debug.LogError("Song-select artwork is missing; layout was not baked.", this);
            return;
        }
        if (transform.Find("Background/SelectedSongBackdrop") != null ||
            transform.Find("TrackListPanel/BrowseBar") != null)
        {
            Debug.LogError("Generated layout objects already exist. Resolve the duplicate layout before baking.", this);
            return;
        }

        UnityEditor.Undo.IncrementCurrentGroup();
        int undoGroup = UnityEditor.Undo.GetCurrentGroup();
        UnityEditor.Undo.SetCurrentGroupName("Bake Song Select Layout");
        UnityEditor.Undo.RegisterFullObjectHierarchyUndo(gameObject, "Bake Song Select Layout");
        var previous = new HashSet<GameObject>();
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            previous.Add(child.gameObject);

        // Prepare the same references that Awake normally looks up,
        // without starting audio, adding gameplay listeners or loading a chart.
        listArea = transform.Find("TrackListPanel") as RectTransform;
        arcadeMotion = GetComponent<SongSelectArcadeMotion>();
        artistLabel = ChildText("SelectedTrackPanel/TrackLabel");
        rowOutlines = new Outline[trackButtons.Length];
        rowNumbers = new TMP_Text[trackButtons.Length];
        rowLevelLabels = new TMP_Text[trackButtons.Length];
        for (int i = 0; i < trackButtons.Length; i++)
        {
            if (trackButtons[i] == null) continue;
            rowNumbers[i] = trackButtons[i].transform.Find("Index")?.GetComponent<TMP_Text>();
            rowLevelLabels[i] = trackButtons[i].transform.Find("Arcade_RowLevel")?.GetComponent<TMP_Text>();
            if (i < trackRowBackgrounds.Length && trackRowBackgrounds[i] != null)
                rowOutlines[i] = trackRowBackgrounds[i].GetComponent<Outline>();
        }

        BuildBeatDeckLayout();
        browseUI = GetComponent<SongSelectBrowseUI>();
        if (browseUI == null)
            browseUI = UnityEditor.Undo.AddComponent<SongSelectBrowseUI>(gameObject);
        browseUI.BakeControls(this, interfaceLanguage);
        HidePreviewControls();
        if (useArcadeLocalization) ApplyArcadeLabels();
        else ApplyPrototypeGameConsoleLabels();

        // Use the actual first song art for the editor preview, not invented art.
        // Runtime will still resolve the actual selected catalog song.
        if (tracks != null && tracks.Length > 0)
        {
            if (jacketImage != null && tracks[0].jacket != null)
            {
                jacketImage.sprite = tracks[0].jacket;
                jacketImage.color = Color.white;
                if (jacketPlaceholder != null) jacketPlaceholder.SetActive(false);
            }
            if (selectedSongBackdrop != null)
                selectedSongBackdrop.sprite = tracks[0].illustration;
            for (int i = 0; i < cartridgeCovers.Length && i < tracks.Length; i++)
                if (cartridgeCovers[i] != null && tracks[i].jacket != null)
                    cartridgeCovers[i].sprite = tracks[i].jacket;
        }
        sceneLayoutBaked = true;
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (!previous.Contains(child.gameObject) && child.parent != null &&
                previous.Contains(child.parent.gameObject))
                UnityEditor.Undo.RegisterCreatedObjectUndo(child.gameObject, "Bake Song Select Layout");
        }
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.EditorUtility.SetDirty(browseUI);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        UnityEditor.Undo.CollapseUndoOperations(undoGroup);
        Debug.Log("Song select layout baked. Save the scene (Ctrl+S), then edit it in the Inspector.", this);
    }
#endif

    // The beat deck is an illustrated cartridge library. Each independent PNG
    // is a physical part; all real song titles, artwork and stats remain live.
    private void BuildBeatDeckLayout()
    {
        if(listArea==null || transform.Find("SelectedTrackPanel")==null) return;
        cartridgeNormal=Resources.Load<Sprite>("RuruArt/UI/StudioRow");
        cartridgeActive=Resources.Load<Sprite>("RuruArt/UI/StudioRowFocus");
        cartridgeEmpty=Resources.Load<Sprite>("RuruArt/UI/BeatTarget");
        var dock=Resources.Load<Sprite>("RuruArt/UI/StudioHero");
        var wing=Resources.Load<Sprite>("RuruArt/UI/PinoWingMark");
        if(cartridgeNormal==null || cartridgeActive==null || dock==null || wing==null) return;

        if(arcadeMotion!=null) arcadeMotion.enabled=false;
        var detail=transform.Find("SelectedTrackPanel") as RectTransform;
        var background=transform.Find("Background")?.GetComponent<Image>();
        if(background!=null)
        {
            // The jacket and authored chart background supply the visual identity.
            // This is a full-bleed composition, not a panel on a generic pale page.
            background.sprite=null; background.type=Image.Type.Simple;
            background.color=new Color32(34,26,48,255);
            background.transform.SetAsFirstSibling();
            selectedSongBackdrop=DeckImage(background.transform,"SelectedSongBackdrop",0,0,1,1,null);
            if (!sceneLayoutBaked) selectedSongBackdrop.color=new Color(1f,1f,1f,.36f);
            selectedSongBackdrop.preserveAspect = true;
            RuruConsoleUI.Strip(background.transform,"LeftScrim",0,0,.535f,1,new Color32(27,20,42,166));
            RuruConsoleUI.Strip(background.transform,"BrowseSurface",.535f,0,1,1,new Color32(31,24,46,247));
            RuruConsoleUI.Strip(background.transform,"CompositionDivider",.534f,0,.535f,1,new Color32(144,119,184,70));
        }
        foreach(Transform child in transform)
            if(child.name.StartsWith("Arcade_",StringComparison.Ordinal) || (child.name=="BottomRule" || child.name=="HeaderRule" || child.name=="TopRule"))
                child.gameObject.SetActive(false);
        foreach(Transform child in listArea)
            if(child.name.StartsWith("Arcade_",StringComparison.Ordinal) || child.name=="LeftPanelTopEdge" ||
                child.name=="ListHeading" || child.name=="ListSubheading")
                child.gameObject.SetActive(false);
        foreach(Transform child in detail)
            if(child.name.StartsWith("Arcade_",StringComparison.Ordinal) || child.name=="RightPanelTopEdge" ||
                child.name=="DetailRule" || child.name=="DifficultyLabel" || child.name=="InfoHeading")
                child.gameObject.SetActive(false);
        var shelfBg=listArea.GetComponent<Image>();
        if(shelfBg!=null) { shelfBg.sprite=null; shelfBg.color=Color.clear; shelfBg.raycastTarget=false; }
        var detailBg=detail.GetComponent<Image>();
        if(detailBg!=null) detailBg.color=Color.clear;

        Place(listArea,.565f,.080f,.966f,.873f);
        Place(detail,.055f,.085f,.503f,.855f);
        // The single illustrated chassis supplies the outer header and footer;
        // no duplicate window borders are placed above it.
        // No duplicate header trim.
        // The casing already identifies the game.
        var heading=ChildText("PageHeading");
        if(heading!=null){Place(heading.rectTransform,.145f,.887f,.51f,.974f);heading.color=RuruConsoleUI.Paper;heading.alignment=TextAlignmentOptions.MidlineLeft;heading.font=RuruConsoleUI.Font();heading.enableAutoSizing=true;heading.fontSizeMin=30;heading.fontSizeMax=56;}
        var subtitle=transform.Find("PageSubtitle");if(subtitle!=null) subtitle.gameObject.SetActive(false);
        var footnote=transform.Find("Footnote") as RectTransform;
        Place(footnote,.057f,.022f,.97f,.065f);
        if(footnote!=null){var ft=footnote.GetComponent<TMP_Text>();if(ft!=null){ft.color=RuruConsoleUI.Muted;ft.alignment=TextAlignmentOptions.MidlineLeft;ft.fontSize=23;ft.fontSizeMax=23;}}
        if(footnote!=null) footnote.gameObject.SetActive(false);
        Place(backButton!=null ? backButton.transform as RectTransform:null,.054f,.908f,.129f,.963f);
        // Preserve the inspector path for earlier editable-layout captures.
        var emblem=DeckImage(transform,"PinoWingMark",.916f,.897f,.965f,.961f,wing);
        emblem.gameObject.SetActive(false);
        // Song selection is a music library, not a copy of the playfield casing.
        // Floating record artwork, without an enclosing rectangular card.
        // Thin lavender mat and offset shadow echo the original illustration outlines.
        // Keep the previous Inspector objects inactive; they no longer draw.
        var shade=RuruConsoleUI.Strip(detail,"JacketShadow",.016f,.337f,.570f,.934f,Color.clear);
        shade.transform.SetAsFirstSibling();
        shade.gameObject.SetActive(false);
        var mat=RuruConsoleUI.Strip(detail,"JacketMat",0,.355f,.557f,.955f,Color.clear);
        mat.transform.SetSiblingIndex(shade.transform.GetSiblingIndex()+1);
        mat.gameObject.SetActive(false);
        RuruConsoleUI.Strip(detail,"MetadataRule",.604f,.550f,1,.553f,RuruConsoleUI.Lilac);
        RuruConsoleUI.Strip(detail,"RecordRule",0,.222f,1,.224f,new Color32(135,112,169,255));
        selectedSongLevelCaption=RuruConsoleUI.Text(detail,"LevelCaption","LEVEL",.61f,.825f,.99f,.91f,25,RuruConsoleUI.Lilac);
        selectedSongOriginalName=RuruConsoleUI.Text(detail,"OriginalSongTitle","",0,.24f,1,.30f,24,RuruConsoleUI.Muted);
        var backText=backButton!=null ? backButton.GetComponentInChildren<TMP_Text>(true):null;
        if(backText!=null){backText.color=RuruConsoleUI.Paper;backText.enableAutoSizing=true;}
        if(backButton!=null) StyleDeckButton(backButton,false);
        cartridgeFaces=new Image[trackButtons.Length];
        cartridgeCovers=new Image[trackButtons.Length];
        selectedRowMarks=new Image[trackButtons.Length];
        rowRankBadges=new Image[trackButtons.Length];
        for(int i=0;i<trackButtons.Length;i++)
        {
            if(trackButtons[i]==null) continue;
            var row=trackButtons[i].transform as RectTransform;
            float b=.645f-i*.112f;
            Place(row,0,b,1,b+.107f);
            row.localRotation=Quaternion.identity;
            row.localScale=Vector3.one;
            foreach(Transform child in row)
                if(child.name.StartsWith("Arcade_",StringComparison.Ordinal) && child.name!="Arcade_RowLevel")
                    child.gameObject.SetActive(false);
            if(i<trackRowBackgrounds.Length && trackRowBackgrounds[i]!=null)
                trackRowBackgrounds[i].color=Color.clear;
            if(rowOutlines!=null && i<rowOutlines.Length && rowOutlines[i]!=null) rowOutlines[i].enabled=false;
            var face=DeckImage(row,"BeatCartridgeArt",0,0,1,1,null);
            face.color=i==0?deckSelectedColor:deckNormalColor;
            face.transform.SetAsFirstSibling();
            face.raycastTarget=true;
            trackButtons[i].targetGraphic=face;
            var cb=trackButtons[i].colors;
            cb.normalColor=Color.white;cb.highlightedColor=new Color(.92f,.85f,1f);cb.pressedColor=new Color(.75f,.68f,.90f);
            cb.selectedColor=Color.white;cb.fadeDuration=.09f;trackButtons[i].colors=cb;
            trackButtons[i].navigation=new Navigation{mode=Navigation.Mode.None};
            cartridgeFaces[i]=face;
            var separator=RuruConsoleUI.Strip(row,"RowSeparator",.025f,0,.975f,.009f,new Color32(100,81,131,155));
            separator.transform.SetAsFirstSibling();
            selectedRowMarks[i]=RuruConsoleUI.Strip(row,"SelectedAccent",0,.07f,.008f,.93f,RuruConsoleUI.Lilac);
            selectedRowMarks[i].enabled=i==0;
            var cover=DeckImage(row,"CartridgeCover",.030f,.08f,.143f,.92f,cartridgeEmpty);
            cover.preserveAspect=true; cartridgeCovers[i]=cover;
            rowRankBadges[i]=DeckImage(row,"BestRankBadge",.69f,.12f,.82f,1.02f,null);
            rowRankBadges[i].preserveAspect=true;
            rowRankBadges[i].enabled=false;
            if(i<trackRowLabels.Length && trackRowLabels[i]!=null)
            {
                var title=trackRowLabels[i];
                Place(title.rectTransform,.169f,.10f,.68f,.90f);
                title.alignment=TextAlignmentOptions.MidlineLeft;
                title.font=RuruConsoleUI.Font(); title.enableAutoSizing=true;
                title.fontSizeMin=19; title.fontSizeMax=30;
                title.enableWordWrapping=false; title.overflowMode=TextOverflowModes.Ellipsis;
            }
            if(rowNumbers[i]!=null)
            {
                rowNumbers[i].gameObject.SetActive(false);
                rowNumbers[i].font=RuruConsoleUI.Font(true);
                rowNumbers[i].fontSize=19;rowNumbers[i].alignment=TextAlignmentOptions.MidlineLeft;
            }
            if(rowLevelLabels[i]!=null)
            {
                Place(rowLevelLabels[i].rectTransform,.835f,.11f,.98f,.89f);
                rowLevelLabels[i].font=RuruConsoleUI.Font(true);
                rowLevelLabels[i].fontSize=30;rowLevelLabels[i].enableAutoSizing=true;rowLevelLabels[i].fontSizeMin=18;rowLevelLabels[i].fontSizeMax=30;rowLevelLabels[i].alignment=TextAlignmentOptions.Center;
            }
        }

        if(jacketImage!=null)
        {
            Place(jacketImage.rectTransform,.009f,.43f,.49f,.946f);
            jacketImage.preserveAspect=true;
        }
        Place(artistLabel!=null ? artistLabel.rectTransform:null,.61f,.355f,1,.418f);
        Place(selectedTitle!=null ? selectedTitle.rectTransform:null,0,.30f,1,.41f);
        Place(selectedDifficulty!=null ? selectedDifficulty.rectTransform:null,.60f,.78f,.92f,.88f);
        Place(selectedLevel!=null ? selectedLevel.rectTransform:null,.60f,.66f,.92f,.77f);
        Place(selectedBpm!=null ? selectedBpm.rectTransform:null,.60f,.58f,.92f,.66f);
        Place(selectedDuration!=null ? selectedDuration.rectTransform:null,.60f,.50f,.92f,.58f);
        foreach(var text in new[]{artistLabel,selectedTitle,selectedDifficulty,selectedLevel,selectedBpm,selectedDuration})
            if(text!=null)
            {
                text.gameObject.SetActive(true);
                text.color=RuruConsoleUI.Paper;text.enableAutoSizing=true;
                text.fontSizeMin=18;text.fontSizeMax=text==selectedTitle?50:28;
                text.alignment=TextAlignmentOptions.MidlineLeft;
            }
        if(selectedTitle!=null){selectedTitle.font=RuruConsoleUI.Font();selectedTitle.color=RuruConsoleUI.Paper;selectedTitle.enableWordWrapping=false;selectedTitle.overflowMode=TextOverflowModes.Ellipsis;}
        if(artistLabel!=null) artistLabel.color=RuruConsoleUI.Muted;
        // Each song currently has one chart. Do not present fake difficulty buttons.
        if(selectedDifficulty!=null) selectedDifficulty.gameObject.SetActive(false);
        if(selectedLevel!=null){Place(selectedLevel.rectTransform,.605f,.660f,1,.825f);selectedLevel.fontSizeMax=70;selectedLevel.fontSizeMin=38;selectedLevel.color=RuruConsoleUI.Paper;selectedLevel.font=RuruConsoleUI.Font(true);}
        if(selectedBpm!=null) Place(selectedBpm.rectTransform,.610f,.462f,1,.545f);
        if(selectedDuration!=null) Place(selectedDuration.rectTransform,.610f,.380f,1,.462f);
        if(previousDifficultyButton!=null) previousDifficultyButton.gameObject.SetActive(false);
        if(nextDifficultyButton!=null) nextDifficultyButton.gameObject.SetActive(false);
        bestRecord=RuruConsoleUI.Text(detail,"BestRecord","BEST  -------",.009f,.112f,.61f,.218f,32,RuruConsoleUI.Paper,display:true);
        bestRankBadge=DeckImage(detail,"BestRankBadge",.389f,.856f,.584f,1.015f,null);
        bestRankBadge.preserveAspect=true;bestRankBadge.enabled=false;
        var stickerMaterial=Resources.Load<Material>("RuruArt/UI/RankSticker");
        if(stickerMaterial!=null)
        {
            bestRankBadge.material=stickerMaterial;
            bestRankBadge.gameObject.AddComponent<RuruRankStickerOutline>();
        }
        if(previewStatus!=null)
        {
            previewStatus.gameObject.SetActive(true);
            Place(previewStatus.rectTransform,.64f,.108f,1,.154f);
            previewStatus.color=RuruConsoleUI.Muted;previewStatus.alignment=TextAlignmentOptions.MidlineRight;
        }
        var meter=RuruConsoleUI.Strip(detail,"PreviewMeter",0,.097f,1,.104f,new Color32(148,126,182,255));
        previewMeter=RuruConsoleUI.Strip(meter.transform,"Fill",0,0,0,1,RuruConsoleUI.Lilac).rectTransform;
        if(playButton!=null)
        {
            playButton.gameObject.SetActive(true);
            Place(playButton.transform as RectTransform,0,0,.66f,.084f);
            StyleDeckButton(playButton,true);
        }
        if(previewButton!=null)
        {
            previewButton.gameObject.SetActive(true);
            Place(previewButton.transform as RectTransform,.68f,0,1,.084f);
            StyleDeckButton(previewButton,false);
        }
    }

    private static void Place(RectTransform rt,float l,float b,float r,float t)
    {
        if(rt==null)return;
        rt.anchorMin=new Vector2(l,b);rt.anchorMax=new Vector2(r,t);
        rt.offsetMin=rt.offsetMax=Vector2.zero;
    }
    private static Image DeckImage(Transform parent,string name,float l,float b,float r,float t,Sprite sprite)
    {
        var image=RuruConsoleUI.Region(parent,name,l,b,r,t).gameObject.AddComponent<Image>();
        image.sprite=sprite;image.raycastTarget=false;return image;
    }
    private static void StyleDeckButton(Button button,bool primary)
    {
        var old=button.targetGraphic;
        var art=RuruConsoleUI.Strip(button.transform,"BeatDeckKey",0,0,1,1,
            primary?new Color32(252,234,226,255):new Color32(56,44,72,220));
        art.transform.SetAsFirstSibling();art.raycastTarget=true;
        if(old!=null) old.color=Color.clear;
        button.targetGraphic=art;
        foreach(var t in button.GetComponentsInChildren<TMP_Text>(true))
        {
            t.color=primary?RuruConsoleUI.Ink:RuruConsoleUI.Paper;
            t.font=RuruConsoleUI.Font();t.enableAutoSizing=true;t.fontSizeMin=20;t.fontSizeMax=primary?28:22;
        }
    }

    private void SetupAudioDeckVisual()
    {
        // Add only a new visual CHILD to an existing empty jacket slot.
        // Do not modify any previously authored RectTransform on the scene.
        if (jacketPlaceholder == null || previewSource == null)
            return;
        if (jacketPlaceholder.transform.Find("SoundChipSpectrumUI") != null)
            return;

        GameObject child = new GameObject("SoundChipSpectrumUI",
            typeof(RectTransform), typeof(CanvasRenderer),
            typeof(SongSelectSpectrumUI));
        RectTransform r = child.GetComponent<RectTransform>();
        r.SetParent(jacketPlaceholder.transform, false);
        r.anchorMin = new Vector2(.10f, .15f);
        r.anchorMax = new Vector2(.90f, .85f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        child.GetComponent<SongSelectSpectrumUI>().AttachSource(
            previewSource);
        r.SetAsFirstSibling();
    }

    // Temporary copy only. The user's edited Unity text survives future updates.
    // The final artwork is swapped through MouseModeChartAsset.songSelectJacket.
    private void ApplyPrototypeGameConsoleLabels()
    {
        var header = ChildText("PageHeading");
        if(header != null) RuruLocale.Bind(header,"곡 선택");
        RuruLocale.Bind(ChildText("PageSubtitle"),"루루 인 비트");
        RuruLocale.Bind(ChildText("TrackListPanel/ListSubheading"),"클릭으로 선택 · 다시 클릭하면 시작");
        RuruLocale.Bind(ChildText("TrackListPanel/ListHeading"),"곡 목록");
        RuruLocale.Bind(ChildText("SelectedTrackPanel/InfoHeading"),"선택한 곡");
        var startLabel = playButton != null ? playButton.GetComponentInChildren<TMP_Text>(true) : null;
        if(startLabel != null) RuruLocale.Bind(startLabel,"게임 시작");
        var returnLabel = backButton != null ? backButton.GetComponentInChildren<TMP_Text>(true) : null;
        if(returnLabel != null) RuruLocale.Bind(returnLabel,"뒤로");
    }

    private void ApplyArcadeLabels()
    {
        SetInterfaceText("PageHeading", "heading");
        SetInterfaceText("StoryLibraryButton/ButtonText", "story");
        SetInterfaceText("PageSubtitle", "subtitle");
        SetInterfaceText("TrackListPanel/ListHeading", "list");
        SetInterfaceText("TrackListPanel/ListSubheading", "hint");
        SetInterfaceText("SelectedTrackPanel/InfoHeading", "inserted");
        SetInterfaceText("SelectedTrackPanel/DifficultyLabel", "difficulty");
        SetInterfaceText("SelectedTrackPanel/PreviewButton/ButtonText", "listen");
        SetInterfaceText("BackToTitle/ButtonText", "back");
        SetInterfaceText("SelectedTrackPanel/PlaySelected/ButtonText", "play");
        // The menu controls and no-results state explain themselves.
        SetInterfaceText(
            "SelectedTrackPanel/JacketImage_Replaceable/" +
            "NoJacketArt_Placeholder/JacketPlaceholderLabel", "noJacket");
    }

    private void SetInterfaceText(string path, string key)
    {
        TMP_Text label = ChildText(path);
        if (label != null)
        {
            string value=SongSelectLocalization.Get(interfaceLanguage,key);
            RuruConsoleUI.EnsureGlyphs(label.font,value);
            label.text=value;
        }
    }

     private TMP_Text ChildText(string path)
    {
        Transform child = transform.Find(path);
        return child != null ? child.GetComponent<TMP_Text>() : null;
    }

    private void SortSongs(bool keepSelection)
    {
        AudioClip previous = keepSelection && CurrentSong != null
            ? CurrentSong.clip : MouseModeSongSelection.LastBrowsedChart != null
                ? MouseModeSongSelection.LastBrowsedChart.song : null;

        songs.Sort((a, b) =>
        {
            int cmp = 0;
            if (sortMode == SortMode.Level)
                cmp = a.charts[0].data.level.CompareTo(
                    b.charts[0].data.level);
            else if (sortMode == SortMode.BPM)
                cmp = a.charts[0].data.bpm.CompareTo(
                    b.charts[0].data.bpm);
            else if (sortMode == SortMode.Rank)
                cmp = DisplayBestScore(b.charts[0]).CompareTo(DisplayBestScore(a.charts[0]));
            return cmp != 0 ? cmp :
                StringComparer.OrdinalIgnoreCase.Compare(
                    SongSelectLocalization.DisplayChartTitle(TitleLanguage, a.charts[0]),
                    SongSelectLocalization.DisplayChartTitle(TitleLanguage, b.charts[0]));
        });

        ApplyBrowseFilters(previous);
    }

    private void ApplyBrowseFilters(AudioClip previous)
    {
        matchedSongs.Clear();
        string query = (searchQuery ?? "").Trim();
        foreach (SongEntry entry in songs)
        {
            if(!MatchesRankFilter(rankFilter,DisplayBestScore(entry.charts[0])))continue;
            int level = entry.charts[0].data.level;
            if (level < levelMin || level > levelMax) continue;

            // Exact, user-chosen BPM boundaries. The unfiltered state
            // includes the full catalog even when newly imported tracks
            // exceed a hard-coded limit.
            int bpm = Mathf.RoundToInt(entry.charts[0].data.bpm);
            if (bpm < BpmMin || bpm > BpmMax) continue;

            // The same search works with Korean names, the original chart
            // titles, or their supported English and Japanese aliases.
            if (query.Length > 0 &&
                !SongSelectLocalization.SongTitleMatches(
                    entry.title, query))
                continue;
            matchedSongs.Add(entry);
        }

        int chosen = previous == null ? -1 :
            matchedSongs.FindIndex(x => x.clip == previous);
        selectedIndex = matchedSongs.Count == 0 ? -1 :
            (chosen >= 0 ? chosen : 0);
        pageIndex = selectedIndex < 0 ? 0 : selectedIndex / PageSize;
        difficultyIndex = 0;
        cartridgeClickArmed = false;
        RefreshList();
        RefreshDetails();
        UpdateSelectionHint();
        RefreshBrowseControls();
    }

    public void SetSearchQuery(string value)
    {
        if (gameLaunchInProgress) return;
        string next = value ?? "";
        if (string.Equals(searchQuery, next, StringComparison.Ordinal))
            return;
        searchQuery = next;
        ApplyBrowseFilters(CurrentSong != null ? CurrentSong.clip : null);
        if (arcadeMotion != null) arcadeMotion.PulsePage(0);
    }

    public void SetLevelRange(int minimum,int maximum)
    {
        if(gameLaunchInProgress)return;
        int low = Mathf.Clamp(minimum, 1, 15);
        int high = Mathf.Clamp(maximum, low, 15);
        if(levelMin==low && high==levelMax)return;
        levelMin=low;
        levelMax=high;
        ApplyBrowseFilters(CurrentSong != null ? CurrentSong.clip : null);
    }

    public void SetLevelCategory(int category)
    {
        switch (category)
        {
            case 1: SetLevelRange(1, 5); break;
            case 2: SetLevelRange(6, 10); break;
            case 3: SetLevelRange(11, 15); break;
            default: SetLevelRange(1, 15); break;
        }
    }

    public void SetBpmRange(int minimum,int maximum)
    {
        if(gameLaunchInProgress)return;
        int high=Mathf.Clamp(maximum,BpmBoundMin,BpmBoundMax);
        if(BpmMin==BpmBoundMin && high==BpmMax)return;
        // The lower endpoint remains fixed. A full-range upper bound must
        // also include charts imported after this screen opened.
        bpmMin=int.MinValue;
        bpmMax=high>=BpmBoundMax ? int.MaxValue : high;
        ApplyBrowseFilters(CurrentSong != null ? CurrentSong.clip : null);
    }

    public void ResetBrowseFilters()
    {
        if(gameLaunchInProgress)return;
        if(levelMin==1 && levelMax==15 &&
            bpmMin==int.MinValue && bpmMax==int.MaxValue && rankFilter==0)return;
        rankFilter=0;
        levelMin=1;
        levelMax=15;
        bpmMin=int.MinValue;
        bpmMax=int.MaxValue;
        ApplyBrowseFilters(CurrentSong != null ? CurrentSong.clip : null);
    }

    public void CycleSortFromUI()
    {
        CycleSort();
    }

    public void ChangePage(int direction)
    {
        if (gameLaunchInProgress || matchedSongs.Count == 0)
            return;
        if (carouselRoot != null) { MoveCarousel(direction); return; }
        int target = Mathf.Clamp(pageIndex + direction, 0,
            PageCount - 1);
        if (target == pageIndex) return;
        RuruSfx.Play(RuruSfx.Cue.Click);
        pageIndex = target;
        selectedIndex = target * PageSize;
        cartridgeClickArmed = false;
        RefreshList();
        RefreshDetails();
        UpdateSelectionHint();
        RefreshBrowseControls();
        if (arcadeMotion != null) arcadeMotion.PulsePage(direction);
    }

    private void RefreshBrowseControls()
    {
        if (browseUI != null)
            browseUI.Refresh(levelMin,levelMax,BpmMin,BpmMax,
                BpmBoundMin,BpmBoundMax,(int)sortMode,pageIndex,
                PageCount,matchedSongs.Count);
    }

    private void UpdateSelectionHint()
    {
        if (carouselRoot != null)
        {
            carouselHint.text = matchedSongs.Count == 0 ? "" : SongSelectLocalization.Get(TitleLanguage,"again");
            return;
        }
        if (sortLabel != null) sortLabel.gameObject.SetActive(false);
    }

    private void CycleSort()
    {
        cartridgeClickArmed = false;
        sortMode = (SortMode)(((int)sortMode + 1) % 4);
        SortSongs(true);
        RefreshBrowseControls();
        if (arcadeMotion != null) arcadeMotion.PulsePage(0);
    }

    private int PageSize
    {
        get { return Mathf.Max(1, trackButtons.Length); }
    }

    private void BuildCatalog()
    {
        songs.Clear();
        var unique = new HashSet<MouseModeChartAsset>();
        MouseModeChartAsset[] input = chartFiles;
        if (input == null || input.Length == 0)
        {
            if (catalog == null)
                catalog = Resources.Load<SongSelectChartCatalog>(
                    "SongSelectChartCatalog");
            input = catalog != null ? catalog.chartFiles : null;
        }

        if (input != null)
            foreach (MouseModeChartAsset chart in input)
                RegisterChart(chart, unique, null);

        // Backwards-compatible fallback for a scene created by the original
        // six-song script before catalog auto-import has completed.
        if (songs.Count == 0 && tracks != null)
        {
            foreach (Track item in tracks)
            {
                if (item == null || item.charts == null) continue;
                foreach (MouseModeChartAsset chart in item.charts)
                    RegisterChart(chart, unique, item.jacket);
            }
        }

        foreach (SongEntry song in songs)
        {
            song.charts.Sort((a, b) =>
                a.data.level.CompareTo(b.data.level));

            // One playable chart per song. When older chart variants share
            // the AudioClip, prefer the real MOUSE chart and ignore all
            // other variants without touching the source assets.
            int preferred = song.charts.FindIndex(c =>
                string.Equals(c.data.difficulty, "MOUSE",
                    StringComparison.OrdinalIgnoreCase));
            MouseModeChartAsset primary =
                song.charts[preferred >= 0 ? preferred : 0];
            song.charts.Clear();
            song.charts.Add(primary);

            // Prefer the song's normal display name over a placeholder
            // or a difficulty suffix such as " - Challenge".
            MouseModeChartAsset titleChart = song.charts[0];
            foreach (MouseModeChartAsset candidate in song.charts)
            {
                string title = candidate.displayTitle;
                if (string.IsNullOrWhiteSpace(title) ||
                    title == "New Song" || title.Contains("_") ||
                    title.Contains(" - Challenge"))
                    continue;
                titleChart = candidate;
                break;
            }
            song.title = string.IsNullOrWhiteSpace(titleChart.displayTitle)
                ? titleChart.name : titleChart.displayTitle;
            ApplySceneArtwork(song);
        }

        // Auto-import may not finish the first time the editor loads.
        if (songs.Count == 0)
            Debug.LogWarning("[SongSelect] No valid MouseModeChartAsset with " +
                "audio and level 1..15. Open Unity Editor and refresh the chart catalog.");
    }

    // Song-select-only art overrides are serialized on the existing scene
    // tracks. Match by the actual AudioClip, never the translated title or
    // sorted row index. Gameplay chart assets remain unchanged.
    private void ApplySceneArtwork(SongEntry song)
    {
        if (song == null || song.clip == null || tracks == null) return;
        foreach (Track track in tracks)
        {
            if (track == null || track.charts == null) continue;
            foreach (MouseModeChartAsset chart in track.charts)
            {
                if (chart == null || chart.song != song.clip) continue;
                if (track.jacket != null) song.jacket = track.jacket;
                if (track.illustration != null) song.illustration = track.illustration;
                return;
            }
        }
    }

    private void RegisterChart(MouseModeChartAsset chart,
        HashSet<MouseModeChartAsset> unique, Sprite jacket)
    {
        if (chart == null || chart.hideFromSongSelect ||
            !unique.Add(chart) || chart.song == null ||
            chart.data == null || chart.data.level < 1 ||
            chart.data.level > 15 || chart.data.notes == null ||
            chart.data.notes.Count == 0)
            return;

        SongEntry found = null;
        foreach (SongEntry existing in songs)
            if (existing.clip == chart.song) { found = existing; break; }

        Sprite catalogCover = chart.songSelectJacket != null
            ? chart.songSelectJacket : jacket;
        if (found == null)
        {
            found = new SongEntry
            {
                clip = chart.song,
                title = chart.displayTitle,
                jacket = catalogCover
            };
            songs.Add(found);
        }
        if (found.jacket == null && catalogCover != null)
            found.jacket = catalogCover;
        found.charts.Add(chart);
    }

    private SongEntry CurrentSong
    {
        get
        {
            return selectedIndex >= 0 &&
                selectedIndex < matchedSongs.Count
                ? matchedSongs[selectedIndex] : null;
        }
    }

    private MouseModeChartAsset CurrentChart
    {
        get
        {
            SongEntry song = CurrentSong;
            return song == null || song.charts.Count == 0
                ? null : song.charts[0];
        }
    }

    private void SelectTrack(int index)
    {
        if (index < 0 || index >= matchedSongs.Count ||
            gameLaunchInProgress) return;

        if(selectedIndex!=index)RuruSfx.Play(RuruSfx.Cue.Click);
        selectedIndex = index;
        pageIndex = selectedIndex / PageSize;
        difficultyIndex = 0;
        cartridgeClickArmed = false;
        RefreshList();
        RefreshDetails();
        UpdateSelectionHint();
        RefreshBrowseControls();
    }

    private void OnCartridgeClicked(int index)
    {
        if (index < 0 || index >= matchedSongs.Count ||
            gameLaunchInProgress) return;

        // Selection made on entry, or by the wheel/keyboard, is not armed:
        // the first physical click only selects; a repeat click plays.
        if ((cartridgeClickArmed || carouselRoot != null) && selectedIndex == index)
        {
            Debug.Log("[SongSelect] Second cartridge click: " +
                matchedSongs[index].title + " -> game");
            PlaySelected();
            return;
        }

        SelectTrack(index);
        cartridgeClickArmed = true;
        UpdateSelectionHint();
        Debug.Log("[SongSelect] First cartridge click: " +
            matchedSongs[index].title + " selected");
        if (arcadeMotion != null)
            arcadeMotion.LiftCartridge(index);
    }

    private int DisplayBestScore(MouseModeChartAsset chart)
    {
        if(chart==null||chart.data==null)return 0;
#if UNITY_EDITOR
        // Do not alter actual save data. Stable ordering by song ID means
        // a sample follows the song through sorting and filtering.
        int ordinal=0;
        foreach(var entry in songs)
            if(entry.charts.Count>0&&entry.charts[0]!=null&&entry.charts[0].data!=null&&
                StringComparer.Ordinal.Compare(entry.charts[0].data.songId,chart.data.songId)<0)
                ordinal++;
        if(RuruEditorQARunner.TrySongSelectPreviewScore(ordinal,out int sample))
            return sample;
#endif
        return SaveManager.Instance!=null?SaveManager.Instance.GetBestScore(chart.data.songId):0;
    }

    private void SetRankBadge(Image badge, MouseModeChartAsset chart)
    {
        if(badge==null)return;
        int best=DisplayBestScore(chart);
        badge.sprite=rankTheme!=null?rankTheme.GetSongSelectRank(best):null;
        badge.enabled=badge.sprite!=null;
        badge.color=Color.white;
        badge.raycastTarget=false;
        if(badge.enabled&&!badge.gameObject.activeSelf)badge.gameObject.SetActive(true);
    }

    private void RefreshList()
    {
        if (carouselRoot != null) { RefreshCarousel(); return; }
        int first = pageIndex * PageSize;
        if (trackCountLabel != null)
        {
            // Duplicate counts are not meaningful when a player can
            // already see every cartridge and no additional page exists.
            trackCountLabel.gameObject.SetActive(false);
        }

        for (int slot = 0; slot < trackButtons.Length; slot++)
        {
            int index = first + slot;
            bool valid = index >= 0 && index < matchedSongs.Count;
            SongEntry entry = valid ? matchedSongs[index] : null;
            if(rowRankBadges!=null&&slot<rowRankBadges.Length)
                SetRankBadge(rowRankBadges[slot],valid?entry.charts[0]:null);

            Button row = trackButtons[slot];
            if (row != null)
            {
                row.gameObject.SetActive(valid);
                row.interactable = valid;
            }
            if (slot < trackRowLabels.Length &&
                trackRowLabels[slot] != null)
                trackRowLabels[slot].text = valid
                    ? SongSelectLocalization.DisplayChartTitle(TitleLanguage, entry.charts[0]) : "";

            if (rowLevelLabels != null && slot < rowLevelLabels.Length &&
                rowLevelLabels[slot] != null)
                rowLevelLabels[slot].text = valid ?
                    Localized("rowLevel", "LV ") +
                    entry.charts[0].data.level.ToString("00") : "";
            if (rowNumbers[slot] != null)
                rowNumbers[slot].text = valid
                    ? (index + 1).ToString("00") : "";
            if(cartridgeFaces!=null && slot<cartridgeFaces.Length && cartridgeFaces[slot]!=null)
            {
                bool current=valid && index==selectedIndex;
                // Only the current song receives the printed selection face.
                // Normal rows retain their quiet background and original hit areas.
                var face=cartridgeFaces[slot];
                var print=current?RuruConsoleUI.PrintSongSelection:null;
                face.sprite=print;
                face.type=print!=null?Image.Type.Sliced:Image.Type.Simple;
                face.color=print!=null?Color.white:(current?deckSelectedColor:deckNormalColor);
                if(selectedRowMarks!=null && slot<selectedRowMarks.Length && selectedRowMarks[slot]!=null)
                    selectedRowMarks[slot].enabled=current&&print==null;
                Color ink=current?deckSelectedText:deckNormalText;
                if(slot<trackRowLabels.Length && trackRowLabels[slot]!=null) trackRowLabels[slot].color=ink;
                if(rowNumbers[slot]!=null) rowNumbers[slot].color=RuruConsoleUI.Muted;
                if(rowLevelLabels[slot]!=null) rowLevelLabels[slot].color=current?deckSelectedText:deckNormalLevel;
                if(cartridgeCovers!=null && slot<cartridgeCovers.Length && cartridgeCovers[slot]!=null)
                    cartridgeCovers[slot].sprite=valid && entry.jacket!=null?entry.jacket:cartridgeEmpty;
            }
            else if (slot < trackRowBackgrounds.Length &&
                trackRowBackgrounds[slot] != null)
            {
                Image rowImage = trackRowBackgrounds[slot];
                bool isCurrent = valid && index == selectedIndex;
                // The existing image remains intact for every unselected row.
                // The user-authored TitleUI sprite is applied only to the
                // selected one; no extra frame, highlight or icon is created.
                rowImage.sprite = isCurrent ? selectedRowArtwork : null;
                rowImage.type = Image.Type.Simple;
                rowImage.color = isCurrent && selectedRowArtwork != null
                    ? Color.white : (isCurrent ? selectedRow : normalRow);
            }
            if (rowOutlines != null && slot < rowOutlines.Length &&
                rowOutlines[slot] != null && cartridgeFaces==null)
                rowOutlines[slot].effectColor = valid &&
                    index == selectedIndex ? selectedOutline :
                    new Color(0f, 0f, 0f, 0f);
        }
    }

    private void RefreshDetails()
    {
        SongEntry song = CurrentSong;
        MouseModeChartAsset chart = CurrentChart;
        bool valid = chart != null && chart.data != null;
        bool changed=motionChartKnown && motionChart!=chart;
        motionChart=chart;motionChartKnown=true;
        if (valid) MouseModeSongSelection.RememberBrowse(chart);

        if (selectedTitle != null)
            selectedTitle.text = song != null
                ? SongSelectLocalization.DisplayChartTitle(TitleLanguage, chart)
                : Localized("noSongs", "NO SONGS FOUND");
        if (artistLabel != null)
            artistLabel.text = valid &&
                !string.IsNullOrWhiteSpace(chart.artist)
                ? chart.artist.ToUpperInvariant()
                : (useArcadeLocalization ? "" :
                    Localized("defaultArtist", "LULU / RHYTHM LIBRARY"));
        if (cartridgeLabel != null)
            cartridgeLabel.text = useArcadeLocalization
                ? Localized("noJacket", "JACKET ART COMING SOON")
                : (song != null
                    ? Localized("cartridge", "CARTRIDGE") + "  " +
                      (selectedIndex + 1).ToString("00")
                    : Localized("noCartridge", "NO CARTRIDGE"));
        // The selected cartridge already carries its level. The detail
        // panel shows the selected track and one restrained context line,
        // rather than repeating three heading/value boxes.
        float seconds = chart != null && chart.song != null
            ? chart.song.length : 0f;
        string duration = seconds > 0f
            ? Mathf.FloorToInt(seconds / 60f).ToString("00") + ":" +
              Mathf.FloorToInt(seconds % 60f).ToString("00")
            : "--:--";

        if (selectedLevel != null)
        {
            if (useArcadeLocalization && cartridgeFaces==null)
                selectedLevel.text = valid
                    ? chart.data.bpm.ToString("0") + " BPM"
                    : "";
            else
                selectedLevel.text = valid
                    ? chart.data.level.ToString("00")
                    : "--";
        }

        if (selectedDifficulty != null)
            selectedDifficulty.text = valid
                ? (useArcadeLocalization
                    ? SongSelectLocalization.DifficultyName(
                        interfaceLanguage, chart.data.difficulty)
                    : (chart.data.difficulty ?? "MOUSE").Replace("_", " "))
                : Localized("noChart", "NO CHART");

        if (selectedBpm != null)
            selectedBpm.text = valid
                ? chart.data.bpm.ToString("0") + " BPM"
                : "-- BPM";
        // Play duration is not part of this compact PC song-select view.
        // Keep the original serialized reference for legacy scenes without
        // deleting the object or breaking older prefab bindings.
        if (selectedDuration != null)
        {
            selectedDuration.text = duration;
            selectedDuration.gameObject.SetActive(cartridgeFaces!=null);
        }

        // Only a single chart is available; difficulty selection is gone.
        if (previousDifficultyButton != null)
            previousDifficultyButton.interactable = false;
        if (nextDifficultyButton != null)
            nextDifficultyButton.interactable = false;
        if (playButton != null)
            playButton.interactable = valid &&
                Application.CanStreamedLevelBeLoaded(gameplaySceneName);

        if(selectedSongBackdrop!=null)
        {
            RuruMenuArtBlend.Set(selectedSongBackdrop,
                song != null && song.illustration != null
                    ? song.illustration : (chart != null ? chart.backgroundImage : null),changed);
            selectedSongBackdrop.enabled=selectedSongBackdrop.sprite!=null;
        }
        if(selectedSongOriginalName!=null)
            selectedSongOriginalName.text=song!=null && selectedTitle!=null && selectedTitle.text!=song.title?song.title:"";
        if(selectedSongLevelCaption!=null) selectedSongLevelCaption.text=Localized("level","LEVEL");
        if (jacketImage != null)
        {
            Sprite art = song != null && song.jacket != null
                ? song.jacket : fallbackJacket;
            bool hasArt = art != null;
            RuruMenuArtBlend.Set(jacketImage,art,changed);
            if (!sceneLayoutBaked)
                jacketImage.color = hasArt ? Color.white : new Color(.19f, .175f, .26f, 1f);
            if (!sceneLayoutBaked) jacketImage.preserveAspect = hasArt;
            if (jacketPlaceholder != null)
                jacketPlaceholder.SetActive(!hasArt);
        }

        RefreshBestRecord(valid?chart:null);
        if (carouselRoot != null) RefreshCarouselDetails(chart, valid);
        if(changed && carouselRoot == null)
        {
            foreach(var label in new[]{selectedTitle,artistLabel,selectedLevel,selectedBpm,
                selectedDuration,selectedSongOriginalName,bestRecord})
                RuruMenuFade.Refresh(label,.58f);
            if(valid&&trackButtons!=null&&trackButtons.Length>0)
            {
                int slot=selectedIndex%PageSize;
                if(slot>=0&&slot<trackButtons.Length)RuruMenuMotion.Pulse(trackButtons[slot]);
            }
        }
        StartPreview();
    }

    private void RefreshBestRecord(MouseModeChartAsset chart)
    {
        SetRankBadge(bestRankBadge,chart);
        if(bestRecord==null)return;
        int best=DisplayBestScore(chart);
        bestRecord.gameObject.SetActive(best>=600000);
        bestRecord.text=best>=600000?"BEST  "+MouseModeResultFlow.FormatScoreDisplay(best):"";
    }

#if UNITY_EDITOR
    // Refresh the real UI after scene initialization, or in place while
    // inspecting it. No audio restart, no changes to the underlying record.
    public string EditorQARefreshRankRecords()
    {
        if(!RuruEditorQARunner.Active||!Application.isPlaying)return "QA 세션이 아닙니다.";
        if(rankTheme==null)rankTheme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        SortSongs(true);
        RefreshStoryUnread();
        if (carouselRoot != null)
        {
            int expectedCarousel=0, visibleCarousel=0;
            foreach (var tile in carouselTiles)
            {
                if (tile.Index<0 || tile.Index>=matchedSongs.Count) continue;
                if (DisplayBestScore(matchedSongs[tile.Index].charts[0])<600000) continue;
                expectedCarousel++;
                if (tile.Rank.isActiveAndEnabled && tile.Rank.sprite!=null) visibleCarousel++;
            }
            RefreshBestRecord(CurrentChart);
            bool detailOK=DisplayBestScore(CurrentChart)<600000 || (bestRankBadge!=null && bestRankBadge.isActiveAndEnabled && bestRecord!=null && bestRecord.gameObject.activeInHierarchy);
            return "선곡 랭크 · 재킷 "+visibleCarousel+"/"+expectedCarousel+(expectedCarousel==visibleCarousel&&detailOK?"":" · 표시 오류")+" · 저장 차단";
        }
        int first=pageIndex*PageSize,expected=0,visible=0,missingSlots=0,missingSprites=0;
        for(int slot=0;slot<trackButtons.Length;slot++)
        {
            int index=first+slot;
            var chart=index>=0&&index<matchedSongs.Count?matchedSongs[index].charts[0]:null;
            int best=DisplayBestScore(chart);
            var badge=rowRankBadges!=null&&slot<rowRankBadges.Length?rowRankBadges[slot]:null;
            if(badge==null&&trackButtons[slot]!=null)
            {
                var child=trackButtons[slot].transform.Find("BestRankBadge");
                if(child!=null)badge=child.GetComponent<Image>();
            }
            SetRankBadge(badge,chart);
            if(best<600000)continue;
            expected++;
            if(badge==null)missingSlots++;
            else if(badge.sprite==null)missingSprites++;
            else if(badge.isActiveAndEnabled)visible++;
        }
        if(bestRankBadge==null)
        {
            var child=transform.Find("SelectedTrackPanel/BestRankBadge");
            if(child!=null)bestRankBadge=child.GetComponent<Image>();
        }
        if(bestRecord==null)bestRecord=ChildText("SelectedTrackPanel/BestRecord");
        RefreshBestRecord(CurrentChart);
        Canvas.ForceUpdateCanvases();
        int mode=UnityEditor.SessionState.GetInt(RuruEditorQARunner.SongRankPreviewKey,0);
        string status="선곡 랭크 · 모드 "+mode+" · 목록 "+visible+"/"+expected+" · 선택곡 "+DisplayBestScore(CurrentChart).ToString("N0")+"점";
        if(expected!=visible||missingSlots>0||missingSprites>0||(DisplayBestScore(CurrentChart)>=600000&&
            (bestRankBadge==null||!bestRankBadge.isActiveAndEnabled||bestRankBadge.sprite==null||bestRecord==null||!bestRecord.gameObject.activeInHierarchy)))
        {
            status+=" · 표시 오류 (슬롯 "+missingSlots+", Sprite "+missingSprites+")";
            Debug.LogError("[Ruru QA] "+status,this);
        }
        else Debug.Log("[Ruru QA] "+status,this);
        return status+" · 저장 차단";
    }
#endif

    private void StartPreview(bool forceRestart = false)
    {
        if (previewSource == null) return;
        MouseModeChartAsset chart = CurrentChart;
        AudioClip clip = chart != null ? chart.song : null;
        UpdatePreviewToggleAppearance();

        if (!previewEnabled || clip == null)
        {
            previewPending = false;
            previewRequestedClip = clip;
            previewSource.Stop();
            previewSource.clip = null;
            previewSource.volume = 0f;
            previewShownVolume = 0f;
            if (previewStatus != null) previewStatus.text = "";
            return;
        }

        // Refreshing metadata or filters must not restart the same music.
        if (!forceRestart && previewRequestedClip == clip &&
            (previewPending || previewSource.isPlaying)) return;

        previewRequestedClip = clip;
        previewPending = true;
        previewReadyAt = Time.unscaledTime + PreviewDebounce;
        if (previewStatus != null) previewStatus.text = "";
    }

    private void BeginPreviewClip()
    {
        AudioClip clip = previewRequestedClip;
        if (previewSource == null || clip == null || !previewEnabled) return;
        previewPending = false;
        previewSource.Stop();
        previewSource.clip = clip;
        previewSource.volume = 0f;
        previewShownVolume = 0f;

        previewStart = Mathf.Min(clip.length * .22f,
            Mathf.Max(0f, clip.length - previewSegmentSeconds - 1f));
        previewEnd = Mathf.Min(clip.length - .2f,
            previewStart + previewSegmentSeconds);
        if (previewEnd <= previewStart)
        {
            previewStart = 0f;
            previewEnd = clip.length;
        }

        if (!previewEnabled)
        {
            if (previewStatus != null)
                previewStatus.text = ""; // OFF is already on the toggle.
            return;
        }

        previewSource.time = previewStart;
        previewSource.Play();

        if (previewStatus != null)
            previewStatus.text = "00 / " +
                Mathf.CeilToInt(previewEnd - previewStart).ToString("00") +
                Localized("seconds", "초");
    }

    private void HidePreviewControls()
    {
        if(previewButton!=null)previewButton.gameObject.SetActive(false);
        if(previewStatus!=null)previewStatus.gameObject.SetActive(false);
        if(previewMeter!=null && previewMeter.parent!=null)previewMeter.parent.gameObject.SetActive(false);
    }

    private void UpdatePreviewToggleAppearance() { HidePreviewControls(); }

    private void Update()
    {
        // Never restart preview or accept more clicks during insertion.
        if (gameLaunchInProgress || SceneLoadingTransition.IsLoading) return;

        // Do not consume typing keys while the search field has focus.
        bool searching = browseUI != null && browseUI.SearchFocused;
        if (carouselRoot != null) TickCarousel();
        if (!searching)
        {
            if (Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                // A focused filter closes first; search typing is excluded above.
                if(browseUI==null||!browseUI.TryCloseFilterPanel())PlaySelected();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F2)) CycleSort();
            if (carouselRoot != null && (browseUI == null || !browseUI.CarouselFilterOpen))
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow)) MoveCarousel(-1);
                if (Input.GetKeyDown(KeyCode.RightArrow)) MoveCarousel(1);
            }
            if (Input.GetKeyDown(KeyCode.DownArrow))
                SelectTrack(Mathf.Min(selectedIndex + 1,
                    matchedSongs.Count - 1));
            if (Input.GetKeyDown(KeyCode.UpArrow))
                SelectTrack(Mathf.Max(0,selectedIndex - 1));
            if (Input.GetKeyDown(KeyCode.PageDown)) ChangePage(1);
            if (Input.GetKeyDown(KeyCode.PageUp)) ChangePage(-1);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // Escape first dismisses the focused filter drawer.
                // Pressing it again returns to the title.
                if(browseUI == null || !browseUI.TryCloseFilterPanel())
                    BackToTitle();
            }
        }

        // Mouse wheel turns a full 2x3 page; the right-side jacket/preview
        // stays in place. One wheel event is never a launch click.
        if (carouselRoot != null && !searching && matchedSongs.Count > 0 &&
            (browseUI == null || !browseUI.CarouselFilterOpen) &&
            RectTransformUtility.RectangleContainsScreenPoint(carouselWheelArea, Input.mousePosition))
        {
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > .01f) MoveCarousel(wheel > 0 ? -1 : 1);
        }
        else if (carouselRoot == null && listArea != null && matchedSongs.Count > 0 &&
            (browseUI == null ||
                !browseUI.BlocksCartridgeClick(Input.mousePosition)) &&
            RectTransformUtility.RectangleContainsScreenPoint(
                listArea, Input.mousePosition))
        {
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > .01f)
                ChangePage(wheel > 0 ? -1 : 1);
        }

        if (previewSource == null || !previewEnabled || previewRequestedClip == null) return;

        // Do not leave menu music running while the window is unfocused.
        if (!Application.isFocused)
        {
            previewSource.Stop();
            previewSource.volume = previewShownVolume = 0f;
            previewPending = true;
            previewReadyAt = Time.unscaledTime + PreviewDebounce;
            return;
        }

        float dt = Time.unscaledDeltaTime;
        float fadeRate = Mathf.Max(.01f, previewVolume) / PreviewFadeOut;
        if (previewPending)
        {
            previewShownVolume = Mathf.MoveTowards(previewShownVolume, 0f, dt * fadeRate);
            previewSource.volume = previewShownVolume;
            if (Time.unscaledTime >= previewReadyAt && previewShownVolume <= .001f)
                BeginPreviewClip();
            return;
        }

        if (!previewSource.isPlaying || previewSource.time >= previewEnd)
        {
            BeginPreviewClip();
            return;
        }

        float target = previewVolume;
        SaveManager save = SaveManager.Instance;
        if (save != null && save.Data != null)
            target *= Mathf.Clamp01(save.Data.masterVolume) * Mathf.Clamp01(save.Data.musicVolume);
        target *= Mathf.Clamp01((previewEnd - previewSource.time) / PreviewFadeOut);
        previewShownVolume = Mathf.MoveTowards(previewShownVolume, target,
            dt * Mathf.Max(.01f, previewVolume) /
            Mathf.Max(.04f, target < previewShownVolume ? PreviewFadeOut : previewFadeIn));
        previewSource.volume = previewShownVolume;

    }

    private void PlaySelected()
    {
        if (gameLaunchInProgress) return;
        MouseModeChartAsset chart = CurrentChart;
        if (chart == null || !Application.CanStreamedLevelBeLoaded(
            gameplaySceneName))
        {
            Debug.LogError("[SongSelect] Missing chart or game scene: " +
                gameplaySceneName);
            return;
        }

        // Second click starts the song directly. Do not create a clone,
        // slide the selected cartridge sideways or fly it into the jacket.
        gameLaunchInProgress = true;
        LoadSelectedChart(chart);
    }

    private void LoadSelectedChart(MouseModeChartAsset chart)
    {
        if (previewSource != null)
            previewSource.Stop();
        MouseModeSongSelection.ChooseWithLanguage(chart, TitleLanguage);
        if (!SceneLoadingTransition.Load(gameplaySceneName))
        {
            // Failed transition: do not leave the menu permanently locked.
            MouseModeSongSelection.Choose(null);
            gameLaunchInProgress = false;
            StartPreview(true);
        }
        else
        {
            RuruMenuMotion.Accept(playButton);
            int slot=selectedIndex%PageSize;
            if(carouselRoot!=null)
            {
                foreach(var tile in carouselTiles) if(tile.Index==selectedIndex) RuruMenuMotion.Accept(tile.Button);
            }
            else if(trackButtons!=null&&slot>=0&&slot<trackButtons.Length)
                RuruMenuMotion.Accept(trackButtons[slot]);
        }
    }

    private void BindStoryLibraryButton()
    {
        if(storyLibraryButton==null)
            storyLibraryButton=transform.Find("StoryLibraryButton")?.GetComponent<Button>();
        if(storyLibraryButton==null) return;
        if(storyUnreadDot==null) storyUnreadDot=storyLibraryButton.transform.Find("UnreadDot")?.gameObject;
        var caption=storyLibraryButton.transform.Find("ButtonText")?.GetComponent<TMP_Text>();
        if(caption!=null)
        {
            caption.text=Localized("story","스토리");
            RuruConsoleUI.EnsureGlyphs(caption.font,caption.text);
        }
        if(storyUnreadDot!=null)
        {
            var dot=storyUnreadDot.GetComponent<TMP_Text>();
            if(dot!=null)RuruConsoleUI.EnsureGlyphs(dot.font,dot.text);
        }
        storyLibraryButton.onClick.RemoveListener(OpenStoryLibrary);
        storyLibraryButton.onClick.AddListener(OpenStoryLibrary);
        RefreshStoryUnread();
    }

    private void RefreshStoryUnread()
    {
        if(storyUnreadDot==null)return;
        var save=SaveManager.Instance;
        var data=save!=null?save.Data:null;
        var settings=Resources.Load<StoryFlowSettings>("StoryFlowSettings");
        var source=catalog!=null?catalog:Resources.Load<SongSelectChartCatalog>("SongSelectChartCatalog");
        int clears=StoryFlow.CountClears(data,source);
#if UNITY_EDITOR
        RuruEditorQARunner.ApplyStoryPreview(settings,ref data,ref clears);
#endif
        storyUnreadDot.SetActive(StoryFlow.HasUnread(settings,data,clears));
    }

    private void OpenStoryLibrary()
    {
        if(gameLaunchInProgress||SceneLoadingTransition.IsLoading)return;
        if(browseUI!=null&&browseUI.TryCloseFilterPanel())return;
        if(!StoryFlow.OpenLibrary())return;
        RuruMenuMotion.Accept(storyLibraryButton);
        gameLaunchInProgress=true;
        if(previewSource!=null)previewSource.Stop();
        MouseModeSongSelection.Choose(null);
    }


    // Uploaded sprite pack is the only visual source for the new carousel.
    // The old serialized layout stays intact as an asset-missing fallback.
    private RectTransform carouselRoot,carouselWheelArea;
    private Image carouselBackdrop,carouselLevelFace;
    private TMP_Text carouselHint,carouselHeading;
    private Button carouselPrevious,carouselNext;
    private TMP_FontAsset carouselFont;
    private Sprite[] carouselArt;
    private readonly List<CarouselTile> carouselTiles=new List<CarouselTile>(5);
    private sealed class CarouselTile
    {
        public int Index=-1;
        public RectTransform Rect;
        public Image Cover,Frame,Marker,Rank;
        public Button Button;
        public Vector2 From,Target;
        public float FromSize,TargetSize,Age;
    }
    private static readonly string[] CarouselArtNames={
        "01_Header","02_Footer","03_Back","04_Search","05_Dropdown","06_Story",
        "07_Level","08_Jacket_Selected","09_Jacket_Normal","10_Selection_Marker","11_Previous","12_Next"
    };
    private static readonly Color CarouselInk=new Color32(42,22,59,255);
    private static readonly Color CarouselPaper=new Color32(255,246,246,255);

    private RectTransform CarouselRect(string name,Transform parent,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        PlaceCarousel(r,x,y,w,h);
        return r;
    }
    private static void PlaceCarousel(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=new Vector2(0,1);
        r.pivot=new Vector2(.5f,.5f);
        r.anchoredPosition=new Vector2(x+w*.5f,-y-h*.5f);
        r.sizeDelta=new Vector2(w,h);
        r.localScale=Vector3.one;
        r.localRotation=Quaternion.identity;
    }
    private Image CarouselImage(string name,Transform parent,float x,float y,float w,float h,Sprite sprite,Color color)
    {
        var img=CarouselRect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();
        img.sprite=sprite;img.color=color;img.type=Image.Type.Simple;img.raycastTarget=false;
        return img;
    }
    private TMP_Text CarouselText(string name,Transform parent,float x,float y,float w,float h,float size,Color color,TextAlignmentOptions alignment)
    {
        var label=CarouselRect(name,parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font=carouselFont;label.fontSize=size;label.fontSizeMax=size;
        label.fontSizeMin=Mathf.Max(17,size*.60f);label.enableAutoSizing=true;
        label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Overflow;
        label.color=color;label.alignment=alignment;label.raycastTarget=false;
        return label;
    }
    private static void CarouselButtonStyle(Button button,Image face)
    {
        button.targetGraphic=face;face.raycastTarget=true;
        button.transition=Selectable.Transition.ColorTint;
        var colors=ColorBlock.defaultColorBlock;
        colors.normalColor=Color.white;colors.highlightedColor=new Color32(255,220,240,255);
        colors.pressedColor=new Color32(220,164,238,255);
        colors.selectedColor=Color.white;colors.disabledColor=new Color32(160,142,176,150);
        colors.fadeDuration=.08f;button.colors=colors;
    }
    private Button CarouselNav(string name,int art,float x,int direction)
    {
        var img=CarouselImage(name,carouselRoot,x,772,100,47,carouselArt[art],Color.white);
        var button=img.gameObject.AddComponent<Button>();
        CarouselButtonStyle(button,img);
        button.onClick.AddListener(()=>MoveCarousel(direction));
        return button;
    }
    private void BuildCarouselLayout()
    {
        if(browseUI==null||!(transform is RectTransform))return;
        carouselArt=new Sprite[CarouselArtNames.Length];
        for(int i=0;i<carouselArt.Length;i++)
        {
            carouselArt[i]=Resources.Load<Sprite>("RuruArt/UI/SongSelect/"+CarouselArtNames[i]);
            if(carouselArt[i]==null)
            {
                Debug.LogWarning("[SongSelect] Missing carousel sprite: "+CarouselArtNames[i]+"; keeping library layout.",this);
                return;
            }
        }
        carouselFont=selectedTitle!=null&&selectedTitle.font!=null?selectedTitle.font:RuruConsoleUI.Font();
        var legacy=new List<GameObject>();
        for(int i=0;i<transform.childCount;i++)legacy.Add(transform.GetChild(i).gameObject);
        carouselRoot=CarouselRect("SongSelectCarousel",transform,0,0,1920,1080);
        carouselRoot.anchorMin=carouselRoot.anchorMax=new Vector2(.5f,.5f);
        carouselRoot.anchoredPosition=Vector2.zero;
        carouselRoot.gameObject.AddComponent<RectMask2D>();
        FitCarousel();
        CarouselImage("Base",carouselRoot,0,0,1920,1080,null,new Color32(37,20,56,255));
        carouselBackdrop=CarouselImage("SelectedSongBackdrop",carouselRoot,0,0,1920,1080,null,Color.white);
        carouselBackdrop.rectTransform.anchorMin=Vector2.zero;
        carouselBackdrop.rectTransform.anchorMax=Vector2.one;
        carouselBackdrop.rectTransform.offsetMin=carouselBackdrop.rectTransform.offsetMax=Vector2.zero;
        var fitter=carouselBackdrop.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fitter.aspectRatio=16f/9f;
        CarouselImage("BackdropShade",carouselRoot,0,0,1920,1080,null,new Color32(28,15,43,155));
        CarouselImage("Header",carouselRoot,0,0,1920,276*1920f/1648,carouselArt[0],Color.white);
        CarouselImage("Footer",carouselRoot,0,1080-324*1920f/1648,1920,324*1920f/1648,carouselArt[1],Color.white);
        carouselHeading=CarouselText("PageHeading",carouselRoot,182,7,360,80,54,CarouselInk,TextAlignmentOptions.MidlineLeft);
        carouselWheelArea=CarouselRect("CarouselWheelArea",carouselRoot,0,150,1920,610);
        for(int i=0;i<5;i++)
        {
            var tile=new CarouselTile();
            tile.Rect=CarouselRect("Jacket_"+i,carouselWheelArea,0,0,404,404);
            tile.Cover=CarouselImage("Cover",tile.Rect,0,0,404,404,null,Color.white);
            tile.Cover.preserveAspect=true;
            tile.Button=tile.Rect.gameObject.AddComponent<Button>();
            CarouselButtonStyle(tile.Button,tile.Cover);
            tile.Frame=CarouselImage("Frame",tile.Rect,-69,-69,542,542,carouselArt[7],Color.white);
            tile.Marker=CarouselImage("SelectionMarker",tile.Rect,-47,-10,78,82,carouselArt[9],Color.white);
            tile.Rank=CarouselImage("BestRankBadge",tile.Rect,330,-25,74,74,null,Color.white);
            tile.Rank.preserveAspect=true;
            var captured=tile;
            tile.Button.onClick.AddListener(()=>OnCartridgeClicked(captured.Index));
            carouselTiles.Add(tile);tile.Rect.gameObject.SetActive(false);
        }
        rowRankBadges=new Image[5];
        for(int i=0;i<5;i++)rowRankBadges[i]=carouselTiles[i].Rank;
        carouselPrevious=CarouselNav("PreviousSong",10,610,-1);
        carouselNext=CarouselNav("NextSong",11,1210,1);
        carouselHint=CarouselText("SelectionHint",carouselRoot,722,776,476,42,24,CarouselPaper,TextAlignmentOptions.Center);
        selectedTitle=CarouselText("SelectedTitle",carouselRoot,245,915,450,63,42,CarouselInk,TextAlignmentOptions.MidlineLeft);
        carouselLevelFace=CarouselImage("LevelFace",carouselRoot,710,920,142,55,carouselArt[6],Color.white);
        selectedLevel=CarouselText("SelectedLevel",carouselRoot,723,924,116,44,30,CarouselInk,TextAlignmentOptions.Center);
        selectedBpm=CarouselText("SelectedBpm",carouselRoot,875,919,245,55,27,CarouselInk,TextAlignmentOptions.MidlineLeft);
        bestRecord=CarouselText("BestRecord",carouselRoot,1150,920,310,56,26,CarouselInk,TextAlignmentOptions.MidlineRight);
        bestRankBadge=CarouselImage("BestRankBadge",carouselRoot,1470,899,83,83,null,Color.white);
        bestRankBadge.preserveAspect=true;
        if(backButton!=null)
        {
            backButton.transform.SetParent(carouselRoot,false);
            PlaceCarousel((RectTransform)backButton.transform,24,12,124,79);
            var img=backButton.targetGraphic as Image;
            if(img!=null){img.sprite=carouselArt[2];img.type=Image.Type.Simple;img.color=Color.white;CarouselButtonStyle(backButton,img);}
            foreach(var label in backButton.GetComponentsInChildren<TMP_Text>(true))label.gameObject.SetActive(false);
        }
        if(storyLibraryButton==null)storyLibraryButton=transform.Find("StoryLibraryButton")?.GetComponent<Button>();
        if(storyLibraryButton!=null)
        {
            storyLibraryButton.transform.SetParent(carouselRoot,false);
            PlaceCarousel((RectTransform)storyLibraryButton.transform,1704,29,180,56);
            var img=storyLibraryButton.targetGraphic as Image;
            if(img!=null){img.sprite=carouselArt[5];img.type=Image.Type.Simple;img.color=Color.white;CarouselButtonStyle(storyLibraryButton,img);}
            var caption=storyLibraryButton.transform.Find("ButtonText")?.GetComponent<TMP_Text>();
            if(caption!=null){PlaceCarousel(caption.rectTransform,53,5,112,44);caption.color=CarouselInk;caption.enableAutoSizing=true;caption.fontSizeMin=17;caption.fontSizeMax=25;caption.enableWordWrapping=false;}
        }
        browseUI.MountCarouselControls(carouselRoot,carouselArt[3],carouselArt[4],CarouselInk);
        foreach(var go in legacy)
        {
            if(go==null||go==backButton?.gameObject||go==storyLibraryButton?.gameObject)continue;
            go.SetActive(false);
        }
        selectedSongBackdrop=carouselBackdrop;
    }
    private void FitCarousel()
    {
        if(carouselRoot==null)return;
        var canvas=(RectTransform)transform;
        float scale=Mathf.Min(canvas.rect.width/1920f,canvas.rect.height/1080f);
        if(scale>0)carouselRoot.localScale=new Vector3(scale,scale,1);
    }
    private void MoveCarousel(int direction)
    {
        if(gameLaunchInProgress||matchedSongs.Count==0||direction==0)return;
        if(browseUI!=null&&browseUI.CarouselFilterOpen)return;
        int target=Mathf.Clamp(selectedIndex+Math.Sign(direction),0,matchedSongs.Count-1);
        if(target!=selectedIndex)SelectTrack(target);
    }
    public static int CarouselSlotIndex(int selected,int offset,int count)
    {
        if(count<=0||selected<0||selected>=count||offset<-2||offset>2)return -1;
        int index=selected+offset;
        return index>=0&&index<count?index:-1;
    }
    private void RefreshCarousel()
    {
        var old=new Dictionary<int,CarouselTile>();
        foreach(var tile in carouselTiles)if(tile.Index>=0)old[tile.Index]=tile;
        var assigned=new Dictionary<int,CarouselTile>();
        for(int offset=-2;offset<=2;offset++)
        {
            int index=CarouselSlotIndex(selectedIndex,offset,matchedSongs.Count);
            if(index>=0&&old.TryGetValue(index,out var tile))assigned[index]=tile;
        }
        for(int offset=-2;offset<=2;offset++)
        {
            int index=CarouselSlotIndex(selectedIndex,offset,matchedSongs.Count);
            if(index<0||assigned.ContainsKey(index))continue;
            foreach(var tile in carouselTiles)
            {
                if(assigned.ContainsValue(tile))continue;
                assigned[index]=tile;break;
            }
        }
        foreach(var tile in carouselTiles)
        {
            if(assigned.ContainsValue(tile))continue;
            tile.Index=-1;tile.Rect.gameObject.SetActive(false);
        }
        foreach(var pair in assigned)
        {
            int index=pair.Key,offset=index-selectedIndex;
            var tile=pair.Value;
            bool existing=tile.Rect.gameObject.activeSelf&&tile.Index==index;
            float size=offset==0?404:Math.Abs(offset)==1?304:246;
            float center=960+(offset==0?0:Math.Sign(offset)*(Math.Abs(offset)==1?450:775));
            var target=new Vector2(center,-304);
            tile.From=existing?tile.Rect.anchoredPosition:target;
            tile.FromSize=existing?tile.Rect.sizeDelta.x:size;
            tile.Target=target;tile.TargetSize=size;
            tile.Age=existing&&RuruMenuMotion.Effects?0:.2f;
            tile.Index=index;tile.Cover.sprite=matchedSongs[index].jacket;
            tile.Cover.color=offset==0?Color.white:(Color)(Math.Abs(offset)==1?new Color32(218,212,225,255):new Color32(184,177,195,255));
            tile.Frame.sprite=carouselArt[offset==0?7:8];
            tile.Marker.gameObject.SetActive(offset==0);
            SetRankBadge(tile.Rank,matchedSongs[index].charts[0]);
            tile.Rect.gameObject.SetActive(true);UpdateCarouselTile(tile);
        }
        if(assigned.TryGetValue(selectedIndex,out var active))active.Rect.SetAsLastSibling();
        carouselPrevious.interactable=selectedIndex>0;
        carouselNext.interactable=selectedIndex>=0&&selectedIndex<matchedSongs.Count-1;
        UpdateSelectionHint();
    }
    private void UpdateCarouselTile(CarouselTile tile)
    {
        float t=Mathf.Clamp01(tile.Age/.2f);t=1-(1-t)*(1-t);
        float size=Mathf.Lerp(tile.FromSize,tile.TargetSize,t);
        tile.Rect.anchoredPosition=Vector2.Lerp(tile.From,tile.Target,t);
        tile.Rect.sizeDelta=Vector2.one*size;
        bool selected=tile.Index==selectedIndex;
        // Align to the actual transparent square, not the padded PNG canvas.
        float margin=size*(selected?69f/404:52f/304);
        PlaceCarousel(tile.Cover.rectTransform,0,0,size,size);
        PlaceCarousel(tile.Frame.rectTransform,-margin,-margin,size+2*margin,size+2*margin);
        PlaceCarousel(tile.Marker.rectTransform,-47*size/404,-10*size/404,78*size/404,82*size/404);
        PlaceCarousel(tile.Rank.rectTransform,size-62,-19,76,76);
    }
    private void TickCarousel()
    {
        FitCarousel();
        foreach(var tile in carouselTiles)
        {
            if(tile.Index<0||tile.Age>=.2f)continue;
            tile.Age=RuruMenuMotion.Effects?Mathf.Min(.2f,tile.Age+Time.unscaledDeltaTime):.2f;
            UpdateCarouselTile(tile);
        }
    }
    private void RefreshCarouselDetails(MouseModeChartAsset chart,bool valid)
    {
        carouselHeading.text=SongSelectLocalization.Get(TitleLanguage,"heading");
        carouselLevelFace.gameObject.SetActive(valid);
        selectedTitle.gameObject.SetActive(valid);selectedLevel.gameObject.SetActive(valid);selectedBpm.gameObject.SetActive(valid);
        if(valid)
        {
            selectedLevel.text="Lv. "+chart.data.level;
            selectedBpm.text="BPM "+chart.data.bpm.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
        }
        if(carouselBackdrop.sprite!=null)
            carouselBackdrop.GetComponent<AspectRatioFitter>().aspectRatio=carouselBackdrop.sprite.rect.width/carouselBackdrop.sprite.rect.height;
        carouselBackdrop.enabled=valid&&carouselBackdrop.sprite!=null;
        foreach(var label in new[]{carouselHeading,selectedTitle,selectedLevel,selectedBpm,carouselHint,bestRecord})
            if(label!=null)RuruLocale.PrepareFont(label.font,label.text);
    }

    private void BackToTitle()
    {
        if (gameLaunchInProgress) return;
        if (!SceneLoadingTransition.Load("TitleScene")) return;
        RuruMenuMotion.Accept(backButton);
        gameLaunchInProgress = true;
        if (previewSource != null)
            previewSource.Stop();
        MouseModeSongSelection.Choose(null);
    }
}
