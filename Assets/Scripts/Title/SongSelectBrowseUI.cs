using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Search, level filters, sorting and six-slot page navigation for the
/// single Unity song-select scene. The editor bake saves uGUI/TMP controls;
/// runtime binds their events without rebuilding or repositioning them.
/// </summary>
[DisallowMultipleComponent]
public sealed class SongSelectBrowseUI : MonoBehaviour
{
    private SongSelectMenuUI owner;
    private TMP_FontAsset font;
    [SerializeField] private bool controlsBaked;
    [SerializeField] private TMP_InputField search;
    [SerializeField] private TMP_Text searchPlaceholder;
    [SerializeField] private Image searchBackground;
    [SerializeField] private Outline searchFocusOutline;
    [SerializeField] private TMP_Text sortCaption;
    [SerializeField] private TMP_Text pageCaption;
    [SerializeField] private TMP_Text emptyCaption;
    [SerializeField] private Button prevPage, nextPage;
    [SerializeField] private Button filterToggle, sortButton;
    [SerializeField] private Button resetButton, doneButton;
    [SerializeField] private TMP_Text filterToggleCaption;
    [SerializeField] private RectTransform filterPanel;
    [SerializeField] private CanvasGroup filterPanelGroup;
    [SerializeField] private Vector2 filterOpenOffset = new Vector2(0f, 8f);
    private Vector2 filterRestPosition;
    private float filterEnter = 1f;
    private bool filterClosing;
    [SerializeField] private Button[] levelChoices;
    [SerializeField] private TMP_Text[] levelChoiceCaptions;
    [SerializeField] private TMP_Text filterTitle;
    [SerializeField] private TMP_Text levelHeading;
    [SerializeField] private TMP_Text resetCaption, doneCaption, matchesCaption;
    private Button[] rankChoices;
    private TMP_Text[] rankCaptions;
    private TMP_Text rankHeading;
    private bool eventsBound;
    private string lastSearchCommitted, lastSearchComposition;
    private Button clearSearchButton;
    private const float SearchTextRight=.76f;
    private const float SearchClearLeft=.78f;
    private const float SearchClearRight=.89f;
    private SongSelectLanguage language;

    private static readonly Color Field = new Color(.145f,.125f,.194f,1f);
    private static readonly Color ButtonFill = new Color(.20f,.177f,.252f,1f);
    private static readonly Color Selected = new Color(.53f,.37f,.53f,1f);
    private static readonly Color Ink = new Color(.96f,.91f,.94f,1f);
    private static readonly Color SoftInk = new Color(.77f,.70f,.80f,1f);
    private static readonly Color SearchFocusedFill =
        new Color(.18f, .15f, .235f, 1f);
    private static readonly Color SearchFocusedEdge =
        new Color(.78f, .64f, .83f, .9f);

    public bool SearchFocused => search != null && search.isFocused;
    public bool FilterOpen => filterPanel!=null&&filterPanel.gameObject.activeSelf;
    internal void LayoutCarouselControls()
    {
        var bar=transform.Find("TrackListPanel/BrowseBar") as RectTransform;
        if(bar!=null)
        {
            SongSelectMenuUI.PlacePixels(bar,670,20,865,66);
            var heading=bar.Find("LibraryListTitle");if(heading!=null)heading.gameObject.SetActive(false);
            if(search!=null)
            {
                SetRelative(search.transform as RectTransform,0,0,.50f,1);
                LayoutAuthoredSearchText();
            }
            if(sortButton!=null)SetRelative(sortButton.transform as RectTransform,.52f,0,.75f,1);
            if(filterToggle!=null)SetRelative(filterToggle.transform as RectTransform,.77f,0,1,1);
            foreach(var caption in new[]{sortCaption,filterToggleCaption})
                if(caption!=null)
                {
                    SetRelative(caption.rectTransform,.09f,.08f,.76f,.92f);
                    SongSelectAuthoredArt.Type(caption,28,20,RuruConsoleUI.Ink);
                    caption.alignment=TextAlignmentOptions.Center;
                }
        }
        var pager=transform.Find("TrackListPanel/BrowsePager") as RectTransform;
        if(pager!=null)
        {
            SongSelectMenuUI.PlacePixels(pager,748,774,424,64);
            if(prevPage!=null)SetRelative(prevPage.transform as RectTransform,0,0,.285f,1);
            if(nextPage!=null)SetRelative(nextPage.transform as RectTransform,.715f,0,1,1);
            if(pageCaption!=null){SetRelative(pageCaption.rectTransform,.30f,0,.70f,1);SongSelectAuthoredArt.Type(pageCaption,32,24,RuruConsoleUI.Paper);pageCaption.alignment=TextAlignmentOptions.Center;}
        }
        if(emptyCaption!=null){SongSelectMenuUI.PlacePixels(emptyCaption.rectTransform,510,360,900,110);SongSelectAuthoredArt.Type(emptyCaption,36,24,RuruConsoleUI.Paper);}
        if(filterPanel!=null)
        {
            SongSelectMenuUI.PlacePixels(filterPanel,1030,95,500,330);
            filterRestPosition=filterPanel.anchoredPosition;
            foreach(var label in filterPanel.GetComponentsInChildren<TMP_Text>(true))
            {
                var font=RuruConsoleUI.Font();
                if(font!=null){label.font=font;label.fontSharedMaterial=font.material;RuruConsoleUI.EnsureGlyphs(font,label.text);}
                label.fontStyle=FontStyles.Bold;label.fontWeight=FontWeight.Regular;
            }
        }
        RaiseCarouselControls();
    }
    private void LayoutAuthoredSearchText()
    {
        if(search==null)return;
        // 04_Search is a slanted 290x55 plate. Its embedded magnifier
        // extends to roughly x=58 (20%); the lower right edge is at 92%.
        // Reserve a separate safe rectangle for both glyphs and caret.
        if(search.textViewport!=null)
            SetRelative(search.textViewport,.26f,.16f,SearchTextRight,.84f);
        var typed=search.textComponent;
        if(typed!=null)
        {
            SetRelative(typed.rectTransform,0,0,1,1);
            SongSelectAuthoredArt.Type(typed,26,26,RuruConsoleUI.Ink);
            typed.alignment=TextAlignmentOptions.MidlineLeft;
            typed.enableAutoSizing=false;
            typed.enableWordWrapping=false;
            typed.richText=false;
            typed.fontSize=26;
            // Let TMP_InputField scroll long queries instead of shrinking
            // them. The existing RectMask2D clips the text and selection.
            typed.overflowMode=TextOverflowModes.Masking;
            typed.raycastTarget=false;
        }
        if(searchPlaceholder!=null)
        {
            SetRelative(searchPlaceholder.rectTransform,0,0,1,1);
            SongSelectAuthoredArt.Type(searchPlaceholder,26,20,new Color32(88,74,107,255));
            searchPlaceholder.alignment=TextAlignmentOptions.MidlineLeft;
            searchPlaceholder.raycastTarget=false;
        }
        search.customCaretColor=true;
        search.caretColor=RuruConsoleUI.Ink;
        search.caretWidth=2;
        search.selectionColor=new Color32(192,172,229,150);
        // TMP owns horizontal scroll, caret, selection and IME. The X stays outside its viewport.
        search.ForceLabelUpdate();
    }

