#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;

public sealed class RuruAudioChartInspectorEditModeTests
{
    [Test]
    public void ExportAllActualSongAudioSyncEvidence()
    {
        // CI exports the same report as the Unity editor; it never changes production charts.
        if(!UnityEngine.Application.isBatchMode) Assert.Ignore("Run the inspector's all-song export in interactive mode.");
        var type=Type.GetType("RuruAudioChartInspector, Assembly-CSharp-Editor");
        Assert.IsNotNull(type);
        var method=type.GetMethod("RunBatchAuditAndVerifyAuthoredTiming",BindingFlags.Public|BindingFlags.Static);
        Assert.IsNotNull(method);
        try { method.Invoke(null,null); }
        catch(TargetInvocationException ex){Assert.Fail(ex.InnerException?.ToString()??ex.ToString());}
    }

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
