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

    [Header("설정 제목 배치 (1920 x 1080)")]
    [Tooltip("제목 중앙 위치. X는 오른쪽, Y는 아래쪽으로 증가합니다.")]
    [SerializeField] private Vector2 titleCenter = new Vector2(449f,67f);
    [Tooltip("제목 텍스트 영역의 너비와 높이.")]
    [SerializeField] private Vector2 titleSize = new Vector2(474f,110f);
    [Tooltip("제목 전체의 Z축 회전. 양수는 오른쪽이 올라갑니다.")]
    [SerializeField, Range(-15f,15f)] private float titleRotation = 2.5f;
    [Tooltip("제목의 최대 TMP 글자 크기. 긴 번역은 자동 축소됩니다.")]
    [SerializeField, Min(24f)] private float titleFontSize = 92f;

    internal void ApplyTitleLayout(RuruSettingsPopLayout target)
    {
        if(target!=null)
            target.SetTitleLayout(titleCenter,titleSize,titleRotation,titleFontSize);
    }

    private void LateUpdate()
    {
        // Only changed Inspector values are applied to the generated title.
        if(popMode) ApplyTitleLayout(popLayout);
    }

    private int selectedIndex;
    private int focusIndex;
    private Slider comboOpacitySlider;
    private TMP_Text comboOpacityNumber;
    private Button fastLateOn, fastLateOff;
    private bool popMode;
    private RuruSettingsPopLayout popLayout;

    private void Start()
    {
        if (categories == null || categories.Length == 0)
        {
            return;
        }

        popMode=RuruSettingsPopLayout.CanApply(categories);
        if(popMode) System.Array.Sort(categories,(a,b)=>RuruSettingsPopLayout.Order(a).CompareTo(RuruSettingsPopLayout.Order(b)));
        selectedIndex = Mathf.Clamp(
            popMode?0:defaultIndex,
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
                StyleCategory(categories[i]);
                var tab=categories[i].button.transform as RectTransform;
                if(tab!=null && tab.anchorMin==tab.anchorMax)
                {
                    // The sidebar art includes dividers between the authored
                    // slots. Compact the faces without moving their centers.
                    tab.sizeDelta=new Vector2(390f,122f);
                }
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

        foreach (CategoryItem category in categories)
        {
            if(category.page==null) continue;
            BindPageHeading(category.page.transform);
            if(category.page.name=="ControlPage") BuildMouseControlGuide(category.page.transform);
            else
            {
                if (category.page.name=="GamePage") { BuildComboOpacity(category.page.transform); BuildLanguageSelector(category.page.transform); BuildFastLateDisplay(category.page.transform); }
                StyleSliders(category.page.transform);
                foreach (var label in category.page.GetComponentsInChildren<TMP_Text>(true))
                    if (label.text.Trim() == RuruLocale.Translate("레인 타격 표시") || label.text.Trim() == "레인 타격 표시")
                        RuruLocale.Bind(label,"판정 효과 표시");
            }
        }
        if(popMode)
        {
            TitleMenuController title=null;
            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                title=root.GetComponentInChildren<TitleMenuController>(true);
                if(title!=null)break;
            }
            popLayout=RuruSettingsPopLayout.Apply(categories,title,this);
            popMode=popLayout!=null;
        }
        RefreshFastLateDisplay();
        RuruLocale.BindRoot(transform);
        foreach(var category in categories)
            if(category.page!=null)
            {
                RuruLocale.BindRoot(category.page.transform);
                RuruMenuMotion.AttachTree(category.page.transform);
            }
        RefreshSelected();
    }

    private static void BindPageHeading(Transform page)
    {
        string source;
        switch(page.name)
        {
            case "GamePage": source="게임"; break;
            case "SoundPage": source="사운드"; break;
            case "DisplayPage": source="화면"; break;
            case "ControlPage": source="조작"; break;
            case "EtcPage": source="기타"; break;
            default: return;
        }
        foreach(Transform child in page)
        {
            var rect=child as RectTransform;
            if(child.name!="Label"||rect==null||rect.anchoredPosition.y<350f)continue;
            var label=child.GetComponent<TMP_Text>();
            if(label==null)continue;
            float oldWidth=rect.sizeDelta.x;
            rect.sizeDelta=new Vector2(Mathf.Max(260f,oldWidth),rect.sizeDelta.y);
            rect.anchoredPosition+=new Vector2((rect.sizeDelta.x-oldWidth)*.5f,0f);
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing=true;
            label.fontSizeMin=24f;label.fontSizeMax=38f;
            RuruLocale.Bind(label,source);
            break;
        }
    }

    // Keep the authored window and its controls. Replace only the category
    // chrome so selected, hovered and idle states use the shared deck art.
    private static void StyleCategory(CategoryItem item)
    {
        if(item.button==null) return;
        var icon=item.button.transform.Find("Icon") as RectTransform;
        if(icon!=null)
        {
            icon.anchorMin=new Vector2(.07f,.20f);icon.anchorMax=new Vector2(.29f,.80f);
            icon.offsetMin=icon.offsetMax=Vector2.zero;
            var iconImage=icon.GetComponent<Image>();if(iconImage!=null)iconImage.preserveAspect=true;
        }
        var label=item.button.transform.Find("Label")?.GetComponent<TMP_Text>();
        if(label!=null)
        {
            var rt=label.rectTransform;
            rt.anchorMin=new Vector2(.34f,.12f);rt.anchorMax=new Vector2(.94f,.88f);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing=true;label.fontSizeMin=22f;label.fontSizeMax=30f;
            label.enableWordWrapping=true;
            label.overflowMode=TextOverflowModes.Overflow;
            string source=null;
            switch(item.button.name)
            {
                case "GameButton": source="게임 설정"; break;
                case "SoundButton": source="사운드 설정"; break;
                case "DisplayButton": source="화면 설정"; break;
                case "ControlButton": source="조작 설정"; break;
                case "EtcButton": source="기타 설정"; break;
            }
            if(source!=null)RuruLocale.Bind(label,source);
        }
        var baseImage=item.button.GetComponent<Image>();
        if(baseImage!=null)
        {
            baseImage.sprite=RuruConsoleUI.AltKey;
            baseImage.type=Image.Type.Sliced;
            baseImage.color=Color.white;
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
                art.color=new Color(.82f,.76f,.94f,.95f);
                art.raycastTarget=false;
                art.transform.SetAsFirstSibling();
            }
        }
    }

    private Button[] languageButtons;
    private void BuildLanguageSelector(Transform page)
    {
        if (languageButtons != null || page.Find("InterfaceLanguageRow") != null) return;
        var row=RuruConsoleUI.Region(page,"InterfaceLanguageRow",0f,0f,1f,1f);
        var heading=RuruConsoleUI.Text(row,"Label","언어",.052f,.04f,.255f,.11f,30f,RuruConsoleUI.Ink);
        heading.fontSizeMin=24f;
        string[] names={"한국어","English","日本語"};
        languageButtons=new Button[3];
        for(int i=0;i<3;i++)
        {
            int index=i; float left=.253f+i*.185f;
            languageButtons[i]=RuruConsoleUI.Key(row,"Language_"+i,names[i],left,.045f,left+.165f,.11f,false,()=>{
                RuruLocale.SetLanguage((SongSelectLanguage)index);
            });
            var label=languageButtons[i].GetComponentInChildren<TMP_Text>(true);
            if(label!=null)
            {
                label.fontSizeMin=24f;
                RuruConsoleUI.EnsureGlyphs(label.font,names[i]);
            }
        }
        RuruLocale.LanguageChanged += RefreshLanguageSelector;
        RefreshLanguageSelector();
    }
    private void RefreshLanguageSelector()
    {
        if(languageButtons==null)return;
        for(int i=0;i<languageButtons.Length;i++)
        {
            var b=languageButtons[i]; if(b==null)continue;
            bool selected=(int)RuruLocale.Current==i;
            var image=b.targetGraphic as Image;
            if(image!=null){image.sprite=popMode?RuruSettingsPopLayout.Asset(selected?"10_Tab_Selected":"10_Tab_Normal"):(selected?RuruConsoleUI.MainKey:RuruConsoleUI.AltKey);if(popMode){image.type=Image.Type.Simple;image.color=Color.white;}}
            var label=b.GetComponentInChildren<TMP_Text>(true);
            if(label!=null){label.color=popMode||selected?RuruConsoleUI.Ink:RuruConsoleUI.Paper;label.fontStyle=selected?FontStyles.Bold|FontStyles.Underline:FontStyles.Bold;}
        }
    }
    private void OnDestroy(){RuruLocale.LanguageChanged-=RefreshLanguageSelector;}

    private void BuildFastLateDisplay(Transform page)
    {
        if(fastLateOn!=null)return;
        var row=RuruConsoleUI.Region(page,"FastLateRow",0f,0f,1f,1f);
        var label=RuruConsoleUI.Text(row,"Label","FAST/LATE 표시",.052f,.01f,.32f,.075f,30f,RuruConsoleUI.Ink);
        label.fontSizeMin=24f;
        label.overflowMode=TextOverflowModes.Overflow;
        fastLateOn=RuruConsoleUI.Key(row,"OnButton","ON",.34f,.01f,.60f,.075f,false,()=>SetFastLateDisplay(true));
        fastLateOff=RuruConsoleUI.Key(row,"OffButton","OFF",.63f,.01f,.89f,.075f,false,()=>SetFastLateDisplay(false));
        RefreshFastLateDisplay();
    }

    private void SetFastLateDisplay(bool value)
    {
        var save=SaveManager.Instance;
        if(save!=null&&save.Data!=null)
        {
            save.Data.fastLateDisplay=value;
            save.SaveNow();
        }
        RefreshFastLateDisplay();
    }

    public void RefreshFastLateDisplay()
    {
        if(fastLateOn==null||fastLateOff==null)return;
        bool value=SaveManager.FastLateDisplayEnabled;
        var buttons=new[]{fastLateOn,fastLateOff};
        for(int i=0;i<buttons.Length;i++)
        {
            bool selected=(i==0)==value;
            var button=buttons[i];
            var image=button.targetGraphic as Image;
            if(image!=null)
            {
                image.sprite=popMode?RuruSettingsPopLayout.Asset(selected?"02_Action_Selected":"02_Action_Normal"):
                    (selected?RuruConsoleUI.MainKey:RuruConsoleUI.AltKey);
                image.overrideSprite=null;
                image.color=Color.white;
            }
            RuruSettingsButtonFeedback.SetPersistentSelection(button,selected);
            var caption=button.GetComponentInChildren<TMP_Text>(true);
            if(caption!=null)
            {
                caption.color=popMode||selected?RuruConsoleUI.Ink:RuruConsoleUI.Paper;
                caption.fontStyle=selected?FontStyles.Bold|FontStyles.Underline:FontStyles.Bold;
            }
        }
    }

    private void BuildComboOpacity(Transform page)
    {
        if (comboOpacitySlider!=null) return;
        var row=RuruConsoleUI.Region(page,"ComboOpacityRow",0f,0f,1f,1f);
        var comboLabel=RuruConsoleUI.Text(row,"Label","콤보 불투명도",.052f,.155f,.25f,.23f,30f,RuruConsoleUI.Ink,TextAlignmentOptions.MidlineLeft);
        comboLabel.enableWordWrapping=true;
        comboLabel.fontSizeMin=24f;
        comboLabel.overflowMode=TextOverflowModes.Overflow;
        comboOpacityNumber=RuruConsoleUI.Text(row,"ValueText","25%",.79f,.155f,.93f,.23f,30f,RuruConsoleUI.Ink,TextAlignmentOptions.Center);
        var sliderRect=RuruConsoleUI.Region(row,"Slider",.253f,.138f,.747f,.248f);
        var clickArea=sliderRect.gameObject.AddComponent<Image>();
        clickArea.color=Color.clear; clickArea.raycastTarget=true;
        comboOpacitySlider=sliderRect.gameObject.AddComponent<Slider>();
        var bg=RuruConsoleUI.Strip(sliderRect,"Background",0f,.42f,1f,.58f,RuruConsoleUI.Muted);
        var fillArea=RuruConsoleUI.Region(sliderRect,"Fill Area",0f,.42f,1f,.58f);
        var fill=RuruConsoleUI.Strip(fillArea,"Fill",0f,0f,1f,1f,RuruConsoleUI.Paper);
        var handleArea=RuruConsoleUI.Region(sliderRect,"Handle Slide Area",.025f,0f,.975f,1f);
        var knob=RuruConsoleUI.Strip(handleArea,"Handle",.5f,.5f,.5f,.5f,RuruConsoleUI.Paper);
        knob.rectTransform.sizeDelta=new Vector2(36f,36f);
        knob.raycastTarget=true;
        comboOpacitySlider.fillRect=fill.rectTransform; comboOpacitySlider.handleRect=knob.rectTransform;
        comboOpacitySlider.targetGraphic=knob; comboOpacitySlider.minValue=0f; comboOpacitySlider.maxValue=100f;
        comboOpacitySlider.wholeNumbers=true;
        comboOpacitySlider.navigation=new Navigation{mode=Navigation.Mode.None};
        RefreshComboOpacity();
        comboOpacitySlider.onValueChanged.AddListener(raw=>{
            float value=Mathf.Clamp(Mathf.Round(raw/5f)*5f,0f,100f);
            comboOpacitySlider.SetValueWithoutNotify(value);
            comboOpacityNumber.text=Mathf.RoundToInt(value)+"%";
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
            if(background!=null) {background.sprite=track;background.type=Image.Type.Sliced;background.color=Color.white;}
            var fillImage=slider.fillRect!=null?slider.fillRect.GetComponent<Image>():null;
            if(fillImage!=null) {fillImage.sprite=fill;fillImage.type=Image.Type.Sliced;fillImage.color=Color.white;}
            var handle=slider.handleRect!=null?slider.handleRect.GetComponent<Image>():null;
            if(handle!=null)
            {
                handle.sprite=knob;handle.type=Image.Type.Simple;handle.preserveAspect=true;handle.color=Color.white;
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
            if(!heading) child.gameObject.SetActive(false);
        }

        var area=RuruConsoleUI.Frame(page,"MouseControlGuide",.055f,.055f,.93f,.94f,RuruConsoleUI.Shell).rectTransform;
        RuruConsoleUI.Text(area,"Heading","마우스 조작",.04f,.86f,.96f,.96f,30,RuruConsoleUI.Paper,display:true);
        string[] icons={"Guide_MouseMove","Guide_LeftClick","Guide_RightClick","Guide_Wheel"};
        string[] names={"이동 / 회피","왼쪽 클릭","오른쪽 클릭","마우스 휠"};
        string[] hints={"피노를 움직여 붉은 탄막을 피해요.","L 노트의 두 원이 겹칠 때 클릭해요.","R 노트의 두 원이 겹칠 때 클릭해요.","W 노트의 시작과 끝에서 휠을 한 번씩 돌려요."};
        string[] keys={"MOVE","L","R","W"};
        for(int i=0;i<4;i++)
        {
            int col=i%2,row=i/2;
            float left=.04f+col*.47f,bottom=.52f-row*.29f;
            var tile=RuruConsoleUI.Frame(area,"MouseGuide_"+keys[i],left,bottom,left+.45f,bottom+.265f,RuruConsoleUI.Inset).rectTransform;
            var art=RuruConsoleUI.Region(tile,"GuideIcon",.035f,.16f,.25f,.84f).gameObject.AddComponent<Image>();
            art.sprite=Resources.Load<Sprite>("RuruArt/Tutorial/"+icons[i]);
            art.preserveAspect=true; art.raycastTarget=false;
            art.enabled=art.sprite!=null;
            RuruConsoleUI.Text(tile,"Input",names[i],.28f,.52f,.96f,.91f,28,RuruConsoleUI.Paper);
            var hint=RuruConsoleUI.Text(tile,"Instruction",hints[i],.28f,.10f,.96f,.52f,21,RuruConsoleUI.Muted);
            hint.enableWordWrapping=true;
        }
        RuruConsoleUI.Text(area,"PauseHelp","ESC  /  일시정지 및 재개",.04f,.055f,.50f,.18f,24,RuruConsoleUI.Muted);
        RuruConsoleUI.Key(area,"ReplayTutorial","튜토리얼 다시 하기",.55f,.055f,.96f,.18f,true,()=>{
            if(SceneLoadingTransition.IsLoading) return;
            MouseModeSongSelection.Choose(null);
            SceneLoadingTransition.Load("Tutorial");
        });
    }

    private void Update()
    {
        if(popMode&&(popLayout==null||!popLayout.IsOpen))return;
        if(popMode&&EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=null)
        {
            var focused=EventSystem.current.currentSelectedGameObject;
            bool tab=false;
            foreach(var item in categories)if(item.button!=null&&item.button.gameObject==focused){tab=true;break;}
            if(!tab)return;
        }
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
        if(popMode){RuruSettingsPopLayout.TabState(item,index==selectedIndex,true);return;}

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
        if(popMode){RuruSettingsPopLayout.TabState(item,index==selectedIndex,false);return;}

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
        bool changed=selectedIndex!=index;

        selectedIndex = index;
        focusIndex = index;

        RefreshSelected();
        if(changed&&categories[index].page!=null)
            RuruMenuFade.Reveal(categories[index].page.transform,.50f,.35f,0f);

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

            if(popMode)
            {
                RuruSettingsPopLayout.TabState(categories[i],selected,false);
                if(categories[i].page!=null)categories[i].page.SetActive(selected);
                continue;
            }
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
        var exitEntry=new EventTrigger.Entry{eventID=EventTriggerType.PointerExit};
        exitEntry.callback.AddListener(data=>{
            if(popMode)RuruSettingsPopLayout.TabState(categories[index],index==selectedIndex,false);
        });
        trigger.triggers.Add(exitEntry);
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