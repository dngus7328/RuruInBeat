using NUnit.Framework;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;

public sealed class FramelessHudSceneEditModeTests
{
    [TestCase("Assets/Scene/Mouse.unity")]
    [TestCase("Assets/Scene/Tutorial.unity")]
    public void HudElementsAreAuthoredAndLegacyFrameIsDisabled(string path)
    {
        var source = File.ReadAllText(path);
        foreach (var name in new[]{"HUD_Readouts","SongJacketReadout","SongTitle",
            "Stability_Frame","Stability_Track","Stability_Fill","Stability_Divisions",
            "Combo_Label","Combo_Value","Score_Label","Score_Value"})
            StringAssert.Contains("m_Name: "+name+"\n",source.Replace("\r\n","\n"));
        var frame=Regex.Match(source,@"(?ms)^--- !u!114 &1846730929\s*\n.*?(?=^--- !u!|\z)");
        Assert.IsTrue(frame.Success);
        StringAssert.Contains("m_Enabled: 0",frame.Value);
        var ids=Regex.Matches(source,@"(?m)^--- !u!\d+ &(-?\d+)\s*$")
            .Cast<Match>().Select(m=>m.Groups[1].Value).ToArray();
        Assert.AreEqual(ids.Length,ids.Distinct().Count(),"Scene has duplicate local file IDs.");
    }
}
