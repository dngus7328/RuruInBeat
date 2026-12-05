using System;
using System.Reflection;
using NUnit.Framework;

public sealed class MouseApproachRingTimingEditModeTests
{
    private static float Scale(double hitTime, double now,
        float lead, float startScale)
    {
        Type type = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(type);
        MethodInfo method = type.GetMethod("ApproachScaleAt",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method);
        return (float)method.Invoke(null,
            new object[] { hitTime, now, lead, startScale });
    }

    [Test]
    public void SmallerVisualNotesPreserveExistingSpatialReference()
    {
        Type type=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(type);
        var visual=type.GetMethod("NoteSizeFromInspector");
        var spatial=type.GetMethod("SpatialNoteSize");
        Assert.IsNotNull(visual);
        Assert.IsNotNull(spatial);
        Assert.AreEqual(105.8f,(float)visual.Invoke(null,new object[]{92f,1.15f}),.001f);
        Assert.AreEqual(133.4f,(float)spatial.Invoke(null,new object[]{92f,1.15f,1.45f}),.001f);
        Assert.AreEqual(105.8f,(float)spatial.Invoke(null,new object[]{92f,1.15f,0f}),.001f);
    }

    [Test]
    public void PauseRowsUseOneIdleColorAndOnlyInteractionHighlights()
    {
        Type theme=Type.GetType("RuruPauseMenuVisual, Assembly-CSharp");
        Assert.IsNotNull(theme);
        var method=theme.GetMethod("PauseLabelColor");
        Assert.IsNotNull(method);
        var idle=(UnityEngine.Color)method.Invoke(null,new object[]{false,false,true});
        var hover=(UnityEngine.Color)method.Invoke(null,new object[]{true,false,true});
        var press=(UnityEngine.Color)method.Invoke(null,new object[]{true,true,true});
        var disabled=(UnityEngine.Color)method.Invoke(null,new object[]{false,false,false});
        Assert.AreEqual((UnityEngine.Color)new UnityEngine.Color32(252,234,226,255),idle);
        Assert.AreNotEqual(idle,hover);
        Assert.AreNotEqual(hover,press);
        Assert.AreEqual(.45f,disabled.a,.0001f);
    }

    [Test]
    public void FasterDefaultRetainsSlowAndFastSettingsAndExactHitTime()
    {
        var type=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        var method=type.GetMethod("ApproachTravelForSpeed");
        Assert.AreEqual(1.75f,(float)method.Invoke(null,new object[]{1.75f,5f}),.0001f);
        Assert.AreEqual(2.8f,(float)method.Invoke(null,new object[]{1.75f,1f}),.0001f);
        Assert.AreEqual(.7f,(float)method.Invoke(null,new object[]{1.75f,10f}),.0001f);
        Assert.AreEqual(1f,Scale(10d,10d,1.75f,3.3f),.0001f);
    }

    [Test]
    public void GuideStartsAtConfiguredSize()
    {
        Assert.AreEqual(1.8f, Scale(10d, 8.25d, 1.75f, 1.8f), .0001f);
    }

    [Test]
    public void GuideShrinksContinuouslyTowardHitTime()
    {
        Assert.AreEqual(1.4f, Scale(10d, 9.125d, 1.75f, 1.8f), .0001f);
    }

    [Test]
    public void GuideExactlyMatchesNoteAtJudgementTime()
    {
        Assert.AreEqual(1f, Scale(10d, 10d, 1.75f, 1.8f), .0001f);
    }

    [Test]
    public void GuideDoesNotShrinkPastJudgementSize()
    {
        Assert.AreEqual(1f, Scale(10d, 11d, 1.75f, 1.8f), .0001f);
    }

    [Test]
    public void PreSpawnGuideDoesNotExceedInitialSize()
    {
        Assert.AreEqual(1.8f, Scale(10d, 5d, 1.75f, 1.8f), .0001f);
    }
    [NUnit.Framework.Test]
    public void DistantApproachesYieldToImmediateInputAndWheelTail()
    {
        var type = System.Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        NUnit.Framework.Assert.IsNotNull(type);
        var cue = type.GetMethod("ApproachVisibilityForOrder");
        var tail = type.GetMethod("WheelTailGuideScale");
        NUnit.Framework.Assert.IsNotNull(cue);
        NUnit.Framework.Assert.IsNotNull(tail);
        float next = (float)cue.Invoke(null, new object[] {1, .5f, true, false});
        float far = (float)cue.Invoke(null, new object[] {6, .5f, false, false});
        float duringWheel = (float)cue.Invoke(null, new object[] {1, .5f, true, true});
        NUnit.Framework.Assert.Greater(next, far * 10f);
        NUnit.Framework.Assert.Less(duringWheel, next);
        NUnit.Framework.Assert.AreEqual(1f, (float)tail.Invoke(null, new object[] {0f}), .001f);
        NUnit.Framework.Assert.AreEqual(1.65f, (float)tail.Invoke(null, new object[] {.55f}), .001f);
    }

    [Test]
    public void DensePreviewsDistinguishTheNextTwoInputsWithoutHidingDistantOnes()
    {
        var type=System.Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(type);
        var priority=type.GetMethod("RhythmBodyPriority");
        var preview=type.GetMethod("RhythmPreviewVisibility");
        float Body(int order,float time,bool current=false)=>(float)priority.Invoke(null,
            new object[]{order,time,current,false});
        Assert.Greater(Body(1,.2f,true),Body(2,.2f));
        Assert.Greater(Body(2,.2f),Body(3,.2f));
        Assert.Greater(Body(3,.2f),Body(5,1.2f));
        Assert.Greater((float)preview.Invoke(null,new object[]{8,1.7f}),0f);
    }

    [Test]
    public void GameplayBackgroundUsesBuildIncludedReadabilityShader()
    {
        var shader = UnityEngine.Resources.Load<UnityEngine.Shader>("RuruPlayfieldReadability");
        Assert.IsNotNull(shader);
        var material = new UnityEngine.Material(shader);
        try
        {
            Assert.IsTrue(material.HasProperty("_Saturation"));
            Assert.IsTrue(material.HasProperty("_Detail"));
            Assert.IsTrue(material.HasProperty("_Floor"));
            Assert.AreEqual(.45f, material.GetFloat("_Saturation"), .0001f);
            Assert.AreEqual(.65f, material.GetFloat("_Detail"), .0001f);
            Assert.AreEqual(.018f, material.GetFloat("_Floor"), .0001f);
        }
        finally { UnityEngine.Object.DestroyImmediate(material); }
    }

    [Test]
    public void WheelOpacityPreservesHiddenAndFullEndpoints()
    {
        var type = Type.GetType("LuluInBeat.MouseMode.ChartSystem.RuruWheelRibbonGraphic, Assembly-CSharp");
        Assert.IsNotNull(type);
        var method = type.GetMethod("ReadablePathOpacity");
        Assert.IsNotNull(method);
        Assert.AreEqual(0f, (float)method.Invoke(null, new object[]{0f}), .0001f);
        Assert.AreEqual(.8775f, (float)method.Invoke(null, new object[]{.65f}), .0001f);
        Assert.AreEqual(1f, (float)method.Invoke(null, new object[]{1f}), .0001f);
    }

}
