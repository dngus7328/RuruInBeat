using System;
using System.Collections.Generic;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

public enum StoryTrigger
{
    BeforeTutorial, AfterTutorial, AfterSongClear
}

[Serializable]
public sealed class StoryRoute
{
    public StoryTrigger trigger;
    public StoryData story;
    [Tooltip("곡 클리어 이후에만 사용. 비워 두면 모든 곡이 대상입니다.")]
    public MouseModeChartAsset chart;
    [Tooltip("해당 스토리를 끝까지 본 뒤에는 자동으로 재생하지 않습니다.")]
    public bool oncePerSave = true;
}

[Serializable]
public sealed class StoryEpisode
{
    public StoryData story;
    [Min(0)] public int requiredClears;
    public string prerequisiteId;
    public bool prologue;
    public string category = "본편";
    [TextArea(2,5)] public string synopsis;
}

[CreateAssetMenu(menuName = "Ruru In Beat/Story/스토리 연결 설정", fileName = "StoryFlowSettings")]
public sealed class StoryFlowSettings : ScriptableObject
{
    public StoryRoute[] routes = new StoryRoute[0];
    public StoryEpisode[] episodes = new StoryEpisode[0];
}

// All game transitions retain their original destination when no route matches.
public static class StoryFlow
{
    public const string SceneName = "StoryScene";
    private static readonly Queue<StoryRoute> pending = new Queue<StoryRoute>();
    private static string destination;
    public static StoryRoute Current { get; private set; }
    public static bool HasRoute => Current != null;
    public static bool LibraryMode { get; private set; }
    public static bool OpenLibrary()
    {
        if(SceneLoadingTransition.IsLoading) return false;
        Reset();
        LibraryMode=true;
        destination="SongSelectScene";
        if(SceneLoadingTransition.Load(SceneName)) return true;
        Reset(); return false;
    }
    public static void PrepareDirectPreview() => Reset();
    public static void PrepareLibraryPreview()
    {
        Reset();
        LibraryMode=true;
        destination="SongSelectScene";
    }
    public static bool HasUnread(StoryFlowSettings settings, SaveManager.SaveData data, int clears)
    {
        if(settings==null||settings.episodes==null)return false;
        foreach(var episode in settings.episodes)
            if(IsUnlocked(episode,data,clears) && (data==null||data.completedStoryIds==null||!data.completedStoryIds.Contains(episode.story.Id)))return true;
        return false;
    }
    public static int CountClears(SaveManager.SaveData data, SongSelectChartCatalog catalog)
    {
        if(data==null || data.songBestRecords==null || catalog==null || catalog.chartFiles==null) return 0;
        var valid=new HashSet<string>(StringComparer.Ordinal);
        foreach(var chart in catalog.chartFiles)
            if(chart!=null && !chart.hideFromSongSelect && chart.data!=null && chart.song!=null &&
                chart.data.level>=1 && chart.data.level<=15 && chart.data.notes!=null && chart.data.notes.Count>0 &&
                !string.IsNullOrEmpty(chart.data.songId)) valid.Add(chart.data.songId);
        var cleared=new HashSet<string>(StringComparer.Ordinal);
        foreach(var record in data.songBestRecords)
            if(record!=null && record.bestScore>=600000 && !string.IsNullOrEmpty(record.songId) && valid.Contains(record.songId))
                cleared.Add(record.songId);
        return cleared.Count;
    }
    public static bool IsUnlocked(StoryEpisode episode, SaveManager.SaveData data, int clears)
    {
        if(episode==null || episode.story==null || !episode.story.HasLines) return false;
#if UNITY_EDITOR
        if(RuruEditorQARunner.StoryUnlockAll) return true;
#endif
        if(data!=null && data.completedStoryIds!=null && data.completedStoryIds.Contains(episode.story.Id)) return true;
        if(episode.prologue) return true;
        if(data==null || (!data.tutorialCompleted && !data.tutorialSkipped)) return false;
        return clears>=Mathf.Max(0,episode.requiredClears) &&
            (string.IsNullOrEmpty(episode.prerequisiteId) || (data.completedStoryIds!=null && data.completedStoryIds.Contains(episode.prerequisiteId)));
    }
    public static void MarkCompleted(StoryData story)
    {
        if(story==null) return;
#if UNITY_EDITOR
        if(RuruEditorQARunner.Active) return;
#endif
        var save=SaveManager.Instance;
        if(save==null || save.Data==null) return;
        if(save.Data.completedStoryIds==null) save.Data.completedStoryIds=new List<string>();
        if(!save.Data.completedStoryIds.Contains(story.Id))
        {
            int unlockedBefore=RuruSfx.UnlockedCount();
            save.Data.completedStoryIds.Add(story.Id);
            save.Save();
            RuruSfx.CheckUnlock(unlockedBefore);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        pending.Clear();
        LibraryMode = false;
        Current = null;
        destination = null;
    }

    public static StoryRoute[] SelectRoutes(StoryFlowSettings settings, StoryTrigger trigger,
        MouseModeChartAsset chart, List<string> completed)
    {
        var result = new List<StoryRoute>();
        if (settings == null || settings.routes == null) return result.ToArray();
        var seen = new HashSet<string>();
        foreach (StoryRoute route in settings.routes)
        {
            if (route == null || route.trigger != trigger || route.story == null ||
                !route.story.HasLines) continue;
            if (trigger == StoryTrigger.AfterSongClear && route.chart != null &&
                route.chart != chart) continue;
            if (route.oncePerSave && completed != null && completed.Contains(route.story.Id)) continue;
            if (seen.Add(route.story.Id)) result.Add(route);
        }
        return result.ToArray();
    }

    public static bool Load(StoryTrigger trigger, string fallback, MouseModeChartAsset chart = null)
    {
        if (SceneLoadingTransition.IsLoading) return false;
        var save = SaveManager.Instance;
        var settings = Resources.Load<StoryFlowSettings>("StoryFlowSettings");
        var routes = SelectRoutes(settings, trigger, chart,
            save != null && save.Data != null ? save.Data.completedStoryIds : null);
        if (routes.Length == 0 || !Application.CanStreamedLevelBeLoaded(SceneName))
            return SceneLoadingTransition.Load(fallback);
        if (!Application.CanStreamedLevelBeLoaded(fallback)) return SceneLoadingTransition.Load(fallback);
        Reset();
        foreach (var route in routes) pending.Enqueue(route);
        destination = fallback;
        Current = pending.Dequeue();
        if (SceneLoadingTransition.Load(SceneName)) return true;
        Reset();
        return false;
    }

    // Stay in the same StoryScene for consecutive chapters; record only completed chapters.
    public static StoryData FinishCurrent()
    {
        if (Current == null) return null;
        if (Current.oncePerSave) MarkCompleted(Current.story);
        Current = pending.Count > 0 ? pending.Dequeue() : null;
        return Current != null ? Current.story : null;
    }

    public static bool Leave(string directExit)
    {
        string next = string.IsNullOrEmpty(destination) ? directExit : destination;
        if (!SceneLoadingTransition.Load(next)) return false;
        Reset();
        return true;
    }
}
