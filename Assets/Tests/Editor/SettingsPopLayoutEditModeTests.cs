using System;
using NUnit.Framework;
using UnityEngine;

public class SettingsPopLayoutEditModeTests
{
    private static Type LayoutType()
    {
        var type=Type.GetType("RuruSettingsPopLayout, Assembly-CSharp");
        Assert.NotNull(type);
        return type;
    }
    [TestCase(1920f,1080f,1f)]
    [TestCase(1280f,720f,2f/3f)]
    [TestCase(2560f,1440f,4f/3f)]
    [TestCase(2560f,1080f,1f)]
    public void ReferenceStageKeepsAspect(float w,float h,float expected)
    {
        Assert.That((float)LayoutType().GetMethod("FitScale").Invoke(null,new object[]{w,h}),Is.EqualTo(expected).Within(.0001f));
    }

    [Test]
    public void SuppliedSettingsPartsAreImportedAsSprites()
    {
        string[] names={"01_Base","02_LeftPanel","03_TopPanel","04_MainPanel","05_BottomPanel","06_Halftone",
            "07_Header","08_BackButton","09_BackArrow","10_Tab_Normal","10_Tab_Hover","10_Tab_Pressed",
            "10_Tab_Selected","10_Tab_Disabled","11_SelectBurst","12_SliderTrack","13_SliderFill",
            "14_SliderKnob","15_ValuePlate","16_RowDivider","17_PreviewFrame","18_PreviewBackground",
            "19_PreviewHeader","20_Footer"};
        foreach(string name in names)
            Assert.IsNotNull(LayoutType().GetMethod("Asset").Invoke(null,new object[]{name}),name);
    }

