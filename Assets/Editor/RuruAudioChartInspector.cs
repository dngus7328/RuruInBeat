#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;
using LuluInBeat.MouseMode.ChartSystem.EditorTools;
using Analysis=RuruAudioChartAnalysis.Analysis;
using Attack=RuruAudioChartRebuild.InspectionAttack;

// Read-only inspection. All timing conversions use the game tempo-map implementation.
public sealed class RuruAudioChartInspector : EditorWindow
{
    private const string Root="Reports/AudioChartInspector";
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private static readonly Color Left=new Color(.61f,.87f,.79f),Right=new Color(.97f,.65f,.72f),Wheel=new Color(.95f,.82f,.55f);
    [Serializable] public sealed class EventRow
    {
        public int id;
        public string kind,endpoint;
        public float beat,seconds;
        public bool matched;
        public float onsetSeconds,deltaMs,strength,low,middle,high,energy;
    }
    [Serializable] public sealed class Metrics
    {
        public int left,right,wheel,events,within25ms,within50ms,unmatched,peakEvents1s,longestSameClickRun;
        public int modeledAttacks,unmodeledAttacks;
        public float minIntervalSeconds,medianMatchedAbsoluteMs;
    }
    [Serializable] public sealed class Report
    {
        public string schema="ruru.audio-inspector.v1",status="STATIC_AUDIO_EVIDENCE_ONLY";
        public string assetPath,guid,title,songId,audioHash,chartHash,sceneHash,generatedUtc;
        public string candidateStatus="NOT_LOADED",spectrumFile;
        public Analysis analysis;
        public MouseModeChartData original,candidate;
        public List<EventRow> originalEvents,candidateEvents;
        public List<Attack> originalAttacks,candidateAttacks;
        public Metrics originalMetrics,candidateMetrics;
        public int spectrumBands,spectrumStride;
        public string sourceFileSha256,chartAssetSha256,commit;
        public SyncSummary noteSync,candidateNoteSync;
        public List<ReleaseEvidence> releaseEvidence,candidateReleaseEvidence;
        public SyncSummary releaseSync,candidateReleaseSync;
        public List<WindowEvidence> windows;
        public float[] spectrumEdgesHz;
        public float spectrumFrameSeconds;
    }
    [Serializable] public sealed class SyncSummary
    {
        public int events,matched,within25ms,within50ms,within100ms,unmatched;
        public bool hasMatched;
        public float within25Fraction,within50Fraction,meanSignedMs,medianSignedMs,medianAbsoluteMs,p95AbsoluteMs,meanStrength;
    }
    [Serializable] public sealed class ReleaseEvidence
    {
        public int attackIndex,pellets;
        public string patternId,status;
        public float beat,seconds;
        public bool matched;
        public float onsetSeconds,deltaMs,strength,low,middle,high;
    }
    [Serializable] public sealed class WindowEvidence
    {
        public float startSeconds,endSeconds;
        public SyncSummary notes,releases;
        public int unmodeledOrPartialAttacks;
    }
    [Serializable] private sealed class Manifest
    {
        public string schema="ruru.audio-inspector.manifest.v1",status="IN_PROGRESS",generatedUtc;
        public int expected,completed;
        public string commit,unityVersion,verification="STATIC_PCM_ONLY";
        public List<string> reports=new List<string>(),errors=new List<string>();
    }
    [SerializeField] private MouseModeChartAsset chart;
    private List<MouseModeChartAsset> catalog;
    private Report report;
    private float cursor,viewStart,viewSeconds=8f,rangeStart,rangeEnd=8f,volume=.7f;
    private bool loop,hits=true,compare,follow=true,playing;
    private int speedIndex=1;
    private AudioClip preview;
    private float previewFrom,previewTo,previewSpeed=1f;
    private double previewStarted;
    private string notice="",lastFolder="";
    private EventRow selected;
    private Vector2 scroll;
    private float Duration=>report!=null?report.analysis.duration:0;
    private Analysis A=>report.analysis;

