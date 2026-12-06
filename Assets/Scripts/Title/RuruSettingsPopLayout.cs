using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

// Fullscreen presentation of the existing title SettingsPanel.
// Existing pages, control objects and all serialized settings listeners remain live.
// All coordinates are top-left pixels on the supplied 1920x1080 reference.
[DisallowMultipleComponent]
public sealed class RuruSettingsPopLayout : MonoBehaviour
{
    public const string ResourceRoot = "RuruArt/UI/Setting/";
    public const float Width = 1920f, Height = 1080f;
    // Non-game pages occupy the center of the usable area to the right
    // of the sidebar. Game keeps its narrow column beside the live preview.
    private const float WideRowX = 528f, WideRowWidth = 1200f;
    private const float WideExtra = WideRowWidth - 937f;
    private static bool IsWideRow(Transform row) => row.parent != null &&
        (row.parent.name == "SoundPage" || row.parent.name == "DisplayPage");
    private static readonly Color Ink = new Color32(50,25,70,255);
    private static readonly Color Paper = new Color32(255,246,245,255);
    private static readonly Color Lilac = new Color32(204,153,239,255);
    private static readonly string[] Required = {
        "01_Base","02_LeftPanel","03_TopPanel","04_MainPanel","05_BottomPanel",
        "06_Halftone","07_Header","08_BackButton","09_BackArrow",
        "10_Tab_Normal","10_Tab_Hover","10_Tab_Pressed","10_Tab_Selected","10_Tab_Disabled",
        "11_SelectBurst","12_SliderTrack","13_SliderFill","14_SliderKnob",
        "15_ValuePlate","16_RowDivider","17_PreviewFrame","18_PreviewBackground",
        "19_PreviewHeader","20_Footer","01_ConfirmPanel","02_Action_Normal",
        "02_Action_Hover","02_Action_Pressed","02_Action_Selected","02_Action_Disabled"
    };
    private static readonly string[] Pages = {"SoundPage","GamePage","DisplayPage","ControlPage","EtcPage"};
    private static readonly string[] TabKeys = {"사운드","게임","화면","조작","기타"};
    private RectTransform stage, panel;
    internal TitleMenuController PreviewMusicOwner {get;private set;}
    private TMP_Text titleCaption;
    private bool titleLayoutApplied;
    private Vector2 appliedTitleCenter, appliedTitleSize;
    private float appliedTitleRotation, appliedTitleFontSize;

    internal void SetTitleLayout(Vector2 center,Vector2 size,float rotation,float fontSize)
    {
        if(titleCaption==null)return;
        size=new Vector2(Mathf.Max(32f,size.x),Mathf.Max(32f,size.y));
        rotation=Mathf.Clamp(rotation,-15f,15f);
        fontSize=Mathf.Max(24f,fontSize);
        if(titleLayoutApplied && center==appliedTitleCenter && size==appliedTitleSize &&
            Mathf.Approximately(rotation,appliedTitleRotation) &&
            Mathf.Approximately(fontSize,appliedTitleFontSize))return;
        var rt=titleCaption.rectTransform;
        rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta=size;
        rt.anchoredPosition=new Vector2(center.x,-center.y);
        rt.localRotation=Quaternion.Euler(0f,0f,rotation);
        titleCaption.fontSizeMin=24f;
        titleCaption.fontSizeMax=fontSize;
        titleCaption.fontSize=fontSize;
        appliedTitleCenter=center; appliedTitleSize=size;
        appliedTitleRotation=rotation; appliedTitleFontSize=fontSize;
        titleLayoutApplied=true;
    }
    private GameObject resetPopup;
    private readonly List<ValueReadout> readouts=new List<ValueReadout>();
    private sealed class ValueReadout
    {
        public TMP_Text number,unit,display;
        public void Refresh()
        {
            if(number==null||display==null)return;
            string suffix=unit!=null?unit.text.Trim():string.Empty;
            string next=number.text.Trim()+(suffix=="ms"?" ms":suffix);
            if(display.text!=next)display.text=next;
        }
    }