    private void EnsureClearSearchButton()
    {
        if(search==null||search.textViewport==null||search.textComponent==null)return;
        var viewport=search.textViewport;
        viewport.anchorMax=new Vector2(SearchTextRight,viewport.anchorMax.y);
        viewport.offsetMax=new Vector2(0f,viewport.offsetMax.y);
        search.lineType=TMP_InputField.LineType.SingleLine;
        search.richText=false;
        search.textComponent.richText=false;
        search.textComponent.enableWordWrapping=false;
        search.textComponent.enableAutoSizing=false;
        search.textComponent.overflowMode=TextOverflowModes.Masking;
        if(clearSearchButton!=null)return;
        var go=new GameObject("ClearSongSearch",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
        var rt=(RectTransform)go.transform;
        rt.SetParent(search.transform,false);
        SetRelative(rt,SearchClearLeft,.12f,SearchClearRight,.88f);
        var bg=go.GetComponent<Image>();bg.color=Color.clear;bg.raycastTarget=true;
        clearSearchButton=go.GetComponent<Button>();
        clearSearchButton.targetGraphic=bg;
        clearSearchButton.navigation=new Navigation{mode=Navigation.Mode.None};
        clearSearchButton.transition=Selectable.Transition.None;
        // Fixed independent hit area. Two strokes require no font glyph.
        // Keep X active even when an IME-only character is lost on pointer down.
        for(int i=0;i<2;i++)
        {
            var stroke=new GameObject("CrossStroke"+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
            var sr=(RectTransform)stroke.transform;sr.SetParent(rt,false);
            sr.anchorMin=sr.anchorMax=sr.pivot=new Vector2(.5f,.5f);
            sr.anchoredPosition=Vector2.zero;sr.sizeDelta=new Vector2(19f,2.8f);
            sr.localRotation=Quaternion.Euler(0f,0f,i==0?45f:-45f);
            var image=stroke.GetComponent<Image>();image.color=RuruConsoleUI.Ink;image.raycastTarget=false;
        }
        clearSearchButton.onClick.AddListener(ClearSearch);
        RuruMenuMotion.Attach(clearSearchButton);
        RuruButtonHoverZoom.Attach(clearSearchButton);
        search.ForceLabelUpdate();
    }

    private void ClearSearch()
    {
        if(search==null||owner==null)return;
        search.DeactivateInputField();
        if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        search.SetTextWithoutNotify("");
        search.stringPosition=0;
        search.caretPosition=0;
        if(search.textComponent!=null)search.textComponent.rectTransform.anchoredPosition=Vector2.zero;
        lastSearchCommitted=lastSearchComposition=null;
        search.ForceLabelUpdate();
        owner.SetSearchQuery("");
    }

    private static void SetRelative(RectTransform rt,float l,float b,float r,float t)
    {
        if(rt==null)return;rt.anchorMin=new Vector2(l,b);rt.anchorMax=new Vector2(r,t);rt.offsetMin=rt.offsetMax=Vector2.zero;
    }
    internal void RaiseCarouselControls()
    {
        var bar=transform.Find("TrackListPanel/BrowseBar");if(bar!=null)bar.SetAsLastSibling();
        var pager=transform.Find("TrackListPanel/BrowsePager");if(pager!=null)pager.SetAsLastSibling();
        if(filterPanel!=null)filterPanel.SetAsLastSibling();
    }

    private void SetSearchFocusAppearance(bool focused)
    {
        if (searchBackground != null)
            searchBackground.color = focused ? new Color(.87f,.81f,.98f,1f) : Color.white;
        if (searchFocusOutline != null)
            searchFocusOutline.effectColor = focused
                ? SearchFocusedEdge : Color.clear;
    }

    public void Initialize(SongSelectMenuUI menu,
        TMP_FontAsset typeface, SongSelectLanguage initialLanguage)
    {
        owner=menu;
        font=RuruConsoleUI.Font();
        language=initialLanguage;
        if (!controlsBaked && !menu.SceneLayoutBaked) BuildControls();
        if (filterPanel != null) filterRestPosition = filterPanel.anchoredPosition;
        if (search != null && search.textViewport != null &&
            search.textViewport.GetComponent<RectMask2D>() == null)
            search.textViewport.gameObject.AddComponent<RectMask2D>();
        if (menu.SceneLayoutBaked) ApplyAuthoredBrowseArtwork();
        BindRankControls();
        BindControls();
        EnsureClearSearchButton();
        SetLanguage(initialLanguage);
        Refresh(1,15,60,240,60,240,0,0,1,0);
    }

#if UNITY_EDITOR
    public void BakeControls(SongSelectMenuUI menu, SongSelectLanguage initialLanguage)
    {
        if (controlsBaked || Application.isPlaying) return;
        owner = menu;
        font = RuruConsoleUI.Font();
        language = initialLanguage;
        BuildControls();
        controlsBaked = true;
        SetLanguage(initialLanguage);
        // Show the library as it will appear for the six demo songs.
        Refresh(1,15,60,240,60,240,0,0,1,6);
    }
#endif

    private void BuildControls()
    {
        RectTransform shelf = transform.Find("TrackListPanel") as RectTransform;
        if(shelf == null) return;
        if(shelf.Find("SongRow_01/BeatCartridgeArt")==null) AddShelfRails(shelf);
        RectTransform bar=Root("BrowseBar",shelf,.008f,.777f,.992f,.990f);
        RuruLocale.Bind(Label("LibraryListTitle",bar,.015f,.57f,.97f,.98f,43,RuruConsoleUI.Paper,TextAlignmentOptions.MidlineLeft),"곡 목록");
        // A real TextMeshPro input field supports typing, Korean IME,
        // selection, paste and keyboard editing.
        search=SearchInput(bar,.010f,.06f,.650f,.54f);

        // Small secondary actions. Filters are grouped into one popover
        // instead of permanently covering the cartridge shelf.
        filterToggle=ButtonAt("FilterToggle",bar,
            .665f,.06f,.820f,.54f,out filterToggleCaption,24);
        sortButton=ButtonAt("SortButton",bar,
            .832f,.06f,.990f,.54f,out sortCaption,24);
 
        // Page arrows are compact navigation controls below the six cases.
        RectTransform pager=Root("BrowsePager",shelf,
            .688f,.012f,.968f,.088f);
        prevPage=ButtonAt("PreviousPage",pager,
            .015f,.13f,.220f,.87f,out TMP_Text leftText,18);
        leftText.text="〈";
        nextPage=ButtonAt("NextPage",pager,
            .780f,.13f,.985f,.87f,out TMP_Text rightText,18);
        rightText.text="〉";
        pageCaption=Label("PageNumber",pager,.245f,.10f,.755f,.90f,17,
            RuruConsoleUI.Paper,TextAlignmentOptions.Center);
 
        emptyCaption=Label("NoSearchResults",shelf,.12f,.40f,.88f,.56f,
            23,RuruConsoleUI.Paper,TextAlignmentOptions.Center);
        emptyCaption.raycastTarget=false;
        BuildFilterPanel();
    }

    private void ApplyAuthoredBrowseArtwork()
    {
        if(searchBackground!=null)
        {
            var sprite=SongSelectAuthoredArt.Load("04_Search");
            if(sprite!=null)
            {
                searchBackground.sprite=sprite;
                searchBackground.type=Image.Type.Simple;
                searchBackground.color=Color.white;
                if(search!=null)
                {
                    SongSelectAuthoredArt.Caption(search.textComponent,90f,18f,RuruConsoleUI.Ink);
                    SongSelectAuthoredArt.Caption(searchPlaceholder,90f,18f,RuruConsoleUI.Ink);
                    search.caretColor=RuruConsoleUI.Ink;
                    search.customCaretColor=true;
                }
            }
        }
        SongSelectAuthoredArt.ButtonFace(filterToggle,"05_Dropdown",false);
        SongSelectAuthoredArt.ButtonFace(sortButton,"05_Dropdown",false);
        if(SongSelectAuthoredArt.Load("05_Dropdown")!=null)
        {
            SongSelectAuthoredArt.Caption(filterToggleCaption,8f,23f,RuruConsoleUI.Ink);
            SongSelectAuthoredArt.Caption(sortCaption,8f,23f,RuruConsoleUI.Ink);
        }
        SongSelectAuthoredArt.ButtonFace(prevPage,"11_Previous",true);
        SongSelectAuthoredArt.ButtonFace(nextPage,"12_Next",true);
        // The original arrow sprites already contain the direction glyph.
        if(prevPage!=null&&SongSelectAuthoredArt.Load("11_Previous")!=null)
        {
            var caption=prevPage.GetComponentInChildren<TMP_Text>(true);
            if(caption!=null)caption.enabled=false;
        }
        if(nextPage!=null&&SongSelectAuthoredArt.Load("12_Next")!=null)
        {
            var caption=nextPage.GetComponentInChildren<TMP_Text>(true);
            if(caption!=null)caption.enabled=false;
        }
    }

    private void BindControls()
    {
        if (eventsBound || owner == null) return;
        eventsBound = true;
        if (filterToggle != null) filterToggle.onClick.AddListener(ToggleFilterPanel);
        if (sortButton != null) sortButton.onClick.AddListener(owner.CycleSortFromUI);
        if (prevPage != null) prevPage.onClick.AddListener(()=>owner.ChangePage(-1));
        if (nextPage != null) nextPage.onClick.AddListener(()=>owner.ChangePage(1));
        if (resetButton != null) resetButton.onClick.AddListener(owner.ResetBrowseFilters);
        if (doneButton != null) doneButton.onClick.AddListener(()=>TryCloseFilterPanel());
        if (levelChoices != null)
            for (int i = 0; i < levelChoices.Length; i++)
            {
                int category = i;
                if (levelChoices[i] != null)
                    levelChoices[i].onClick.AddListener(() => owner.SetLevelCategory(category));
            }
        if (search != null)
        {
            search.onSelect.AddListener(_ => SetSearchFocusAppearance(true));
            search.onDeselect.AddListener(_ => SetSearchFocusAppearance(false));
            // Focused edits are coalesced with IME changes in LateUpdate.
            search.onValueChanged.AddListener(value=>{if(!SearchFocused)owner.SetSearchQuery(value);});
            search.onEndEdit.AddListener(value=>owner.SetSearchQuery(value));
        }
    }

    public void SetLanguage(SongSelectLanguage next)
    {
        language=next;
        var listHeading=transform.Find("TrackListPanel/BrowseBar/LibraryListTitle")?.GetComponent<TMP_Text>();
        if(listHeading!=null) RuruLocale.Bind(listHeading,"곡 목록");
        if(searchPlaceholder != null)
            searchPlaceholder.text=Get("searchPlaceholder");
        if(filterTitle != null)
            filterTitle.text=Get("filter");
        if(levelHeading != null)
            levelHeading.text=Get("filterLevelHeading");
        if (levelChoiceCaptions != null && levelChoiceCaptions.Length > 0 &&
            levelChoiceCaptions[0] != null)
            levelChoiceCaptions[0].text = Get("filterAll");
        if(rankHeading!=null)rankHeading.text=Get("filterRankHeading");
        if(rankCaptions!=null)
            for(int i=0;i<rankCaptions.Length;i++)if(rankCaptions[i]!=null)rankCaptions[i].text=RankLabel(i);
        if(resetCaption != null)
            resetCaption.text=Get("filterReset");
        if(doneCaption != null)
            doneCaption.text=Get("filterDone");
        if(emptyCaption != null)
            emptyCaption.text=Get("noMatches");

        Refresh(owner != null ? owner.LevelMin : 1,
            owner != null ? owner.LevelMax : 15,
            owner != null ? owner.BpmMin : 60,
            owner != null ? owner.BpmMax : 240,
            owner != null ? owner.BpmBoundMin : 60,
            owner != null ? owner.BpmBoundMax : 240,
            owner != null ? owner.CurrentSortIndex : 0,
            owner != null ? owner.CurrentPage : 0,
            owner != null ? owner.PageCount : 1,
            owner != null ? owner.MatchCount : 0);
    }

    public void Refresh(int levelMin,int levelMax,int bpmMin,int bpmMax,
        int bpmBoundMin,int bpmBoundMax,int sort,int page,
        int pageCount,int matches)
    {
        if(sortCaption != null)
        {
            sortCaption.text=Get(sort==1 ? "sortLevelShort" :
                sort==2 ? "sortBpmShort" : sort==3 ? "sortRankShort" : "sortTitleShort");
        }

        bool levelActive=levelMin>1||levelMax<15;
        bool bpmActive=bpmMin>bpmBoundMin||bpmMax<bpmBoundMax;
        bool rankActive=owner!=null&&owner.RankFilter!=0;
        RefreshRankChoices();
        if(filterToggleCaption != null)
            filterToggleCaption.text=Get("filter")+
                (levelActive||bpmActive||rankActive?" •":"");
        if(filterToggle != null)
        {
            Image background=filterToggle.targetGraphic as Image;
            var authored=owner!=null&&owner.SceneLayoutBaked?SongSelectAuthoredArt.Load("05_Dropdown"):null;
            if(background != null)
            {
                background.sprite=authored!=null?authored:
                    (levelActive||bpmActive||rankActive ? RuruConsoleUI.MainKey : RuruConsoleUI.AltKey);
                background.type=authored!=null?Image.Type.Simple:Image.Type.Sliced;
                background.color=authored!=null&&(levelActive||bpmActive||rankActive)?
                    new Color32(246,185,226,255):Color.white;
            }
            if(filterToggleCaption!=null) filterToggleCaption.color=authored!=null||levelActive||bpmActive||rankActive ? RuruConsoleUI.Ink : RuruConsoleUI.Paper;
        }

        int selected = levelMin >= 11 ? 3 : levelMin >= 6 ? 2 :
            levelMax <= 5 ? 1 : 0;
        if (levelChoices != null)
            for (int i = 0; i < levelChoices.Length; i++)
            {
                if (levelChoices[i] == null) continue;
                Image face = levelChoices[i].targetGraphic as Image;
                if (face != null)
                    face.color = i == selected ? new Color32(247,239,224,255) :
                        new Color32(49,48,55,255);
                if (levelChoiceCaptions != null && i < levelChoiceCaptions.Length &&
                    levelChoiceCaptions[i] != null)
                    levelChoiceCaptions[i].color = i == selected ? new Color32(34,32,36,255) :
                        new Color32(247,244,238,255);
            }
        if(matchesCaption != null)
            matchesCaption.text=Get("filterMatches")+"  "+matches;

        if(pageCaption != null)
            pageCaption.text=(page+1).ToString("00")+" / "+
                Mathf.Max(1,pageCount).ToString("00");
        bool carousel=owner!=null&&owner.CarouselActive;
        if(carousel){page=Mathf.Max(0,owner.ArcadeSelectedIndex);pageCount=Mathf.Max(1,matches);if(pageCaption!=null)pageCaption.text=matches>0?(page+1).ToString("00")+" / "+matches.ToString("00"):"00 / 00";}
        bool manyPages=carousel||pageCount>1;
        if(prevPage != null)
        {
            prevPage.gameObject.SetActive(manyPages);
            prevPage.interactable=matches>0&&page>0;
        }
        if(nextPage != null)
        {
            nextPage.gameObject.SetActive(manyPages);
            nextPage.interactable=matches>0&&page<pageCount-1;
        }
        if(pageCaption != null)
            pageCaption.gameObject.SetActive(manyPages);
        if(emptyCaption != null)
            emptyCaption.gameObject.SetActive(matches==0);
        if(carousel)
        {
            foreach(var label in new[]{searchPlaceholder,sortCaption,filterToggleCaption,pageCaption,emptyCaption})
                if(label!=null)RuruConsoleUI.EnsureGlyphs(label.font,label.text);
            if(filterPanel!=null)
                foreach(var label in filterPanel.GetComponentsInChildren<TMP_Text>(true))
                    RuruConsoleUI.EnsureGlyphs(label.font,label.text);
        }
    }

    // The menu intentionally hit-tests cartridges directly. Never allow
    // a click on the filter panel to pass through to a cartridge below.
    public bool BlocksCartridgeClick(Vector2 screenPoint)
    {
        // The compact popover overlays the list; do not pass clicks through.
        if(owner!=null&&owner.CarouselActive)
        {
            if(FilterOpen)return true;
            var bar=transform.Find("TrackListPanel/BrowseBar") as RectTransform;
            if(bar!=null&&RectTransformUtility.RectangleContainsScreenPoint(bar,screenPoint,null))return true;
        }
        return filterPanel != null && filterPanel.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(filterPanel,screenPoint,null);
    }

    public bool TryCloseFilterPanel()
    {
        if (filterPanel == null || !filterPanel.gameObject.activeSelf)
            return false;
        if(!filterClosing)
        {
            if(RuruMenuMotion.Effects&&filterPanelGroup!=null)
            {
                filterClosing=true;filterPanelGroup.interactable=false;
            }
            else FinishFilterClose();
        }
        return true;
    }

    private void FinishFilterClose()
    {
        filterClosing=false;
        filterPanel.gameObject.SetActive(false);
        filterPanel.anchoredPosition=filterRestPosition;
        filterEnter=1f;
        if(filterPanelGroup!=null){filterPanelGroup.alpha=1f;filterPanelGroup.interactable=true;}
    }

    private void ToggleFilterPanel()
    {
        if(filterPanel==null)return;
        if(filterPanel.gameObject.activeSelf&&!filterClosing){TryCloseFilterPanel();return;}
        bool reopening=filterClosing;
        filterClosing=false;
        filterPanel.gameObject.SetActive(true);
        filterPanel.SetAsLastSibling();
        if(!reopening)filterEnter=RuruMenuMotion.Effects?0f:1f;
        if(filterPanelGroup!=null)
        {
            filterPanelGroup.interactable=true;
            filterPanelGroup.alpha=1f-(1f-filterEnter)*(1f-filterEnter);
        }
        filterPanel.anchoredPosition=filterRestPosition+filterOpenOffset*(1f-filterEnter);
    }

    public bool MountPreviewPreference(Button button)
    {
        if (button == null) return false;
        var rt = button.transform as RectTransform;
        var detail = transform.Find("SelectedTrackPanel") as RectTransform;
        if (rt == null || detail == null) return false;
        // Preview preference is independent of difficulty filtering.
        rt.SetParent(detail, false);
        rt.anchorMin = new Vector2(.67f, 0f);
        rt.anchorMax = new Vector2(.98f, .065f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        var label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = 22f;
            label.alignment = TextAlignmentOptions.Center;
        }
        button.gameObject.SetActive(true);
        return true;
    }

    private string RankLabel(int index)
    {
        switch(index)
        {
            case 0:return Get("filterAll");
            case 1:return "SS";
            case 2:return "S";
            case 3:return "A";
            case 4:return "B";
            case 5:return "C";
            case 6:return Get("filterUnrecorded");
            case 7:return Get("filterNotSS");
            default:return "";
        }
    }
    private void BindRankControls()
    {
        if(filterPanel==null||owner==null)return;
        rankHeading=filterPanel.Find("RankHeading")?.GetComponent<TMP_Text>();
        rankChoices=new Button[8];rankCaptions=new TMP_Text[8];
        for(int i=0;i<8;i++)
        {
            int choice=i;
            var child=filterPanel.Find("RankChoice_"+i);
            if(child==null)continue;
            rankChoices[i]=child.GetComponent<Button>();
            rankCaptions[i]=child.GetComponentInChildren<TMP_Text>(true);
            if(rankChoices[i]!=null)rankChoices[i].onClick.AddListener(()=>owner.SetRankFilter(choice));
        }
    }
    private void RefreshRankChoices()
    {
        if(rankChoices==null||owner==null)return;
        for(int i=0;i<rankChoices.Length;i++)
        {
            if(rankChoices[i]==null)continue;
            bool active=owner.RankFilter==i;
            var image=rankChoices[i].targetGraphic as Image;
            if(image!=null)image.color=active?new Color32(247,239,224,255):new Color32(49,48,55,255);
            if(rankCaptions[i]!=null)rankCaptions[i].color=active?new Color32(34,32,36,255):new Color32(247,244,238,255);
        }
    }

    private void BuildFilterPanel()
    {
        // A compact popover aligned under the filter button.
        RectTransform shelf = transform.Find("TrackListPanel") as RectTransform;
        if (shelf == null) return;
        filterPanel=Root("SongFilterPanel",shelf,.83f,.79f,.83f,.79f);
        filterPanel.pivot = Vector2.one;
        filterPanel.sizeDelta = new Vector2(500f, 330f);
        filterPanel.anchoredPosition = new Vector2(0f, -8f);

        Image background=filterPanel.gameObject.AddComponent<Image>();
        background.sprite=RuruConsoleUI.Shell;
        background.type=Image.Type.Sliced;
        background.color=Color.white;
        background.raycastTarget=true;
        filterPanelGroup=filterPanel.gameObject.AddComponent<CanvasGroup>();
        filterPanelGroup.blocksRaycasts=true;

        // A narrow accent line is enough to indicate a separate mode.
        RectTransform edge=Root("TopAccent",filterPanel,
            .04f,.84f,.96f,.845f);
        Image line=edge.gameObject.AddComponent<Image>();
        line.color=RuruConsoleUI.Lilac;
        line.raycastTarget=false;

        filterTitle=Label("FilterTitle",filterPanel,
            .04f,.86f,.40f,.97f,20,Ink,
            TextAlignmentOptions.MidlineLeft);
        matchesCaption=Label("ResultCount",filterPanel,
            .43f,.86f,.96f,.97f,18,SoftInk,
            TextAlignmentOptions.MidlineRight);

        levelHeading=Label("LevelHeading",filterPanel,
            .04f,.74f,.40f,.83f,18,Ink,TextAlignmentOptions.MidlineLeft);
        levelChoices = new Button[4];
        levelChoiceCaptions = new TMP_Text[4];
        string[] names = { "LevelAll", "Level1To5", "Level6To10", "Level11To15" };
        string[] labels = { "전체", "1–5", "6–10", "11–15" };
        for (int i = 0; i < 4; i++)
        {
            float left = (16f + 92f * i) / 400f;
            levelChoices[i] = ButtonAt(names[i], filterPanel, left, .60f,
                left + .21f, .72f, out levelChoiceCaptions[i], 20);
            levelChoiceCaptions[i].text = labels[i];
            Image image = levelChoices[i].targetGraphic as Image;
            if (image != null) { image.sprite = null; image.type = Image.Type.Simple; }
        }

        rankHeading=Label("RankHeading",filterPanel,.04f,.49f,.96f,.58f,19,Ink,TextAlignmentOptions.MidlineLeft);
        rankHeading.text=Get("filterRankHeading");
        rankChoices=new Button[8];rankCaptions=new TMP_Text[8];
        for(int i=0;i<8;i++)
        {
            float left=.04f+.23f*(i%4),bottom=i<4?.35f:.20f;
            rankChoices[i]=ButtonAt("RankChoice_"+i,filterPanel,left,bottom,left+.21f,bottom+.12f,out rankCaptions[i],20);
            rankCaptions[i].text=RankLabel(i);
            var image=rankChoices[i].targetGraphic as Image;
            if(image!=null){image.sprite=null;image.type=Image.Type.Simple;}
        }
        resetButton=ButtonAt("ResetFilter",filterPanel,
            .04f,.04f,.265f,.15f,out resetCaption,18);
        doneButton=ButtonAt("DoneFilter",filterPanel,
            .735f,.04f,.96f,.15f,out doneCaption,18);
        var doneImage=doneButton.targetGraphic as Image;
        if(doneImage!=null) doneImage.sprite=RuruConsoleUI.MainKey;
        doneCaption.color=RuruConsoleUI.Ink;

        filterPanel.SetAsLastSibling();
        filterPanel.gameObject.SetActive(false);
    }

    // TMP 3.0.x can miss a composition-only change between key events.
    // Refresh its own label, never write unfinished IME text into field.text:
    // TMP still owns insertion, selection, cancellation and the real caret.
    private void LateUpdate()
    {
        if(search==null||owner==null)return;
        if(!SearchFocused || search.textComponent==null)
        {
            if(lastSearchCommitted!=null)owner.SetSearchQuery(search.text);
            lastSearchCommitted=null;
            lastSearchComposition=null;
            return;
        }

        var events=EventSystem.current;
        var module=events!=null?events.currentInputModule:null;
        var input=module!=null?module.input:null;
        string composition=(input!=null?input.compositionString:Input.compositionString)??"";
        string committed=search.text??"";
        if(!SearchLabelNeedsRefresh(lastSearchCommitted,lastSearchComposition,committed,composition))
            return;

        RuruConsoleUI.EnsureGlyphs(search.textComponent.font,committed+composition);
        search.ForceLabelUpdate();
        // TMP may delete a selected range at IME start. Its public string
        // anchor includes the composition length; read it after refreshing.
        committed=search.text??"";
        lastSearchCommitted=committed;
        lastSearchComposition=composition;
        owner.SetSearchQuery(ComposeLiveSearchQuery(committed,composition,search.selectionStringAnchorPosition));
    }

    public static string ComposeLiveSearchQuery(string committed,string composition,int anchorWithComposition)
    {
        committed=committed??"";
        if(string.IsNullOrEmpty(composition))return committed;
        int index=Mathf.Clamp(anchorWithComposition-composition.Length,0,committed.Length);
        if(index>0&&index<committed.Length&&char.IsHighSurrogate(committed[index-1])&&char.IsLowSurrogate(committed[index]))index--;
        return committed.Insert(index,composition);
    }

    public static bool SearchLabelNeedsRefresh(string previousCommitted,string previousComposition,
        string committed,string composition)
    {
        return !string.Equals(previousCommitted,committed,System.StringComparison.Ordinal) ||
            !string.Equals(previousComposition,composition,System.StringComparison.Ordinal);
    }

    private void Update()
    {
        if(filterPanel != null && filterPanel.gameObject.activeSelf &&
            Input.GetMouseButtonDown(0))
        {
            Vector2 pointer=Input.mousePosition;
            RectTransform button=filterToggle != null
                ? filterToggle.transform as RectTransform : null;
            bool overPanel=RectTransformUtility.RectangleContainsScreenPoint(
                filterPanel,pointer,null);
            bool overToggle=button != null &&
                RectTransformUtility.RectangleContainsScreenPoint(
                    button,pointer,null);
            if(!overPanel && !overToggle)
                TryCloseFilterPanel();
        }

        if(filterClosing&&filterPanel!=null&&filterPanel.gameObject.activeSelf)
        {
            filterEnter=RuruMenuMotion.Effects?Mathf.Max(0f,filterEnter-Time.unscaledDeltaTime/.20f):0f;
            float eased=1f-(1f-filterEnter)*(1f-filterEnter);
            if(filterPanelGroup!=null)filterPanelGroup.alpha=eased;
            filterPanel.anchoredPosition=filterRestPosition+filterOpenOffset*(1f-eased);
            if(filterEnter<=0f)FinishFilterClose();
            return;
        }
        if(filterPanel != null && filterPanel.gameObject.activeSelf && filterEnter<1f)
        {
            filterEnter=!RuruMenuMotion.Effects?1f:Mathf.Min(1f,filterEnter+
                Time.unscaledDeltaTime/.32f);
            float eased=1f-(1f-filterEnter)*(1f-filterEnter);
            filterPanel.anchoredPosition=
                filterRestPosition+filterOpenOffset*(1f-eased);
            if(filterPanelGroup!=null)
                filterPanelGroup.alpha=eased;
        }

    }

    private void AddShelfRails(RectTransform shelf)
    {
        // Avoid heavy black boxes behind every cartridge. Thin shelves
        // indicate storage without adding another frame to each button.
        for (int i=0;i<6;i++)
        {
            int row=i/2, col=i%2;
            float y=.537f-row*.220f;
            float left=col==0?.042f:.519f;
            float right=col==0?.484f:.958f;
            RectTransform rail=Root("ShelfRail_"+(i+1),
                shelf,left,y-.008f,right,y);
            Image image=rail.gameObject.AddComponent<Image>();
            image.color=new Color(.33f,.26f,.36f,.55f);
            image.raycastTarget=false;
            rail.SetAsFirstSibling();
        }
    }

    private string Get(string key)
    {
        return SongSelectLocalization.Get(language,key);
    }

    private static RectTransform Root(string name,Transform parent,
        float left,float bottom,float right,float top)
    {
        GameObject go=new GameObject(name,typeof(RectTransform));
        RectTransform rt=go.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        Rect(rt,left,bottom,right,top);
        return rt;
    }

    private static void Rect(RectTransform r,float l,float b,float x,float t)
    {
        r.anchorMin=new Vector2(l,b);
        r.anchorMax=new Vector2(x,t);
        r.offsetMin=Vector2.zero;
        r.offsetMax=Vector2.zero;
        r.pivot=new Vector2(.5f,.5f);
        r.localScale=Vector3.one;
    }

    private TMP_Text Label(string name,Transform parent,float l,float b,
        float r,float t,int size,Color ink,TextAlignmentOptions alignment)
    {
        GameObject go=new GameObject(name,typeof(RectTransform),
            typeof(CanvasRenderer),typeof(TextMeshProUGUI));
        RectTransform rt=go.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        Rect(rt,l,b,r,t);
        TextMeshProUGUI label=go.GetComponent<TextMeshProUGUI>();
        label.font=font;
        label.fontSize=size;
        label.enableAutoSizing=true;
        label.fontSizeMin=Mathf.Max(12,size*.62f);
        label.fontSizeMax=size;
        label.color=ink;
        label.alignment=alignment;
        label.raycastTarget=false;
        label.enableWordWrapping=false;
        label.overflowMode=TextOverflowModes.Ellipsis;
        return label;
    }

    private Button ButtonAt(string name,Transform parent,float l,float b,
        float r,float t,out TMP_Text caption,int fontSize)
    {
        GameObject go=new GameObject(name,typeof(RectTransform),
            typeof(CanvasRenderer),typeof(Image),typeof(Button));
        RectTransform rt=go.GetComponent<RectTransform>();
        rt.SetParent(parent,false);
        Rect(rt,l,b,r,t);
        Image bg=go.GetComponent<Image>();
        bg.sprite=RuruConsoleUI.AltKey;
        bg.type=Image.Type.Sliced;
        bg.color=Color.white;
        Button button=go.GetComponent<Button>();
        button.targetGraphic=bg;
        ColorBlock colors=button.colors;
        colors.normalColor=Color.white;
        colors.highlightedColor=new Color(.92f,.93f,1f,1f);
        colors.pressedColor=new Color(.84f,.79f,.87f,1f);
        colors.disabledColor=new Color(.63f,.60f,.69f,.4f);
        button.colors=colors;
        caption=Label("Caption",rt,.03f,.05f,.97f,.95f,
            fontSize,Ink,TextAlignmentOptions.Center);
        return button;
    }

    private TMP_InputField SearchInput(Transform parent,
        float l,float b,float r,float t)
    {
        GameObject go=new GameObject("SearchBySongTitle",
            typeof(RectTransform),typeof(CanvasRenderer),
            typeof(Image),typeof(TMP_InputField));
        RectTransform rect=go.GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        Rect(rect,l,b,r,t);
        Image bg=go.GetComponent<Image>();
        bg.sprite=RuruConsoleUI.Inset;
        bg.type=Image.Type.Sliced;
        bg.color=Color.white;
        bg.raycastTarget=true;
        searchBackground=bg;
        searchFocusOutline=go.AddComponent<Outline>();
        searchFocusOutline.effectDistance=new Vector2(1.4f,-1.4f);
        searchFocusOutline.useGraphicAlpha=false;
        searchFocusOutline.effectColor=Color.clear;

        RectTransform viewport=Root("TextArea",rect,.045f,.06f,.955f,.94f);
        viewport.gameObject.AddComponent<RectMask2D>();
        TMP_Text typed=Label("TypedText",viewport,0f,0f,1f,1f,24,
            RuruConsoleUI.Paper,TextAlignmentOptions.MidlineLeft);
        TMP_Text placeholder=Label("Placeholder",viewport,0f,0f,1f,1f,
            23,RuruConsoleUI.Muted,TextAlignmentOptions.MidlineLeft);
        searchPlaceholder=placeholder;
        TMP_InputField field=go.GetComponent<TMP_InputField>();
        field.targetGraphic=bg;
        field.textViewport=viewport;
        field.textComponent=(TextMeshProUGUI)typed;
        field.placeholder=(TextMeshProUGUI)placeholder;
        field.lineType=TMP_InputField.LineType.SingleLine;
        field.characterLimit=80;
        // TMP's real input caret tracks insertion position, selection,
        // IME composition and keyboard navigation. Do not add fake '|'
        // characters to the user's search query.
        field.caretColor=RuruConsoleUI.Paper;
        field.customCaretColor=true;
        field.caretWidth=3;
        field.caretBlinkRate=.75f;
        field.selectionColor=new Color(.69f,.53f,.75f,.4f);
         SetSearchFocusAppearance(false);
        return field;
    }
}
