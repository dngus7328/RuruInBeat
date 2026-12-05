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
}