    public static Sprite Asset(string name) => Resources.Load<Sprite>(ResourceRoot+name);
    public static int Order(SettingsCategoryController.CategoryItem item) =>
        item != null && item.page != null ? Array.IndexOf(Pages,item.page.name) : -1;

    private static RectTransform PanelOf(SettingsCategoryController.CategoryItem[] items)
    {
        if(items==null||items.Length!=5||items[0]==null||items[0].page==null)return null;
        var content=items[0].page.transform.parent;
        var window=content!=null?content.parent:null;
        var root=window!=null?window.parent as RectTransform:null;
        return root!=null&&root.name=="SettingsPanel"&&window.name=="Window"&&content.name=="ContentRoot"?root:null;
    }

    public static bool CanApply(SettingsCategoryController.CategoryItem[] items)
    {
        var root=PanelOf(items);
        if(root==null)return false;
        var seen=new bool[5];
        foreach(var item in items)
        {
            int i=Order(item);
            if(i<0||seen[i]||item.button==null||item.selectedBG==null||item.focusBG==null)return false;
            seen[i]=true;
        }
        foreach(var name in Required)
            if(Asset(name)==null){Debug.LogError("[SettingsPop] Missing sprite "+name);return false;}
        return true;
    }

    public static float FitScale(float width,float height) =>
        Mathf.Max(0f,Mathf.Min(width/Width,height/Height));

