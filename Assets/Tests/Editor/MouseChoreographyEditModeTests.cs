using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class MouseChoreographyEditModeTests
{
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void AuthoredGestureUsesVisibleOriginAndDistinctSafeLanes(int shape)
    {
        var type=Type.GetType("MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(type);
        var shots=(IList)type.GetMethod("Generate").Invoke(null,new object[]{
            "mix_arc|choreo=1|shape="+shape+"|source=0.34|waves=5|lanes=9|cadence=2|flight=5"});
        Assert.GreaterOrEqual(shots.Count,15);
        var positions=type.GetMethod("Position");
        foreach(var shot in shots)
        {
            var origin=(Vector2)shot.GetType().GetField("origin").GetValue(shot);
            Assert.AreEqual(.34f,origin.x,.001f);
            Assert.AreEqual(.18f,origin.y,.001f);
            var atRisk=(Vector2)positions.Invoke(null,new object[]{shot,5f,900f,450f});
            Assert.AreEqual(-99f,atRisk.y,.1f);
            Assert.IsFalse((bool)shot.GetType().GetField("aimAtPino").GetValue(shot));
        }
        for(int wave=0;wave<5;wave++)
        {
            int count=0;
            foreach(var shot in shots)
                if(Mathf.Abs((float)shot.GetType().GetField("atBeat").GetValue(shot)-wave*2f)<.001f)count++;
            Assert.That(count,Is.InRange(3,6),"A volley must keep a wide opening.");
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void FlowGestureKeepsVisibleSourceAndAspectRatio(int gesture)
    {
        var type=Type.GetType("MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(type);
        var shots=(IList)type.GetMethod("Generate").Invoke(null,new object[]{
            "mix_arc|choreo=1|gesture="+gesture+"|source=0.34|waves=5|lanes=9|cadence=2|flight=5"});
        Assert.Greater(shots.Count,10);
        var position=type.GetMethod("Position");
        foreach(var shot in shots)
        {
            var origin=(Vector2)shot.GetType().GetField("origin").GetValue(shot);
            Assert.AreEqual(.34f,origin.x,.001f);
            Assert.AreEqual(.18f,origin.y,.001f);
            Assert.IsFalse((bool)shot.GetType().GetField("aimAtPino").GetValue(shot));
            var a=(Vector2)position.Invoke(null,new object[]{shot,3f,900f,450f});
            var b=(Vector2)position.Invoke(null,new object[]{shot,3f,1200f,450f});
            Assert.AreEqual(a.x/900f,b.x/1200f,.0001f);
            Assert.AreEqual(a.y,b.y,.001f);
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void MusicalPhraseHasMultipleReadableEmissionsAtVisibleVirus(int phrase)
    {
        var type=Type.GetType("MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(type);
        var generate=type.GetMethod("Generate");
        string encoded="mix_arc|choreo=1|phrase="+phrase+
            "|waves=6|spokes=13|cadence=2|flight=5|source=0.36|flip=1";
        var shots=(IList)generate.Invoke(null,new object[]{encoded});
        Assert.That(shots.Count,Is.InRange(25,100));
        var releases=new System.Collections.Generic.HashSet<float>();
        float earliest=100f, latest=0f;
        foreach(var shot in shots)
        {
            var fields=shot.GetType();
            var origin=(Vector2)fields.GetField("origin").GetValue(shot);
            float at=(float)fields.GetField("atBeat").GetValue(shot);
            releases.Add(at);
            earliest=Mathf.Min(earliest,at);
            latest=Mathf.Max(latest,at);
            Assert.AreEqual(.36f,origin.x,.001f);
            Assert.AreEqual(.18f,origin.y,.001f);
            Assert.IsFalse((bool)fields.GetField("aimAtPino").GetValue(shot));
            Assert.AreEqual(Mathf.Round(at*4f),at*4f,.001f);
        }
        Assert.AreEqual(0f,earliest,.001f);
        Assert.GreaterOrEqual(latest,10f);
        Assert.GreaterOrEqual(releases.Count,6);
    }
}
