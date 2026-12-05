using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Launches the real Mouse scene against each selected song and asks the real
/// bullet director to create its runtime schedule. This smoke test catches
/// missing scene references, chart mismatches and pattern factory failures.
/// It does not claim to verify human playability or audiovisual sync.
/// </summary>
public sealed class MouseSixSongScenePlayModeTests
{
    private static readonly string[] ChartNames =
    {
        "BOOTBEAT_MOUSE_LV6",
        "ArcadeGroove_MOUSE",
        "FullBandHit_MOUSE",
        "MabatakiNoSenritsu_MOUSE",
        "RhythmGameTheme_MOUSE",
        "popn_dash"
    };

    private static readonly int[] AttackCounts = { 20, 17, 15, 16, 14, 19 };

    private static Type RuntimeType(string name)
    {
        Type found = Type.GetType(name + ", Assembly-CSharp");
        Assert.IsNotNull(found, "Runtime type missing: " + name);
        return found;
    }

    private static FieldInfo Field(Type type, string name)
    {
        FieldInfo field = type.GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic |
            BindingFlags.Public);
        Assert.IsNotNull(field, "Missing field: " + type.Name + "." + name);
        return field;
    }

    private static void Invoke(object instance, string methodName)
    {
        MethodInfo method = instance.GetType().GetMethod(methodName,
            BindingFlags.Instance | BindingFlags.NonPublic |
            BindingFlags.Public);
        Assert.IsNotNull(method, "Missing method " + methodName);
        method.Invoke(instance, null);
    }

    private static int Count(object collection)
    {
        ICollection value = collection as ICollection;
        Assert.IsNotNull(value, "Expected a projectile collection.");
        return value.Count;
    }

    [UnityTest]
    public IEnumerator TitleAcceptedActionStaysHighlightedWhileMenuInputIsLocked()
    {
        yield return SceneManager.LoadSceneAsync("TitleScene", LoadSceneMode.Single);
        yield return null;
        var type=RuntimeType("TitleMenuController");
        var menu=UnityEngine.Object.FindObjectOfType(type) as MonoBehaviour;
        Assert.NotNull(menu);
        var intro=UnityEngine.Object.FindObjectOfType(RuntimeType("TitleIntroAnimation")) as MonoBehaviour;
        if(intro!=null)intro.StopAllCoroutines();
        var animationType=RuntimeType("TitleButtonAnimation");
        var buttons=new[]{
            (UnityEngine.UI.Button)Field(type,"startButton").GetValue(menu),
            (UnityEngine.UI.Button)Field(type,"settingsButton").GetValue(menu),
            (UnityEngine.UI.Button)Field(type,"exitButton").GetValue(menu)
        };
        var enable=type.GetMethod("SetInputEnabled");
        var keep=type.GetMethod("KeepActionSelection",BindingFlags.Instance|BindingFlags.NonPublic);
        Assert.NotNull(keep);
        enable.Invoke(menu,new object[]{true});
        Invoke(menu,"SelectStartButton");

        void AssertVisual(int expected,bool locked)
        {
            for(int i=0;i<buttons.Length;i++)
            {
                var button=buttons[i];
                var animation=button.GetComponent(animationType);
                Assert.AreEqual(i==expected,Field(animationType,"selected").GetValue(animation),button.name);
                var sprite=(Sprite)Field(animationType,i==expected?"selectedSprite":"normalSprite").GetValue(animation);
                var face=(UnityEngine.UI.Image)Field(animationType,"face").GetValue(animation);
                Assert.AreSame(sprite,face.sprite,button.name);
                if(locked)Assert.IsFalse(button.IsInteractable(),button.name);
            }
        }

        // Exercise the same lock used after a successful StartGame load,
        // without changing the user's tutorial completion or loading a song.
        keep.Invoke(menu,new object[]{buttons[0]});
        enable.Invoke(menu,new object[]{false});
        yield return null;
        AssertVisual(0,true);
        enable.Invoke(menu,new object[]{true});
        Invoke(menu,"SelectStartButton");
        AssertVisual(0,false);

        // Real modal entry and exit paths; focus may move inside either modal.
        buttons[1].onClick.Invoke();
        yield return null;
        AssertVisual(1,true);
        Invoke(menu,"CloseSettings");
        yield return new WaitForSecondsRealtime(.16f);
        AssertVisual(1,false);
        buttons[2].onClick.Invoke();
        yield return null;
        AssertVisual(2,true);
        var exit=Field(type,"exitConfirmController").GetValue(menu);
        Invoke(exit,"CloseConfirm");
        yield return new WaitForSecondsRealtime(.16f);
        AssertVisual(2,false);
        foreach(var button in buttons)
            Assert.IsFalse((bool)Field(animationType,"actionSelection").GetValue(button.GetComponent(animationType)),
                "Modal return must release the visual latch.");
    }


    [UnityTest]
    public IEnumerator SettingsPopOpensRealPanelAndPreservesExistingControls()
    {
        yield return SceneManager.LoadSceneAsync("TitleScene",LoadSceneMode.Single);
        yield return null;
        var menuType=RuntimeType("TitleMenuController");
        var menu=UnityEngine.Object.FindObjectOfType(menuType) as MonoBehaviour;
        Assert.NotNull(menu);
        var panel=(GameObject)Field(menuType,"settingsPanel").GetValue(menu);
        var settings=(UnityEngine.UI.Button)Field(menuType,"settingsButton").GetValue(menu);
        // Let the actual title intro restore its CanvasGroups. Stopping it
        // leaves the ancestor group non-interactable even when Button.interactable is true.
        float introDeadline=Time.realtimeSinceStartup+8f;
        while(!settings.IsInteractable()&&Time.realtimeSinceStartup<introDeadline)
            yield return null;
        Assert.IsTrue(settings.IsInteractable(),"Title intro must finish before opening settings.");
        settings.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.22f);
        Assert.IsTrue(panel.activeInHierarchy);
        var root=panel.GetComponent<RectTransform>();
        Assert.AreEqual(Vector3.one,root.localScale);
        Assert.AreEqual(Vector2.zero,root.offsetMin);
        Assert.AreEqual(Vector2.zero,root.offsetMax);
        var window=panel.transform.Find("Window");
        Assert.NotNull(window.GetComponent(RuntimeType("RuruSettingsPopLayout")));
        Assert.AreEqual(new Vector2(1920,1080),((RectTransform)window).sizeDelta);
        var content=window.Find("ContentRoot");
        var sound=content.Find("SoundPage");
        Assert.IsTrue(sound.gameObject.activeInHierarchy);
        string[] rows={"MasterVolumeRow","MusicVolumeRow","SFXVolumeRow","HitSoundVolumeRow"};
        foreach(string row in rows)
        {
            var slider=sound.Find(row+"/Slider").GetComponent<UnityEngine.UI.Slider>();
            Assert.NotNull(slider);
            Assert.AreEqual(0f,slider.minValue);
            Assert.AreEqual(100f,slider.maxValue);
            Assert.AreEqual("12_SliderTrack",slider.transform.Find("Background").GetComponent<UnityEngine.UI.Image>().sprite.name);
            Assert.AreEqual("13_SliderFill",slider.fillRect.GetComponent<UnityEngine.UI.Image>().sprite.name);
            Assert.AreEqual("14_SliderKnob",slider.handleRect.GetComponent<UnityEngine.UI.Image>().sprite.name);
            Assert.IsTrue(slider.handleRect.GetComponent<UnityEngine.UI.Image>().preserveAspect);
            float previous=slider.value;
            foreach(float fraction in new[]{0f,.5f,1f})
            {
                slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue,slider.maxValue,fraction));
                Canvas.ForceUpdateCanvases();
                Assert.That(slider.handleRect.rect.width,Is.EqualTo(46f).Within(.1f),row);
                Assert.That(slider.handleRect.rect.height,Is.EqualTo(46f*55f/53f).Within(.1f),row);
                var corners=new Vector3[4];slider.handleRect.GetWorldCorners(corners);
                var valuePlate=sound.Find(row+"/PopValuePlate") as RectTransform;
                var plateCorners=new Vector3[4];valuePlate.GetWorldCorners(plateCorners);
                Assert.Less(corners[2].x,plateCorners[0].x,row+" knob/value collision");
            }
            var fillImage=slider.fillRect.GetComponent<UnityEngine.UI.Image>();
            Assert.That(slider.fillRect.rect.width,Is.EqualTo(597f).Within(.1f),row);
            slider.SetValueWithoutNotify(slider.maxValue);
            Assert.That(fillImage.fillAmount,Is.EqualTo(1f).Within(.001f),row);
            slider.SetValueWithoutNotify(previous);
            var readout=sound.Find(row+"/PopValueReadout");
            Assert.NotNull(readout,row);
            Assert.IsFalse(((Behaviour)sound.Find(row+"/ValueText").GetComponent("TextMeshProUGUI")).enabled,row);
            Assert.IsFalse(((Behaviour)sound.Find(row+"/UnitText").GetComponent("TextMeshProUGUI")).enabled,row);
        }
        // The real scene uses a centered 1200px content column only on pages
        // without the gameplay preview. Verify actual runtime rectangles.
        void AssertColumn(string path,float x,float width)
        {
            var rect=content.Find(path) as RectTransform;
            Assert.NotNull(rect,path);
            Assert.That(rect.anchoredPosition.x,Is.EqualTo(x).Within(.1f),path);
            Assert.That(rect.sizeDelta.x,Is.EqualTo(width).Within(.1f),path);
        }
        foreach(string row in rows) AssertColumn("SoundPage/"+row,528f,1200f);
        foreach(string row in new[]{"WindowModeRow","ResolutionRow","VSyncRow","FrameRateRow"})
            AssertColumn("DisplayPage/"+row,528f,1200f);
        AssertColumn("ControlPage/MouseControlGuide",528f,1200f);
        AssertColumn("EtcPage/ResetDivider",528f,1200f);
        AssertColumn("EtcPage/ResetControlsButton",1408f,300f);
        AssertColumn("GamePage/TimingRow",434f,937f);
        AssertColumn("GamePage/NoteSpeedRow",434f,937f);
        AssertColumn("GamePage/SettingsPlayPreview/PreviewFrame",1397f,498f);
        string[] pages={"SoundPage","GamePage","DisplayPage","ControlPage","EtcPage"};
        string[] tabs={"SoundButton","GameButton","DisplayButton","ControlButton","EtcButton"};
        for(int i=0;i<tabs.Length;i++)
        {
            var b=window.Find("CategoryArea/"+tabs[i]).GetComponent<UnityEngine.UI.Button>();
            b.onClick.Invoke();
            yield return null;
            for(int j=0;j<pages.Length;j++)
                Assert.AreEqual(i==j,content.Find(pages[j]).gameObject.activeInHierarchy,pages[j]);
        }
        foreach(string selector in new[]{"WindowModeRow","ResolutionRow","FrameRateRow"})
        {
            var row=content.Find("DisplayPage/"+selector);
            var left=row.Find("LeftButton/PopDirection");
            var right=row.Find("RightButton/PopDirection");
            Assert.NotNull(left,selector);Assert.NotNull(right,selector);
            Assert.AreEqual(1f,left.localScale.x,selector);
            Assert.AreEqual(-1f,right.localScale.x,selector);
        }
        foreach(string rowName in new[]{"TimingRow","NoteSpeedRow","BackgroundBrightnessRow","ComboOpacityRow"})
            Assert.NotNull(content.Find("GamePage/"+rowName+"/PopValueReadout"),rowName);
        var brightness=content.Find("GamePage/BackgroundBrightnessRow");
        Assert.IsFalse(((Behaviour)brightness.Find("%").GetComponent("TextMeshProUGUI")).enabled);
        Assert.NotNull(content.Find("GamePage/SettingsPlayPreview/PreviewBackground/PracticeField"));
        Assert.IsNull(window.Find("SettingsPopChrome/PreviewFrame"));
        // Verify the actual raycast target, not just the onClick callback.
        void AssertButtonHit(UnityEngine.UI.Button button)
        {
            Assert.IsTrue(button.IsInteractable(),button.name);
            Assert.AreEqual(Vector4.zero,button.targetGraphic.raycastPadding,button.name);
            var rt=(RectTransform)button.transform;
            var canvas=button.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            foreach(var uv in new[]{new Vector2(.5f,.5f),new Vector2(.25f,.3f),new Vector2(.75f,.7f)})
            {
                var local=new Vector3(Mathf.Lerp(rt.rect.xMin,rt.rect.xMax,uv.x),
                    Mathf.Lerp(rt.rect.yMin,rt.rect.yMax,uv.y),0f);
                var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                e.position=RectTransformUtility.WorldToScreenPoint(camera,rt.TransformPoint(local));
                var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                UnityEngine.EventSystems.EventSystem.current.RaycastAll(e,hits);
                Assert.Greater(hits.Count,0,button.name+" no raycast hit "+uv);
                Assert.AreSame(button,hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>(),button.name+" blocked "+uv);
            }
        }
        var reset=content.Find("EtcPage/ResetControlsButton").GetComponent<UnityEngine.UI.Button>();
        Canvas.ForceUpdateCanvases();
        AssertButtonHit(reset);
        UnityEngine.EventSystems.ExecuteEvents.Execute(reset.gameObject,
            new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {button=UnityEngine.EventSystems.PointerEventData.InputButton.Left},
            UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        yield return null;
        var popup=window.Find("ResetConfirmPanel");
        Assert.IsTrue(popup.gameObject.activeInHierarchy);
        Canvas.ForceUpdateCanvases();
        var choice=popup.Find("ConfirmButton").GetComponent<UnityEngine.UI.Button>();
        AssertButtonHit(choice);
        AssertButtonHit(popup.Find("CancelButton").GetComponent<UnityEngine.UI.Button>());
        var feedback=choice.GetComponent(RuntimeType("RuruSettingsButtonFeedback"));
        Assert.NotNull(feedback);
        var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
        pointer.button=UnityEngine.EventSystems.PointerEventData.InputButton.Left;
        var face=choice.targetGraphic;
        var normal=((UnityEngine.UI.Image)face).overrideSprite;
        ((UnityEngine.EventSystems.IPointerEnterHandler)feedback).OnPointerEnter(pointer);
        var hovered=((UnityEngine.UI.Image)face).overrideSprite;
        ((UnityEngine.EventSystems.IPointerDownHandler)feedback).OnPointerDown(pointer);
        var pressed=((UnityEngine.UI.Image)face).overrideSprite;
        Assert.AreNotEqual(normal,hovered);
        Assert.AreNotEqual(hovered,pressed);
        ((UnityEngine.EventSystems.IPointerUpHandler)feedback).OnPointerUp(pointer);
        ((UnityEngine.EventSystems.IPointerExitHandler)feedback).OnPointerExit(pointer);
        Assert.AreEqual(normal,((UnityEngine.UI.Image)face).overrideSprite);
        var paper=popup.Find("PopDialogPaper") as RectTransform;
        Assert.NotNull(paper);
        var paperCorners=new Vector3[4];paper.GetWorldCorners(paperCorners);
        foreach(string name in new[]{"MessageText","ConfirmButton","CancelButton"})
        {
            var child=popup.Find(name) as RectTransform;
            Assert.NotNull(child,name);
            var corners=new Vector3[4];child.GetWorldCorners(corners);
            Assert.GreaterOrEqual(corners[0].x,paperCorners[0].x,name);
            Assert.GreaterOrEqual(corners[0].y,paperCorners[0].y,name);
            Assert.LessOrEqual(corners[2].x,paperCorners[2].x,name);
            Assert.LessOrEqual(corners[2].y,paperCorners[2].y,name);
        }
        Invoke(menu,"CloseSettings");
        yield return new WaitForSecondsRealtime(.16f);
        Assert.IsFalse(popup.gameObject.activeSelf);
        Assert.IsTrue(panel.activeSelf);
        window.Find("SettingsBackButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(.16f);
        Assert.IsFalse(panel.activeSelf);
        Assert.IsTrue(settings.IsInteractable());
    }

    [UnityTest]
    public IEnumerator ExitConfirmUsesSeparateScrimAndCenteredFrame()
    {
        yield return SceneManager.LoadSceneAsync("TitleScene",LoadSceneMode.Single);
        yield return null;
        var type=RuntimeType("ExitConfirmController");
        var controller=UnityEngine.Object.FindObjectOfType(type);
        Assert.NotNull(controller);
        var root=(GameObject)Field(type,"confirmPanel").GetValue(controller);
        var scrim=root.transform.Find("ModalScrim").GetComponent<UnityEngine.UI.Image>();
        var frame=root.transform.Find("ConfirmFrame").GetComponent<UnityEngine.UI.Image>();
        Assert.IsNull(scrim.sprite);
        Assert.IsTrue(scrim.raycastTarget);
        Assert.AreEqual(Vector2.zero,scrim.rectTransform.anchorMin);
        Assert.AreEqual(Vector2.one,scrim.rectTransform.anchorMax);
        Assert.AreEqual(Vector2.zero,scrim.rectTransform.offsetMin);
        Assert.AreEqual(Vector2.zero,scrim.rectTransform.offsetMax);
        Assert.AreEqual("01_ConfirmPanel",frame.sprite.name);
        Assert.AreEqual(new Vector2(.5f,.5f),frame.rectTransform.anchorMin);
        Assert.AreEqual(frame.rectTransform.anchorMin,frame.rectTransform.anchorMax);
        Assert.AreEqual(Vector2.zero,frame.rectTransform.anchoredPosition);
        Assert.That(frame.rectTransform.sizeDelta.x/frame.rectTransform.sizeDelta.y,
            Is.EqualTo(frame.sprite.rect.width/frame.sprite.rect.height).Within(.001f));
        Assert.IsFalse(frame.raycastTarget);
        Assert.IsNull(root.transform.Find("Image"));
    }

    [UnityTest]
    public IEnumerator LateCreatedButtonReceivesHoverAndPressWithoutChangingHitArea()
    {
        var root=new GameObject("LateButtonQA",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
        try
        {
            var rt=root.GetComponent<RectTransform>();
            rt.sizeDelta=new Vector2(240f,64f);rt.anchoredPosition=new Vector2(42f,88f);
            var button=root.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic=root.GetComponent<UnityEngine.UI.Image>();
            var pos=rt.anchoredPosition;var size=rt.sizeDelta;var scale=rt.localScale;
            yield return new WaitForSecondsRealtime(.40f);
            var zoom=root.GetComponent(RuntimeType("RuruButtonHoverZoom"));
            Assert.NotNull(zoom);
            var pointer=new UnityEngine.EventSystems.PointerEventData(null){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
            ((UnityEngine.EventSystems.IPointerEnterHandler)zoom).OnPointerEnter(pointer);
            ((UnityEngine.EventSystems.IPointerDownHandler)zoom).OnPointerDown(pointer);
            yield return null;
            Assert.AreEqual(pos,rt.anchoredPosition);
            Assert.AreEqual(size,rt.sizeDelta);
            Assert.AreEqual(scale,rt.localScale);
            ((UnityEngine.EventSystems.IPointerUpHandler)zoom).OnPointerUp(pointer);
            ((UnityEngine.EventSystems.IPointerExitHandler)zoom).OnPointerExit(pointer);
        }
        finally{UnityEngine.Object.Destroy(root);}
    }

    [UnityTest]
    public IEnumerator SharedMenuMotionKeepsHitGeometryAndRestoresModalState()
    {
        var root=new GameObject("MotionQA",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
        var rt=root.GetComponent<RectTransform>();
        rt.sizeDelta=new Vector2(240f,64f);
        rt.anchoredPosition=new Vector2(42f,88f);
        var button=root.GetComponent<UnityEngine.UI.Button>();
        button.targetGraphic=root.GetComponent<UnityEngine.UI.Image>();
        var pos=rt.anchoredPosition;var size=rt.sizeDelta;var scale=rt.localScale;
        var type=RuntimeType("RuruMenuMotion");
        var motion=(Component)type.GetMethod("Attach").Invoke(null,new object[]{button});
        Assert.NotNull(motion);
        type.GetMethod("Pulse").Invoke(null,new object[]{button});
        yield return null;
        Assert.AreEqual(pos,rt.anchoredPosition);
        Assert.AreEqual(size,rt.sizeDelta);
        Assert.AreEqual(scale,rt.localScale);
        var fade=RuntimeType("RuruMenuFade");
        var group=root.AddComponent<CanvasGroup>();group.alpha=.8f;
        fade.GetMethod("Open").Invoke(null,new object[]{root});
        yield return new WaitForSecondsRealtime(.40f);
        Assert.AreEqual(.8f,group.alpha,.001f);
        bool completed=false;
        fade.GetMethod("Close").Invoke(null,new object[]{root,(Action)(()=>completed=true)});
        yield return new WaitForSecondsRealtime(.30f);
        Assert.IsFalse(root.activeSelf);
        Assert.IsTrue(completed);
        Assert.AreEqual(.8f,group.alpha,.001f);
        Assert.IsTrue(group.interactable);
        Assert.AreEqual(pos,rt.anchoredPosition);
        Assert.AreEqual(size,rt.sizeDelta);
        Assert.AreEqual(scale,rt.localScale);
        UnityEngine.Object.Destroy(root);
    }

    [UnityTest]
    public IEnumerator SettingsLanguageButtonsUpdateRealTitleAndPersistToIsolatedSave()
    {
        yield return SceneManager.LoadSceneAsync("TitleScene", LoadSceneMode.Single);
        yield return null;

        Type menuType=RuntimeType("TitleMenuController");
        var menu=UnityEngine.Object.FindObjectOfType(menuType) as MonoBehaviour;
        Assert.NotNull(menu);
        var panel=(GameObject)Field(menuType,"settingsPanel").GetValue(menu);
        Assert.NotNull(panel);
        var saveType=RuntimeType("SaveManager");
        var save=saveType.GetProperty("Instance").GetValue(null);
        Assert.NotNull(save);
        var data=saveType.GetProperty("Data").GetValue(save);
        var languageField=Field(data.GetType(),"interfaceLanguage");
        int previous=(int)languageField.GetValue(data);
        var pathField=Field(saveType,"savePath");
        string originalPath=(string)pathField.GetValue(save);
        string testPath=System.IO.Path.Combine(Application.temporaryCachePath,
            "ruru-locale-"+Guid.NewGuid().ToString("N")+".json");
        var locale=RuntimeType("RuruLocale");
        var langType=RuntimeType("SongSelectLanguage");
        var set=locale.GetMethod("SetLanguage");
        Type buttonType=Type.GetType("UnityEngine.UI.Button, UnityEngine.UI",true);
        Type textType=Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro",true);

        try
        {
            pathField.SetValue(save,testPath);
            Field(menuType,"inputEnabled").SetValue(menu,true);
            Invoke(menu,"OpenSettings");
            Assert.IsTrue(panel.activeInHierarchy,"Settings did not open.");
            yield return null;
            var controllerType=RuntimeType("SettingsCategoryController");
            var controller=UnityEngine.Object.FindObjectOfType(controllerType) as MonoBehaviour;
            Assert.NotNull(controller);
            var categories=(Array)Field(controllerType,"categories").GetValue(controller);
            GameObject gamePage=null;
            for(int i=0;i<categories.Length;i++)
            {
                var entry=categories.GetValue(i);
                var page=(GameObject)Field(entry.GetType(),"page").GetValue(entry);
                if(page==null||page.name!="GamePage")continue;
                gamePage=page;
                controllerType.GetMethod("SelectCategory").Invoke(controller,new object[]{i});
                break;
            }
            Assert.NotNull(gamePage);
            var row=gamePage.transform.Find("InterfaceLanguageRow");
            Assert.NotNull(row,"Missing settings language controls.");
            Assert.IsTrue(row.gameObject.activeInHierarchy);
            var heading=row.Find("Label").GetComponent(textType);
            var startButton=(Component)Field(menuType,"startButton").GetValue(menu);
            var title=startButton.GetComponentInChildren(textType,true);
            Assert.NotNull(heading);
            Assert.NotNull(title);

            string[] expectedHeading={"언어","Language","言語"};
            string[] expectedTitle={"게임 시작","Play","ゲームスタート"};
            string[] names={"한국어","English","日本語"};
            // Always change the saved value on the first click, too.
            set.Invoke(null,new object[]{Enum.ToObject(langType,2),false});
            for(int i=0;i<3;i++)
            {
                var button=row.Find("Language_"+i);
                Assert.NotNull(button);
                var caption=button.Find("Caption").GetComponent(textType);
                Assert.AreEqual(names[i],textType.GetProperty("text").GetValue(caption));
                var component=button.GetComponent(buttonType);
                Assert.NotNull(component);
                var click=(UnityEngine.Events.UnityEvent)buttonType.GetProperty("onClick").GetValue(component);
                click.Invoke();
                yield return null;
                Assert.AreEqual(i,languageField.GetValue(data));
                Assert.AreEqual(expectedHeading[i],textType.GetProperty("text").GetValue(heading));
                Assert.AreEqual(expectedTitle[i],textType.GetProperty("text").GetValue(title));
                // Verify each localized caption in the actual settings panel,
                // including glyph overhang rather than only the text rect.
                Canvas.ForceUpdateCanvases();
                var window=panel.transform.Find("Window");
                void AssertInsetCaption(string path,float width)
                {
                    var node=window.Find(path);
                    Assert.NotNull(node,path);
                    var label=node.GetComponent(textType);
                    Assert.NotNull(label,path);
                    var rect=(RectTransform)node;
                    Assert.That(rect.rect.width,Is.EqualTo(width).Within(.1f),path);
                    Assert.AreEqual("Center",textType.GetProperty("alignment").GetValue(label).ToString(),path);
                    Assert.AreEqual(new Vector4(10f,0f,10f,0f),
                        (Vector4)textType.GetProperty("margin").GetValue(label),path);
                    textType.GetMethod("ForceMeshUpdate",new[]{typeof(bool),typeof(bool)})
                        .Invoke(label,new object[]{false,true});
                    var bounds=(Bounds)textType.GetProperty("textBounds").GetValue(label);
                    Assert.Greater(bounds.size.x,0f,path);
                    Assert.GreaterOrEqual(bounds.min.x,rect.rect.xMin-1f,path+" left glyph overflow");
                    Assert.LessOrEqual(bounds.max.x,rect.rect.xMax+1f,path+" right glyph overflow");
                    Assert.That(bounds.center.x,Is.EqualTo(rect.rect.center.x).Within(16f),path+" optical center");
                }
                var titleCenter=(Vector2)Field(controllerType,"titleCenter").GetValue(controller);
                var titleSize=(Vector2)Field(controllerType,"titleSize").GetValue(controller);
                var titleRotation=(float)Field(controllerType,"titleRotation").GetValue(controller);
                AssertInsetCaption("SettingsPopChrome/Title",Mathf.Max(32f,titleSize.x));
                var titleRect=(RectTransform)window.Find("SettingsPopChrome/Title");
                Assert.AreEqual(new Vector2(.5f,.5f),titleRect.pivot);
                Assert.AreEqual(new Vector2(titleCenter.x,-titleCenter.y),titleRect.anchoredPosition);
                Assert.That(Mathf.DeltaAngle(titleRect.localEulerAngles.z,Mathf.Clamp(titleRotation,-15f,15f)),Is.EqualTo(0f).Within(.01f));
                Assert.That(Mathf.DeltaAngle(window.Find("ContentRoot/GamePage/SettingsPlayPreview/PreviewCaption").localEulerAngles.z,0f),
                    Is.EqualTo(0f).Within(.01f));
                AssertInsetCaption("ContentRoot/GamePage/SettingsPlayPreview/PreviewCaption",330f);
                foreach(string tab in new[]{"SoundButton","GameButton","DisplayButton","ControlButton","EtcButton"})
                    AssertInsetCaption("CategoryArea/"+tab+"/Label",232f);
                Assert.IsTrue(System.IO.File.Exists(testPath),"Language was not saved.");
                var round=JsonUtility.FromJson(System.IO.File.ReadAllText(testPath),data.GetType());
                Assert.AreEqual(i,languageField.GetValue(round));
            }

            // Change the same serialized fields the Inspector edits and verify
            // the generated title updates, without rebuilding the settings UI.
            var centerField=Field(controllerType,"titleCenter");
            var sizeField=Field(controllerType,"titleSize");
            var rotationField=Field(controllerType,"titleRotation");
            var fontField=Field(controllerType,"titleFontSize");
            var previousCenter=centerField.GetValue(controller);
            var previousSize=sizeField.GetValue(controller);
            var previousRotation=rotationField.GetValue(controller);
            var previousFont=fontField.GetValue(controller);
            try
            {
                centerField.SetValue(controller,new Vector2(455f,70f));
                sizeField.SetValue(controller,new Vector2(460f,100f));
                rotationField.SetValue(controller,1.25f);
                fontField.SetValue(controller,80f);
                yield return null;
                yield return null;
                var rt=(RectTransform)panel.transform.Find("Window/SettingsPopChrome/Title");
                Assert.AreEqual(new Vector2(455f,-70f),rt.anchoredPosition);
                Assert.AreEqual(new Vector2(460f,100f),rt.sizeDelta);
                Assert.That(Mathf.DeltaAngle(rt.localEulerAngles.z,1.25f),Is.EqualTo(0f).Within(.01f));
                Assert.AreEqual(80f,(float)textType.GetProperty("fontSizeMax").GetValue(rt.GetComponent(textType)));
            }
            finally
            {
                centerField.SetValue(controller,previousCenter);
                sizeField.SetValue(controller,previousSize);
                rotationField.SetValue(controller,previousRotation);
                fontField.SetValue(controller,previousFont);
            }
        }
        finally
        {
            set.Invoke(null,new object[]{Enum.ToObject(langType,previous),false});
            pathField.SetValue(save,originalPath);
            if(System.IO.File.Exists(testPath))System.IO.File.Delete(testPath);
        }
    }

    [UnityTest]
    public IEnumerator PowerMaskCoversHudAndTutorialGuideBeforeGameplayStarts()
    {
        foreach (string sceneName in new[] { "Mouse", "Tutorial" })
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            Assert.IsNotNull(load);
            yield return load;

            Type bootType = RuntimeType("MouseBootSequenceUI");
            var boot = UnityEngine.Object.FindObjectOfType(bootType) as MonoBehaviour;
            Assert.IsNotNull(boot);
            boot.StopAllCoroutines();
            boot.enabled = false;

            var mask = Field(bootType, "overlayRoot").GetValue(boot) as RectTransform;
            Assert.IsNotNull(mask);
            var hud = GameObject.Find("HUDLayer").transform;
            var readouts = hud.Find("HUD_Readouts");
            Assert.IsNotNull(readouts);
            Assert.AreSame(hud, mask.parent);
            Assert.Greater(mask.GetSiblingIndex(), readouts.GetSiblingIndex());

            if (sceneName == "Tutorial")
            {
                var guide = hud.parent.Find("TutorialGuide");
                Assert.IsNotNull(guide);
                Assert.Less(guide.GetSiblingIndex(), hud.GetSiblingIndex());
            }

            // Test the actual runtime mask and HUD rather than wall-clock/focus timing.
            Canvas.ForceUpdateCanvases();
            Invoke(boot, "SyncOverlayRect");
            var canvas = hud.GetComponentInParent<Canvas>().transform as RectTransform;
            var maskCorners = new Vector3[4];
            var canvasCorners = new Vector3[4];
            mask.GetWorldCorners(maskCorners);
            canvas.GetWorldCorners(canvasCorners);
            for (int i = 0; i < 4; i++)
                Assert.Less(Vector3.Distance(maskCorners[i], canvasCorners[i]), .1f,
                    "Frameless mask must cover the entire canvas.");

            var setOpening = bootType.GetMethod("SetOpening", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(setOpening);
            setOpening.Invoke(boot, new object[] { .5f });
            var top = Field(bootType, "blackTop").GetValue(boot) as RectTransform;
            var bottom = Field(bootType, "blackBottom").GetValue(boot) as RectTransform;
            Assert.AreEqual(.75f, top.anchorMin.y, .0001f);
            Assert.AreEqual(.25f, bottom.anchorMax.y, .0001f);
            Field(bootType, "hudRevealStarted").SetValue(boot, true);
            yield return null;
            Assert.AreEqual(1f, readouts.GetComponent<CanvasGroup>().alpha, .0001f,
                "HUD must be ready under the mask before READY.");
            Assert.IsFalse((bool)bootType.GetProperty("IsDisplayPowered").GetValue(boot));
            Assert.IsFalse((bool)bootType.GetProperty("IsGameplayStarted").GetValue(boot));
        }
    }

    [UnityTest]
    public IEnumerator TutorialPreludeCreatesRealMaskedProfileWithoutStartingChart()
    {
        var load=SceneManager.LoadSceneAsync("Tutorial",LoadSceneMode.Single);
        Assert.IsNotNull(load);
        yield return load;
        var tutorial=UnityEngine.Object.FindObjectOfType(RuntimeType("MouseTutorialController")) as MonoBehaviour;
        var boot=UnityEngine.Object.FindObjectOfType(RuntimeType("MouseBootSequenceUI"),true) as MonoBehaviour;
        var chart=UnityEngine.Object.FindObjectOfType(RuntimeType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer"),true) as MonoBehaviour;
        Assert.IsNotNull(tutorial);
        Assert.IsNotNull(boot);
        Assert.IsNotNull(chart);
        // Invoke the real prelude explicitly so a headless runner need not
        // synthesize OS mouse focus. Do not seek or start the chart.
        Invoke(tutorial,"BeginPractice");
        boot.StopAllCoroutines();
        boot.enabled=false;
        var routine=(IEnumerator)tutorial.GetType().GetMethod("RunMovementPrelude").Invoke(tutorial,null);
        Assert.IsTrue(routine.MoveNext());
        Canvas.ForceUpdateCanvases();
        var profile=GameObject.Find("PinoMovementProfile");
        Assert.IsNotNull(profile,"The actual prelude must build a visible profile window.");
        Assert.IsTrue(profile.activeInHierarchy);
        var mask=profile.transform.Find("CircularMask");
        Assert.IsNotNull(mask);
        Assert.IsNotNull(mask.GetComponent<UnityEngine.UI.Mask>());
        var portrait=mask.Find("OriginalPinoExpression").GetComponent<UnityEngine.UI.Image>();
        Assert.IsNotNull(portrait.sprite,"Use a real existing Pino portrait.");
        var shade=profile.transform.Find("ProfileShade");
        Assert.IsNotNull(shade);
        Assert.AreSame(Resources.Load<Sprite>("RuruArt/UI/TutorialGuideShade"),shade.GetComponent<UnityEngine.UI.Image>().sprite);
        Assert.Less(shade.localScale.x,0f,"The shared shade must fade toward the center.");
        var speech=Field(tutorial.GetType(),"profileText").GetValue(tutorial);
        Assert.IsFalse((bool)speech.GetType().GetProperty("enableWordWrapping").GetValue(speech));
        var lineType=RuntimeType("StoryLine");
        var show=tutorial.GetType().GetMethod("ShowProfileLine",BindingFlags.Instance|BindingFlags.NonPublic);
        foreach(string source in new[]{
            "저 움직임… 입력 신호랑 내 움직임이 연결된 건가?",
            "잘됐어! 이 신호를 이용하면 이상 데이터를 처리할 수 있겠는데?"})
        {
            object line=Activator.CreateInstance(lineType);
            Field(lineType,"text").SetValue(line,source);
            Field(lineType,"expression").SetValue(line,2);
            show.Invoke(tutorial,new[]{line});
            string wrapped=(string)speech.GetType().GetProperty("text").GetValue(speech);
            Assert.AreEqual(source,wrapped.Replace('\n',' '),"Only whitespace between words may become a newline.");
        }
        Assert.IsFalse(chart.enabled);
        Assert.IsFalse((bool)chart.GetType().GetProperty("IsChartPlaying").GetValue(chart));
        Assert.IsFalse((bool)boot.GetType().GetProperty("IsGameplayStarted").GetValue(boot));
        // Teardown through the actual scene transition; no tutorial completion.
        if(routine is IDisposable disposable)disposable.Dispose();
        yield return SceneManager.LoadSceneAsync("TitleScene",LoadSceneMode.Single);
    }

    [UnityTest]
    public IEnumerator DeactivatingPlayAreaWithForegroundBulletDoesNotReparentDuringOnDisable()
    {
        AsyncOperation load=SceneManager.LoadSceneAsync("Mouse",LoadSceneMode.Single);
        Assert.IsNotNull(load);
        yield return load;
        var boot=UnityEngine.Object.FindObjectOfType(RuntimeType("MouseBootSequenceUI")) as MonoBehaviour;
        Assert.IsNotNull(boot);
        boot.StopAllCoroutines();
        boot.enabled=false;
        var director=UnityEngine.Object.FindObjectOfType(RuntimeType("MouseModeBulletDirector")) as MonoBehaviour;
        Assert.IsNotNull(director);
        Type type=director.GetType();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        Invoke(director,"ClearShots");
        var active=type.GetMethod("AcquireAdvancedBulletVisual",flags).Invoke(director,null) as RectTransform;
        Assert.IsNotNull(active);
        type.GetMethod("SetProjectileVisualLayer",flags).Invoke(director,new object[]{active,new Vector2(0,-9999)});
        Assert.AreEqual("DodgeProjectileForeground",active.parent.name);
        var shots=(IList)Field(type,"advancedShots").GetValue(director);
        Type shotType=type.GetNestedType("AdvancedShot",BindingFlags.NonPublic);
        Assert.IsNotNull(shotType);
        object shot=Activator.CreateInstance(shotType,true);
        Field(shotType,"body").SetValue(shot,active);
        Field(shotType,"image").SetValue(shot,active.GetComponent<UnityEngine.UI.Image>());
        shots.Add(shot);
        var pooled=type.GetMethod("AcquireAdvancedBulletVisual",flags).Invoke(director,null) as RectTransform;
        Assert.IsNotNull(pooled);
        type.GetMethod("SetProjectileVisualLayer",flags).Invoke(director,new object[]{pooled,new Vector2(0,-9999)});
        object retired=Activator.CreateInstance(shotType,true);
        Field(shotType,"body").SetValue(retired,pooled);
        type.GetMethod("RecycleAdvancedBulletVisual",flags).Invoke(director,new[]{retired});
        Assert.IsFalse(pooled.gameObject.activeSelf);
        Assert.AreEqual("DodgeProjectileForeground",pooled.parent.name,"Normal recycle must not move the visual.");
        var board=director.transform.parent.gameObject;
        board.SetActive(false);
        Assert.AreEqual(0,shots.Count);
        Assert.AreEqual(0,Count(Field(type,"advancedBulletVisualPool").GetValue(director)));
        yield return null;
        Assert.IsTrue(active==null && pooled==null,"Both live and pooled visuals must be discarded at teardown.");
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator EverySelectedSongCreatesPlayableBulletScheduleInRealMouseScene()
    {
#if UNITY_EDITOR
        Time.timeScale = 1f;
        for (int index = 0; index < ChartNames.Length; index++)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(
                "Mouse", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            yield return load;
            Assert.AreEqual("Mouse", SceneManager.GetActiveScene().name);

            Type cursorType = RuntimeType("PinoMouseCursorUI");
            MonoBehaviour cursor = UnityEngine.Object.FindObjectOfType(cursorType) as MonoBehaviour;
            Assert.IsNotNull(cursor);
            var pausePanel = Field(cursorType, "pausePanel").GetValue(cursor) as GameObject;
            Assert.IsNotNull(pausePanel);
            Assert.IsFalse(pausePanel.activeSelf, "Pause panel must be closed on startup.");
            var menu = pausePanel.transform.Find("PauseSideMenu");
            Assert.IsNotNull(menu, "The actual mouse scene must have a pause menu, not only a scrim.");
            foreach (string action in new[] { "ResumeFromPause", "RestartFromPause", "SongSelectFromPause" })
            {
                var button = menu.Find(action);
                Assert.IsNotNull(button, action);
                Assert.IsNotNull(button.GetComponent<UnityEngine.UI.Button>(), action);
            }

            Type bootType = RuntimeType("MouseBootSequenceUI");
            MonoBehaviour boot = UnityEngine.Object.FindObjectOfType(bootType)
                as MonoBehaviour;
            Assert.IsNotNull(boot);
            // The boot animation owns its own delayed activation. This test
            // manually starts its song so the test is deterministic.
            boot.StopAllCoroutines();
            boot.enabled = false;

            Type playerType = RuntimeType(
                "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
            MonoBehaviour player = UnityEngine.Object.FindObjectOfType(
                playerType) as MonoBehaviour;
            Assert.IsNotNull(player);
            player.enabled = false;

            string path = "Assets/MouseMode/ChartSystem/Charts/" +
                ChartNames[index] + ".asset";
            UnityEngine.Object chart = AssetDatabase.LoadMainAssetAtPath(path);
            Assert.IsNotNull(chart, "Missing playable song asset: " + path);
            Field(playerType, "chartAsset").SetValue(player, chart);
            Invoke(player, "StartChart");

            Assert.IsTrue((bool)playerType.GetProperty(
                "IsChartPlaying").GetValue(player),
                "Chart did not start for " + ChartNames[index]);

            Type directorType = RuntimeType("MouseModeBulletDirector");
            MonoBehaviour director = UnityEngine.Object.FindObjectOfType(
                directorType) as MonoBehaviour;
            Assert.IsNotNull(director, "Missing BulletDirector in Mouse scene");
            Invoke(director, "FindReferences");
            Invoke(director, "BuildScheduleIfNeeded");

            object scheduled = Field(directorType, "scheduledChart")
                .GetValue(director);
            Assert.AreSame(chart, scheduled,
                "BulletDirector did not follow the selected song.");

            int shotCount =
                Count(Field(directorType, "shots").GetValue(director)) +
                Count(Field(directorType, "advancedShots").GetValue(director)) +
                Count(Field(directorType, "rainCues").GetValue(director)) +
                Count(Field(directorType, "specialAttacks").GetValue(director));
            Assert.Greater(shotCount, 0,
                ChartNames[index] + " created no live barrage schedule.");

            object data = chart.GetType().GetField("data").GetValue(chart);
            ICollection attacks = data.GetType().GetField("attacks")
                .GetValue(data) as ICollection;
            Assert.IsNotNull(attacks);
            Assert.AreEqual(AttackCounts[index], attacks.Count,
                "Unexpected attack cadence for " + ChartNames[index]);

            // No gameplay graphics may appear during READY/3/2/1.
            Transform noteLayer = GameObject.Find("NoteLayer")?.transform;
            Assert.IsNotNull(noteLayer);
            Invoke(player, "StopChart");
            yield return null;
        }
#else
        Assert.Ignore("Scene asset load requires Unity Editor PlayMode.");
        yield break;
#endif
    }
    /// <summary>
    /// Exercise the real runtime input path, not just isolated timing formulas:
    /// a late left/right click must create a GREAT and a readable LATE label;
    /// a wrong mouse button must MISS the authored note, not award a hit;
    /// an empty click may notify the HUD but must not count as a chart note.
    /// The real Mouse scene, authored chart, UI objects and judgement callbacks
    /// are used. Inputs are injected at exact song-local timestamps so CI does
    /// not depend on physical mouse devices or real-time audio playback.
    /// </summary>
    [UnityTest]
    public IEnumerator SyntheticMouseInputProducesRealVerdictsAndOnScreenTimingFeedback()
    {
#if UNITY_EDITOR
        Time.timeScale = 1f;
        AsyncOperation load = SceneManager.LoadSceneAsync("Mouse", LoadSceneMode.Single);
        Assert.IsNotNull(load);
        yield return load;

        Type bootType = RuntimeType("MouseBootSequenceUI");
        MonoBehaviour boot = UnityEngine.Object.FindObjectOfType(bootType)
            as MonoBehaviour;
        Assert.IsNotNull(boot);
        boot.StopAllCoroutines();
        boot.enabled = false;

        Type playerType = RuntimeType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        MonoBehaviour player = UnityEngine.Object.FindObjectOfType(playerType)
            as MonoBehaviour;
        Assert.IsNotNull(player);
        player.enabled = false;

        UnityEngine.Object chart = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/BOOTBEAT_MOUSE_LV6.asset");
        Assert.IsNotNull(chart);
        Field(playerType, "chartAsset").SetValue(player, chart);
        Invoke(player, "StartChart");

        IList activeNotes = Field(playerType, "notes").GetValue(player)
            as IList;
        Assert.IsNotNull(activeNotes);
        object first = null;
        object second = null;
        Type noteType = null;
        foreach (object entry in activeNotes)
        {
            object data = Field(entry.GetType(), "data").GetValue(entry);
            object kind = Field(data.GetType(), "kind").GetValue(data);
            if (kind.ToString() != "Left" && kind.ToString() != "Right")
                continue;
            if (first == null) first = entry;
            else { second = entry; break; }
        }
        Assert.IsNotNull(first, "A playable song needs click notes.");
        Assert.IsNotNull(second, "A playable song needs two click notes.");
        noteType = first.GetType();

        MethodInfo createVisual = playerType.GetMethod("CreateVisual",
            BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo handleInput = playerType.GetMethod("HandleRhythmInput",
            BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo offsetMethod = playerType.GetMethod(
            "EffectiveJudgeOffsetSeconds",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(createVisual);
        Assert.IsNotNull(handleInput);
        Assert.IsNotNull(offsetMethod);
        double savedOffset = (double)offsetMethod.Invoke(player, null);

        List<string> actualNoteVerdicts = new List<string>();
        List<string> hudVerdicts = new List<string>();
        Action<string> noteListener = actualNoteVerdicts.Add;
        Action<string, int, int> hudListener =
            (result, combo, score) => hudVerdicts.Add(result);
        EventInfo chartEvent = playerType.GetEvent("ChartNoteJudged");
        EventInfo hudEvent = playerType.GetEvent("Judged");
        Assert.IsNotNull(chartEvent);
        Assert.IsNotNull(hudEvent);
        chartEvent.AddEventHandler(player, noteListener);
        hudEvent.AddEventHandler(player, hudListener);

        // Generate the same runtime graphic used by the live Update loop.
        createVisual.Invoke(player, new[] { first });
        RectTransform firstRoot = Field(noteType, "root")
            .GetValue(first) as RectTransform;
        Assert.IsNotNull(firstRoot);
        Canvas firstCanvas = firstRoot.GetComponentInParent<Canvas>();
        Camera firstCamera = firstCanvas != null &&
            firstCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (firstCanvas.worldCamera != null
                    ? firstCanvas.worldCamera : Camera.main)
                : null;
        Vector2 firstScreen = RectTransformUtility.WorldToScreenPoint(
            firstCamera, firstRoot.position);
        object firstData = Field(noteType, "data").GetValue(first);
        object correctButton = Field(firstData.GetType(), "kind")
            .GetValue(firstData);
        double firstHitTime = (double)Field(noteType, "hitTime")
            .GetValue(first);
        MethodInfo updateOrder = playerType.GetMethod("UpdateInputOrderLabel",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(updateOrder);
        updateOrder.Invoke(player, new object[] { first, 1, firstHitTime - 0.30d });
        UnityEngine.UI.Text orderTag = Field(noteType, "orderLabel")
            .GetValue(first) as UnityEngine.UI.Text;
        Assert.IsNotNull(orderTag, "Live click notes need an order label.");
        Assert.IsTrue(orderTag.enabled, "The next note should show order 1.");
        Assert.AreEqual("1", orderTag.text);
        Assert.IsFalse(orderTag.raycastTarget,
            "Order labels must never intercept mouse input.");
        updateOrder.Invoke(player, new object[] { first, 4, firstHitTime - 0.30d });
        Assert.IsFalse(orderTag.enabled,
            "Only the next three input steps should be labelled.");
        handleInput.Invoke(player, new object[] {
            correctButton, firstHitTime + 0.070d - savedOffset,
            0f, firstScreen
        });
        Assert.AreEqual(1, (int)playerType.GetProperty("GreatCount")
            .GetValue(player), "70ms late must score GREAT.");
        Assert.AreEqual(0, (int)playerType.GetProperty("PerfectCount")
            .GetValue(player));
        CollectionAssert.AreEqual(new[] { "GREAT" }, actualNoteVerdicts);

        Transform noteLayer = Field(playerType, "noteLayer")
            .GetValue(player) as Transform;
        Assert.IsNotNull(noteLayer);
        UnityEngine.UI.Text[] labels =
            noteLayer.GetComponentsInChildren<UnityEngine.UI.Text>(true);
        Assert.IsTrue(Array.Exists(labels, item =>
            item.name == "Judge_GREAT" && item.text == "GREAT"),
            "The real GREAT verdict must be visibly created.");
        Assert.IsTrue(Array.Exists(labels, item =>
            item.name == "InputTimingError" && item.text == "LATE 70ms"),
            "The rendered judgement must include the signed ms error.");

        createVisual.Invoke(player, new[] { second });
        RectTransform secondRoot = Field(noteType, "root")
            .GetValue(second) as RectTransform;
        Assert.IsNotNull(secondRoot);
        Canvas secondCanvas = secondRoot.GetComponentInParent<Canvas>();
        Camera secondCamera = secondCanvas != null &&
            secondCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? (secondCanvas.worldCamera != null
                    ? secondCanvas.worldCamera : Camera.main)
                : null;
        Vector2 secondScreen = RectTransformUtility.WorldToScreenPoint(
            secondCamera, secondRoot.position);
        object secondData = Field(noteType, "data").GetValue(second);
        object secondKind = Field(secondData.GetType(), "kind")
            .GetValue(secondData);
        object wrongButton = Enum.Parse(secondKind.GetType(),
            secondKind.ToString() == "Left" ? "Right" : "Left");
        double secondHitTime = (double)Field(noteType, "hitTime")
            .GetValue(second);
        handleInput.Invoke(player, new object[] {
            wrongButton, secondHitTime - savedOffset,
            0f, secondScreen
        });
        Assert.AreEqual(1, (int)playerType.GetProperty("MissCount")
            .GetValue(player), "Wrong button must consume the real note as MISS.");
        CollectionAssert.AreEqual(new[] { "GREAT", "MISS" },
            actualNoteVerdicts);

        // Deliberately enable empty-click penalties for this check.
        Field(playerType, "penalizeEmptyClicks").SetValue(player, true);
        handleInput.Invoke(player, new object[] {
            correctButton, Math.Max(firstHitTime, secondHitTime) +
                100d - savedOffset, 0f, firstScreen
        });
        CollectionAssert.AreEqual(new[] { "GREAT", "MISS" },
            actualNoteVerdicts,
            "A blank click must not emit ChartNoteJudged.");
        CollectionAssert.AreEqual(new[] { "GREAT", "MISS", "MISS" },
            hudVerdicts,
            "The normal HUD still receives blank-click feedback.");

        chartEvent.RemoveEventHandler(player, noteListener);
        hudEvent.RemoveEventHandler(player, hudListener);
        Invoke(player, "StopChart");
        yield return null;
#else
        Assert.Ignore("Scene asset load requires Unity Editor PlayMode.");
        yield break;
#endif
    }

    [UnityTest]
    public IEnumerator EveryAuthoredNoteAcceptsItsActualTimedInputInAllSixSongs()
    {
#if UNITY_EDITOR
        Time.timeScale = 1f;
        foreach (string chartName in ChartNames)
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Mouse", LoadSceneMode.Single);
            Assert.IsNotNull(load);
            yield return load;
            var boot = UnityEngine.Object.FindObjectOfType(
                RuntimeType("MouseBootSequenceUI")) as MonoBehaviour;
            Assert.IsNotNull(boot);
            boot.StopAllCoroutines();
            boot.enabled = false;
            Type playerType = RuntimeType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
            var player = UnityEngine.Object.FindObjectOfType(playerType) as MonoBehaviour;
            Assert.IsNotNull(player);
            player.enabled = false;
            var chart = AssetDatabase.LoadMainAssetAtPath(
                "Assets/MouseMode/ChartSystem/Charts/" + chartName + ".asset");
            Assert.IsNotNull(chart);
            Field(playerType, "chartAsset").SetValue(player, chart);
            Invoke(player, "StartChart");
            IList notes = Field(playerType, "notes").GetValue(player) as IList;
            Assert.IsNotNull(notes);
            Assert.Greater(notes.Count, 0);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            MethodInfo create = playerType.GetMethod("CreateVisual", flags);
            MethodInfo input = playerType.GetMethod("HandleRhythmInput", flags);
            MethodInfo moveWheel = playerType.GetMethod("UpdateWheelMovement", flags);
            MethodInfo offset = playerType.GetMethod("EffectiveJudgeOffsetSeconds", flags);
            Assert.IsNotNull(create);
            Assert.IsNotNull(input);
            Assert.IsNotNull(moveWheel);
            Assert.IsNotNull(offset);
            double correction = (double)offset.Invoke(player, null);
            int expected = 0;
            foreach (object note in notes)
            {
                Type type = note.GetType();
                object data = Field(type, "data").GetValue(note);
                object kind = Field(data.GetType(), "kind").GetValue(data);
                double hit = (double)Field(type, "hitTime").GetValue(note);
                double end = (double)Field(type, "endTime").GetValue(note);
                create.Invoke(player, new[] { note });
                var root = Field(type, "root").GetValue(note) as RectTransform;
                Assert.IsNotNull(root, chartName);
                Vector2 Point()
                {
                    var canvas = root.GetComponentInParent<Canvas>();
                    Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                        ? (canvas.worldCamera != null ? canvas.worldCamera : Camera.main) : null;
                    return RectTransformUtility.WorldToScreenPoint(camera, root.position);
                }
                input.Invoke(player, new object[] { kind, hit - correction, 1f, Point() });
                expected++;
                if (kind.ToString() == "Wheel")
                {
                    Assert.IsTrue((bool)Field(type, "started").GetValue(note), chartName);
                    var guides = Field(type, "wheelGuideGroup").GetValue(note) as CanvasGroup;
                    Assert.IsNotNull(guides, chartName + " missing wheel guide");
                    Assert.AreEqual(1f, guides.alpha, .001f);
                    // Feed scroll ticks throughout the actual sustained span.
                    // Start/end are separate judgements; middle ticks are not.
                    for (double at = hit + .20d; at < end - .16d; at += .12d)
                    {
                        moveWheel.Invoke(player, new object[] { note, (float)((at-hit)/(end-hit)) });
                        input.Invoke(player, new object[] { kind, at - correction, 1f, Point() });
                    }
                    moveWheel.Invoke(player, new object[] { note, 1f });
                    input.Invoke(player, new object[] { kind, end - correction, 1f, Point() });
                    expected++;
                }
                Assert.IsTrue((bool)Field(type, "finished").GetValue(note),
                    chartName + " unresolved note at " + hit.ToString("F3"));
                Assert.AreEqual(expected, (int)playerType.GetProperty("PerfectCount").GetValue(player),
                    chartName + " imperfect synthetic input at " + hit.ToString("F3"));
                // Flush destroyed UI objects in bounded batches, instead of
                // accumulating every note's effect in a single rendered frame.
                if (expected % 24 < 2) yield return null;
            }
            Assert.AreEqual(0, (int)playerType.GetProperty("MissCount").GetValue(player));
            Assert.AreEqual(expected, (int)playerType.GetProperty("PerfectCount").GetValue(player));
            Invoke(player, "StopChart");
            yield return null;
        }
#else
        Assert.Ignore("Scene asset load requires Unity Editor PlayMode.");
        yield break;
#endif
    }

    [UnityTest]
    public IEnumerator SongSelectUsesFiveJacketCarouselAndAuthoredSprites()
    {
#if UNITY_EDITOR
        yield return SceneManager.LoadSceneAsync("SongSelectScene",LoadSceneMode.Single);
        yield return null;
        Canvas.ForceUpdateCanvases();
        var type=RuntimeType("SongSelectMenuUI");
        var menu=UnityEngine.Object.FindObjectOfType(type) as MonoBehaviour;
        Assert.IsNotNull(menu);
        const string root="Assets/Resources/RuruArt/UI/SongSelect/";
        void AssertArt(Component component,string asset)
        {
            Assert.IsNotNull(component,asset);
            var sprite=component.GetType().GetProperty("sprite").GetValue(component) as Sprite;
            Assert.IsNotNull(sprite,asset);
            Assert.AreEqual(root+asset+".png",AssetDatabase.GetAssetPath(sprite));
        }
        Component ImageAt(string path)
        {
            var child=menu.transform.Find(path);
            Assert.IsNotNull(child,path);
            return child.GetComponent("Image");
        }
        AssertArt(ImageAt("Background/AuthoredHeader"),"01_Header");
        AssertArt(ImageAt("SelectedTrackPanel/AuthoredFooter"),"02_Footer");
        AssertArt(ImageAt("TrackListPanel/SongRow_03/CartridgeCover/AuthoredJacketFrame"),"08_Jacket_Selected");
        AssertArt(ImageAt("TrackListPanel/SongRow_02/CartridgeCover/AuthoredJacketFrame"),"09_Jacket_Normal");
        AssertArt(ImageAt("SelectedTrackPanel/AuthoredLevelPlate"),"07_Level");
        var detail=menu.transform.Find("SelectedTrackPanel") as RectTransform;
        Assert.IsNotNull(detail);
        var footer=detail.Find("AuthoredFooter") as RectTransform;
        Assert.That(footer.anchorMax.y,Is.EqualTo(.33f).Within(.001f));
        foreach(string fieldName in new[]{"selectedTitle","selectedLevel","selectedBpm"})
        {
            var label=Field(type,fieldName).GetValue(menu) as Component;
            Assert.IsNotNull(label,fieldName);
            var rect=label.transform as RectTransform;
            Assert.AreSame(detail,rect.parent,fieldName);
            Assert.That(rect.anchorMax.y,Is.LessThan(.15f),fieldName);
            Assert.That(rect.anchorMin.y,Is.GreaterThan(.05f),fieldName);
            var color=(Color)label.GetType().GetProperty("color").GetValue(label);
            Assert.That(color.grayscale,Is.LessThan(.25f),fieldName);
            Assert.That(color.a,Is.EqualTo(1f).Within(.001f),fieldName);
        }
        var closure=detail.Find("FooterLeftClosure") as RectTransform;
        Assert.IsNotNull(closure);
        Assert.AreEqual(0f,closure.anchorMin.x);
        Assert.That(closure.anchorMax.y,Is.GreaterThan(.15f));
        Assert.Less(closure.GetSiblingIndex(),footer.GetSiblingIndex());
        var bestLabel=Field(type,"bestRecord").GetValue(menu) as Component;
        Assert.IsNotNull(bestLabel);
        var bestRect=bestLabel.transform as RectTransform;
        Assert.That(bestRect.anchorMin.y,Is.GreaterThan(.81f));
        Assert.That(bestRect.anchorMax.y,Is.LessThan(.91f));
        Assert.That(bestRect.anchorMin.x,Is.GreaterThan(.64f));
        Assert.That(bestRect.anchorMax.x,Is.LessThan(.97f));
        var bestColor=(Color)bestLabel.GetType().GetProperty("color").GetValue(bestLabel);
        Assert.That(bestColor.grayscale,Is.GreaterThan(.8f));
        var pager=menu.transform.Find("TrackListPanel/BrowsePager") as RectTransform;
        Assert.That(pager.anchorMin.y,Is.GreaterThan(.20f));
        Assert.Greater(bestRect.anchorMin.y,pager.anchorMax.y);
        var story=menu.transform.Find("StoryLibraryButton");
        var storyDot=story.Find("UnreadDot") as RectTransform;
        var storyText=story.Find("ButtonText") as RectTransform;
        Assert.That(storyDot.anchorMax.y,Is.GreaterThan(1f));
        var fixedArrow=menu.transform.Find("TrackListPanel/FixedSelectionArrow") as RectTransform;
        Assert.IsNotNull(fixedArrow);
        AssertArt(fixedArrow.GetComponent("Image"),"10_Selection_Marker");
        Assert.That(Mathf.DeltaAngle(fixedArrow.localEulerAngles.z,-90f),Is.EqualTo(0f).Within(.01f));
        Assert.AreEqual(new Vector2(918f/1920f,1f-264f/1080f),fixedArrow.anchorMin);
        Assert.AreEqual(new Vector2(1002f/1920f,1f-180f/1080f),fixedArrow.anchorMax);
        var rankSlots=(Array)Field(type,"rowRankBadges").GetValue(menu);
        var rankRect=(RectTransform)((Component)rankSlots.GetValue(2)).transform;
        Assert.AreEqual(new Vector2(.70f,.73f),rankRect.anchorMin);
        Assert.AreEqual(new Vector2(.98f,1.01f),rankRect.anchorMax);
        var arrowSize=fixedArrow.sizeDelta;
        var arrowMin=fixedArrow.anchorMin;
        var arrowMax=fixedArrow.anchorMax;
        Assert.That(storyText.anchorMin.x,Is.GreaterThanOrEqualTo(.43f));
        AssertArt(ImageAt("TrackListPanel/BrowseBar/SearchBySongTitle"),"04_Search");
        var searchNode=menu.transform.Find("TrackListPanel/BrowseBar/SearchBySongTitle");
        var viewport=searchNode.Find("TextArea") as RectTransform;
        Assert.IsNotNull(viewport);
        Assert.AreEqual(new Vector2(.26f,.16f),viewport.anchorMin);
        Assert.AreEqual(new Vector2(.88f,.84f),viewport.anchorMax);
        Assert.IsNotNull(viewport.GetComponent("RectMask2D"));
        var typed=viewport.Find("TypedText") as RectTransform;
        var placeholder=viewport.Find("Placeholder") as RectTransform;
        Assert.AreEqual(Vector2.zero,typed.anchorMin);
        Assert.AreEqual(Vector2.one,typed.anchorMax);
        Assert.AreEqual(typed.anchorMin,placeholder.anchorMin);
        Assert.AreEqual(typed.anchorMax,placeholder.anchorMax);
        var input=searchNode.GetComponent("TMP_InputField");
        Assert.IsNotNull(input);
        var inputType=input.GetType();
        Assert.AreSame(viewport,inputType.GetProperty("textViewport").GetValue(input));
        Assert.AreEqual(2,inputType.GetProperty("caretWidth").GetValue(input));
        Assert.IsTrue((bool)inputType.GetProperty("customCaretColor").GetValue(input));
        AssertArt(ImageAt("TrackListPanel/BrowseBar/FilterToggle"),"05_Dropdown");
        AssertArt(ImageAt("TrackListPanel/BrowseBar/SortButton"),"05_Dropdown");
        foreach(string name in new[]{"backButton","storyLibraryButton"})
        {
            var button=Field(type,name).GetValue(menu) as Component;
            Assert.IsNotNull(button);
            var target=button.GetType().GetProperty("targetGraphic").GetValue(button) as Component;
            AssertArt(target,name=="backButton"?"03_Back":"06_Story");
        }
        Assert.IsTrue((bool)type.GetProperty("CarouselActive").GetValue(menu));
        var setLanguage=type.GetMethod("SetLanguage");
        var langType=RuntimeType("SongSelectLanguage");
        var oldLanguage=Field(type,"interfaceLanguage").GetValue(menu);
        var textType=Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
        Assert.IsNotNull(textType);
        try
        {
            for(int language=0;language<3;language++)
            {
                setLanguage.Invoke(menu,new[]{Enum.ToObject(langType,language)});
                Canvas.ForceUpdateCanvases();
                foreach(string path in new[]{
                    "PageHeading","StoryLibraryButton/ButtonText",
                    "TrackListPanel/BrowseBar/SearchBySongTitle/TextArea/Placeholder",
                    "TrackListPanel/BrowseBar/FilterToggle/Caption",
                    "TrackListPanel/BrowseBar/SortButton/Caption",
                    "SelectedTrackPanel/CarouselLaunchHint"})
                {
                    var node=menu.transform.Find(path);
                    Assert.IsNotNull(node,path);
                    var label=node.GetComponent(textType);
                    Assert.IsNotNull(label,path);
                    var rect=(RectTransform)node;
                    textType.GetMethod("ForceMeshUpdate",new[]{typeof(bool),typeof(bool)})
                        .Invoke(label,new object[]{true,true});
                    var bounds=(Bounds)textType.GetProperty("textBounds").GetValue(label);
                    Assert.Greater(bounds.size.x,0f,path);
                    Assert.GreaterOrEqual(bounds.min.x,rect.rect.xMin-2f,path+" left overflow");
                    Assert.LessOrEqual(bounds.max.x,rect.rect.xMax+2f,path+" right overflow");
                    Assert.AreEqual("Bold",textType.GetProperty("fontStyle").GetValue(label).ToString(),path);
                }
            }
        }
        finally {setLanguage.Invoke(menu,new[]{oldLanguage});}
        var typedLabel=typed.GetComponent(textType);
        Assert.IsFalse((bool)textType.GetProperty("enableAutoSizing").GetValue(typedLabel));
        var queryProperty=inputType.GetProperty("text");
        var previousQuery=(string)queryProperty.GetValue(input);
        try
        {
            queryProperty.SetValue(input,"__no_match__");
            Assert.AreEqual(0,type.GetProperty("MatchCount").GetValue(menu));
            Assert.AreEqual("__no_match__",queryProperty.GetValue(input));
        }
        finally{queryProperty.SetValue(input,previousQuery);}
        var slots=(Array)Field(type,"trackButtons").GetValue(menu);
        var change=type.GetMethod("ChangePage");
        var index=type.GetMethod("SongIndexForSlot");
        int count=(int)type.GetProperty("MatchCount").GetValue(menu);
        Assert.GreaterOrEqual(count,5);
        change.Invoke(menu,new object[]{-count});
        Assert.AreEqual(0,index.Invoke(menu,new object[]{2}));
        Assert.IsFalse(((Component)slots.GetValue(0)).gameObject.activeSelf);
        Assert.IsFalse(((Component)slots.GetValue(1)).gameObject.activeSelf);
        change.Invoke(menu,new object[]{2});
        yield return new WaitForSecondsRealtime(.25f);
        for(int i=0;i<5;i++){Assert.IsTrue(((Component)slots.GetValue(i)).gameObject.activeSelf);Assert.AreEqual(i,index.Invoke(menu,new object[]{i}));}
        Assert.AreEqual(arrowSize,fixedArrow.sizeDelta);
        Assert.AreEqual(arrowMin,fixedArrow.anchorMin);
        Assert.AreEqual(arrowMax,fixedArrow.anchorMax);
        Assert.IsFalse(((Component)slots.GetValue(5)).gameObject.activeSelf);
        Canvas.ForceUpdateCanvases();
        var frame=menu.transform.Find("TrackListPanel/SongRow_03/CartridgeCover/AuthoredJacketFrame") as RectTransform;
        Assert.That(Mathf.Abs(frame.rect.width-frame.rect.height),Is.LessThan(.1f));
        var image=frame.GetComponent("Image");
        Assert.IsFalse((bool)image.GetType().GetProperty("raycastTarget").GetValue(image));
        change.Invoke(menu,new object[]{count});
        Assert.AreEqual(count-1,index.Invoke(menu,new object[]{2}));
        Assert.IsFalse(((Component)slots.GetValue(3)).gameObject.activeSelf);
        Assert.IsFalse(((Component)slots.GetValue(4)).gameObject.activeSelf);
        type.GetMethod("SetSearchQuery").Invoke(menu,new object[]{"__no_match__"});
        for(int i=0;i<slots.Length;i++)Assert.IsFalse(((Component)slots.GetValue(i)).gameObject.activeSelf);
        Assert.IsFalse(((Behaviour)fixedArrow.GetComponent("Image")).enabled);
#else
        Assert.Ignore("Editor-only asset path validation.");
        yield break;
#endif
    }

    [UnityTest]
    public IEnumerator SongSelectQARankRecordsRefreshOnRealScene()
    {
#if UNITY_EDITOR
        const string activeKey="Ruru.QA.Active", modeKey="Ruru.QA.SongRankPreview";
        bool previousActive=SessionState.GetBool(activeKey,false);
        int previousMode=SessionState.GetInt(modeKey,0);
        SessionState.SetBool(activeKey,true);
        SessionState.SetInt(modeKey,3);
        try
        {
            yield return SceneManager.LoadSceneAsync("SongSelectScene",LoadSceneMode.Single);
            yield return null;
            var type=RuntimeType("SongSelectMenuUI");
            var menu=UnityEngine.Object.FindObjectOfType(type) as MonoBehaviour;
            Assert.IsNotNull(menu);
            var refresh=type.GetMethod("EditorQARefreshRankRecords");
            Assert.IsNotNull(refresh);
            var badges=(Array)Field(type,"rowRankBadges").GetValue(menu);
            int count=(int)type.GetProperty("MatchCount").GetValue(menu);
            Assert.Greater(count,0);
            Assert.Greater(badges.Length,0);
            string status=(string)refresh.Invoke(menu,null);
            Assert.IsFalse(status.Contains("표시 오류"),status);
            var slotIndex=type.GetMethod("SongIndexForSlot");
            for(int i=0;i<badges.Length;i++)
            {
                var badge=badges.GetValue(i) as Behaviour;
                Assert.IsNotNull(badge);
                int songIndex=(int)slotIndex.Invoke(menu,new object[]{i});
                if(i!=2||songIndex<0||songIndex>=count){Assert.IsFalse(badge.isActiveAndEnabled);continue;}
                Assert.IsTrue(badge.isActiveAndEnabled,status);
                var sprite=badge.GetType().GetProperty("sprite").GetValue(badge) as Sprite;
                Assert.IsNotNull(sprite);
                Assert.AreEqual("Assets/Image2/Rank_AP.png",AssetDatabase.GetAssetPath(sprite));
            }
            var detail=Field(type,"bestRankBadge").GetValue(menu) as Behaviour;
            var record=Field(type,"bestRecord").GetValue(menu) as Component;
            Assert.IsNotNull(detail);
            Assert.IsNotNull(record);
            Assert.IsFalse(detail.isActiveAndEnabled,"Selected rank must appear only on the center jacket");
            Assert.IsTrue(record.gameObject.activeInHierarchy);
            Assert.AreEqual("<size=65%>BEST</size>  <color=#F3D18C>1,000,000</color>",record.GetType().GetProperty("text").GetValue(record));
            var format=type.GetMethod("FormatCarouselBestRecord");
            Assert.AreEqual("<size=65%>BEST</size>  803,672",format.Invoke(null,new object[]{803672}));
            Assert.AreEqual("",format.Invoke(null,new object[]{0}));
            Assert.AreEqual(68f,record.GetType().GetProperty("fontSizeMax").GetValue(record));
            SessionState.SetInt(modeKey,2);
            refresh.Invoke(menu,null);
            foreach(Behaviour badge in badges) Assert.IsFalse(badge.isActiveAndEnabled);
            Assert.IsFalse(detail.isActiveAndEnabled);
            Assert.IsFalse(record.gameObject.activeSelf);
        }
        finally
        {
            SessionState.SetInt(modeKey,previousMode);
            SessionState.SetBool(activeKey,previousActive);
        }
#else
        Assert.Ignore("Editor-only QA preview.");
        yield break;
#endif
    }

}

