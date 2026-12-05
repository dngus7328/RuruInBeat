using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

/// <summary>
/// Transient chart selection when entering the single Mouse scene.
/// No scene object, RectTransform or saved chart asset is changed.
/// </summary>
public static class MouseModeSongSelection
{
    public static MouseModeChartAsset CurrentChart { get; private set; }
    public static MouseModeChartAsset LastBrowsedChart { get; private set; }
    private static Sprite selectedJacket;
    public static SongSelectLanguage SelectedTitleLanguage { get; private set; } = SongSelectLanguage.Korean;

    public static void RememberBrowse(MouseModeChartAsset chart)
    {
        if (chart != null) LastBrowsedChart = chart;
    }

    public static void Choose(MouseModeChartAsset chart)
    {
        ChooseWithLanguage(chart, RuruLocale.Current);
    }

    public static void ChooseWithLanguage(MouseModeChartAsset chart, SongSelectLanguage language)
    {
        CurrentChart = chart;
        selectedJacket = chart!=null?chart.songSelectJacket:null;
        SelectedTitleLanguage = chart != null ? language : SongSelectLanguage.Korean;
        RememberBrowse(chart);
    }

    public static void ChooseWithArtwork(MouseModeChartAsset chart,SongSelectLanguage language,Sprite jacket)
    {
        ChooseWithLanguage(chart,language);
        if(chart!=null&&jacket!=null)selectedJacket=jacket;
    }

    public static Sprite DisplayJacket(MouseModeChartAsset chart)
        => chart==null?null:chart==CurrentChart&&selectedJacket!=null?selectedJacket:chart.songSelectJacket;

    public static string DisplayTitle(MouseModeChartAsset chart)
    {
        return SongSelectLocalization.DisplayChartTitle(
            chart != null && chart == CurrentChart ? SelectedTitleLanguage : RuruLocale.Current, chart);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnNewPlaySession()
    {
        CurrentChart = null;
        selectedJacket = null;
        LastBrowsedChart = null;
        SelectedTitleLanguage = SongSelectLanguage.Korean;
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool("Ruru.SimpleChart.Test.Active",false))
        {
            string path=UnityEditor.SessionState.GetString("Ruru.SimpleChart.Test.Asset","");
            if(!string.IsNullOrEmpty(path))CurrentChart=UnityEditor.AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(path);
        }
#endif
    }
}
