using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using LuluInBeat.MouseMode.ChartSystem;

// Explicit command-line opt-in. Normal game launches never install this component.
public sealed class RuruVisualCapture : MonoBehaviour
{
    private string output;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-ruru-ui-capture");
        if(i<0 || i+1>=args.Length) return;
        var go=new GameObject("RuruVisualCapture_QA");
        DontDestroyOnLoad(go);
        var qa=go.AddComponent<RuruVisualCapture>();
        qa.output=Path.GetFullPath(args[i+1]);
        Directory.CreateDirectory(qa.output);
        Application.runInBackground=true;
        Screen.SetResolution(1920,1080,FullScreenMode.Windowed);
        qa.StartCoroutine(qa.Run());
    }
    private IEnumerator Shot(string name)
    {
        Canvas.ForceUpdateCanvases();
        yield return new WaitForEndOfFrame();
        var image=ScreenCapture.CaptureScreenshotAsTexture();
        if(image==null) { Debug.LogError("Missing QA screenshot: "+name); Application.Quit(2); yield break; }
        File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
        Destroy(image);
    }
    private IEnumerator Load(string scene)
    {
        Time.timeScale=1f; AudioListener.pause=false;
        yield return SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
        yield return new WaitForSecondsRealtime(2f);
    }
    private IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(7f);
        yield return Shot("01-title");
        var title=FindObjectOfType<TitleMenuController>();
        if(title!=null)
        {
            title.SetInputEnabled(true); title.OpenSettings();
            yield return new WaitForSecondsRealtime(.7f);
            yield return Shot("02-settings");
            var originalLanguage=RuruLocale.Current;
            try
            {
                foreach(var language in new[]{SongSelectLanguage.Korean,SongSelectLanguage.English,SongSelectLanguage.Japanese})
                {
                    RuruLocale.SetLanguage(language,false);
                    yield return null;
                    var layout=FindObjectOfType<RuruSettingsPopLayout>();
                    if(layout==null){Debug.LogError("QA: settings layout missing");Application.Quit(5);yield break;}
                    string lang=language.ToString().ToLowerInvariant();
                    string[] tabs={"SoundButton","GameButton","DisplayButton","ControlButton","EtcButton"};
                    string[] names={"sound","game","display","controls","other"};
                    for(int i=0;i<tabs.Length;i++)
                    {
                        var button=layout.transform.Find("CategoryArea/"+tabs[i]).GetComponent<UnityEngine.UI.Button>();
                        button.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.25f);
                        if(i==0)yield return Shot("02-settings-"+lang);
                        yield return Shot("02-settings-"+lang+"-"+names[i]);
                    }
                    var reset=layout.transform.Find("ContentRoot/EtcPage/ResetControlsButton").GetComponent<UnityEngine.UI.Button>();
                    reset.onClick.Invoke();
                    yield return new WaitForSecondsRealtime(.25f);
                    yield return Shot("02-settings-"+lang+"-reset");
                    title.CloseSettings();
                    yield return new WaitForSecondsRealtime(.25f);
                }
            }
            finally
            {
                RuruLocale.SetLanguage(originalLanguage,false);
            }
        }
        yield return Load("SongSelectScene"); yield return Shot("03-song-select");
        var selector=FindObjectOfType<SongSelectMenuUI>();
        if(selector!=null)
        {
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var frames=(UnityEngine.UI.Image[])typeof(SongSelectMenuUI).GetField("authoredRowFrames",flags)?.GetValue(selector);
            var badges=(UnityEngine.UI.Image[])typeof(SongSelectMenuUI).GetField("rowRankBadges",flags)?.GetValue(selector);
            var aura=typeof(SongSelectMenuUI).GetMethod("UpdateRecordAura",flags);
            var theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
            if(frames!=null&&aura!=null&&theme!=null)
            {
                foreach(int score in new[]{970000,1000000})
                {
                    foreach(var frame in frames)if(frame!=null)aura.Invoke(selector,new object[]{frame,score});
                    if(badges!=null&&badges.Length>SongSelectMenuUI.CarouselCenterSlot)
                    {
                        var badge=badges[SongSelectMenuUI.CarouselCenterSlot];
                        if(badge!=null){badge.sprite=theme.GetSongSelectRank(score);badge.enabled=true;}
                    }
                    yield return new WaitForSecondsRealtime(.3f);
                    yield return Shot(score==1000000?"03b-song-select-lavender-ss":"03a-song-select-gold-ss");
                }
            }
        }
        yield return Load("Tutorial"); yield return new WaitForSecondsRealtime(2f);
        yield return Shot("04-tutorial-dialogue");
        // Capture the actual new UI via the normal boot/prelude path; do not
        // simulate completion or run the chart during this visual check.
        var tutorial=FindObjectOfType<MouseTutorialController>();
        var begin=typeof(MouseTutorialController).GetMethod("BeginPractice",BindingFlags.Instance|BindingFlags.NonPublic);
        if(tutorial==null||begin==null){Debug.LogError("QA: missing tutorial practice entry");Application.Quit(3);yield break;}
        begin.Invoke(tutorial,null);
        float profileDeadline=Time.realtimeSinceStartup+12f;
        while(GameObject.Find("PinoMovementProfile")==null&&Time.realtimeSinceStartup<profileDeadline)yield return null;
        var preludeChart=FindObjectOfType<MouseModeChartPlayer>(true);
        if(GameObject.Find("PinoMovementProfile")==null||preludeChart==null||preludeChart.IsChartPlaying)
        {Debug.LogError("QA: tutorial profile absent or chart started before movement");Application.Quit(3);yield break;}
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("04b-tutorial-movement-profile");
        var catalog = Resources.Load<SongSelectChartCatalog>("SongSelectChartCatalog");
        if (catalog != null)
        {
            foreach (var chart in catalog.chartFiles)
                if (chart != null && chart.data != null && chart.data.songId == "FullBandHit_MOUSE")
                { MouseModeSongSelection.Choose(chart); break; }
        }
        yield return Load("Mouse");
        var boot=FindObjectOfType<MouseBootSequenceUI>();
        float deadline=Time.realtimeSinceStartup+22f;
        while(boot!=null && !boot.IsInitialGoFinished && Time.realtimeSinceStartup<deadline) yield return null;
        if (boot == null || !boot.IsInitialGoFinished)
        {
            Debug.LogError("QA: initial GO did not finish, focused=" + Application.isFocused +
                " timeScale=" + Time.timeScale + " audioPaused=" + AudioListener.pause +
                " loading=" + SceneLoadingTransition.IsLoading + " DSP=" + AudioSettings.dspTime);
            Application.Quit(3); yield break;
        }
        var player = FindObjectOfType<MouseModeChartPlayer>(true);
        if (player == null) { Debug.LogError("QA: no chart player"); Application.Quit(3); yield break; }
        float chartDeadline = Time.realtimeSinceStartup + 35f;
        while ((!player.HasReachedSongStart || player.SongElapsedSeconds < 8f) && Time.realtimeSinceStartup < chartDeadline) yield return null;
        if (!player.HasReachedSongStart || player.SongElapsedSeconds < 8f)
        {
            Debug.LogError("QA: song clock failed to advance, elapsed=" + player.SongElapsedSeconds +
                " focused=" + Application.isFocused + " DSP=" + AudioSettings.dspTime);
            Application.Quit(3); yield break;
        }
        yield return Shot("05-gameplay");
        var pino=FindObjectOfType<PinoMouseCursorUI>(true);
        var pause=FindObjectOfType<MouseRhythmPauseUI>(true);
        if(pino!=null)
        {
            pino.PauseGame(); yield return new WaitForSecondsRealtime(.65f);
            if (!pino.IsPaused) { Debug.LogError("QA: pause not active"); Application.Quit(4); yield break; }
            var menu = GameObject.Find("PauseSideMenu");
            if (menu == null || menu.GetComponentsInChildren<UnityEngine.UI.Button>(false).Length != 3)
            {
                Debug.LogError("QA: actual mouse pause controls missing");
                Application.Quit(4); yield break;
            }
            yield return Shot("06-pause");
            pino.ResumeGame(); yield return new WaitForSecondsRealtime(6f);
        }
        else if(pause!=null)
        {
            pause.PauseGame(); yield return new WaitForSecondsRealtime(.65f);
            yield return Shot("06-pause");
            pause.ResumeGame(); yield return new WaitForSecondsRealtime(6f);
        }
        var result=FindObjectOfType<MouseModeResultFlow>();
        var finish=typeof(MouseModeResultFlow).GetMethod("Finish",BindingFlags.Instance|BindingFlags.NonPublic);
        if(result!=null && finish!=null)
        {
            finish.Invoke(result,new object[]{false});
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var completed=typeof(MouseModeResultFlow).GetField("revealComplete",flags);
            var present=typeof(MouseModeResultFlow).GetMethod("PresentResult",flags);
            if(completed==null||present==null)
            {Debug.LogError("QA: result presenter unavailable");Application.Quit(6);yield break;}
            float revealDeadline=Time.realtimeSinceStartup+8f;
            while(!(bool)completed.GetValue(result)&&Time.realtimeSinceStartup<revealDeadline)yield return null;
            if(!(bool)completed.GetValue(result))
            {Debug.LogError("QA: result reveal did not finish");Application.Quit(6);yield break;}
            yield return Shot("07-result");
            // Explicit command-line capture only. PresentResult updates the
            // actual UI without calling Finish or writing a synthetic record.
            foreach(int score in new[]{970000,1000000})
            {
                int perfect=score==1000000?100:85;
                int great=100-perfect;
                present.Invoke(result,new object[]{player.ActiveChartAsset,score,false,true,score,
                    0,perfect,great,0,0,100,0,score/10000f,100});
                revealDeadline=Time.realtimeSinceStartup+8f;
                while(!(bool)completed.GetValue(result)&&Time.realtimeSinceStartup<revealDeadline)yield return null;
                if(!(bool)completed.GetValue(result))
                {Debug.LogError("QA: SS result reveal did not finish");Application.Quit(6);yield break;}
                yield return Shot(score==1000000?"07b-result-lavender-ss":"07a-result-gold-ss");
            }
        }
        Application.Quit(0);
    }
}
