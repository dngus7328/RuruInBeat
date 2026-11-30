using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;

public sealed class MouseAttackPhraseEditModeTests
{
    private static MethodInfo Method(string name)
    {
        Type type=Type.GetType("MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(type);
        return type.GetMethod(name,BindingFlags.Public|BindingFlags.Static);
    }

    [TestCase("mix_echo")]
    [TestCase("fh_cross")]
    [TestCase("boot_pulse")]
    [TestCase("pop_twinfan")]
    public void AuthoredResponsePreservesBaseAndAddsASecondGesture(string id)
    {
        var gen=Method("Generate");
        var original=(IList)gen.Invoke(null,new object[]{id});
        var extended=(IList)gen.Invoke(null,new object[]{id+"|encore=1|encoreat=8"});
        Assert.Greater(extended.Count,original.Count);
        for(int i=0;i<original.Count;i++)Assert.AreEqual(original[i],extended[i]);
        var lead=Method("FirstRiskCrossingBeat");
        float first=(float)lead.Invoke(null,new object[]{id});
        float extendedFirst=(float)lead.Invoke(null,new object[]{id+"|encore=1|encoreat=8"});
        Assert.AreEqual(first,extendedFirst,.051f);
    }

    [TestCase("pop_twinfan",12)]
    [TestCase("pop_echo",12)]
    [TestCase("pop_pendulum",18)]
    [TestCase("pop_aim",10)]
    [TestCase("pop_pulse",10)]
    public void WidePopFansPreserveAllBasePellets(string id,int extra)
    {
        var gen=Method("Generate");
        var a=(IList)gen.Invoke(null,new object[]{id});
        var b=(IList)gen.Invoke(null,new object[]{id+"|fanwide=1"});
        Assert.AreEqual(a.Count+extra,b.Count);
        for(int i=0;i<a.Count;i++)Assert.AreEqual(a[i],b[i]);
    }

    [TestCase("boot_gate")]
    [TestCase("mix_gate")]
    [TestCase("fh_gate")]
    [TestCase("pop_gate")]
    public void GatePatternsDoNotReceiveUnplannedResponses(string id)
    {
        var gen=Method("Generate");
        var a=(IList)gen.Invoke(null,new object[]{id});
        var b=(IList)gen.Invoke(null,new object[]{id+"|encore=2"});
        Assert.AreEqual(a.Count,b.Count);
        for(int i=0;i<a.Count;i++)Assert.AreEqual(a[i],b[i]);
    }
}
