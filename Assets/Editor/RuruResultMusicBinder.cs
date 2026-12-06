using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Bind the exact imported clips on editor startup/import and before a build.
// Original files and importer settings are preserved. No placeholder music.
public sealed class RuruResultMusicBinder : AssetPostprocessor, IPreprocessBuildWithReport
{
    private const string AssetPath="Assets/Resources/RuruResultMusicLibrary.asset";
    private static bool queued;

    [InitializeOnLoadMethod]
    private static void OnEditorLoad()=>QueueRefresh();

    private static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
    {
        if(HasNamedClip(imported)||HasNamedClip(deleted)||HasNamedClip(moved)||HasNamedClip(movedFrom))
            QueueRefresh();
    }

    private static bool HasNamedClip(string[] paths)
    {
        foreach(var path in paths)
            if(MatchesName(path,RuruResultMusicLibrary.SuccessName)||MatchesName(path,RuruResultMusicLibrary.FailureName))
                return true;
        return false;
    }

    public static bool MatchesName(string path,string expected)
        =>!string.IsNullOrEmpty(path)&&
            string.Equals(Path.GetFileNameWithoutExtension(path).Normalize(),expected.Normalize(),StringComparison.Ordinal);

    private static void QueueRefresh()
    {
        if(queued)return;
        queued=true;
        EditorApplication.delayCall+=DelayedRefresh;
    }

    private static void DelayedRefresh()
    {
        queued=false;
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        Refresh(false);
    }

    private static AudioClip Resolve(string[] guids,string name,AudioClip current)
    {
        AudioClip found=null;
        int count=0;
        foreach(var guid in guids)
        {
            var path=AssetDatabase.GUIDToAssetPath(guid);
            if(!path.StartsWith("Assets/",StringComparison.Ordinal)||!MatchesName(path,name))continue;
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if(clip==null)continue;
            found=clip;
            count++;
        }
        if(count<=1)return found;
        // Keep an existing exact reference when duplicate named files exist.
        if(current!=null&&MatchesName(AssetDatabase.GetAssetPath(current),name))return current;
        Debug.LogWarning("[ResultMusic] Multiple clips named "+name+". Keep one or assign the library explicitly.");
        return null;
    }

    [MenuItem("Tools/Ruru In Beat/Bind Result Music")]
    public static void BindNow()=>Refresh(true);

    private static void Refresh(bool warnMissing)
    {
        var library=AssetDatabase.LoadAssetAtPath<RuruResultMusicLibrary>(AssetPath);
        var guids=AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets"});
        var success=Resolve(guids,RuruResultMusicLibrary.SuccessName,library!=null?library.success:null);
        var failure=Resolve(guids,RuruResultMusicLibrary.FailureName,library!=null?library.failure:null);
        if(warnMissing&&(success==null||failure==null))
            Debug.LogWarning("[ResultMusic] Missing exact result clip(s): "+
                (success==null?RuruResultMusicLibrary.SuccessName+" ":"")+
                (failure==null?RuruResultMusicLibrary.FailureName:""));
        if(library==null&&success==null&&failure==null)return;
        if(library==null)
        {
            if(!AssetDatabase.IsValidFolder("Assets/Resources"))AssetDatabase.CreateFolder("Assets","Resources");
            library=ScriptableObject.CreateInstance<RuruResultMusicLibrary>();
            library.success=success;library.failure=failure;
            AssetDatabase.CreateAsset(library,AssetPath);
        }
        else
        {
            if(library.success==success&&library.failure==failure)return;
            library.success=success;library.failure=failure;
            EditorUtility.SetDirty(library);
        }
        AssetDatabase.SaveAssets();
    }

    public int callbackOrder=>0;
    public void OnPreprocessBuild(BuildReport report)=>Refresh(true);
}
