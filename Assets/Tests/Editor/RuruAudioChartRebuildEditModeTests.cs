#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;

public sealed class RuruAudioChartRebuildEditModeTests
{
    [Test]
    public void SyntheticPcmAndSweptPaths()
    {
        var type=Type.GetType("RuruAudioChartRebuild, Assembly-CSharp-Editor");
        Assert.IsNotNull(type);
        var method=type.GetMethod("RunSyntheticChecks",BindingFlags.Public|BindingFlags.Static);
        Assert.IsNotNull(method);
        try { method.Invoke(null,null); }
        catch(TargetInvocationException e){Assert.Fail(e.InnerException?.ToString()??e.ToString());}
    }
}
#endif
