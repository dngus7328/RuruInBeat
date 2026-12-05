using System;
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
    private static readonly Color Ink = new Color32(50,25,70,255);
    private static readonly Color Paper = new Color32(255,246,245,255);
    private static readonly Color Lilac = new Color32(204,153,239,255);
    private static readonly string[] Required = {
        "01_Base","02_LeftPanel","03_TopPanel","04_MainPanel","05_BottomPanel",
        "06_Halftone","07_Header","08_BackButton","09_BackArrow",
        "10_Tab_Normal","10_Tab_Hover","10_Tab_Pressed","10_Tab_Selected","10_Tab_Disabled",
        "11_SelectBurst","12_SliderTrack","13_SliderFill","14_SliderKnob",
        "15_ValuePlate","16_RowDivider","17_PreviewFrame","18_PreviewBackground",
        "19_PreviewHeader","20_Footer"
    };
    private static readonly string[] Pages = {"SoundPage","GamePage","DisplayPage","ControlPage","EtcPage"};
    private static readonly string[] TabKeys = {"사운드","게임","화면","조작","기타"};
    private RectTransform stage, panel;
    private GameObject resetPopup;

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
    private static TMP_Text TextAt(Transform parent,string name)=>parent.Find(name)?.GetComponent<TMP_Text>();
    private static void CenterButtonText(Button button,float w,float h,float size)
    {
        if(button==null)return;
        var t=button.GetComponentInChildren<TMP_Text>(true);
        Caption(t,18f,3f,w-36f,h-12f,size,Ink,TextAlignmentOptions.Center);
    }

    // Reuses the real SettingsPanel and its window. No new scene, save data or BGM.
    public static RuruSettingsPopLayout Apply(SettingsCategoryController.CategoryItem[] items,
        TitleMenuController title)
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
        layout.panel=root; layout.stage=window;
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
        Label(chrome,"Title","설정",215,12,500,110,92,Ink);
        Art(chrome,"PreviewFrame","17_PreviewFrame",1397,254,498,598);
        Art(chrome,"PreviewBackground","18_PreviewBackground",1414,293,467,542);
        Art(chrome,"PreviewHeader","19_PreviewHeader",1387,213,509,83);
        Label(chrome,"PreviewCaption","플레이 미리보기",1428,221,365,58,43,Ink,TextAlignmentOptions.Center);
        Art(chrome,"Footer","20_Footer",1317,934,584,118);
        Label(chrome,"BackHint","esc를 누르면 돌아갑니다.",1440,966,405,52,30,Paper,TextAlignmentOptions.Center,false);

        Place(categories,0,0,Width,Height);
        Place(content,0,0,Width,Height);
        // The old moving indicator is replaced by each tab's supplied burst.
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
                    SliderRow(page.Find("MasterVolumeRow"),339);
                    SliderRow(page.Find("MusicVolumeRow"),479);
                    SliderRow(page.Find("SFXVolumeRow"),619);
                    SliderRow(page.Find("HitSoundVolumeRow"),759);
                    break;
                case "GamePage":
                    SliderRow(page.Find("TimingRow"),290);
                    SliderRow(page.Find("NoteSpeedRow"),394);
                    SliderRow(page.Find("BackgroundBrightnessRow"),498);
                    ToggleRow(page.Find("EffectRow"),602);
                    SliderRow(page.Find("ComboOpacityRow"),706);
                    LanguageRow(page.Find("InterfaceLanguageRow"),810);
                    break;
                case "DisplayPage":
                    SelectorRow(page.Find("WindowModeRow"),339);
                    SelectorRow(page.Find("ResolutionRow"),479);
                    ToggleRow(page.Find("VSyncRow"),619);
                    SelectorRow(page.Find("FrameRateRow"),759);
                    break;
                case "ControlPage":
                    var guide=page.Find("MouseControlGuide") as RectTransform;
                    Place(guide,434,250,937,580);
                    break;
                case "EtcPage":
                    var about=TextAt(page,"Text (TMP)");
                    Caption(about,444,270,900,370,34,Ink,TextAlignmentOptions.TopLeft,false,true);
                    break;
            }
        }

        var back=Art(window,"SettingsBackButton","08_BackButton",14,13,180,118);
        back.raycastTarget=true;
        var button=back.gameObject.AddComponent<Button>();button.targetGraphic=back;
        button.transition=Selectable.Transition.ColorTint;
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        Art(back.transform,"BackArrow","09_BackArrow",46,23,92,73);
        if(title!=null)button.onClick.AddListener(title.CloseSettings);
        RuruMenuMotion.Attach(button);
        layout.ReuseReset(content);
        layout.Refit();
        return layout;
    }
    private void LateUpdate()=>Refit();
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
        Place(reset as RectTransform,780,690,490,86);
        var b=reset.GetComponent<Button>();
        if(b!=null)
        {
            Face(b.targetGraphic as Image,"10_Tab_Normal",true);
            CenterButtonText(b,490,86,36);
            RuruLocale.Bind(b.GetComponentInChildren<TMP_Text>(true),"초기화");
            RuruMenuMotion.Attach(b);
        }
        Label(other,"ResetCaption","설정 기본값 초기화",444,690,320,86,34,Ink);
        Art(other,"ResetDivider","16_RowDivider",434,675,937,8);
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
        resetPopup=popup.gameObject;
        resetPopup.SetActive(false);
    }

    private static void StyleTab(SettingsCategoryController.CategoryItem item,int index)
    {
        var button=item.button; var rt=button.transform as RectTransform;
        Place(rt,18,280+112*index,350,124);
        var old=button.GetComponent<SettingsCategoryButtonAnimation>();
        if(old!=null)old.enabled=false;
        for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
            if(button.onClick.GetPersistentTarget(i) is SettingsCategoryIndicator)
                button.onClick.SetPersistentListenerState(i,UnityEventCallState.Off);
        Hide(rt,"Icon"); Hide(rt,"PreviewIndicator");
        var baseImage=button.GetComponent<Image>(); button.targetGraphic=baseImage;
        Face(baseImage,"10_Tab_Normal",true);
        button.navigation=new Navigation{mode=Navigation.Mode.None};
        button.transition=Selectable.Transition.SpriteSwap;
        Face(item.selectedBG.GetComponent<Image>(),"11_SelectBurst");
        Place(item.selectedBG.transform as RectTransform,315,-55,84,102);
        var focus=item.focusBG.GetComponent<Image>();
        if(focus!=null){focus.enabled=false;focus.raycastTarget=false;}
        item.focusBG.SetActive(false);
        var label=TextAt(rt,"Label");
        Caption(label,65,20,249,68,46,Ink);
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
        var state=b.spriteState;
        state.highlightedSprite=Asset(selected?"10_Tab_Selected":"10_Tab_Hover");
        state.selectedSprite=state.highlightedSprite;
        state.pressedSprite=Asset("10_Tab_Pressed");state.disabledSprite=Asset("10_Tab_Disabled");
        b.spriteState=state;
        var label=TextAt(b.transform,"Label");if(label!=null)label.color=Ink;
    }

    private static void Row(Transform row,float center)
    {
        Place(row as RectTransform,434,center-35,937,70);
        Caption(TextAt(row,"Label"),10,0,325,70,40,Ink);
        Art(row,"PopDivider","16_RowDivider",0,98,937,8);
    }
    private static void SliderRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        var slider=row.GetComponentInChildren<Slider>(true);
        if(slider==null)return;
        var sr=slider.transform as RectTransform;
        Place(sr,344,0,429,70);
        var hit=sr.GetComponent<Image>();
        if(hit==null)hit=sr.gameObject.AddComponent<Image>();
        hit.color=Color.clear;hit.raycastTarget=true;
        var track=sr.Find("Background")?.GetComponent<Image>();
        Face(track,"12_SliderTrack");
        if(track!=null)Place(track.rectTransform,0,16,429,37);
        var fill=slider.fillRect;
        if(fill!=null)
        {
            var area=fill.parent as RectTransform;
            Place(area,9,24,411,21);
            fill.anchorMin=Vector2.zero;fill.anchorMax=Vector2.one;
            fill.pivot=new Vector2(.5f,.5f);fill.offsetMin=fill.offsetMax=Vector2.zero;
            var f=fill.GetComponent<Image>();Face(f,"13_SliderFill");
            if(f!=null){f.type=Image.Type.Filled;f.fillMethod=Image.FillMethod.Horizontal;f.fillOrigin=0;f.fillAmount=slider.normalizedValue;}
        }
        var knob=slider.handleRect;
        if(knob!=null)
        {
            Place(knob.parent as RectTransform,9,0,411,70);
            knob.anchorMin=knob.anchorMax=new Vector2(slider.normalizedValue,.5f);
            knob.pivot=new Vector2(.5f,.5f);knob.sizeDelta=new Vector2(53,55);
            knob.anchoredPosition=Vector2.zero;knob.localScale=Vector3.one;
            var k=knob.GetComponent<Image>();Face(k,"14_SliderKnob",true);
            slider.targetGraphic=k;
        }
        var value=TextAt(row,"ValueText");
        var unit=TextAt(row,"UnitText")??TextAt(row,"ms")??TextAt(row,"'%'");
        var plate=Art(row,"PopValuePlate","15_ValuePlate",786,-1,152,71);
        plate.transform.SetAsFirstSibling();
        if(unit!=null)
        {
            Caption(value,803,0,77,65,40,Ink,TextAlignmentOptions.MidlineRight);
            Caption(unit,880,0,42,65,34,Ink,TextAlignmentOptions.MidlineLeft);
            value?.transform.SetAsLastSibling();unit.transform.SetAsLastSibling();
        }
        else
        {
            Caption(value,797,0,132,65,40,Ink,TextAlignmentOptions.Center);
            value?.transform.SetAsLastSibling();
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
            Place(b.transform as RectTransform,344+260*i,0,246,70);
            Face(b.targetGraphic as Image,"10_Tab_Normal",true);
            CenterButtonText(b,246,70,35);
        }
        var effect=row.GetComponentInChildren<EffectToggleUI>(true);
        if(effect!=null&&effect.enabled)effect.UsePopAppearance(Asset("10_Tab_Selected"),Asset("10_Tab_Normal"));
        var vsync=row.GetComponentInChildren<VSyncToggleUI>(true);
        if(vsync!=null)vsync.UsePopAppearance(Asset("10_Tab_Selected"),Asset("10_Tab_Normal"));
    }
    private static void SelectorRow(Transform row,float center)
    {
        if(row==null)return;Row(row,center);
        var backing=row.Find("Image")?.GetComponent<Image>();
        if(backing!=null){Face(backing,"15_ValuePlate");Place(backing.rectTransform,410,0,408,70);}
        Caption(TextAt(row,"ValueText"),430,2,368,64,34,Ink,TextAlignmentOptions.Center,false);
        foreach(var pair in new[]{new{ name="LeftButton",x=344f},new{ name="RightButton",x=824f}})
        {
            var b=row.Find(pair.name)?.GetComponent<Button>();
            if(b==null)continue;
            Place(b.transform as RectTransform,pair.x,3,62,62);
            // The original selector's arrow Graphic and disabled tint are preserved.
            var image=b.targetGraphic as Image;
            if(image!=null)image.preserveAspect=true;
        }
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
            var label=b.GetComponentInChildren<TMP_Text>(true);
            if(label!=null)label.fontStyle=i==(int)RuruLocale.Current?FontStyles.Bold|FontStyles.Underline:FontStyles.Bold;
        }
    }
}