    public static void Place(RectTransform rt,float x,float y,float width,float height)
    {
        if(rt==null)return;
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0f,1f);
        rt.localRotation=Quaternion.identity;
        rt.localScale=Vector3.one;
        rt.sizeDelta=new Vector2(width,height);
        rt.anchoredPosition3D=new Vector3(x,-y,0f);
    }
    private static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
    {
        var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent,false); Place(rt,x,y,w,h); return rt;
    }
    private static void Face(Image image,string asset,bool raycast=false)
    {
        if(image==null)return;
        image.enabled=true; image.sprite=Asset(asset); image.overrideSprite=null;
        image.type=Image.Type.Simple; image.color=Color.white;
        image.CrossFadeColor(Color.white,0f,true,true);
        image.preserveAspect=false; image.raycastTarget=raycast;
    }
    private static Image Art(Transform parent,string name,string asset,float x,float y,float w,float h)
    {
        var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        Face(image,asset); return image;
    }
    private static void Hide(Transform parent,string name)
    {
        var child=parent.Find(name);
        if(child!=null)child.gameObject.SetActive(false);
    }
    private static void Caption(TMP_Text label,float x,float y,float w,float h,float size,
        Color color,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft,bool italic=true,bool wrap=false)
    {
        if(label==null)return;
        Place(label.rectTransform,x,y,w,h);
        label.font=RuruConsoleUI.Font();
        label.fontStyle=italic?FontStyles.Bold|FontStyles.Italic|FontStyles.UpperCase:FontStyles.Bold;
        label.color=color; label.alignment=alignment; label.margin=Vector4.zero;
        label.enableAutoSizing=true; label.fontSize=size;
        label.fontSizeMin=Mathf.Min(size,24f); label.fontSizeMax=size;
        label.enableWordWrapping=wrap; label.overflowMode=TextOverflowModes.Overflow;
        label.raycastTarget=false;
        RuruConsoleUI.EnsureGlyphs(label.font,label.text);
    }
    private static TMP_Text Label(Transform parent,string name,string source,float x,float y,float w,float h,
        float size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.MidlineLeft,bool italic=true)
    {
        var t=Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        Caption(t,x,y,w,h,size,color,alignment,italic);
        RuruLocale.Bind(t,source); return t;
    }
    // Center the visible text on the inset face, not the full asymmetric
    // sprite (which also includes diagonal edges, strokes and accent art).
    // Keep an additional horizontal reserve for italic glyph overhang.
    private static void InsetCenteredCaption(TMP_Text label)
    {
        if(label==null)return;
        label.alignment=TextAlignmentOptions.Center;
        label.margin=new Vector4(10f,0f,10f,0f);
        label.enableAutoSizing=true;
        label.enableWordWrapping=false;
    }
    private static TMP_Text TextAt(Transform parent,string name)=>parent.Find(name)?.GetComponent<TMP_Text>();
    private static void CenterButtonText(Button button,float w,float h,float size)
    {
        if(button==null)return;
        var t=button.GetComponentInChildren<TMP_Text>(true);
        Caption(t,w*.12f,h*.12f,w*.69f,h*.76f,size,Ink,TextAlignmentOptions.Center,false);
        RuruConsoleUI.StyleActionCaption(t,size);
    }

    // Reuses the real SettingsPanel and its window. No new scene, save data or BGM.
    public static RuruSettingsPopLayout Apply(SettingsCategoryController.CategoryItem[] items,
        TitleMenuController title,SettingsCategoryController owner)
    {
        var root=PanelOf(items);
        if(root==null)return null;
        var window=root.Find("Window") as RectTransform;
        var content=window.Find("ContentRoot") as RectTransform;
        var categories=window.Find("CategoryArea") as RectTransform;
        if(content==null||categories==null)return null;
        var layout=window.GetComponent<RuruSettingsPopLayout>();
        if(layout!=null)return layout;
        layout=window.gameObject.AddComponent<RuruSettingsPopLayout>();
        layout.panel=root; layout.stage=window;layout.PreviewMusicOwner=title;
        root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;
        root.pivot=new Vector2(.5f,.5f);root.offsetMin=root.offsetMax=Vector2.zero;
        root.localScale=Vector3.one;
        Face(root.GetComponent<Image>(),"01_Base",true);
        Hide(root,"DimmedBackground");
        window.anchorMin=window.anchorMax=window.pivot=new Vector2(.5f,.5f);
        window.anchoredPosition=Vector2.zero;window.sizeDelta=new Vector2(Width,Height);
        var oldWindow=window.GetComponent<Image>();
        if(oldWindow!=null)oldWindow.enabled=false;

        var chrome=Rect(window,"SettingsPopChrome",0,0,Width,Height);
        chrome.SetAsFirstSibling();
        Art(chrome,"Base","01_Base",0,0,1920,1080);
        Art(chrome,"LeftPanel","02_LeftPanel",0,0,364,1080);
        Art(chrome,"TopPanel","03_TopPanel",0,0,1402,224);
        Art(chrome,"MainPanel","04_MainPanel",218,48,1702,1032);
        Art(chrome,"BottomPanel","05_BottomPanel",1207,1015,713,65);
        Art(chrome,"Halftone","06_Halftone",0,0,1920,1080);
        Art(chrome,"Header","07_Header",164,0,772,168);
        layout.titleCaption=Label(chrome,"Title","설정",0,0,32,32,24,Ink,TextAlignmentOptions.Center);
        InsetCenteredCaption(layout.titleCaption);
        owner.ApplyTitleLayout(layout);
        Art(chrome,"Footer","20_Footer",1317,934,584,118);
        Label(chrome,"BackHint","esc를 누르면 돌아갑니다.",1440,966,405,52,30,Paper,TextAlignmentOptions.Center,false);

        Place(categories,0,0,Width,Height);
        Place(content,0,0,Width,Height);
        // The old moving indicator is replaced by each tab's supplied burst.
        // Disconnect every legacy persistent callback before hiding the
        // indicator or configuring any individual tab.
        foreach(var item in items)
            for(int j=0;j<item.button.onClick.GetPersistentEventCount();j++)
                if(item.button.onClick.GetPersistentTarget(j) is SettingsCategoryIndicator)
                    item.button.onClick.SetPersistentListenerState(j,UnityEventCallState.Off);
        foreach(var g in categories.GetComponentsInChildren<SettingsCategoryIndicator>(true))
            g.enabled=false;
        Hide(categories,"SelectionIndicator");
        for(int i=0;i<items.Length;i++)
        {
            StyleTab(items[i],i);
            var page=items[i].page.transform as RectTransform;
            Place(page,0,0,Width,Height);
            foreach(Transform child in page)
                if(child.name=="Guide"||child.name=="Label"||child.name=="Icon")
                    child.gameObject.SetActive(false);
            switch(page.name)
            {
                case "SoundPage":
                    layout.SliderRow(page.Find("MasterVolumeRow"),339);
                    layout.SliderRow(page.Find("MusicVolumeRow"),479);
                    layout.SliderRow(page.Find("SFXVolumeRow"),619);
                    layout.SliderRow(page.Find("HitSoundVolumeRow"),759);
                    break;
                case "GamePage":
                    layout.SliderRow(page.Find("TimingRow"),290);
                    layout.SliderRow(page.Find("NoteSpeedRow"),394);
                    layout.SliderRow(page.Find("BackgroundBrightnessRow"),498);
                    ToggleRow(page.Find("EffectRow"),602);
                    layout.SliderRow(page.Find("ComboOpacityRow"),706);
                    LanguageRow(page.Find("InterfaceLanguageRow"),810);
                    ToggleRow(page.Find("FastLateRow"),914);
                    BuildPreview(page,layout);
                    break;
                case "DisplayPage":
                    SelectorRow(page.Find("WindowModeRow"),339);
                    SelectorRow(page.Find("ResolutionRow"),479);
                    ToggleRow(page.Find("VSyncRow"),619);
                    SelectorRow(page.Find("FrameRateRow"),759);
                    break;
                case "ControlPage":
                    var guide=page.Find("MouseControlGuide") as RectTransform;
                    StyleControlGuide(guide);
                    break;
                case "EtcPage":
                    var about=TextAt(page,"Text (TMP)");
                    Caption(about,WideRowX+180,278,WideRowWidth-180,340,34,Ink,TextAlignmentOptions.TopLeft,false,true);
                    break;
            }
        }

        // Settings uses the same story artwork and dimensions, with a lower header alignment.
        var back=Art(window,"SettingsBackButton","08_BackButton",RuruConsoleUI.StoryBackX,32f,RuruConsoleUI.StoryBackWidth,RuruConsoleUI.StoryBackHeight);
        back.raycastTarget=true;
        var button=back.gameObject.AddComponent<Button>();button.targetGraphic=back;
        RuruConsoleUI.ApplyStoryBackArtwork(button);
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        if(title!=null)button.onClick.AddListener(title.CloseSettings);
        RuruMenuMotion.Attach(button);
        layout.ReuseReset(content);
        layout.Refit();
        return layout;
    }
    private void LateUpdate()
    {
        Refit();
        foreach(var readout in readouts)readout.Refresh();
    }
    private static void BuildPreview(RectTransform page,RuruSettingsPopLayout layout)
    {
        var preview=Rect(page,"SettingsPlayPreview",0,0,Width,Height);
        Art(preview,"PreviewFrame","17_PreviewFrame",1397,254,498,598);
        var background=Art(preview,"PreviewBackground","18_PreviewBackground",1414,293,467,542);
        Art(preview,"PreviewHeader","19_PreviewHeader",1387,213,509,83);
        InsetCenteredCaption(Label(preview,"PreviewCaption","플레이 미리보기",1440,221,330,58,43,Ink,TextAlignmentOptions.Center));
        var play=Rect(background.transform,"PracticeField",0,0,467,542);
        play.gameObject.AddComponent<RectMask2D>();
        play.gameObject.AddComponent<RuruSettingsPlayPreview>().Initialize(layout);
        var hint=Label(preview,"PreviewInputHint","미리보기 안 어디든 클릭",1400,856,484,54,24,Ink,TextAlignmentOptions.Center,false);
        RuruConsoleUI.StyleActionCaption(hint,24f,true);
    }

    private void Refit()
    {
        if(stage==null||panel==null)return;
        float s=FitScale(panel.rect.width,panel.rect.height);
        if(s>0f)stage.localScale=new Vector3(s,s,1f);
    }
    public bool IsOpen => panel!=null&&panel.gameObject.activeInHierarchy&&!RuruMenuFade.IsClosing(panel.gameObject)
        &&(resetPopup==null||!resetPopup.activeInHierarchy);

    public bool TryDismissPopup()
    {
        if(resetPopup==null||!resetPopup.activeInHierarchy)return false;
        RuruMenuFade.Close(resetPopup);
        return true;
    }

    private void ReuseReset(Transform content)
    {
        var control=content.Find("ControlPage");
        var other=content.Find("EtcPage");
        var reset=control?.Find("ResetControlsButton");
        var popup=control?.Find("ResetConfirmController/ResetConfirmPanel") as RectTransform;
        if(other==null||reset==null||popup==null)return;
        // The mouse-guide builder hid this older button. Retain its real
        // ResetAllSettingsButton listener and confirmation references.
        reset.SetParent(other,false);
        Place(reset as RectTransform,WideRowX+WideRowWidth-320,690,300,94);
        var b=reset.GetComponent<Button>();
        if(b!=null)
        {
            StyleActionButton(b,300,94,36,false);
            RuruLocale.Bind(b.GetComponentInChildren<TMP_Text>(true),"초기화");
            RuruMenuMotion.Attach(b);
        }
        Label(other,"ResetCaption","설정 기본값 초기화",WideRowX+10,690,WideRowWidth-350,94,34,Ink,TextAlignmentOptions.MidlineLeft,false);
        Art(other,"ResetDivider","16_RowDivider",WideRowX,675,WideRowWidth,8);
        reset.gameObject.SetActive(true);
        // Full-stage modal raycast barrier: no tab or title interaction behind it.
        popup.SetParent(stage,false);Place(popup,0,0,Width,Height);
        popup.SetAsLastSibling();
        Hide(popup,"Blocker");
        var shield=popup.GetComponent<Image>();
        if(shield==null)shield=popup.gameObject.AddComponent<Image>();
        shield.enabled=true;shield.sprite=null;shield.overrideSprite=null;
        shield.type=Image.Type.Simple;shield.color=new Color(.10f,.06f,.16f,.65f);
        shield.raycastTarget=true;
        StyleResetPopup(popup);
        resetPopup=popup.gameObject;
        resetPopup.SetActive(false);
    }

    // Reuse the existing buttons and their listeners. No confirmation semantics
    // or save keys are replaced by this presentation.
    private static void StyleActionButton(Button button,float w,float h,float fontSize,bool primary)
    {
        if(button==null)return;
        var face=button.targetGraphic as Image;
        Face(face,primary?"02_Action_Selected":"02_Action_Normal",true);
        RuruSettingsButtonFeedback.Attach(button);
        CenterButtonText(button,w,h,fontSize);
        RuruMenuMotion.Attach(button);
    }

    private static Image Solid(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.color=color;image.raycastTarget=false;return image;
    }

    private static void StyleResetPopup(RectTransform popup)
    {
        var old=popup.Find("Image")?.GetComponent<Image>();
        if(old!=null)old.enabled=false;
        // All positions are relative to the full reference stage, not the
        // legacy 680x380 dialog's center anchors.
        var body=Art(popup,"PopDialogPaper","01_ConfirmPanel",540,359.4f,840,361.2f);
        body.preserveAspect=true;
        body.transform.SetAsFirstSibling();
        var message=TextAt(popup,"MessageText");
        Caption(message,614,435,692,120,36,Ink,TextAlignmentOptions.Center,false,true);
        if(message!=null)message.transform.SetAsLastSibling();
        var yes=popup.Find("ConfirmButton")?.GetComponent<Button>();
        var no=popup.Find("CancelButton")?.GetComponent<Button>();
        if(yes!=null){Place(yes.transform as RectTransform,650,590,280,80.33f);StyleActionButton(yes,280,80.33f,32,false);yes.transform.SetAsLastSibling();}
        if(no!=null){Place(no.transform as RectTransform,990,590,280,80.33f);StyleActionButton(no,280,80.33f,32,true);no.transform.SetAsLastSibling();}
    }

    private static void StyleControlGuide(RectTransform guide)
    {
        if(guide==null)return;
        Place(guide,WideRowX,250,WideRowWidth,580);
        var shell=guide.GetComponent<Image>();if(shell!=null)shell.enabled=false;
        Hide(guide,"Heading");
        string[] keys={"MOVE","L","R","W"};
        for(int i=0;i<keys.Length;i++)
        {
            var tile=guide.Find("MouseGuide_"+keys[i]) as RectTransform;
            if(tile==null)continue;
            Place(tile,0,i*112,WideRowWidth,104);
            var old=tile.GetComponent<Image>();if(old!=null)old.enabled=false;
            var icon=tile.Find("GuideIcon")?.GetComponent<Image>();
            if(icon!=null){Place(icon.rectTransform,8,10,78,78);icon.preserveAspect=true;icon.raycastTarget=false;}
            Caption(TextAt(tile,"Input"),110,0,270,100,32,Ink,TextAlignmentOptions.MidlineLeft,false,true);
            Caption(TextAt(tile,"Instruction"),398,0,WideRowWidth-410,100,29,Ink,TextAlignmentOptions.MidlineLeft,false,true);
            Art(tile,"PopDivider","16_RowDivider",0,104,WideRowWidth,4);
        }
        Caption(TextAt(guide,"PauseHelp"),8,470,WideRowWidth-475,82,30,Ink,TextAlignmentOptions.MidlineLeft,false,true);
        var replay=guide.Find("ReplayTutorial")?.GetComponent<Button>();
        if(replay!=null){Place(replay.transform as RectTransform,WideRowWidth-457,464,445,100);StyleActionButton(replay,445,100,32,false);}
    }

    private static void StyleTab(SettingsCategoryController.CategoryItem item,int index)
    {
        var button=item.button; var rt=button.transform as RectTransform;
        Place(rt,18,280+112*index,350,124);
        var old=button.GetComponent<SettingsCategoryButtonAnimation>();
        if(old!=null)old.enabled=false;
        Hide(rt,"Icon"); Hide(rt,"PreviewIndicator");
        var baseImage=button.GetComponent<Image>(); button.targetGraphic=baseImage;
        Face(baseImage,"10_Tab_Normal",true);
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        RuruSettingsButtonFeedback.Attach(button);
        Face(item.selectedBG.GetComponent<Image>(),"11_SelectBurst");
        Place(item.selectedBG.transform as RectTransform,315,-45,72,90);
        var focus=item.focusBG.GetComponent<Image>();
        if(focus!=null){focus.enabled=false;focus.raycastTarget=false;}
        item.focusBG.SetActive(false);
        var label=TextAt(rt,"Label");
        Caption(label,46,20,232,68,46,Ink,TextAlignmentOptions.Center);
        InsetCenteredCaption(label);
        if(label!=null){RuruLocale.Bind(label,TabKeys[index]);label.transform.SetAsLastSibling();}
        RuruMenuMotion.Attach(button);
    }
    public static void TabState(SettingsCategoryController.CategoryItem item,bool selected,bool focused)
    {
        var b=item.button;
        if(b==null)return;
        item.selectedBG.SetActive(selected);item.focusBG.SetActive(focused&&!selected);
        var image=b.targetGraphic as Image;
        if(image!=null)
            image.sprite=Asset(selected?"10_Tab_Selected":focused?"10_Tab_Hover":"10_Tab_Normal");
        RuruSettingsButtonFeedback.SetPersistentSelection(b,selected);
        // A selected tab retains its authored sprite even under the pointer.
        var label=TextAt(b.transform,"Label");if(label!=null)label.color=Ink;
    }

    private static void Row(Transform row,float center)
    {
        bool wide=IsWideRow(row);
        float width=wide?WideRowWidth:937f;
        Place(row as RectTransform,wide?WideRowX:434f,center-35,width,70);
        Caption(TextAt(row,"Label"),10,0,wide?390f:316f,70,38,Ink,TextAlignmentOptions.MidlineLeft,false);
        Art(row,"PopDivider","16_RowDivider",0,96,width,4);
    }
    private void SliderRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        bool wide=IsWideRow(row);
        float start=wide?410f:344f;
        float trackWidth=wide?416f+WideExtra-66f:416f;
        float valueShift=wide?WideExtra:0f;
        var slider=row.GetComponentInChildren<Slider>(true);
        if(slider==null)return;
        var sr=slider.transform as RectTransform;
        Place(sr,start,0,trackWidth,70);
        var hit=sr.GetComponent<Image>();
        if(hit==null)hit=sr.gameObject.AddComponent<Image>();
        hit.color=Color.clear;hit.raycastTarget=true;
        var track=sr.Find("Background")?.GetComponent<Image>();
        Face(track,"12_SliderTrack");
        if(track!=null)Place(track.rectTransform,0,20,trackWidth,30);
        var fill=slider.fillRect;
        if(fill!=null)
        {
            var area=fill.parent as RectTransform;
            // The supplied 429px track has an approximately 8px inner inset.
            // Fill the complete interior, not just the handle-center travel.
            // At intermediate values the <=14px endpoint difference is hidden
            // by the 46px knob; at 100% no purple cap is left exposed.
            Place(area,8,25,trackWidth-16f,20);
            fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;
            fill.pivot=new Vector2(.5f,.5f);fill.offsetMin=fill.offsetMax=Vector2.zero;
            var f=fill.GetComponent<Image>();Face(f,"13_SliderFill");
            if(f!=null){f.type=Image.Type.Filled;f.fillMethod=Image.FillMethod.Horizontal;f.fillOrigin=0;f.fillAmount=slider.normalizedValue;}
        }
        var knob=slider.handleRect;
        if(knob!=null)
        {
            Place(knob.parent as RectTransform,22,0,trackWidth-44f,70);
            // Slider.UpdateVisuals drives both anchors; the cross axis is
            // stretched from 0 to 1. Use the desired height minus parent
            // height, so a value change cannot stretch the round sprite.
            knob.anchorMin=new Vector2(slider.normalizedValue,0f);
            knob.anchorMax=new Vector2(slider.normalizedValue,1f);
            knob.pivot=new Vector2(.5f,.5f);
            knob.sizeDelta=new Vector2(46f,46f*55f/53f-70f);
            knob.anchoredPosition=Vector2.zero;knob.localScale=Vector3.one;
            var k=knob.GetComponent<Image>();Face(k,"14_SliderKnob",true);
            if(k!=null)k.preserveAspect=true;
            slider.targetGraphic=k;
            slider.transition=Selectable.Transition.ColorTint;
        }
        var value=TextAt(row,"ValueText");
        var unit=TextAt(row,"UnitText")??TextAt(row,"ms")??TextAt(row,"%")??TextAt(row,"'%'");
        var plate=Art(row,"PopValuePlate","15_ValuePlate",786+valueShift,-1,152,71);
        plate.transform.SetAsFirstSibling();
        // Keep serialized number/unit references alive for the original
        // settings controllers and reset path, but render only one text run.
        if(value!=null)
        {
            value.enabled=false;
            value.raycastTarget=false;
            if(unit!=null){unit.enabled=false;unit.raycastTarget=false;}
            var display=Rect(row,"PopValueReadout",789+valueShift,0,146,65).gameObject.AddComponent<TextMeshProUGUI>();
            Caption(display,789+valueShift,0,146,65,29,Ink,TextAlignmentOptions.Center,false);
            display.enableAutoSizing=false;
            display.fontSize=29f;
            var readout=new ValueReadout{number=value,unit=unit,display=display};
            readouts.Add(readout);
            readout.Refresh();
            display.transform.SetAsLastSibling();
        }
        // Refresh Unity's driven fill/handle anchors, without firing any save listeners.
        slider.SetValueWithoutNotify(slider.value);
    }
    private static void ToggleRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        string[] names={"OnButton","OffButton"};
        for(int i=0;i<names.Length;i++)
        {
            var b=row.Find(names[i])?.GetComponent<Button>();
            if(b==null)continue;
            Place(b.transform as RectTransform,(IsWideRow(row)?540f:344f)+260*i,0,246,70);
            Face(b.targetGraphic as Image,"02_Action_Normal",true);
            RuruSettingsButtonFeedback.Attach(b);
            CenterButtonText(b,246,70,35);
        }
        var effect=row.GetComponentInChildren<EffectToggleUI>(true);
        if(effect!=null&&effect.enabled)effect.UsePopAppearance(Asset("02_Action_Selected"),Asset("02_Action_Normal"));
        var vsync=row.GetComponentInChildren<VSyncToggleUI>(true);
        if(vsync!=null)vsync.UsePopAppearance(Asset("02_Action_Selected"),Asset("02_Action_Normal"));
    }
    private static void SelectorRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        bool wide=IsWideRow(row);
        float left=wide?410f:344f;
        float plateWidth=wide?376f+WideExtra-66f:376f;
        var backing=row.Find("Image")?.GetComponent<Image>();
        if(backing!=null){Face(backing,"15_ValuePlate");Place(backing.rectTransform,left+86f,2,plateWidth,66);}
        Caption(TextAt(row,"ValueText"),left+103f,3,plateWidth-36f,64,32,Ink,TextAlignmentOptions.Center,false);
        StyleSelectorArrow(row.Find("LeftButton")?.GetComponent<Button>(),left,false);
        StyleSelectorArrow(row.Find("RightButton")?.GetComponent<Button>(),wide?824f+WideExtra:824f,true);
    }
    private static void StyleSelectorArrow(Button button,float x,bool right)
    {
        if(button==null)return;
        Place(button.transform as RectTransform,x,7,80,54);
        var face=button.targetGraphic as Image;
        Face(face,"08_BackButton",true);
        RuruSettingsButtonFeedback.Attach(button);
        var arrow=Art(button.transform,"PopDirection","09_BackArrow",21,7,38,30);
        arrow.preserveAspect=true;
        // Flip only the arrow, not the asymmetric button art or hitbox.
        var rt=arrow.rectTransform;rt.pivot=new Vector2(.5f,.5f);
        rt.anchoredPosition=new Vector2(40,-22);
        rt.localScale=new Vector3(right?-1f:1f,1f,1f);
    }

    private static void LanguageRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        for(int i=0;i<3;i++)
        {
            var b=row.Find("Language_"+i)?.GetComponent<Button>();
            if(b==null)continue;
            Place(b.transform as RectTransform,344+i*192,0,184,70);
            CenterButtonText(b,184,70,28);
            RuruSettingsButtonFeedback.Attach(b);
            var label=b.GetComponentInChildren<TMP_Text>(true);
            if(label!=null)label.fontStyle=i==(int)RuruLocale.Current?FontStyles.Bold|FontStyles.Underline:FontStyles.Bold;
        }
    }
}