    [MenuItem("Tools/Ruru In Beat/음원·채보 정밀 분석기")]
    public static void Open()
    {
        var w=GetWindow<RuruAudioChartInspector>("음원·채보 정밀 분석");
        w.minSize=new Vector2(860,610);w.Show();
    }
    private void OnEnable(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=ModeChanged;}
    private void OnDisable(){Stop();EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=ModeChanged;}
    private void ModeChanged(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingEditMode)Stop();}
    private void Stop()
    {
        if(playing||preview!=null)MouseModeEditorAudioPreview.Stop();
        playing=false;RuruChartPreviewMix.Release(preview);preview=null;
    }
    private void ResetData(){Stop();report=null;selected=null;compare=false;}
    private static float Sec(MouseModeChartData d,float b)=>(float)MouseModeChartTiming.BeatToSeconds(d,b);
    private static MouseModeChartData Copy(MouseModeChartData d)=>JsonUtility.FromJson<MouseModeChartData>(JsonUtility.ToJson(d));
    private static string F(float f)=>f.ToString("0.######",Inv);
    private static string Stamp(float t)=>TimeSpan.FromSeconds(Mathf.Max(0,t)).ToString(@"mm\:ss\.fff");
    public static List<EventRow> BuildEvents(MouseModeChartData d,Analysis a)
    {
        var rows=new List<EventRow>();
        foreach(var n in d.notes??new List<MouseModeChartNote>())
        {
            if(n==null)continue;
            AddEvent(rows,d,a,n,n.beat,n.kind==MouseModeNoteKind.Wheel?"START":"TAP");
            if(n.kind==MouseModeNoteKind.Wheel)AddEvent(rows,d,a,n,n.endBeat,"END");
        }
        return rows.OrderBy(x=>x.seconds).ThenBy(x=>x.id).ToList();
    }
    private static void AddEvent(List<EventRow> rows,MouseModeChartData d,Analysis a,MouseModeChartNote n,float beat,string endpoint)
    {
        float t=Sec(d,beat);
        var row=new EventRow{id=n.id,kind=n.kind.ToString(),endpoint=endpoint,beat=beat,seconds=t};
        var o=RuruAudioChartAnalysis.Nearest(a,t,.15f);
        if(o!=null)
        {
            row.matched=true;row.onsetSeconds=o.seconds;row.deltaMs=(t-o.seconds)*1000f;
            row.strength=o.strength;row.low=o.low;row.middle=o.middle;row.high=o.high;row.energy=o.energy;
        }
        rows.Add(row);
    }
    private static Metrics Measure(MouseModeChartData d,List<EventRow> rows,List<Attack> attacks)
    {
        var notes=(d.notes??new List<MouseModeChartNote>()).Where(n=>n!=null).OrderBy(n=>n.beat).ToList();
        var m=new Metrics{left=notes.Count(n=>n.kind==MouseModeNoteKind.Left),right=notes.Count(n=>n.kind==MouseModeNoteKind.Right),
            wheel=notes.Count(n=>n.kind==MouseModeNoteKind.Wheel),events=rows.Count,
            within25ms=rows.Count(n=>n.matched&&Mathf.Abs(n.deltaMs)<=25f),within50ms=rows.Count(n=>n.matched&&Mathf.Abs(n.deltaMs)<=50f),
            unmatched=rows.Count(n=>!n.matched),modeledAttacks=attacks.Count(x=>x.status=="MODELED_20MS"),unmodeledAttacks=attacks.Count(x=>x.status!="MODELED_20MS")};
        var abs=rows.Where(x=>x.matched).Select(x=>Mathf.Abs(x.deltaMs)).OrderBy(x=>x).ToList();
        if(abs.Count>0)m.medianMatchedAbsoluteMs=(abs[(abs.Count-1)/2]+abs[abs.Count/2])*.5f;
        int l=0;
        for(int i=0;i<rows.Count;i++)
        {
            while(l<i&&rows[i].seconds-rows[l].seconds>=1f)l++;
            m.peakEvents1s=Math.Max(m.peakEvents1s,i-l+1);
            if(i>0){float gap=rows[i].seconds-rows[i-1].seconds;m.minIntervalSeconds=i==1?gap:Mathf.Min(m.minIntervalSeconds,gap);}
        }
        int run=0;MouseModeNoteKind last=MouseModeNoteKind.Wheel;
        foreach(var n in notes)
        {
            run=n.kind==MouseModeNoteKind.Wheel?0:n.kind==last?run+1:1;
            m.longestSameClickRun=Math.Max(m.longestSameClickRun,run);last=n.kind;
        }
        return m;
    }
    private static Report Analyze(MouseModeChartAsset asset)
    {
        var a=RuruAudioChartAnalysis.AnalyzeAsset(asset,true);
        var d=Copy(asset.data);
        string path=AssetDatabase.GetAssetPath(asset),guid=AssetDatabase.AssetPathToGUID(path);
        var r=new Report{analysis=a,original=d,assetPath=path,guid=guid,title=MouseModeSongSelection.DisplayTitle(asset),songId=d.songId,
            audioHash=a.audioDependencyHash,chartHash=RuruAudioChartRebuild.DataHash(asset.data),sceneHash=RuruAudioChartRebuild.SceneHash(),
            generatedUtc=DateTime.UtcNow.ToString("o",Inv),originalEvents=BuildEvents(d,a),
            originalAttacks=RuruAudioChartRebuild.InspectAttackWindows(d,a.duration),
            spectrumBands=a.spectrumBands,spectrumStride=a.spectrumStride,spectrumEdgesHz=a.spectrumEdgesHz,
            spectrumFrameSeconds=a.hopSamples*a.spectrumStride/(float)a.sampleRate,spectrumFile=guid+".spectrum.csv"};
        r.originalMetrics=Measure(d,r.originalEvents,r.originalAttacks);
        r.schema="ruru.audio-inspector.v2";
        r.sourceFileSha256=FileSha256(a.audioPath);
        r.chartAssetSha256=FileSha256(path);
        r.commit=Environment.GetEnvironmentVariable("GITHUB_SHA")??"LOCAL_CHECKOUT";
        r.noteSync=Summarize(r.originalEvents);
        r.releaseEvidence=BuildReleases(d,a);
        r.releaseSync=Summarize(r.releaseEvidence.Where(x=>x.pellets>0).Select(AsEvent));
        r.windows=BuildWindows(a.duration,r.originalEvents,r.releaseEvidence,r.originalAttacks);
        string cp=Path.Combine("Reports/AudioChartRebuild",guid+".candidate.json");
        if(File.Exists(cp))
        {
            try
            {
                var c=JsonUtility.FromJson<RuruAudioChartRebuild.Candidate>(File.ReadAllText(cp));
                if(c==null||c.data==null||c.guid!=guid||c.songId!=d.songId||c.data.songId!=d.songId||c.originalDataHash!=r.chartHash||c.audioHash!=r.audioHash||c.sceneHash!=r.sceneHash)
                    r.candidateStatus="STALE_OR_MISMATCHED";
                else
                {
                    r.candidateStatus="MATCHED_READ_ONLY: "+c.status;r.candidate=Copy(c.data);
                    r.candidateEvents=BuildEvents(r.candidate,a);r.candidateAttacks=RuruAudioChartRebuild.InspectAttackWindows(r.candidate,a.duration);
                    r.candidateMetrics=Measure(r.candidate,r.candidateEvents,r.candidateAttacks);
                    r.candidateNoteSync=Summarize(r.candidateEvents);
                    r.candidateReleaseEvidence=BuildReleases(r.candidate,a);
                    r.candidateReleaseSync=Summarize(r.candidateReleaseEvidence.Where(x=>x.pellets>0).Select(AsEvent));
                }
            }
            catch(Exception ex){r.candidateStatus="INVALID: "+ex.Message;r.candidate=null;r.candidateEvents=null;r.candidateAttacks=null;r.candidateMetrics=null;}
        }
        return r;
    }
    private static string FileSha256(string path)
    {
        using(var stream=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    private static float Quantile(List<float> ordered,float q)
    {
        if(ordered.Count==0)return 0;
        float i=(ordered.Count-1)*q;
        return Mathf.Lerp(ordered[Mathf.FloorToInt(i)],ordered[Mathf.CeilToInt(i)],i-Mathf.Floor(i));
    }
    public static SyncSummary Summarize(IEnumerable<EventRow> input)
    {
        var rows=input.ToList();
        var matched=rows.Where(x=>x.matched).ToList();
        var signed=matched.Select(x=>x.deltaMs).OrderBy(x=>x).ToList();
        var abs=signed.Select(x=>Mathf.Abs(x)).OrderBy(x=>x).ToList();
        var s=new SyncSummary{events=rows.Count,matched=matched.Count,unmatched=rows.Count-matched.Count,hasMatched=matched.Count>0,
            within25ms=abs.Count(x=>x<=25),within50ms=abs.Count(x=>x<=50),within100ms=abs.Count(x=>x<=100)};
        if(rows.Count>0){s.within25Fraction=s.within25ms/(float)rows.Count;s.within50Fraction=s.within50ms/(float)rows.Count;}
        if(s.hasMatched){s.meanSignedMs=signed.Average();s.medianSignedMs=Quantile(signed,.5f);s.medianAbsoluteMs=Quantile(abs,.5f);
            s.p95AbsoluteMs=Quantile(abs,.95f);s.meanStrength=matched.Average(x=>x.strength);}
        return s;
    }
    private static EventRow AsEvent(ReleaseEvidence r)=>new EventRow{matched=r.matched,deltaMs=r.deltaMs,strength=r.strength,seconds=r.seconds};
    private static ReleaseEvidence MeasureRelease(MouseModeChartData chart, Analysis audio,
        int attackIndex, string patternId, float beat, string status, int pellets=0)
    {
        float seconds=Sec(chart,beat);
        var row=new ReleaseEvidence{attackIndex=attackIndex,patternId=patternId,beat=beat,
            seconds=seconds,pellets=pellets,status=status};
        var onset=RuruAudioChartAnalysis.Nearest(audio,seconds,.15f);
        if(onset!=null)
        {
            row.matched=true;
            row.onsetSeconds=onset.seconds;
            row.deltaMs=(seconds-onset.seconds)*1000;
            row.strength=onset.strength;
            row.low=onset.low;
            row.middle=onset.middle;
            row.high=onset.high;
        }
        return row;
    }

    public static List<ReleaseEvidence> BuildReleases(MouseModeChartData d,Analysis a)
    {
        var rows=new List<ReleaseEvidence>();
        if(d.attacks==null)return rows;
        for(int i=0;i<d.attacks.Count;i++)
        {
            var attack=d.attacks[i];if(attack==null)continue;
            var id=attack.patternId;
            var pending=new List<ReleaseEvidence>();
            try
            {
                // For special attacks the director uses the chart marker itself
                // as fireStart. Report that cue separately, not as a library pellet.
                string key=(id??"").Split('|')[0];
                if(key=="laser"||key=="burst")
                {
                    rows.Add(MeasureRelease(d,a,i,id,attack.beat,"SPECIAL_FIRE_CUE"));
                    if(key=="burst")
                    {
                        int rings=MouseModeBulletDirector.ParseAttack(id).rings;
                        // Legacy half-beat follow-ups are diagnostic until individually authored.
                        for(int ring=1;ring<rings;ring++)
                            rows.Add(MeasureRelease(d,a,i,id,
                                MouseModeBulletDirector.BurstRingBeat(attack.beat,ring),"BOMB_FOLLOW_UP"));
                    }
                    continue;
                }
                if(!MouseModeBulletPatternLibrary.IsSupported(id))throw new InvalidOperationException("unsupported pattern");
                var pellets=MouseModeBulletPatternLibrary.GenerateForChart(id,attack.beat,d);
                if(pellets.Count==0)throw new InvalidOperationException("empty pattern");
                float lead=MouseModeBulletPatternLibrary.AlignDanger(id)
                    ?Mathf.Min(Mathf.Max(0,attack.beat),MouseModeBulletPatternLibrary.FirstRiskCrossingBeat(id)):0;
                // Non-choreography patterns can have additional director-authored replies.
                string status=MouseModeBulletPatternLibrary.UsesChoreography(id)?"LIBRARY_SCHEDULE":"PARTIAL_LIBRARY_SCHEDULE";
                foreach(var wave in pellets.GroupBy(p=>p.atBeat).OrderBy(g=>g.Key))
                {
                    float beat=attack.beat+wave.Key-lead;
                    pending.Add(MeasureRelease(d,a,i,id,beat,status,wave.Count()));
                }
                rows.AddRange(pending);
            }
            catch(Exception ex)
            {
                rows.Add(new ReleaseEvidence{attackIndex=i,patternId=id,beat=attack.beat,seconds=Sec(d,attack.beat),status="UNMODELED: "+ex.Message});
            }
        }
        return rows.OrderBy(x=>x.seconds).ThenBy(x=>x.attackIndex).ToList();
    }
    private static List<WindowEvidence> BuildWindows(float duration,List<EventRow> notes,List<ReleaseEvidence> releases,List<Attack> attacks)
    {
        var result=new List<WindowEvidence>();
        for(float start=0;start<duration;start+=4f)
        {
            float end=Mathf.Min(start+4,duration);
            var windowReleases=releases.Where(x=>x.seconds>=start&&x.seconds<end).ToList();
            result.Add(new WindowEvidence{startSeconds=start,endSeconds=end,
                notes=Summarize(notes.Where(x=>x.seconds>=start&&x.seconds<end)),
                releases=Summarize(windowReleases.Where(x=>x.pellets>0).Select(AsEvent)),
                unmodeledOrPartialAttacks=windowReleases.Where(x=>x.status!="LIBRARY_SCHEDULE").Select(x=>x.attackIndex).Distinct().Count()});
        }
        return result;
    }
    private bool Fresh()
    {
        return report!=null&&chart!=null&&chart.song!=null&&chart.data!=null&&
            RuruAudioChartRebuild.DataHash(chart.data)==report.chartHash&&
            AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(chart.song)).ToString()==report.audioHash&&
            RuruAudioChartRebuild.SceneHash()==report.sceneHash;
    }
    private void AnalyzeSelected()
    {
        ResetData();
        try
        {
            EditorUtility.DisplayProgressBar("음원 정밀 분석",chart.displayTitle,.2f);
            report=Analyze(chart);cursor=viewStart=rangeStart=0;rangeEnd=Mathf.Min(8,Duration);
            notice="PCM 분석 완료. 청취 및 플레이 품질 검수는 별도입니다.";
        }
        catch(Exception ex){notice=ex.Message;Debug.LogException(ex);}
        finally{EditorUtility.ClearProgressBar();}
    }
    private static AudioClip PcmCopy(AudioClip source,string folder)
    {
        string name=Path.GetFileName(folder),path=folder+"/"+Path.GetFileName(AssetDatabase.GetAssetPath(source));
        if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets",name))||!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),path))
            throw new InvalidOperationException("임시 PCM 복사 실패");
        var imp=AssetImporter.GetAtPath(path) as AudioImporter;
        if(imp==null)throw new InvalidOperationException("PCM importer 없음");
        var settings=imp.defaultSampleSettings;
        settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;
        settings.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;imp.defaultSampleSettings=settings;imp.loadInBackground=false;
        foreach(string platform in new[]{"Standalone","Android","iPhone","WebGL"})if(imp.ContainsSampleSettingsOverride(platform))imp.ClearSampleSettingOverride(platform);
        imp.SaveAndReimport();
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if(clip==null)throw new InvalidOperationException("임시 PCM clip 없음");
        if(clip.loadState!=AudioDataLoadState.Loaded)clip.LoadAudioData();
        if(clip.loadState!=AudioDataLoadState.Loaded||Mathf.Abs(clip.length-source.length)>.06f)throw new InvalidOperationException("PCM 로딩/길이 불일치");
        return clip;
    }
    private void Play()
    {
        Stop();
        string folder="Assets/__RuruInspectorPCM_"+Guid.NewGuid().ToString("N");AudioClip mixed=null;
        try
        {
            if(!Fresh())throw new InvalidOperationException("채보/음원/씬 변경됨. 다시 분석하세요.");
            float from=loop?rangeStart:cursor,to=loop?rangeEnd:Duration;
            from=Mathf.Clamp(from,0,Mathf.Max(0,Duration-.05f));to=Mathf.Clamp(to,from+.04f,Duration);
            var input=PcmCopy(chart.song,folder);
            if(hits){mixed=RuruChartPreviewMix.Create(input,compare&&report.candidate!=null?report.candidate:report.original,volume);input=mixed;}
            int first=Mathf.Clamp(Mathf.RoundToInt(from*input.frequency),0,input.samples-1);
            int end=Mathf.Clamp(Mathf.RoundToInt(to*input.frequency),first+1,input.samples);
            var buffer=new float[checked((end-first)*input.channels)];
            if(!input.GetData(buffer,first))throw new InvalidOperationException("미리듣기 PCM 읽기 실패");
            previewSpeed=speedIndex==0?.5f:1f;
            preview=RuruChartPreviewMix.ImportPreview(buffer,input.channels,Mathf.RoundToInt(input.frequency*previewSpeed));
            previewFrom=first/(float)input.frequency;previewTo=end/(float)input.frequency;
            if(!MouseModeEditorAudioPreview.Play(preview,0,loop))throw new InvalidOperationException("Unity 미리듣기 실패");
            cursor=previewFrom;previewStarted=EditorApplication.timeSinceStartup;playing=true;notice="";
        }
        catch(Exception ex){Stop();notice=ex.Message;Debug.LogException(ex);}
        finally{RuruChartPreviewMix.Release(mixed);if(AssetDatabase.IsValidFolder(folder))AssetDatabase.DeleteAsset(folder);}
    }
    private void Tick()
    {
        if(!playing||preview==null)return;
        float t=MouseModeEditorAudioPreview.CurrentSeconds(preview);
        if(t<0){Stop();notice="오디오 샘플 재생 위치 API를 읽을 수 없습니다.";Repaint();return;}
        if(!loop&&EditorApplication.timeSinceStartup-previewStarted>=preview.length+.1f){cursor=previewTo;Stop();}
        else cursor=Mathf.Clamp(previewFrom+t*previewSpeed,previewFrom,previewTo);
        if(follow&&(cursor<viewStart||cursor>viewStart+viewSeconds*.92f))viewStart=Mathf.Clamp(cursor-viewSeconds*.1f,0,Mathf.Max(0,Duration-viewSeconds));
        Repaint();
    }
    private void OnGUI()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){EditorGUILayout.HelpBox("Play Mode를 종료한 후 사용하세요.",MessageType.Info);return;}
        if(catalog==null){try{catalog=AuditSongs();}catch(Exception ex){catalog=new List<MouseModeChartAsset>();notice=ex.Message;}}
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("카탈로그 갱신"))catalog=null;
        if(GUILayout.Button("전곡 AI 보고서 생성"))ExportAll();
        if(GUILayout.Button("보고서 폴더 열기")){Directory.CreateDirectory(Root);EditorUtility.RevealInFinder(string.IsNullOrEmpty(lastFolder)?Root:lastFolder);}
        EditorGUILayout.EndHorizontal();
        if(catalog!=null&&catalog.Count>0)
        {
            int old=catalog.IndexOf(chart)+1;
            int next=EditorGUILayout.Popup("전체 곡 (튜토리얼 포함)",old,new[]{"곡 선택"}.Concat(catalog.Select(x=>MouseModeSongSelection.DisplayTitle(x)+" · Lv."+x.data.level)).ToArray());
            if(next!=old){ResetData();chart=next==0?null:catalog[next-1];}
        }
        var asset=(MouseModeChartAsset)EditorGUILayout.ObjectField("차트 에셋",chart,typeof(MouseModeChartAsset),false);
        if(asset!=chart){ResetData();chart=asset;}
        using(new EditorGUI.DisabledScope(chart==null||chart.song==null||chart.data==null))
        {
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("선택곡 PCM 분석"))AnalyzeSelected();
            if(GUILayout.Button("기존 채보 편집기 열기")){Stop();RuruSimpleChartEditor.OpenChart(chart);}
            EditorGUILayout.EndHorizontal();
        }
        if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.Info);
        if(report==null){EditorGUILayout.EndScrollView();return;}
        EditorGUILayout.LabelField("기준 BPM "+A.priorBpm.ToString("0.00")+" / 관측 비트 "+(A.observedBeatFraction*100).ToString("0.0")+"% / 온셋 "+A.onsets.Count);
        EditorGUILayout.LabelField("독립 BPM 후보: "+string.Join(" / ",A.bpmCandidates.Select(x=>x.bpm.ToString("0.00")+" ("+x.correlation.ToString("0.00")+")")));
        EditorGUILayout.LabelField("후보: "+report.candidateStatus,EditorStyles.wordWrappedLabel);
        DrawMetrics("기존",report.originalMetrics);
        if(report.candidateMetrics!=null)DrawMetrics("후보",report.candidateMetrics);
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.BeginHorizontal();
        hits=EditorGUILayout.ToggleLeft("게임 타격음",hits,GUILayout.Width(108));
        loop=EditorGUILayout.ToggleLeft("구간 반복",loop,GUILayout.Width(92));
        follow=EditorGUILayout.ToggleLeft("재생 따라가기",follow,GUILayout.Width(116));
        speedIndex=EditorGUILayout.Popup(speedIndex,new[]{"0.5배 (음높이 낮아짐)","1.0배"},GUILayout.Width(160));
        using(new EditorGUI.DisabledScope(report.candidate==null))compare=EditorGUILayout.ToggleLeft("후보 청취",compare,GUILayout.Width(100));
        EditorGUILayout.EndHorizontal();
        volume=EditorGUILayout.Slider("타격음 음량",volume,0,1);
        rangeStart=EditorGUILayout.Slider("반복 시작",rangeStart,0,Mathf.Max(0,Duration-.05f));
        rangeEnd=EditorGUILayout.Slider("반복 끝",rangeEnd,rangeStart+.04f,Duration);
        if(EditorGUI.EndChangeCheck()&&playing)Stop();
        EditorGUILayout.BeginHorizontal();
        if(GUILayout.Button("재생"))Play();
        if(GUILayout.Button("정지"))Stop();
        if(GUILayout.Button("현재 위치부터 4초")){Stop();rangeStart=Mathf.Max(0,Mathf.Min(cursor,Duration-.05f));rangeEnd=Mathf.Min(Duration,rangeStart+4);loop=true;}
        if(GUILayout.Button("선택곡 AI 보고서"))ExportSelected();
        EditorGUILayout.EndHorizontal();
        EditorGUI.BeginChangeCheck();
        float t=EditorGUILayout.Slider("재생 위치 "+Stamp(cursor),cursor,0,Duration);
        if(EditorGUI.EndChangeCheck()){Stop();cursor=t;viewStart=Mathf.Clamp(cursor-viewSeconds*.3f,0,Mathf.Max(0,Duration-viewSeconds));}
        viewSeconds=EditorGUILayout.Slider("표시 구간 (초)",viewSeconds,1,Mathf.Max(1,Mathf.Min(30,Duration)));
        viewStart=EditorGUILayout.Slider("타임라인 시작",viewStart,0,Mathf.Max(0,Duration-viewSeconds));
        DrawTimeline(GUILayoutUtility.GetRect(700,352,GUILayout.ExpandWidth(true)));
        if(selected!=null)EditorGUILayout.HelpBox("#"+selected.id+" "+selected.kind+" "+selected.endpoint+" · "+Stamp(selected.seconds)+" · "+
            (selected.matched?"최근접 온셋 "+Stamp(selected.onsetSeconds)+" / "+selected.deltaMs.ToString("+0.0;-0.0;0.0")+" ms / 강도 "+selected.strength.ToString("0.00"):"±150ms 내 검출점 없음"),MessageType.None);
        EditorGUILayout.LabelField("민트=L · 분홍=R · 노랑=W · 양수 오차=노트가 늦음. 최근접 온셋은 음악적 정답이 아님.",EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.LabelField("탄막: 옅은 영역=정적 발사~이탈, 진한 영역=모델 위험 구간, 흰 선=공격 이벤트. 미모델은 흰 선만.",EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
    }
    private static void DrawMetrics(string label,Metrics m)
    {
        EditorGUILayout.LabelField(label+" L/R/W "+m.left+"/"+m.right+"/"+m.wheel+" · 최대 1초 판정 "+m.peakEvents1s+
            " · 동일 클릭 연속 "+m.longestSameClickRun+" · 25ms 근접 "+m.within25ms+"/"+m.events+" · 미모델 탄막 "+m.unmodeledAttacks);
    }
    private static void Bar(Rect rect,Color c){if(rect.width>0&&rect.height>0)EditorGUI.DrawRect(rect,c);}
    private void DrawTimeline(Rect area)
    {
        float x0=area.x+86,w=Mathf.Max(1,area.width-88),end=viewStart+viewSeconds;
        Func<float,float> X=t=>x0+(t-viewStart)/viewSeconds*w;
        Action<float,float,float,float,Color> span=(a,b,y,h,c)=>{
            float l=Mathf.Clamp(X(a),x0,x0+w),r=Mathf.Clamp(X(b),x0,x0+w);
            Bar(new Rect(l,area.y+y,r-l,h),c);
        };
        if(Event.current.type==EventType.MouseDown&&area.Contains(Event.current.mousePosition)&&Event.current.mousePosition.x>=x0)
        {
            Stop();cursor=Mathf.Clamp(viewStart+(Event.current.mousePosition.x-x0)/w*viewSeconds,0,Duration);
            var rows=Event.current.mousePosition.y-area.y>=282&&report.candidateEvents!=null?report.candidateEvents:report.originalEvents;
            selected=rows.OrderBy(v=>Mathf.Abs(v.seconds-cursor)).FirstOrDefault();
            if(selected!=null&&Mathf.Abs(selected.seconds-cursor)>.15f)selected=null;
            Event.current.Use();Repaint();
        }
        if(Event.current.type!=EventType.Repaint)return;
        Bar(area,new Color(.12f,.13f,.17f));
        string[] labels={"파형","스펙트럼","온셋","기존 L/R/W","기존 탄막","후보 L/R/W","후보 탄막"};
        float[] ys={26,80,195,235,265,282,312};
        for(int i=0;i<labels.Length;i++)GUI.Label(new Rect(area.x+4,area.y+ys[i],82,20),labels[i],EditorStyles.whiteMiniLabel);
        float dt=report.spectrumFrameSeconds;
        if(dt>0&&A.spectrumDb!=null)
        {
            int start=Mathf.Clamp(Mathf.FloorToInt(viewStart/dt),0,A.waveformMin.Length-1),last=Mathf.Min(A.waveformMin.Length,Mathf.CeilToInt(end/dt));
            int stride=Mathf.Max(1,Mathf.CeilToInt((last-start)/w));
            for(int i=start;i<last;i+=stride)
            {
                float l=Mathf.Max(x0,X(i*dt)),r=Mathf.Min(x0+w,X((i+stride)*dt));if(r<=l)continue;
                float low=0,high=0;
                for(int j=i;j<Math.Min(last,i+stride);j++){low=Mathf.Min(low,A.waveformMin[j]);high=Mathf.Max(high,A.waveformMax[j]);}
                Bar(new Rect(l,area.y+53-high*24,r-l,Mathf.Max(1,(high-low)*24)),new Color(.68f,.73f,.85f));
                for(int b=0;b<A.spectrumBands;b++)
                {
                    float value=-100f;
                    for(int j=i;j<Math.Min(last,i+stride);j++)value=Mathf.Max(value,A.spectrumDb[j*A.spectrumBands+b]);
                    float h=108f/A.spectrumBands;
                    Bar(new Rect(l,area.y+188-(b+1)*h,r-l,h),Color.Lerp(new Color(.12f,.13f,.17f),new Color(.96f,.64f,.38f),Mathf.Clamp01((value+85)/65f)));
                }
            }
        }
        foreach(var b in A.beats)if(b.seconds>=viewStart&&b.seconds<=end)
            Bar(new Rect(X(b.seconds),area.y+20,1,310),b.observed?new Color(.4f,.8f,.7f,.24f):new Color(.8f,.8f,.8f,.10f));
        for(float t=Mathf.Ceil(viewStart);t<=end;t++)
        {
            GUI.Label(new Rect(X(t),area.y,60,20),t.ToString("0")+"s",EditorStyles.whiteMiniLabel);
            Bar(new Rect(X(t),area.y+20,1,310),new Color(1,1,1,.10f));
        }
        foreach(var o in A.onsets)if(o.seconds>=viewStart&&o.seconds<=end)
            Bar(new Rect(X(o.seconds),area.y+225-26*o.strength,2,26*o.strength),new Color(Mathf.Clamp01(o.high+.2f),Mathf.Clamp01(o.low+.2f),Mathf.Clamp01(o.middle+.2f)));
        DrawNotes(report.original,235,span);DrawAttacks(report.originalAttacks,265,span);
        if(report.candidate!=null){DrawNotes(report.candidate,282,span);DrawAttacks(report.candidateAttacks,312,span);}
        if(loop)span(rangeStart,rangeEnd,332,6,new Color(.4f,.7f,1f,.6f));
        if(cursor>=viewStart&&cursor<=end)Bar(new Rect(X(cursor),area.y+18,2,320),Color.white);
    }
    private static void DrawNotes(MouseModeChartData d,float y,Action<float,float,float,float,Color> draw)
    {
        foreach(var n in d.notes??new List<MouseModeChartNote>())
        {
            if(n==null)continue;
            float t=Sec(d,n.beat);
            if(n.kind==MouseModeNoteKind.Wheel)draw(t,Sec(d,n.endBeat),y+20,8,Wheel);
            else draw(t-.012f,t+.012f,y+(n.kind==MouseModeNoteKind.Left?0:10),8,n.kind==MouseModeNoteKind.Left?Left:Right);
        }
    }
    private static void DrawAttacks(List<Attack> attacks,float y,Action<float,float,float,float,Color> draw)
    {
        if(attacks==null)return;
        foreach(var a in attacks)
        {
            if(a.status=="MODELED_20MS")
            {
                draw(a.firstLaunch,a.lastExit,y,12,new Color(.8f,.35f,.4f,.25f));
                draw(a.firstDanger,a.lastDanger,y,12,new Color(.95f,.4f,.45f,.7f));
            }
            draw(a.markerSeconds-.01f,a.markerSeconds+.01f,y,12,Color.white);
        }
    }
    private static string NewFolder()
    {
        string folder=Path.Combine(Root,DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(folder);return folder;
    }
    private static void WriteReport(string folder,Report r)
    {
        var a=r.analysis;
        using(var writer=new StreamWriter(Path.Combine(folder,r.spectrumFile),false,new UTF8Encoding(false)))
        {
            writer.WriteLine("seconds,wave_min,wave_max,rms_peak,novelty_peak,"+string.Join(",",Enumerable.Range(0,a.spectrumBands).Select(b=>"db_"+b)));
            for(int i=0;i<a.waveformMin.Length;i++)
            {
                int first=i*a.spectrumStride,last=Math.Min(a.rmsFrames.Length,first+a.spectrumStride);float rms=0,novelty=0;
                for(int j=first;j<last;j++){rms=Mathf.Max(rms,a.rmsFrames[j]);novelty=Mathf.Max(novelty,a.noveltyFrames[j]);}
                var line=new StringBuilder();
                line.Append(F(i*r.spectrumFrameSeconds)).Append(',').Append(F(a.waveformMin[i])).Append(',').Append(F(a.waveformMax[i])).Append(',').Append(F(rms)).Append(',').Append(F(novelty));
                for(int b=0;b<a.spectrumBands;b++)line.Append(',').Append(F(a.spectrumDb[i*a.spectrumBands+b]));
                writer.WriteLine(line.ToString());
            }
        }
        File.WriteAllText(Path.Combine(folder,r.guid+".inspection.json"),JsonUtility.ToJson(r,true),new UTF8Encoding(false));
    }
    private void ExportSelected()
    {
        Stop();
        try
        {
            if(!Fresh())throw new InvalidOperationException("채보/음원/씬 변경됨. 다시 분석하세요.");
            lastFolder=NewFolder();WriteReport(lastFolder,report);
            var m=new Manifest{status="COMPLETE_STATIC",expected=1,completed=1,generatedUtc=DateTime.UtcNow.ToString("o",Inv)};
            m.reports.Add(report.guid+".inspection.json");
            File.WriteAllText(Path.Combine(lastFolder,"manifest.json"),JsonUtility.ToJson(m,true),new UTF8Encoding(false));
            notice="선택곡 보고서 저장: "+lastFolder;
        }
        catch(Exception ex){notice=ex.Message;Debug.LogException(ex);}
    }
    private static List<MouseModeChartAsset> AuditSongs()
    {
        var songs=RuruAudioChartRebuild.CurrentSongs();
        if(songs.Count==0)throw new InvalidOperationException("일반 수록곡 없음");
        var tutorial=AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>("Assets/MouseMode/ChartSystem/Charts/TUTORIAL_MOUSE.asset");
        if(tutorial==null||tutorial.data==null||tutorial.song==null)throw new InvalidOperationException("Tutorial chart/audio missing.");
        if(!songs.Contains(tutorial))songs.Insert(0,tutorial);
        return songs;
    }
    private static Manifest ExportAudit(string folder,bool interactive)
    {
        Directory.CreateDirectory(folder);
        var m=new Manifest{generatedUtc=DateTime.UtcNow.ToString("o",Inv),commit=Environment.GetEnvironmentVariable("GITHUB_SHA")??"LOCAL_CHECKOUT",unityVersion=Application.unityVersion};
        string manifestPath=Path.Combine(folder,"manifest.json");
        try
        {
            var songs=AuditSongs();m.expected=songs.Count;
            for(int i=0;i<songs.Count;i++)
            {
                if(interactive&&EditorUtility.DisplayCancelableProgressBar("전곡 정밀 분석",songs[i].displayTitle+" ("+(i+1)+"/"+songs.Count+")",i/(float)songs.Count))break;
                try
                {
                    var r=Analyze(songs[i]);WriteReport(folder,r);m.reports.Add(r.guid+".inspection.json");m.completed++;
                    Debug.Log("RURU_AUDIO_SYNC "+r.songId+" "+JsonUtility.ToJson(r.noteSync)+" release "+JsonUtility.ToJson(r.releaseSync));
                }
                catch(Exception ex){m.errors.Add(songs[i].name+": "+ex.ToString());Debug.LogWarning(ex.ToString());}
            }
        }
        catch(Exception ex){m.errors.Add(ex.ToString());}
        finally
        {
            if(interactive)EditorUtility.ClearProgressBar();
            m.status=m.expected>0&&m.completed==m.expected&&m.errors.Count==0?"COMPLETE_STATIC":"PARTIAL_OR_ERROR";
            File.WriteAllText(manifestPath,JsonUtility.ToJson(m,true),new UTF8Encoding(false));
        }
        return m;
    }
    private void ExportAll()
    {
        Stop();
        try
        {
            lastFolder=NewFolder();var m=ExportAudit(lastFolder,true);
            notice="보고서 "+m.completed+"/"+m.expected+"곡 · "+m.status+" · "+lastFolder;
        }
        catch(Exception ex){notice=ex.Message;Debug.LogException(ex);}
    }
    // Unity -batchmode -nographics -projectPath . -executeMethod RuruAudioChartInspector.RunBatchAudit -quit
    public static void RunBatchAudit(){RunBatchAuditCore(false);}
    public static void RunBatchAuditAndVerifyAuthoredTiming(){RunBatchAuditCore(true);}
    private static void RunBatchAuditCore(bool verify)
    {
        string folder=Environment.GetEnvironmentVariable("RURU_AUDIO_AUDIT_DIR");
        if(string.IsNullOrWhiteSpace(folder))folder=Path.Combine("artifacts","audio-sync");
        // A unique subfolder prevents a stale report from being mistaken for this run.
        folder=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
        var m=ExportAudit(folder,false);
        if(m.status!="COMPLETE_STATIC")throw new InvalidOperationException("Audio audit incomplete: "+folder+" "+string.Join("; ",m.errors));
        Debug.Log("RURU_AUDIO_SYNC_COMPLETE "+folder+" "+m.completed+"/"+m.expected);
        if(!verify)return;
        // This is an authoring gate, not the player's 80/105/130ms judgment.
        // Allow at most one analysis hop plus floating-point tolerance.
        var problems=new List<string>();
        foreach(string file in m.reports)
        {
            var report=JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(folder,file)));
            float limit=1000f*report.analysis.hopSamples/report.analysis.sampleRate+.2f;
            var bad=report.originalEvents.Where(e=>!e.matched||Mathf.Abs(e.deltaMs)>limit).ToList();
            var release=report.releaseEvidence.Where(e=>e.pellets>0||e.status=="SPECIAL_FIRE_CUE").ToList();
            var badRelease=release.Where(e=>!e.matched||Mathf.Abs(e.deltaMs)>limit).ToList();
            Debug.Log("RURU_AUTHORED_TIMING "+report.songId+" events="+report.originalEvents.Count+" off="+bad.Count+" cues="+release.Count+" off="+badRelease.Count+" limitMs="+limit);
            if(bad.Count>0||badRelease.Count>0)
                problems.Add(report.songId+" notes="+bad.Count+" cues="+badRelease.Count);
        }
        if(problems.Count>0)throw new InvalidOperationException("Authored timing exceeds one PCM analysis hop: "+string.Join("; ",problems));
    }
    public static void RunSyntheticChecks()
    {
        const int rate=24000;var pcm=new float[rate*2];
        for(int i=0;i<pcm.Length;i++)pcm[i]=.4f*Mathf.Sin(2*Mathf.PI*1000*i/rate);
        var d=new MouseModeChartData{bpm=120f};
        d.notes.Add(new MouseModeChartNote{id=1,kind=MouseModeNoteKind.Left,beat=1});
        d.notes.Add(new MouseModeChartNote{id=2,kind=MouseModeNoteKind.Wheel,beat=2,endBeat=3});
        var a=RuruAudioChartAnalysis.AnalyzePcm(pcm,rate,d,true);
        if(a.spectrumBands!=32||a.spectrumDb.Length!=a.waveformMin.Length*a.spectrumBands||a.waveformMax.Max()<.3f)
            throw new Exception("PCM spectrum/waveform invalid");
        var rows=BuildEvents(d,a);
        if(rows.Count!=3||Mathf.Abs(rows[0].seconds-.5f)>.00001f||Mathf.Abs(rows[2].seconds-1.5f)>.00001f)
            throw new Exception("Chart timing or wheel endpoints invalid");
        var summary=Summarize(new[]{new EventRow{matched=true,deltaMs=-20,strength=.5f},new EventRow{matched=true,deltaMs=40,strength=1},new EventRow{matched=false}});
        if(summary.events!=3||summary.matched!=2||summary.within25ms!=1||summary.within50ms!=2||summary.unmatched!=1||Mathf.Abs(summary.medianSignedMs-10)>.001f||Mathf.Abs(summary.within50Fraction-2f/3f)>.001f)throw new Exception("Sync summary denominator/sign invalid");
        int band=Enumerable.Range(0,a.spectrumBands).OrderByDescending(b=>a.spectrumDb[20*a.spectrumBands+b]).First();
        if(a.spectrumEdgesHz[band]>1000||a.spectrumEdgesHz[band+1]<1000)throw new Exception("1 kHz band mismatch");
    }
}
#endif
