using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Keep the notice alongside the Windows executable in local and CI builds.
public sealed class RuruThirdPartyNoticeBuild : IPostprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64 &&
            report.summary.platform != BuildTarget.StandaloneWindows) return;
        var source = Path.Combine(Application.dataPath, "..", "THIRD_PARTY_NOTICES.txt");
        var folder = Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath));
        File.Copy(source, Path.Combine(folder, "THIRD_PARTY_NOTICES.txt"), true);
    }
}
