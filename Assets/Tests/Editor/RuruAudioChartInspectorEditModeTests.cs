#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;

public sealed class RuruAudioChartInspectorEditModeTests
{
    [Test]
    public void SyntheticPcmSpectrumAndWheelTiming()
    {
        var type=Type.GetType("RuruAudioChartInspector, Assembly-CSharp-Editor");
        Assert.IsNotNull(type);
        var method=type.GetMethod("RunSyntheticChecks",BindingFlags.Public|BindingFlags.Static);
        Assert.IsNotNull(method);
        try { method.Invoke(null,null); }
        catch(TargetInvocationException ex){Assert.Fail(ex.InnerException?.ToString()??ex.ToString());}
    }
}
#endif