    [Test]
    public void FeedbackAcceptsNonReadableSettingsSprite()
    {
        var go=new GameObject("Button",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
        try
        {
            var image=go.GetComponent<UnityEngine.UI.Image>();
            image.sprite=Resources.Load<Sprite>("RuruArt/UI/Setting/10_Tab_Normal");
            Assert.NotNull(image.sprite);
            Assert.IsFalse(image.sprite.texture.isReadable);
            image.raycastPadding=new Vector4(81,48,81,48);
            var button=go.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic=image;
            var feedback=Type.GetType("RuruSettingsButtonFeedback, Assembly-CSharp");
            Assert.NotNull(feedback);
            Assert.DoesNotThrow(()=>feedback.GetMethod("Attach").Invoke(null,new object[]{button}));
            Assert.AreEqual(Vector4.zero,image.raycastPadding);
            Assert.AreEqual(0f,image.alphaHitTestMinimumThreshold);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [TestCase("RuruArt/UI/Story/Library/L04_Row_")]
    [TestCase("RuruArt/UI/Setting/10_Tab_")]
    [TestCase("RuruArt/UI/Setting/02_Action_")]
    public void PointerFeedbackDoesNotOverrideSelectedSprite(string path)
    {
        var go=new GameObject("Button",typeof(RectTransform),typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
        try
        {
            var image=go.GetComponent<UnityEngine.UI.Image>();
            var button=go.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic=image;
            var normal=Resources.Load<Sprite>(path+"Normal");
            var hover=Resources.Load<Sprite>(path+"Hover");
            var pressed=Resources.Load<Sprite>(path+"Pressed");
            var selected=Resources.Load<Sprite>(path+"Selected");
            Assert.NotNull(normal);Assert.NotNull(hover);Assert.NotNull(pressed);Assert.NotNull(selected);
            image.sprite=normal;
            var type=Type.GetType("RuruSettingsButtonFeedback, Assembly-CSharp");
            type.GetMethod("Attach").Invoke(null,new object[]{button});
            var feedback=go.GetComponent(type);
            var enter=(UnityEngine.EventSystems.IPointerEnterHandler)feedback;
            var exit=(UnityEngine.EventSystems.IPointerExitHandler)feedback;
            var down=(UnityEngine.EventSystems.IPointerDownHandler)feedback;
            var up=(UnityEngine.EventSystems.IPointerUpHandler)feedback;
            var pointer=new UnityEngine.EventSystems.PointerEventData(null)
                {button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
            enter.OnPointerEnter(pointer);Assert.AreEqual(hover,image.overrideSprite);
            down.OnPointerDown(pointer);Assert.AreEqual(pressed,image.overrideSprite);
            up.OnPointerUp(pointer);Assert.AreEqual(hover,image.overrideSprite);
            image.sprite=selected;
            type.GetMethod("SetPersistentSelection").Invoke(null,new object[]{button,true});
            Assert.AreEqual(selected,image.overrideSprite);
            down.OnPointerDown(pointer);Assert.AreEqual(selected,image.overrideSprite);
            up.OnPointerUp(pointer);exit.OnPointerExit(pointer);
            Assert.AreEqual(selected,image.overrideSprite);
            Assert.AreEqual(Color.white,image.canvasRenderer.GetColor());
            image.sprite=normal;
            type.GetMethod("SetPersistentSelection").Invoke(null,new object[]{button,false});
            Assert.AreEqual(normal,image.overrideSprite);
            enter.OnPointerEnter(pointer);Assert.AreEqual(hover,image.overrideSprite);
            exit.OnPointerExit(pointer);Assert.AreEqual(normal,image.overrideSprite);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void CommonHoverZoomIsUniformAndPreservesCenter()
    {
        var type=Type.GetType("RuruButtonHoverZoom, Assembly-CSharp");
        Assert.NotNull(type);
        var method=type.GetMethod("ScaleAround");
        var center=new Vector3(37,-12,0);
        var point=center+new Vector3(100,50,0);
        var result=(Vector3)method.Invoke(null,new object[]{point,center,1.04f});
        Assert.That(result.x-center.x,Is.EqualTo(104f).Within(.001f));
        Assert.That(result.y-center.y,Is.EqualTo(52f).Within(.001f));
        Assert.AreEqual(center,(Vector3)method.Invoke(null,new object[]{center,center,1.04f}));
    }

    [Test]
    public void DisabledLegacyIndicatorIgnoresSelection()
    {
        var go=new GameObject("SelectionIndicator",typeof(RectTransform));
        try
        {
            var type=Type.GetType("SettingsCategoryIndicator, Assembly-CSharp");
            Assert.NotNull(type);
            var component=(Behaviour)go.AddComponent(type);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            type.GetField("indicator",flags).SetValue(component,go.GetComponent<RectTransform>());
            type.GetField("categoryTargets",flags).SetValue(component,new[]{go.GetComponent<RectTransform>()});
            component.enabled=false;
            go.SetActive(false);
            Assert.DoesNotThrow(()=>type.GetMethod("SelectCategory").Invoke(component,new object[]{0}));
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [Test]
    public void TopLeftCoordinatesKeepExpectedSize()
    {
        var go=new GameObject("Rect",typeof(RectTransform));
        try
        {
            var rt=go.GetComponent<RectTransform>();
            LayoutType().GetMethod("Place").Invoke(null,new object[]{rt,434f,304f,937f,70f});
            Assert.AreEqual(new Vector2(0,1),rt.anchorMin);
            Assert.AreEqual(new Vector2(0,1),rt.anchorMax);
            Assert.AreEqual(new Vector2(434,-304),rt.anchoredPosition);
            Assert.AreEqual(new Vector2(937,70),rt.sizeDelta);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    [TestCase("PERFECT",0d)]
    [TestCase("PERFECT",-30d)]
    [TestCase("GREAT",92d)]
    [TestCase("GOOD",-118d)]
    [TestCase("MISS",double.NaN)]
    public void PracticeVerdictAndTimingUseGameplayRenderer(string grade,double error)
    {
        var canvas=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas));
        try
        {
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var field=new GameObject("PracticeField",typeof(RectTransform),typeof(UnityEngine.UI.RectMask2D));
            field.transform.SetParent(canvas.transform,false);
            var rt=field.GetComponent<RectTransform>();rt.sizeDelta=new Vector2(467,542);
            var type=Type.GetType("RuruSettingsPlayPreview, Assembly-CSharp");
            Assert.NotNull(type);
            var preview=field.AddComponent(type);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            type.GetField("field",flags).SetValue(preview,rt);
            type.GetMethod("CreateVerdictVisuals",flags).Invoke(preview,null);
            type.GetMethod("ShowVerdict",flags).Invoke(preview,new object[]{0,grade,error});
            Canvas.ForceUpdateCanvases();
            var root=rt.Find("PracticeJudge_0");
            Assert.NotNull(root);Assert.IsTrue(root.gameObject.activeSelf);
            Assert.IsNull(root.GetComponent<TMPro.TMP_Text>());
            var visual=root.Find("RhythmJudgementVisual");
            Assert.NotNull(visual);
            var verdict=visual.GetComponent<TMPro.TMP_Text>();
            var timing=visual.Find("RhythmTimingText").GetComponent<TMPro.TMP_Text>();
            Assert.That(verdict.fontSize,Is.EqualTo(40.3f).Within(.001f));
            Assert.AreEqual(TMPro.FontStyles.Bold,verdict.fontStyle);
            Assert.That(verdict.characterSpacing,Is.EqualTo(.8f).Within(.001f));
            Assert.IsTrue(verdict.enableVertexGradient);
            Assert.That(timing.fontSize,Is.EqualTo(18f));
            Assert.AreEqual(new Vector2(360f,92f),verdict.rectTransform.sizeDelta);
            Assert.AreEqual(grade,verdict.text);
            Assert.AreEqual(TMPro.TextOverflowModes.Overflow,verdict.overflowMode);
            Assert.AreEqual(TMPro.TextOverflowModes.Overflow,timing.overflowMode);
            Assert.AreEqual(grade!="MISS"&&!double.IsNaN(error)&&Math.Abs(error)>=15d,timing.gameObject.activeSelf);
            Assert.AreSame(root,verdict.transform.parent);
            Assert.AreSame(visual,timing.transform.parent);
            type.GetMethod("ApplyVerdictFrame",flags).Invoke(preview,new object[]{0,.02f});
            Assert.Greater(visual.GetComponent<CanvasGroup>().alpha,0f);
            verdict.ForceMeshUpdate();
            Assert.AreEqual(grade.Length,verdict.textInfo.characterCount);
            for(int i=0;i<grade.Length;i++)Assert.IsTrue(verdict.textInfo.characterInfo[i].isVisible,grade+" glyph "+i);
            Assert.Greater(verdict.color.a,0f);
            type.GetMethod("ClearVerdicts",flags).Invoke(preview,null);
            Assert.IsFalse(root.gameObject.activeSelf);
        }
        finally { UnityEngine.Object.DestroyImmediate(canvas); }
    }
}
