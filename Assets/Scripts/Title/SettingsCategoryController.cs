using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class SettingsCategoryController : MonoBehaviour
{
    [System.Serializable]
    public class CategoryItem
    {
        [Header("버튼")]
        public Button button;

        [Header("선택 상태")]
        public GameObject selectedBG;

        [Header("선택 전 미리보기")]
        public GameObject focusBG;

        [Header("미리보기 애니메이션")]
        public SettingsFocusAnimation focusAnimation;

        [Header("오른쪽 페이지")]
        public GameObject page;
    }

    [Header("카테고리")]
    [SerializeField] private CategoryItem[] categories;

    [Header("처음 선택")]
    [SerializeField] private int defaultIndex = 0;

    private int selectedIndex;
    private int focusIndex;
    private Slider comboOpacitySlider;
    private TMP_Text comboOpacityNumber;

    private void Start()
    {
        if (categories == null || categories.Length == 0)
        {
            return;
        }

        selectedIndex = Mathf.Clamp(
            defaultIndex,
            0,
            categories.Length - 1
        );

        focusIndex = selectedIndex;

        for (int i = 0; i < categories.Length; i++)
        {
            int index = i;

            if (categories[i].button != null)
            {
                categories[i].button.onClick.AddListener(
                    () => SelectCategory(index)
                );

                AddPointerEvents(
                    categories[i].button,
                    index
                );
                StyleCategory(categories[i],i);
            }

            // 시작할 때 Focus 전부 숨김
            if (categories[i].focusAnimation != null)
            {
                categories[i].focusAnimation.HideImmediate();
            }
            else if (categories[i].focusBG != null)
            {
                categories[i].focusBG.SetActive(false);
            }
        }

        // The authored window art stays intact; slightly more room around it.
        var window=categories[0].button!=null ? categories[0].button.transform.parent.parent as RectTransform : null;
        if(window!=null&&window.name=="Window") window.localScale=Vector3.one*.92f;
        foreach (CategoryItem category in categories)
        {
            if(category.page==null) continue;
            if(category.page.name=="ControlPage") BuildMouseControlGuide(category.page.transform);
            else
            {
                if (category.page.name=="GamePage") BuildComboOpacity(category.page.transform);
                LayoutPage(category.page.transform);
                StyleSliders(category.page.transform);
                foreach (var label in category.page.GetComponentsInChildren<TMP_Text>(true))
                    if (label.text.Trim() == "레인 타격 표시")
                        label.text = "판정 효과 표시";
            }
        }
        RefreshSelected();
    }

    // Keep the authored window and its controls. Replace only the category
    // chrome so selected, hovered and idle states use the shared deck art.
    private static void StyleCategory(CategoryItem item,int index)
    {
        if(item.button==null) return;
        var buttonRect=item.button.transform as RectTransform;
        Place(buttonRect,-731f,CategoryRowY(index),350f,80f);
        var names=new[]{"게임","사운드","화면","조작","기타"};
        var icon=item.button.transform.Find("Icon") as RectTransform;
        if(icon!=null)
        {
            Place(icon,-116f,0f,36f,36f);
            var iconImage=icon.GetComponent<Image>();
            if(iconImage!=null){iconImage.preserveAspect=true;iconImage.raycastTarget=false;
                if(index==3){var mouse=Resources.Load<Sprite>("RuruArt/Tutorial/Guide_MouseMove");if(mouse!=null)iconImage.sprite=mouse;else iconImage.enabled=false;}}
        }
        var label=item.button.transform.Find("Label")?.GetComponent<TMP_Text>();
        if(label!=null)
        {
            var rt=label.rectTransform;
            Place(rt,31f,0f,226f,48f);
            SetCaption(label,names[Mathf.Clamp(index,0,names.Length-1)],30f,TextAlignmentOptions.MidlineLeft);
        }
        var baseImage=item.button.GetComponent<Image>();
        if(baseImage!=null)
        {
            baseImage.sprite=RuruConsoleUI.AltKey;
            baseImage.type=Image.Type.Sliced;
            baseImage.color=new Color(1f,1f,1f,.38f);
        }
        if(item.selectedBG!=null)
        {
            var art=item.selectedBG.GetComponent<Image>();
            if(art!=null)
            {
                art.sprite=RuruConsoleUI.MainKey;
                art.type=Image.Type.Sliced;
                art.color=Color.white;
                art.raycastTarget=false;
            }
            var rt=item.selectedBG.transform as RectTransform;
            if(rt!=null)
            {
                rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one;
                rt.offsetMin=rt.offsetMax=Vector2.zero;
                rt.SetAsFirstSibling();
            }
        }
        if(item.focusBG!=null)
        {
            var art=item.focusBG.GetComponent<Image>();
            if(art!=null)
            {
                art.sprite=RuruConsoleUI.AltKey;
                art.type=Image.Type.Sliced;
                art.color=new Color(.82f,.76f,.94f,.78f);
                art.raycastTarget=false;
                var rt=art.rectTransform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
                art.transform.SetAsFirstSibling();
            }
        }
    }

    public static float CategoryRowY(int index) { return 304f-index*106f; }
    public static float OptionRowY(int index) { return 252f-index*104f; }

    private static void Place(RectTransform rt,float x,float y,float w,float h)
    {
        if(rt==null)return;
        rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(w,h);
        rt.localScale=Vector3.one;
    }

    private static TMP_Text TextAt(Transform root,string name)
    {
        var child=root.Find(name);
        return child!=null?child.GetComponent<TMP_Text>():null;
    }

    private static void SetCaption(TMP_Text text,string value,float size,TextAlignmentOptions align)
    {
        if(text==null)return;
        if(value!=null){RuruConsoleUI.EnsureGlyphs(text.font,value);text.text=value;}
        text.enableWordWrapping=false;text.alignment=align;
        text.enableAutoSizing=true;text.fontSizeMin=size*.75f;text.fontSizeMax=size;text.fontSize=size;
        text.margin=Vector4.zero;text.raycastTarget=false;
    }

    private static void InkCaption(TMP_Text text,string value,float size,TextAlignmentOptions align)
    {
        if(text==null)return;
        SetCaption(text,value,size,align);text.color=RuruConsoleUI.Ink;
    }

    private static void LayoutPage(Transform page)
    {
        if(page.name=="GamePage")
        {
            LayoutSliderRow(page.Find("TimingRow"),0,"판정 타이밍 조정","ms");
            LayoutSliderRow(page.Find("NoteSpeedRow"),1,"노트 속도",null);
            LayoutSliderRow(page.Find("BackgroundBrightnessRow"),2,"화면 밝기","%");
            LayoutSliderRow(page.Find("ComboOpacityRow"),3,"콤보 불투명도",null);
            LayoutToggleRow(page.Find("EffectRow"),4,"판정 효과 표시");
        }
        else if(page.name=="SoundPage")
        {
            string[] rows={"MasterVolumeRow","MusicVolumeRow","SFXVolumeRow","HitSoundVolumeRow"};
            string[] labels={"전체 음량","음악 음량","효과음 음량","타격음 음량"};
            for(int i=0;i<rows.Length;i++)LayoutSliderRow(page.Find(rows[i]),i,labels[i],"UnitText");
        }
        else if(page.name=="DisplayPage")
        {
            LayoutSelectorRow(page.Find("WindowModeRow"),0,"화면 모드");
            LayoutSelectorRow(page.Find("ResolutionRow"),1,"해상도");
            LayoutSelectorRow(page.Find("FrameRateRow"),2,"프레임 제한");
            LayoutToggleRow(page.Find("VSyncRow"),3,"수직 동기화");
        }
        // Preserve the existing heading and footer art; only scale their text/icons.
        var heading=page.Find("Icon") as RectTransform;
        if(heading!=null)Place(heading,-618f,418f,60f,60f);
        foreach(Transform child in page)
        {
            var rt=child as RectTransform;
            if(rt==null)continue;
            if(child.name=="Label"&&rt.anchoredPosition.y>350f)
            {
                Place(rt,-490f,415f,174f,44f);
                InkCaption(child.GetComponent<TMP_Text>(),null,34f,TextAlignmentOptions.MidlineLeft);
            }
            if(child.name=="Guide")
                InkCaption(child.GetComponent<TMP_Text>(),null,20f,TextAlignmentOptions.Center);
        }
    }

    private static void LayoutRow(Transform row,int index,string caption)
    {
        if(row==null)return;
        Place(row as RectTransform,0f,OptionRowY(index),1320f,76f);
        var label=TextAt(row,"Label");
        if(label!=null){Place(label.rectTransform,-450f,0f,330f,48f);InkCaption(label,caption,28f,TextAlignmentOptions.MidlineLeft);}
    }

    private static void LayoutSliderRow(Transform row,int index,string caption,string unit)
    {
        if(row==null)return;
        LayoutRow(row,index,caption);
        var slider=row.Find("Slider") as RectTransform;
        Place(slider,35f,0f,600f,54f);
        var value=TextAt(row,"ValueText");
        if(value!=null)
        {
            Place(value.rectTransform,445f,0f,152f,46f);
            InkCaption(value,null,28f,TextAlignmentOptions.MidlineRight);
        }
        if(unit!=null)
        {
            var label=TextAt(row,unit);
            if(label!=null){Place(label.rectTransform,560f,0f,60f,46f);InkCaption(label,null,24f,TextAlignmentOptions.MidlineLeft);}
        }
    }

    private static void CompactButton(Transform button,float x,float width)
    {
        if(button==null)return;
        Place(button as RectTransform,x,0f,width,52f);
        var label=button.GetComponentInChildren<TMP_Text>(true);
        if(label!=null)
        {
            Place(label.rectTransform,0f,0f,width-12f,44f);
            SetCaption(label,null,24f,TextAlignmentOptions.Center);
        }
    }

    private static void LayoutToggleRow(Transform row,int index,string caption)
    {
        if(row==null)return;
        LayoutRow(row,index,caption);
        CompactButton(row.Find("OnButton"),-179f,154f);
        CompactButton(row.Find("OffButton"),-11f,154f);
    }

    private static void LayoutSelectorRow(Transform row,int index,string caption)
    {
        if(row==null)return;
        LayoutRow(row,index,caption);
        Place(row.Find("Image") as RectTransform,35f,0f,600f,54f);
        CompactButton(row.Find("LeftButton"),-242f,52f);
        CompactButton(row.Find("RightButton"),312f,52f);
        // Keep controls above the existing value backing image.
        if(row.Find("LeftButton")!=null)row.Find("LeftButton").SetAsLastSibling();
        if(row.Find("RightButton")!=null)row.Find("RightButton").SetAsLastSibling();
        var value=TextAt(row,"ValueText");
        if(value!=null){Place(value.rectTransform,35f,0f,470f,44f);SetCaption(value,null,28f,TextAlignmentOptions.Center);value.transform.SetAsLastSibling();}
    }

    private void BuildComboOpacity(Transform page)
    {
        if(comboOpacitySlider!=null)return;
        // Use the actual existing slider row's typography and transform system,
        // not light text on the light page or an independent thin slider.
        var row=RuruConsoleUI.Region(page,"ComboOpacityRow",.5f,.5f,.5f,.5f);
        var label=RuruConsoleUI.Text(row,"Label","콤보 불투명도",0f,0f,1f,1f,28f,RuruConsoleUI.Ink);
        comboOpacityNumber=RuruConsoleUI.Text(row,"ValueText","25%",0f,0f,1f,1f,28f,RuruConsoleUI.Ink,TextAlignmentOptions.MidlineRight);
        var authoredLabel=page.Find("NoteSpeedRow/Label")?.GetComponent<TMP_Text>();
        var authoredValue=page.Find("NoteSpeedRow/ValueText")?.GetComponent<TMP_Text>();
        if(authoredLabel!=null){label.font=authoredLabel.font;label.fontSharedMaterial=authoredLabel.fontSharedMaterial;RuruConsoleUI.EnsureGlyphs(label.font,label.text);}
        if(authoredValue!=null){comboOpacityNumber.font=authoredValue.font;comboOpacityNumber.fontSharedMaterial=authoredValue.fontSharedMaterial;}
        var sliderRect=RuruConsoleUI.Region(row,"Slider",.5f,.5f,.5f,.5f);
        var clickArea=sliderRect.gameObject.AddComponent<Image>();clickArea.color=Color.clear;clickArea.raycastTarget=true;
        comboOpacitySlider=sliderRect.gameObject.AddComponent<Slider>();
        RuruConsoleUI.Strip(sliderRect,"Background",0f,.32f,1f,.68f,RuruConsoleUI.Muted);
        var fillArea=RuruConsoleUI.Region(sliderRect,"Fill Area",0f,.32f,1f,.68f);
        var fill=RuruConsoleUI.Strip(fillArea,"Fill",0f,0f,1f,1f,RuruConsoleUI.Paper);
        var handleArea=RuruConsoleUI.Region(sliderRect,"Handle Slide Area",0f,0f,1f,1f);
        var knob=RuruConsoleUI.Strip(handleArea,"Handle",.5f,.5f,.5f,.5f,RuruConsoleUI.Paper);
        knob.rectTransform.sizeDelta=new Vector2(38f,38f);knob.raycastTarget=true;
        comboOpacitySlider.fillRect=fill.rectTransform;comboOpacitySlider.handleRect=knob.rectTransform;
        comboOpacitySlider.targetGraphic=knob;comboOpacitySlider.minValue=0f;comboOpacitySlider.maxValue=100f;
        comboOpacitySlider.wholeNumbers=true;comboOpacitySlider.navigation=new Navigation{mode=Navigation.Mode.None};
        RefreshComboOpacity();
        comboOpacitySlider.onValueChanged.AddListener(raw=>{
            float value=Mathf.Clamp(Mathf.Round(raw/5f)*5f,0f,100f);
            comboOpacitySlider.SetValueWithoutNotify(value);comboOpacityNumber.text=Mathf.RoundToInt(value)+"%";
            var save=SaveManager.Instance;
            if(save!=null&&save.Data!=null){save.Data.comboOpacity=value/100f;save.SaveNow();}
        });
    }

    public void RefreshComboOpacity()
    {
        if(comboOpacitySlider==null||comboOpacityNumber==null)return;
        var save=SaveManager.Instance;
        float opacity=save!=null&&save.Data!=null?save.Data.comboOpacity:.25f;
        float value=Mathf.Clamp(Mathf.Round(opacity*20f)*5f,0f,100f);
        comboOpacitySlider.SetValueWithoutNotify(value);
        comboOpacityNumber.text=Mathf.RoundToInt(value)+"%";
    }

    private static void StyleSliders(Transform page)
    {
        var track=Resources.Load<Sprite>("RuruArt/UI/ControlTrack");
        var fill=Resources.Load<Sprite>("RuruArt/UI/ControlFill");
        var knob=Resources.Load<Sprite>("RuruArt/UI/ControlKnob");
        if(track==null||fill==null||knob==null) return;
        foreach(var slider in page.GetComponentsInChildren<Slider>(true))
        {
            var background=slider.transform.Find("Background")?.GetComponent<Image>();
            var fillArea=slider.transform.Find("Fill Area") as RectTransform;
            var handleArea=slider.transform.Find("Handle Slide Area") as RectTransform;
            if(background!=null){background.rectTransform.anchorMin=new Vector2(0f,.32f);background.rectTransform.anchorMax=new Vector2(1f,.68f);background.rectTransform.offsetMin=background.rectTransform.offsetMax=Vector2.zero;}
            if(fillArea!=null){fillArea.anchorMin=new Vector2(0f,.32f);fillArea.anchorMax=new Vector2(1f,.68f);fillArea.offsetMin=new Vector2(10f,0f);fillArea.offsetMax=new Vector2(-10f,0f);}
            if(handleArea!=null){handleArea.anchorMin=Vector2.zero;handleArea.anchorMax=Vector2.one;handleArea.offsetMin=new Vector2(10f,0f);handleArea.offsetMax=new Vector2(-10f,0f);}
            if(background!=null) {background.sprite=track;background.type=Image.Type.Sliced;background.color=Color.white;}
            var fillImage=slider.fillRect!=null?slider.fillRect.GetComponent<Image>():null;
            if(fillImage!=null) {fillImage.sprite=fill;fillImage.type=Image.Type.Sliced;fillImage.color=Color.white;}
            var handle=slider.handleRect!=null?slider.handleRect.GetComponent<Image>():null;
            if(handle!=null)
            {
                handle.sprite=knob;handle.type=Image.Type.Simple;handle.preserveAspect=true;handle.color=Color.white;
                handle.rectTransform.sizeDelta=new Vector2(38f,38f);
                slider.targetGraphic=handle;
                slider.transition=Selectable.Transition.ColorTint;
                var colors=slider.colors;
                colors.normalColor=Color.white;colors.highlightedColor=new Color(.94f,.94f,1f);
                colors.pressedColor=new Color(.70f,.64f,.82f);colors.selectedColor=colors.highlightedColor;
                slider.colors=colors;
            }
        }
    }

    private static void BuildMouseControlGuide(Transform page)
    {
        if (page.Find("MouseControlGuide") != null) return;
        // Keep the authored category heading/icon and preserve all existing
        // legacy objects for the old disabled keyboard gameplay scene.
        for (int i=0;i<page.childCount;i++)
        {
            Transform child=page.GetChild(i);
            var rect=child as RectTransform;
            bool heading=(child.name=="Icon" || child.name=="Label") &&
                rect!=null && rect.anchoredPosition.y>350f;
            if(!heading && child.name!="Guide") child.gameObject.SetActive(false);
        }

        var header=page.Find("Icon")?.GetComponent<Image>();
        if(header!=null){var mouse=Resources.Load<Sprite>("RuruArt/Tutorial/Guide_MouseMove");if(mouse!=null)header.sprite=mouse;else header.enabled=false;}
        LayoutPage(page);
        var area=RuruConsoleUI.Region(page,"MouseControlGuide",.055f,.055f,.93f,.94f);
        string[] icons={"Guide_MouseMove","Guide_LeftClick","Guide_RightClick","Guide_Wheel"};
        string[] names={"이동 / 회피","왼쪽 클릭","오른쪽 클릭","마우스 휠"};
        string[] hints={"피노를 움직여 붉은 탄막을 피해요.","L 노트의 두 원이 겹칠 때 클릭해요.","R 노트의 두 원이 겹칠 때 클릭해요.","W 노트를 따라 끝까지 휠을 돌려요."};
        for(int i=0;i<4;i++)
        {
            float top=.96f-i*.185f,bottom=top-.165f;
            var art=RuruConsoleUI.Region(area,"GuideIcon_"+i,.015f,bottom,.09f,top).gameObject.AddComponent<Image>();
            art.sprite=Resources.Load<Sprite>("RuruArt/Tutorial/"+icons[i]);art.preserveAspect=true;art.raycastTarget=false;art.enabled=art.sprite!=null;
            RuruConsoleUI.Text(area,"Input_"+i,names[i],.12f,bottom,.36f,top,28f,RuruConsoleUI.Ink);
            var hint=RuruConsoleUI.Text(area,"Instruction_"+i,hints[i],.38f,bottom,.98f,top,24f,RuruConsoleUI.Ink);
            hint.enableWordWrapping=true;
        }
        RuruConsoleUI.Text(area,"PauseHelp","ESC  /  일시정지 및 재개",.02f,.045f,.54f,.145f,23f,RuruConsoleUI.Ink);
        var replay=RuruConsoleUI.Key(area,"ReplayTutorial","튜토리얼 다시 하기",.62f,.04f,.98f,.14f,true,()=>{
            if(SceneLoadingTransition.IsLoading)return;
            MouseModeSongSelection.Choose(null);SceneLoadingTransition.Load("Tutorial");
        });
        var replayText=replay.GetComponentInChildren<TMP_Text>(true);
        if(replayText!=null)SetCaption(replayText,null,24f,TextAlignmentOptions.Center);
    }

    private void Update()
    {
        if (categories == null || categories.Length == 0)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            MoveFocus(-1);
        }

        if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            MoveFocus(1);
        }

        if (Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SelectCategory(focusIndex);
        }
    }

    // =====================================================
    // 키보드 Focus 이동
    // =====================================================

    private void MoveFocus(int direction)
    {
        int oldIndex = focusIndex;

        focusIndex += direction;

        if (focusIndex < 0)
        {
            focusIndex = categories.Length - 1;
        }
        else if (focusIndex >= categories.Length)
        {
            focusIndex = 0;
        }

        ChangeFocus(
            oldIndex,
            focusIndex,
            direction
        );

        if (categories[focusIndex].button != null &&
            EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                categories[focusIndex].button.gameObject
            );
        }
    }

    // =====================================================
    // Focus 변경
    // =====================================================

    private void ChangeFocus(
        int oldIndex,
        int newIndex,
        int direction)
    {
        if (oldIndex >= 0 &&
            oldIndex < categories.Length &&
            oldIndex != selectedIndex)
        {
            HideFocus(oldIndex);
        }

        // 실제 선택된 버튼이면 FocusBG는 필요 없음
        if (newIndex == selectedIndex)
        {
            HideFocus(newIndex);
            return;
        }

        ShowFocus(
            newIndex,
            direction
        );
    }

    private void ShowFocus(
        int index,
        int direction)
    {
        if (index < 0 || index >= categories.Length)
        {
            return;
        }

        CategoryItem item = categories[index];

        if (item.focusAnimation != null)
        {
            item.focusAnimation.Show(direction);
        }
        else if (item.focusBG != null)
        {
            item.focusBG.SetActive(true);
        }
    }

    private void HideFocus(int index)
    {
        if (index < 0 || index >= categories.Length)
        {
            return;
        }

        CategoryItem item = categories[index];

        if (item.focusAnimation != null)
        {
            item.focusAnimation.Hide();
        }
        else if (item.focusBG != null)
        {
            item.focusBG.SetActive(false);
        }
    }

    // =====================================================
    // 실제 선택
    // =====================================================

    public void SelectCategory(int index)
    {
        if (index < 0 || index >= categories.Length)
        {
            return;
        }

        // 현재 미리보기 제거
        HideFocus(focusIndex);

        selectedIndex = index;
        focusIndex = index;

        RefreshSelected();

        if (categories[index].button != null &&
            EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                categories[index].button.gameObject
            );
        }
    }

    private void RefreshSelected()
    {
        for (int i = 0; i < categories.Length; i++)
        {
            bool selected =
                i == selectedIndex;

            if (categories[i].selectedBG != null)
            {
                categories[i].selectedBG.SetActive(selected);
            }

            if(categories[i].button!=null)
            {
                var label=categories[i].button.transform.Find("Label")?.GetComponent<TMP_Text>();
                if(label!=null) label.color=selected?RuruConsoleUI.Ink:RuruConsoleUI.Paper;
                var icon=categories[i].button.transform.Find("Icon")?.GetComponent<Image>();
                if(icon!=null) icon.color=selected?RuruConsoleUI.Ink:RuruConsoleUI.Paper;
            }
            if (categories[i].page != null)
            {
                categories[i].page.SetActive(selected);
            }
        }
    }

    // =====================================================
    // 마우스 Hover
    // =====================================================

    private void AddPointerEvents(
        Button button,
        int index)
    {
        EventTrigger trigger =
            button.GetComponent<EventTrigger>();

        if (trigger == null)
        {
            trigger =
                button.gameObject.AddComponent<EventTrigger>();
        }

        if (trigger.triggers == null)
        {
            trigger.triggers =
                new List<EventTrigger.Entry>();
        }

        EventTrigger.Entry enterEntry =
            new EventTrigger.Entry();

        enterEntry.eventID =
            EventTriggerType.PointerEnter;

        enterEntry.callback.AddListener((data) =>
        {
            int oldIndex = focusIndex;

            int direction = 0;

            if (index > oldIndex)
            {
                direction = 1;
            }
            else if (index < oldIndex)
            {
                direction = -1;
            }

            focusIndex = index;

            ChangeFocus(
                oldIndex,
                focusIndex,
                direction
            );

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(
                    button.gameObject
                );
            }
        });

        trigger.triggers.Add(enterEntry);
    }

    // =====================================================
    // 확인용
    // =====================================================

    public int GetSelectedIndex()
    {
        return selectedIndex;
    }

    public int GetFocusIndex()
    {
        return focusIndex;
    }
}