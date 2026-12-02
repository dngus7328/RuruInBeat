#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using LuluInBeat.MouseMode.ChartSystem;
using Analysis=RuruAudioChartAnalysis.Analysis;
using Onset=RuruAudioChartAnalysis.Onset;
using Pellet=MouseModeBulletPatternLibrary.Pellet;

// Data-only editor pipeline. Production charts are never changed by analysis.
// Only an explicit Apply click replaces notes/attacks, with a recoverable backup.
public sealed class RuruAudioChartRebuild : EditorWindow
{
    private const string ScenePath="Assets/Scene/Mouse.unity";
    private const string CatalogPath="Assets/Resources/SongSelectChartCatalog.asset";
    private const string Root="Reports/AudioChartRebuild";
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;

    [Serializable] public sealed class NoteEvidence
    {
        public int id;
        public string kind, musicalBasis;
        public float seconds,endSeconds,strength;
    }
    [Serializable] public sealed class PathPoint
    {
        public float seconds,x,y;
    }
    [Serializable] public sealed class AttackEvidence
    {
        public string patternId;
        public float beat,anchorSeconds,firstLaunch,firstDanger,lastDanger,lastExit,warningSeconds;
        public float modeledTravel,minimumClearance,peakRhythmRate;
        public int pellets,peakActivePellets,notesDuringDanger;
        public List<PathPoint> route=new List<PathPoint>();
        public List<PathPoint> narrowRoute=new List<PathPoint>();
    }
    [Serializable] public sealed class Candidate
    {
        public string assetPath,guid,originalDataHash,audioHash,sceneHash,analysisFile;
        public string songId,title,status;
        public int level,oldNotes,oldAttacks,noteCount,wheelCount,attackCount,positionDrops;
        public float peakNps,peakFourSecondNps,minimumInterval,peakNpsDuringDanger;
        public bool ready;
        public MouseModeChartData data;
        public List<NoteEvidence> notes=new List<NoteEvidence>();
        public List<AttackEvidence> attacks=new List<AttackEvidence>();
        public List<string> warnings=new List<string>();
    }
    [Serializable] public sealed class Backup
    {
        public string guid,appliedDataHash;
        public MouseModeChartData original;
    }
    private sealed class Gesture
    {
        public float time,end,score;
        public MouseModeNoteKind kind;
        public string basis;
        public Onset onset;
    }
    private sealed class Profile
    {
        public float gap,threshold,dodgeGap,attackInterval,flightSeconds,cadenceSeconds,moveFraction,margin,reaction;
        public int waves,spokes;
        public static Profile For(int level)
        {
            // Authoring bounds, not a mathematical level conversion.
            if(level<=4)return new Profile{gap=.32f,threshold=.48f,dodgeGap=.54f,attackInterval=10.2f,flightSeconds=1.72f,cadenceSeconds=.66f,waves=3,spokes=7,moveFraction=.55f,margin=22f,reaction=.70f};
            if(level<=5)return new Profile{gap=.28f,threshold=.43f,dodgeGap=.48f,attackInterval=9.5f,flightSeconds=1.62f,cadenceSeconds=.59f,waves=4,spokes=9,moveFraction=.58f,margin=20f,reaction=.65f};
            if(level<=8)return new Profile{gap=.22f,threshold=.33f,dodgeGap=.40f,attackInterval=8.8f,flightSeconds=1.53f,cadenceSeconds=.53f,waves=4,spokes=11,moveFraction=.64f,margin=17f,reaction=.58f};
            if(level<=9)return new Profile{gap=.185f,threshold=.29f,dodgeGap=.36f,attackInterval=8.1f,flightSeconds=1.46f,cadenceSeconds=.47f,waves=5,spokes=11,moveFraction=.67f,margin=16f,reaction=.54f};
            if(level<=13)return new Profile{gap=.145f,threshold=.19f,dodgeGap=.32f,attackInterval=7.6f,flightSeconds=1.39f,cadenceSeconds=.40f,waves=6,spokes=15,moveFraction=.73f,margin=13f,reaction=.48f};
            return new Profile{gap=.135f,threshold=.15f,dodgeGap=.29f,attackInterval=7.0f,flightSeconds=1.34f,cadenceSeconds=.35f,waves=6,spokes=17,moveFraction=.76f,margin=12f,reaction=.45f};
        }
    }

    private sealed class Geometry
    {
        public Vector2 field;
        public Rect move;
        public float diameter,good,lead,hitRadius,bulletRadius,renderRadius,speed;
        public Geometry Narrow()
        {
            // Additional conservative screen-space stress scenario, not a
            // promise about a specific physical monitor or device.
            const float s=.84f;
            return new Geometry{field=field*s,move=new Rect(move.position*s,move.size*s),
                diameter=diameter,good=good,lead=lead,hitRadius=hitRadius,bulletRadius=bulletRadius,
                renderRadius=renderRadius,speed=speed};
        }
    }
    private sealed class Segment
    {
        public Vector2 a,b;
        public Rect bounds;
    }
    private sealed class Flight
    {
        public float start,firstDanger=float.PositiveInfinity,lastDanger,lastExit;
        public int pelletCount,peak;
        public readonly List<List<Segment>> frames=new List<List<Segment>>();
    }
    private sealed class Route
    {
        public float distance,clearance;
        public List<PathPoint> points;
    }
    private const float Step=.02f;
    private const int Substeps=6;
    private Vector2 scroll;
    private string lastMessage="";
    private readonly List<Candidate> candidates=new List<Candidate>();
    private readonly HashSet<string> selected=new HashSet<string>();

    [MenuItem("Tools/Ruru In Beat/채보·탄막 오디오 재제작")]
    public static void Open()
    {
        GetWindow<RuruAudioChartRebuild>("오디오 채보 재제작");
    }
    private void OnEnable(){LoadCandidates();}
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("실제 AudioClip PCM → 온셋/BPM/비트 배열 → 리듬 후보 → 탄막 궤적/안전 경로 검사. 기존 차트는 생성 단계에서 변경되지 않습니다.",MessageType.Info);
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if(GUILayout.Button("일반 수록곡 전체 분석 + 채보·탄막 생성",GUILayout.Height(35)))
                GenerateAll();
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("보고서 다시 불러오기"))LoadCandidates();
                if(GUILayout.Button("보고서 폴더 열기"))
                {
                    Directory.CreateDirectory(Root);EditorUtility.RevealInFinder(Path.GetFullPath(Root));
                }
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var c in candidates.OrderBy(x=>x.level))
            {
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    bool value=selected.Contains(c.guid);
                    bool next=EditorGUILayout.ToggleLeft("Lv."+c.level+"  "+c.title+"  ("+c.status+")",value);
                    if(next)selected.Add(c.guid);else selected.Remove(c.guid);
                    EditorGUILayout.LabelField("노트 "+c.oldNotes+" → "+c.noteCount+" (휠 "+c.wheelCount+") / 공격 "+c.oldAttacks+" → "+c.attackCount);
                    EditorGUILayout.LabelField("1초 최대 "+c.peakNps.ToString("0.0")+" / 4초 최대 평균 "+c.peakFourSecondNps.ToString("0.0")+" / 회피 중 최대 "+c.peakNpsDuringDanger.ToString("0.0"));
                    foreach(string warning in c.warnings)EditorGUILayout.HelpBox(warning,MessageType.Warning);
                    if(GUILayout.Button("분석·후보 JSON 위치 보기"))
                        EditorUtility.RevealInFinder(Path.GetFullPath(CandidatePath(c.guid)));
                }
            }
            EditorGUILayout.EndScrollView();
            using(new EditorGUI.DisabledScope(!candidates.Any(c=>selected.Contains(c.guid)&&c.ready)))
                if(GUILayout.Button("선택한 검토용 후보를 실제 차트에 적용",GUILayout.Height(32)))ApplySelected();
            if(GUILayout.Button("백업 JSON으로 원래 차트 복구"))Restore();
        }
        if(!string.IsNullOrEmpty(lastMessage))EditorGUILayout.HelpBox(lastMessage,MessageType.None);
    }

    private static string CandidatePath(string guid)=>Path.Combine(Root,guid+".candidate.json");
    private static string AnalysisPath(string guid)=>Path.Combine(Root,guid+".analysis.json");
    private static string Hash(string s)
    {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();
    }
    public static string DataHash(MouseModeChartData data)=>Hash(JsonUtility.ToJson(data));
    public static string SceneHash()=>Hash(File.ReadAllText(ScenePath));
    private static MouseModeChartData Clone(MouseModeChartData data)=>JsonUtility.FromJson<MouseModeChartData>(JsonUtility.ToJson(data));

    public static List<MouseModeChartAsset> CurrentSongs()
    {
        var catalog=AssetDatabase.LoadAssetAtPath<SongSelectChartCatalog>(CatalogPath);
        if(catalog==null||catalog.chartFiles==null)throw new InvalidOperationException("선곡 카탈로그 없음.");
        // Mirror the actual single-chart-per-audio selection: prefer MOUSE;
        // tutorial/legacy drafts do not become new normal-song entries.
        var visible=catalog.chartFiles.Where(a=>a!=null&&!a.hideFromSongSelect&&a.song!=null&&a.data!=null&&
            a.data.level>=1&&a.data.level<=15&&a.data.notes!=null&&a.data.notes.Count>0&&
            !string.IsNullOrEmpty(a.data.songId)&&!a.data.songId.StartsWith("TUTORIAL",StringComparison.OrdinalIgnoreCase));
        return visible.GroupBy(a=>a.song).Select(g=>g.OrderByDescending(a=>string.Equals(a.data.difficulty,"MOUSE",StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(a=>a.data.level).ThenBy(a=>AssetDatabase.GetAssetPath(a),StringComparer.Ordinal).First())
            .Where(a=>string.Equals(a.data.difficulty,"MOUSE",StringComparison.OrdinalIgnoreCase))
            .OrderBy(a=>a.data.level).ToList();
    }
    private void LoadCandidates()
    {
        candidates.Clear();selected.Clear();
        if(!Directory.Exists(Root))return;
        foreach(string path in Directory.GetFiles(Root,"*.candidate.json"))
        {
            try
            {
                var c=JsonUtility.FromJson<Candidate>(File.ReadAllText(path));
                if(c==null||string.IsNullOrEmpty(c.guid)||c.data==null)continue;
                candidates.Add(c);if(c.ready)selected.Add(c.guid);
            }
            catch(Exception e){Debug.LogWarning("[Audio Chart] "+path+": "+e.Message);}
        }
    }

    private void GenerateAll()
    {
        Directory.CreateDirectory(Root);
        var summary=new List<string>{"songId,level,independentBpm,beatObservedFraction,onsets,oldNotes,notes,wheels,oldAttacks,attacks,peakNps,peakDangerNps,status"};
        int success=0,failed=0;
        try
        {
            Geometry geometry=ReadGeometry();
            var songs=CurrentSongs();
            if(songs.Count==0)throw new InvalidOperationException("일반 수록곡 없음.");
            string sceneHash=SceneHash();
            for(int i=0;i<songs.Count;i++)
            {
                var a=songs[i];string path=AssetDatabase.GetAssetPath(a),guid=AssetDatabase.AssetPathToGUID(path);
                if(EditorUtility.DisplayCancelableProgressBar("오디오 채보 분석",a.displayTitle+" ("+(i+1)+"/"+songs.Count+")",i/(float)songs.Count))break;
                // A failed regeneration must not leave an older candidate
                // selectable as if it had passed the latest analysis.
                if(File.Exists(CandidatePath(guid)))File.Delete(CandidatePath(guid));
                if(File.Exists(AnalysisPath(guid)))File.Delete(AnalysisPath(guid));
                try
                {
                    Analysis analysis=RuruAudioChartAnalysis.AnalyzeAsset(a);
                    File.WriteAllText(AnalysisPath(guid),JsonUtility.ToJson(analysis,true),new UTF8Encoding(false));
                    Candidate result=Build(a,analysis,geometry,sceneHash);
                    File.WriteAllText(CandidatePath(guid),JsonUtility.ToJson(result,true),new UTF8Encoding(false));
                    float bpm=analysis.bpmCandidates.Count>0?analysis.bpmCandidates[0].bpm:0;
                    summary.Add(string.Join(",",new[]{result.songId,result.level.ToString(),F(bpm),F(analysis.observedBeatFraction),analysis.onsets.Count.ToString(),
                        result.oldNotes.ToString(),result.noteCount.ToString(),result.wheelCount.ToString(),result.oldAttacks.ToString(),
                        result.attackCount.ToString(),F(result.peakNps),F(result.peakNpsDuringDanger),result.status}));
                    if(result.ready)success++;else failed++;
                    Debug.Log("[Audio Chart] "+a.displayTitle+": "+result.status+", "+analysis.onsets.Count+" onsets, "+result.noteCount+" notes, "+result.attackCount+" attacks",a);
                }
                catch(Exception e)
                {
                    failed++;
                    summary.Add(a.data.songId+","+a.data.level+",,,,,,,,,,,ERROR");
                    Debug.LogError("[Audio Chart] "+a.displayTitle+": "+e);
                }
            }
            File.WriteAllLines(Path.Combine(Root,"summary.csv"),summary,new UTF8Encoding(true));
            lastMessage="생성/정적 후보 검사 통과 "+success+"곡, 보류 또는 오류 "+failed+"곡. 실플레이 검수는 별도입니다.";
        }
        catch(Exception e){lastMessage=e.Message;Debug.LogException(e);}
        finally{EditorUtility.ClearProgressBar();LoadCandidates();Repaint();}
    }
    private static string F(float v)=>v.ToString("0.###",Inv);

    [Serializable] public sealed class InspectionAttack
    {
        public string patternId, status;
        public float beat, markerSeconds, firstLaunch, firstDanger, lastDanger, lastExit;
        public int pellets;
    }
    public static List<InspectionAttack> InspectAttackWindows(MouseModeChartData data,float duration)
    {
        var result=new List<InspectionAttack>();
        Geometry geometry=null;string error=null;
        try { geometry=ReadGeometry(); } catch(Exception ex){error=ex.Message;}
        foreach(var attack in data.attacks??new List<MouseModeChartAttack>())
        {
            if(attack==null)continue;
            var row=new InspectionAttack{patternId=attack.patternId,beat=attack.beat,markerSeconds=TimeOf(data,attack.beat),status="UNMODELED"};
            if(geometry==null)row.status="GEOMETRY_BLOCKED: "+error;
            else
            {
                try
                {
                    var f=Trace(data,attack.patternId,attack.beat,geometry,duration);
                    if(f!=null&&!float.IsInfinity(f.firstDanger))
                    {
                        row.status="MODELED_20MS";row.firstLaunch=f.start;row.firstDanger=f.firstDanger;
                        row.lastDanger=f.lastDanger;row.lastExit=f.lastExit;row.pellets=f.pelletCount;
                    }
                }
                catch(Exception ex){row.status="UNMODELED: "+ex.Message;}
            }
            result.Add(row);
        }
        return result;
    }

    private static Geometry ReadGeometry()
    {
        Scene scene=SceneManager.GetSceneByPath(ScenePath);bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        try
        {
            if(scene.isDirty)throw new InvalidOperationException("Mouse 씬의 변경사항을 먼저 저장한 뒤 분석하세요.");
            var roots=scene.GetRootGameObjects();
            var player=roots.Select(x=>x.GetComponentInChildren<MouseModeChartPlayer>(true)).FirstOrDefault(x=>x!=null);
            var director=roots.Select(x=>x.GetComponentInChildren<MouseModeBulletDirector>(true)).FirstOrDefault(x=>x!=null);
            var cursor=roots.Select(x=>x.GetComponentInChildren<PinoMouseCursorUI>(true)).FirstOrDefault(x=>x!=null);
            if(player==null||director==null||cursor==null)throw new InvalidOperationException("Mouse 씬 판정/탄막/피노 참조 없음.");
            var so=new SerializedObject(player);var d=new SerializedObject(director);var p=new SerializedObject(cursor);
            var note=so.FindProperty("noteLayer").objectReferenceValue as RectTransform;
            var bullet=director.transform as RectTransform;
            var movement=p.FindProperty("movementArea").objectReferenceValue as RectTransform;
            var pino=cursor.transform as RectTransform;
            var hit=d.FindProperty("pinoHitbox").objectReferenceValue as CircleCollider2D;
            if(note==null||bullet==null||movement==null||pino==null||hit==null||!hit.enabled)
                throw new InvalidOperationException("노트/피노 이동 영역/실제 충돌체 참조 없음.");
            Rect b=ReferenceRect(bullet),n=ReferenceRect(note),m=ReferenceRect(movement),pin=ReferenceRect(pino);
            if(Vector2.Distance(n.size,b.size)>1f||Vector2.Distance(n.center,b.center)>1f)
                throw new InvalidOperationException("NoteLayer/BulletLayer의 기준 좌표가 다릅니다. 검수 모델을 먼저 갱신하세요.");
            Vector2 size=m.size-pin.size;
            if(size.x<100||size.y<100)throw new InvalidOperationException("피노 이동 영역이 너무 작습니다.");
            Vector2 center=m.center-b.center+hit.offset;
            // Keep route within the actual clamped movement region, with
            // extra edge reserve even after the runtime pivot is centered.
            var move=new Rect(center-size*.5f+Vector2.one*18f,size-Vector2.one*36f);
            float visible=Mathf.Clamp(d.FindProperty("bulletSize").floatValue*Mathf.Clamp(b.height/450f,.82f,1.15f),24f,38f)*.77f;
            return new Geometry{field=b.size,move=move,diameter=so.FindProperty("noteSize").floatValue*so.FindProperty("noteVisualScale").floatValue,
                good=so.FindProperty("goodWindow").floatValue,
                lead=Mathf.Max(2.8f,so.FindProperty("approachTravelSeconds").floatValue),
                hitRadius=hit.radius,bulletRadius=visible*.24f,renderRadius=visible*.5f,
                speed=p.FindProperty("maxMoveSpeed").floatValue};
        }
        finally{if(opened&&scene.IsValid())EditorSceneManager.CloseScene(scene,true);}
    }
    private static Rect ReferenceRect(RectTransform rect)
    {
        Canvas canvas=rect.GetComponentInParent<Canvas>();
        if(canvas==null)throw new InvalidOperationException("Canvas 없음: "+rect.name);
        var scaler=canvas.GetComponent<CanvasScaler>();
        if(scaler==null)throw new InvalidOperationException("CanvasScaler 없음.");
        var chain=new List<RectTransform>();
        for(Transform t=rect;t!=canvas.transform;t=t.parent)
        {
            if(t==null||!(t is RectTransform))throw new InvalidOperationException("Canvas 계층 불일치.");
            chain.Add((RectTransform)t);
        }
        chain.Reverse();
        Rect current=new Rect(-scaler.referenceResolution*.5f,scaler.referenceResolution);
        foreach(RectTransform t in chain)
        {
            if(t.localRotation!=Quaternion.identity||Vector3.Distance(t.localScale,Vector3.one)>.001f)
                throw new InvalidOperationException("회전 또는 배율이 적용된 플레이 영역: "+t.name);
            Vector2 anchorSpan=t.anchorMax-t.anchorMin;
            Vector2 size=Vector2.Scale(current.size,anchorSpan)+t.sizeDelta;
            Vector2 anchor=current.min+Vector2.Scale(current.size,t.anchorMin+Vector2.Scale(anchorSpan,t.pivot));
            Vector2 min=anchor+t.anchoredPosition-Vector2.Scale(size,t.pivot);
            current=new Rect(min,size);
        }
        return current;
    }

    private static Candidate Build(MouseModeChartAsset source,Analysis analysis,Geometry g,string sceneHash)
    {
        string assetPath=AssetDatabase.GetAssetPath(source),guid=AssetDatabase.AssetPathToGUID(assetPath);
        var result=new Candidate{assetPath=assetPath,guid=guid,originalDataHash=DataHash(source.data),audioHash=analysis.audioDependencyHash,
            sceneHash=sceneHash,analysisFile=AnalysisPath(guid),songId=source.data.songId,title=MouseModeSongSelection.DisplayTitle(source),
            level=source.data.level,oldNotes=source.data.notes.Count,oldAttacks=source.data.attacks!=null?source.data.attacks.Count:0,
            data=Clone(source.data),status="REVIEW_REQUIRED"};
        if(analysis.onsets.Count<10||analysis.beats.Count<4)
        {
            result.warnings.Add("충분한 실제 온셋/비트 증거 없음. 원본 유지.");return result;
        }
        if(analysis.observedBeatFraction<.25f)
            result.warnings.Add("관측 비트 비율 낮음: 기존 변속 맵과 독립 BPM 후보를 청취 대조할 것. 온셋 시각은 그대로 사용.");
        var profile=Profile.For(result.level);
        var gestures=MakeRhythm(source.data,analysis,profile);
        // Original tempo metadata stays intact; raw onset seconds are
        // converted using the same piecewise mapping as the runtime.
        result.data.notes=new List<MouseModeChartNote>();result.data.attacks=new List<MouseModeChartAttack>();
        PlanAttacks(result,analysis,g,gestures,profile);
        ThinDodgeWindows(gestures,result.attacks,profile);
        PlaceNotes(result,gestures,g);
        Measure(result);
        bool valid=Validate(result,analysis.duration,profile)&&ValidateGeometry(result,g);
        result.ready=valid&&result.attackCount>=Math.Max(3,Mathf.FloorToInt(result.oldAttacks*.35f))&&
            result.noteCount>=Mathf.Max(16,Mathf.FloorToInt(result.oldNotes*(result.level>=13?.62f:.52f)));
        if(!result.ready)result.warnings.Add("원본 대비 밀도/공격 수 또는 정적 안전 기준 부족: 자동 적용 금지.");
        if(result.positionDrops>0)result.warnings.Add("최대 접근 시간에서 본체 겹침 방지를 위해 "+result.positionDrops+"개 후보 제외.");
        result.status=result.ready?"STATIC_CANDIDATE":"REVIEW_REQUIRED";
        result.warnings.Add("실제 음원 청취·Unity 플레이·사람의 난이도/재미 검증 전입니다. 기존 기록은 유지되므로 개정 전후 점수 비교에는 주의하세요.");
        return result;
    }

    private static float TimeOf(MouseModeChartData c,float beat)=>(float)MouseModeChartTiming.BeatToSeconds(c,beat);
    private static float BeatOf(MouseModeChartData c,float time)=>(float)MouseModeChartTiming.SecondsToBeat(c,time);
    private static bool Conflicts(Gesture a,Gesture b,float gap)=>a.time<b.end+gap&&b.time<a.end+gap;

    private static List<Gesture> MakeRhythm(MouseModeChartData old,Analysis a,Profile p)
    {
        var output=new List<Gesture>();
        var originalTimes=old.notes.Where(n=>n!=null).Select(n=>TimeOf(old,n.beat)).OrderBy(t=>t).ToArray();
        // Preserve real sustained motifs from the existing human-editable
        // chart only when both endpoints and continued PCM energy support them.
        foreach(var n in old.notes.Where(n=>n!=null&&n.kind==MouseModeNoteKind.Wheel))
        {
            float from=TimeOf(old,n.beat),to=TimeOf(old,n.endBeat);
            var start=RuruAudioChartAnalysis.Nearest(a,from,.09f);
            var end=RuruAudioChartAnalysis.Nearest(a,to,.09f);
            if(start==null||end==null||start.seconds<.40f||end.seconds>a.duration-.18f)continue;
            float len=end.seconds-start.seconds;
            if(len<.55f||len>3.3f)continue;
            float local=RuruAudioChartAnalysis.MeanRms(a,Mathf.Max(0,from-.4f),Mathf.Min(a.duration,to+.4f));
            float sustained=RuruAudioChartAnalysis.MeanRms(a,start.seconds+.10f,end.seconds-.10f);
            if(sustained<Mathf.Max(.0001f,local*.55f))continue;
            // Every interior quarter must contain energy; no wheel across silence.
            bool continuous=true;
            for(int q=0;q<4;q++)
            {
                float u=start.seconds+len*q/4,v=start.seconds+len*(q+1)/4;
                if(RuruAudioChartAnalysis.MeanRms(a,u,v)<local*.28f)continuous=false;
            }
            if(!continuous)continue;
            var gesture=new Gesture{time=start.seconds,end=end.seconds,kind=MouseModeNoteKind.Wheel,
                score=Mathf.Max(.75f,(start.strength+end.strength)*.5f),onset=start,basis="PCM onset endpoints + sustained RMS + original wheel motif"};
            if(!output.Any(x=>Conflicts(x,gesture,p.gap)))output.Add(gesture);
        }

        var potential=new List<Gesture>();
        foreach(var o in a.onsets)
        {
            if(o.seconds<.40f||o.seconds>a.duration-.18f)continue;
            float beat=BeatOf(old,o.seconds);
            float localPeriod=(float)MouseModeChartTiming.SecondsPerBeatAt(old,beat);
            float musicalError=Mathf.Abs(beat-Mathf.Round(beat*4f)/4f)*localPeriod;
            bool anchor=NearSorted(originalTimes,o.seconds,.060f);
            // Do not snap swung/triplet/offbeat transients to a made-up grid.
            // The existing map and motif are only preference bonuses.
            float score=o.strength+(anchor?.20f:0)+(musicalError<=.033f?.12f:0);
            if(score<p.threshold)continue;
            var kind=o.low>=Mathf.Max(o.high*.83f,o.middle*.66f)?MouseModeNoteKind.Left:MouseModeNoteKind.Right;
            potential.Add(new Gesture{time=o.seconds,end=o.seconds,score=score,kind=kind,onset=o,
                basis=anchor?"PCM onset near original motif":"PCM spectral-flux onset"});
        }
        // Strongest measured accents first, then enforce spacing.
        // The spacing rule is global, including wheels and section edges.
        foreach(var note in potential.OrderByDescending(x=>x.score).ThenBy(x=>x.time))
            if(!output.Any(x=>Conflicts(x,note,p.gap)))output.Add(note);
        output.Sort((x,y)=>x.time.CompareTo(y.time));

        // Rapid same-band runs on high charts may use alternating hands;
        // preserve two- or four-note rhythmic grouping, never random toggles.
        if(old.level>=8)
        {
            int streak=1;
            for(int i=1;i<output.Count;i++)
            {
                var last=output[i-1];var current=output[i];
                if(current.kind==MouseModeNoteKind.Wheel||last.kind==MouseModeNoteKind.Wheel||current.time-last.end>.28f){streak=1;continue;}
                if(current.kind==last.kind)
                {
                    streak++;
                    if(streak>=3)
                    {
                        current.kind=current.kind==MouseModeNoteKind.Left?MouseModeNoteKind.Right:MouseModeNoteKind.Left;
                        current.basis+=" / grouped rapid alternation";streak=1;
                    }
                }
                else streak=1;
            }
        }
        return output;
    }
    private static bool NearSorted(float[] values,float value,float radius)
    {
        int i=Array.BinarySearch(values,value);if(i>=0)return true;i=~i;
        return (i<values.Length&&Mathf.Abs(values[i]-value)<=radius)||(i>0&&Mathf.Abs(values[i-1]-value)<=radius);
    }

    private static string Pattern(MouseModeChartData data,Profile p,int motif,int variant,float seconds)
    {
        string[] family=data.songId.StartsWith("BOOTBEAT",StringComparison.Ordinal)?new[]{"boot_pulse","boot_answer","boot_sync"}:
            data.songId=="popn_dash"?new[]{"pop_twinfan","pop_echo","pop_ribbon","pop_pendulum","pop_pinwheel","pop_seedflower"}:
            data.songId=="FullBandHit_MOUSE"?new[]{"fh_beat","fh_curtain","fh_cross","fh_sweep","fh_orbit","fh_comet"}:
            new[]{"mix_arc","mix_cross","mix_ribbon","mix_echo","mix_comet","mix_sweep"};
        float beat=BeatOf(data,seconds);
        float period=(float)MouseModeChartTiming.SecondsPerBeatAt(data,beat);
        int phrase=1+(motif+variant)%6;
        int waves=Math.Max(2,p.waves-(variant>=3?1:0));
        int spokes=Math.Max(7,p.spokes-(variant>=4?2:0));
        float cadence=Mathf.Clamp(p.cadenceSeconds/period,.75f,4f);
        float flight=Mathf.Clamp((p.flightSeconds+(variant>=3?.17f:0))/period,3f,9f);
        float source=motif%3==0?.36f:motif%3==1?.64f:.5f;
        return family[(motif+variant)%family.Length]+"|choreo=1|phrase="+phrase+"|waves="+waves+
            "|spokes="+spokes+"|cadence="+F(cadence)+"|flight="+F(flight)+"|source="+F(source)+"|flip="+(motif%2);
    }

    private static void PlanAttacks(Candidate c,Analysis a,Geometry g,List<Gesture> notes,Profile p)
    {
        float next=1f;int motif=0;
        while(next<a.duration-4f)
        {
            // Candidate impact anchors are measured musical onsets near
            // observed beats; weak/estimated beats cannot invent an attack.
            var anchors=a.beats.Where(b=>b.seconds>=next+1.3f&&b.seconds<=next+4.5f&&b.observed)
                .Select(b=>RuruAudioChartAnalysis.Nearest(a,b.seconds,.025f)).Where(o=>o!=null&&o.strength>=.27f).Distinct()
                .OrderBy(o=>LocalLoad(notes,o.seconds-.2f,o.seconds+2.5f)-o.strength*1.6f)
                .Take(4).ToList();
            if(anchors.Count==0)
                anchors=a.onsets.Where(o=>o.seconds>=next+1.5f&&o.seconds<=next+4.5f&&o.strength>=.55f)
                    .OrderBy(o=>LocalLoad(notes,o.seconds-.2f,o.seconds+2.5f)-o.strength*1.6f).Take(3).ToList();
            AttackEvidence accepted=null;
            foreach(var anchor in anchors)
            {
                for(int v=0;v<5;v++)
                {
                    string id=Pattern(c.data,p,motif,v,anchor.seconds);
                    float marker=BeatOf(c.data,anchor.seconds);
                    // pop_* uses launch beats; the other musical families
                    // align the first lower-field crossing to attack.beat.
                    if(!MouseModeBulletPatternLibrary.AlignDanger(id))
                        marker-=MouseModeBulletPatternLibrary.FirstRiskCrossingBeat(id);
                    if(marker<0)continue;
                    Flight flight=Trace(c.data,id,marker,g,a.duration);
                    if(!Eligible(flight,next,a.duration,p,notes))continue;
                    Route route=FindRoute(flight,g,p);
                    if(route==null)continue;
                    // The same actual runtime pattern must also work on
                    // the deliberately smaller independent geometry scenario.
                    Geometry narrow=g.Narrow();
                    Flight stress=Trace(c.data,id,marker,narrow,a.duration);
                    if(!Eligible(stress,next,a.duration,p,notes))continue;
                    Route route2=FindRoute(stress,narrow,p);
                    if(route2==null)continue;
                    accepted=new AttackEvidence{patternId=id,beat=marker,anchorSeconds=anchor.seconds,
                        firstLaunch=Mathf.Min(flight.start,stress.start),firstDanger=Mathf.Min(flight.firstDanger,stress.firstDanger),
                        lastDanger=Mathf.Max(flight.lastDanger,stress.lastDanger),lastExit=Mathf.Max(flight.lastExit,stress.lastExit),
                        warningSeconds=Mathf.Min(flight.firstDanger-flight.start,stress.firstDanger-stress.start),
                        modeledTravel=Mathf.Min(route.distance,route2.distance),minimumClearance=Mathf.Min(route.clearance,route2.clearance),
                        pellets=flight.pelletCount,peakActivePellets=Math.Max(flight.peak,stress.peak),route=route.points,narrowRoute=route2.points};
                    // Prefer a route that actually asks for movement. A
                    // stationary witness is accepted only on easy charts;
                    // higher-level patterns must move the center-start route.
                    if(c.level>=8&&accepted.modeledTravel<(c.level>=13?65f:25f)){accepted=null;continue;}
                    break;
                }
                if(accepted!=null)break;
            }
            if(accepted==null){next+=2.5f;continue;}
            c.attacks.Add(accepted);
            c.data.attacks.Add(new MouseModeChartAttack{beat=accepted.beat,patternId=accepted.patternId});
            motif++;
            // Avoid overlapping entire projectile lifetimes, not just the
            // cue beat. Keep a real quiet interval between attack families.
            next=Mathf.Max(accepted.lastExit+.80f,accepted.anchorSeconds+p.attackInterval-1.7f);
        }
        c.data.attacks.Sort((x,y)=>x.beat.CompareTo(y.beat));
    }
    private static float LocalLoad(List<Gesture> notes,float from,float to)
    {
        float value=0;
        foreach(var n in notes)
        {
            if(n.end<from||n.time>to)continue;
            value+=n.kind==MouseModeNoteKind.Wheel?3.5f:1f;
        }
        return value;
    }
    private static bool Eligible(Flight f,float next,float duration,Profile p,List<Gesture> notes)
    {
        if(f==null||float.IsInfinity(f.firstDanger)||f.firstDanger-f.start<p.reaction||
            f.start<next-.015f||f.lastExit+.4f>duration||f.lastDanger-f.firstDanger<.15f)return false;
        // A wheel can occupy the whole hand. Never create a maneuver
        // window over a sustained wheel (including buffer and preparation).
        return !notes.Any(n=>n.kind==MouseModeNoteKind.Wheel&&n.end+.18f>=f.firstDanger-p.reaction&&n.time-.18f<=f.lastDanger+.28f);
    }

    private static Flight Trace(MouseModeChartData data,string pattern,float beat,Geometry g,float duration)
    {
        if(!MouseModeBulletPatternLibrary.UsesChoreography(pattern))return null;
        var pellets=MouseModeBulletPatternLibrary.GenerateForChart(pattern,beat,data);
        if(pellets.Count==0||pellets.Any(x=>x.aimAtPino))return null;
        float lead=MouseModeBulletPatternLibrary.AlignDanger(pattern)?Mathf.Min(Mathf.Max(0,beat),MouseModeBulletPatternLibrary.FirstRiskCrossingBeat(pattern)):0;
        float first=pellets.Min(x=>TimeOf(data,beat+x.atBeat-lead));
        if(first<0)return null;
        var flight=new Flight{start=Mathf.Floor(first/Step)*Step,pelletCount=pellets.Count};
        // Match actual removal: lifeBeats only limits bullets that never
        // entered. An entered projectile must fly completely off-screen.
        const int maxFrames=900; // 18s bounded search; reject longer unresolved patterns.
        int capacity=Math.Min(maxFrames,Mathf.CeilToInt((duration-flight.start)/Step));
        if(capacity<=0)return null;
        var activity=new int[capacity];
        var frameBeats=new float[capacity+1];
        for(int i=0;i<=capacity;i++)frameBeats[i]=BeatOf(data,flight.start+i*Step);
        for(int i=0;i<capacity;i++)flight.frames.Add(new List<Segment>());
        float collision=g.hitRadius+g.bulletRadius;
        Rect near=new Rect(g.move.min-Vector2.one*(collision+30f),g.move.size+Vector2.one*(collision+30f)*2);
        foreach(var pellet in pellets)
        {
            float launchBeat=beat+pellet.atBeat-lead;
            float launch=TimeOf(data,launchBeat);
            float lifeEnd=TimeOf(data,launchBeat+pellet.lifeBeats);
            bool entered=false,finished=false;
            int frame=Mathf.Max(0,Mathf.FloorToInt((launch-flight.start)/Step));
            for(;frame<capacity;frame++)
            {
                float t0=flight.start+frame*Step,t1=t0+Step;
                if(t1<launch)continue;
                if(!entered&&t0>=lifeEnd){finished=true;flight.lastExit=Mathf.Max(flight.lastExit,t0);break;}
                float a=Mathf.Max(0,frameBeats[frame]-launchBeat);
                float b=Mathf.Max(0,frameBeats[frame+1]-launchBeat);
                Vector2 x=MouseModeBulletPatternLibrary.Position(pellet,a,g.field.x,g.field.y);
                Vector2 y=MouseModeBulletPatternLibrary.Position(pellet,b,g.field.x,g.field.y);
                bool inside=Inside(x,g)||Inside(y,g);
                if(inside)entered=true;
                if(entered)activity[frame]++;
                Rect bounds=Rect.MinMaxRect(Mathf.Min(x.x,y.x),Mathf.Min(x.y,y.y),Mathf.Max(x.x,y.x)+.001f,Mathf.Max(x.y,y.y)+.001f);
                // Swept relative distance is checked on the same continuous
                // interval below; bounds are only a cheap broad-phase filter.
                if(bounds.Overlaps(near)||near.Contains(x)||near.Contains(y))
                {
                    flight.frames[frame].Add(new Segment{a=x,b=y,bounds=bounds});
                    flight.firstDanger=Mathf.Min(flight.firstDanger,t0);
                    flight.lastDanger=Mathf.Max(flight.lastDanger,t1);
                }
                if(entered&&!Inside(y,g))
                {
                    flight.lastExit=Mathf.Max(flight.lastExit,t1);finished=true;break;
                }
            }
            if(!finished)return null;
        }
        flight.peak=activity.Max();
        int keep=Mathf.Clamp(Mathf.CeilToInt((flight.lastExit-flight.start+.42f)/Step)+Substeps,1,capacity);
        if(keep<flight.frames.Count)flight.frames.RemoveRange(keep,flight.frames.Count-keep);
        return flight;
    }
    private static bool Inside(Vector2 p,Geometry g)=>Mathf.Abs(p.x)<=g.field.x*.5f+g.renderRadius&&Mathf.Abs(p.y)<=g.field.y*.5f+g.renderRadius;

    private static Route FindRoute(Flight f,Geometry g,Profile profile)
    {
        float speed=g.speed*profile.moveFraction,interval=Step*Substeps;
        float spacing=Mathf.Max(15f,speed*interval*.72f);
        int cols=Odd(Mathf.CeilToInt(g.move.width/spacing)+1),rows=Odd(Mathf.CeilToInt(g.move.height/spacing)+1);
        int n=cols*rows,home=(rows/2)*cols+cols/2;
        var positions=new Vector2[n];
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
            positions[y*cols+x]=new Vector2(Mathf.Lerp(g.move.xMin,g.move.xMax,x/(float)(cols-1)),Mathf.Lerp(g.move.yMin,g.move.yMax,y/(float)(rows-1)));
        var neighbors=new List<int>[n];
        for(int i=0;i<n;i++)
        {
            neighbors[i]=new List<int>();
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
            {
                int x=i%cols+dx,y=i/cols+dy;
                if(x<0||x>=cols||y<0||y>=rows)continue;
                int j=y*cols+x;if(Vector2.Distance(positions[i],positions[j])<=speed*interval+.001f)neighbors[i].Add(j);
            }
        }
        int steps=Mathf.CeilToInt(f.frames.Count/(float)Substeps);
        var cost=Enumerable.Repeat(float.PositiveInfinity,n).ToArray();cost[home]=0;
        var parents=new int[steps+1,n];
        float radius=g.hitRadius+g.bulletRadius+profile.margin;
        for(int s=0;s<steps;s++)
        {
            var next=Enumerable.Repeat(float.PositiveInfinity,n).ToArray();
            bool any=false;
            for(int i=0;i<n;i++)
            {
                if(float.IsInfinity(cost[i]))continue;
                foreach(int j in neighbors[i])
                {
                    float v=cost[i]+Vector2.Distance(positions[i],positions[j]);
                    if(v>=next[j])continue;
                    // Reaction reserve: no movement before the first
                    // visible spawn has had a reasonable recognition time.
                    if(i!=j&&s*interval<profile.reaction)continue;
                    if(!SafeSegment(f,s,positions[i],positions[j],radius))continue;
                    next[j]=v;parents[s+1,j]=i;any=true;
                }
            }
            if(!any)return null;
            cost=next;
        }
        if(float.IsInfinity(cost[home]))return null;
        var route=new Route{distance=cost[home],clearance=10000f,points=new List<PathPoint>()};
        int[] indices=new int[steps+1];indices[steps]=home;
        for(int s=steps;s>0;s--)indices[s-1]=parents[s,indices[s]];
        for(int s=0;s<=steps;s++)
        {
            Vector2 pos=positions[indices[s]];
            route.points.Add(new PathPoint{seconds=f.start+s*interval,x=pos.x/g.field.x+.5f,y=.5f-pos.y/g.field.y});
            if(s<steps)
                route.clearance=Mathf.Min(route.clearance,Clearance(f,s,pos,positions[indices[s+1]])-g.hitRadius-g.bulletRadius);
        }
        if(route.clearance>9999f)route.clearance=0;
        return route;
    }
    private static int Odd(int v){v=Mathf.Max(3,v);return v%2==0?v+1:v;}
    private static bool SafeSegment(Flight f,int s,Vector2 a,Vector2 b,float radius)
    {
        for(int k=0;k<Substeps;k++)
        {
            int frame=s*Substeps+k;if(frame>=f.frames.Count)break;
            Vector2 x=Vector2.Lerp(a,b,k/(float)Substeps),y=Vector2.Lerp(a,b,(k+1)/(float)Substeps);
            Rect box=Rect.MinMaxRect(Mathf.Min(x.x,y.x)-radius,Mathf.Min(x.y,y.y)-radius,Mathf.Max(x.x,y.x)+radius,Mathf.Max(x.y,y.y)+radius);
            foreach(var shot in f.frames[frame])
                if(shot.bounds.Overlaps(box)&&MouseModeBulletDirector.SweptRelativeDistance(x,y,shot.a,shot.b)<=radius)return false;
        }
        return true;
    }
    private static float Clearance(Flight f,int s,Vector2 a,Vector2 b)
    {
        float best=10000f;
        for(int k=0;k<Substeps;k++)
        {
            int frame=s*Substeps+k;if(frame>=f.frames.Count)break;
            Vector2 x=Vector2.Lerp(a,b,k/(float)Substeps),y=Vector2.Lerp(a,b,(k+1)/(float)Substeps);
            foreach(var shot in f.frames[frame])
                best=Mathf.Min(best,MouseModeBulletDirector.SweptRelativeDistance(x,y,shot.a,shot.b));
        }
        return best;
    }

    private static void ThinDodgeWindows(List<Gesture> notes,List<AttackEvidence> attacks,Profile p)
    {
        foreach(var attack in attacks)
        {
            float from=attack.firstDanger-p.reaction,to=attack.lastDanger+.26f;
            var candidates=notes.Where(n=>n.kind!=MouseModeNoteKind.Wheel&&n.time>=from&&n.time<=to)
                .OrderByDescending(n=>n.score).ThenBy(n=>n.time).ToList();
            var keep=new List<Gesture>();
            foreach(var n in candidates)
                if(!keep.Any(x=>Mathf.Abs(x.time-n.time)<p.dodgeGap))
                    keep.Add(n);
            var accepted=new HashSet<Gesture>(keep);
            notes.RemoveAll(n=>n.kind!=MouseModeNoteKind.Wheel&&n.time>=from&&n.time<=to&&!accepted.Contains(n));
        }
        notes.Sort((a,b)=>a.time.CompareTo(b.time));
    }

    private static void PlaceNotes(Candidate c,List<Gesture> notes,Geometry g)
    {
        // Build a reading area above the dodge field. Derive spacing from
        // the real rendered body, including the narrower stress scenario.
        var grid=new List<Vector2>();float w=g.field.x*.84f,h=g.field.y*.84f;
        float margin=g.diameter*.64f,spacing=g.diameter*1.08f;
        int cols=Mathf.FloorToInt((w-2*margin)/spacing)+1;
        int rows=Mathf.FloorToInt((h*.47f-2*margin)/spacing)+1;
        if(cols<2||rows<1)return;
        for(int y=0;y<rows;y++)for(int x=0;x<cols;x++)
        {
            int column=y%2==0?x:cols-1-x;
            float xx=Mathf.Lerp(margin/w,1-margin/w,column/(float)(cols-1));
            float yy=rows==1?.23f:Mathf.Lerp(margin/h,.47f-margin/h,y/(float)(rows-1));
            grid.Add(new Vector2(xx,yy));
        }
        var until=Enumerable.Repeat(float.NegativeInfinity,grid.Count).ToArray();
        int last=-1,id=1;
        foreach(var gesture in notes)
        {
            int slot=-1,endpoint=-1;
            for(int offset=1;offset<=grid.Count;offset++)
            {
                int i=(last+offset)%grid.Count;
                if(until[i]>gesture.time-g.lead)continue;
                if(gesture.kind==MouseModeNoteKind.Wheel)
                {
                    int j=i%cols==cols-1?i-1:i+1;
                    if(j<0||j>=grid.Count||j/cols!=i/cols||until[j]>gesture.time-g.lead)continue;
                    endpoint=j;
                }
                slot=i;break;
            }
            if(slot<0){c.positionDrops++;continue;}
            float beat=BeatOf(c.data,gesture.time),end=BeatOf(c.data,gesture.end);
            var note=new MouseModeChartNote{id=id++,kind=gesture.kind,beat=beat,endBeat=end,position=grid[slot],path=new List<Vector2>()};
            until[slot]=gesture.end+g.good;
            if(endpoint>=0)
            {
                note.path.Add(grid[slot]);note.path.Add(grid[endpoint]);
                until[endpoint]=gesture.end+g.good;last=endpoint;
            }
            else last=slot;
            c.data.notes.Add(note);
            c.notes.Add(new NoteEvidence{id=note.id,kind=note.kind.ToString(),seconds=gesture.time,endSeconds=gesture.end,
                strength=gesture.onset.strength,musicalBasis=gesture.basis});
        }
    }

    private static List<float> Events(Candidate c)
    {
        var events=new List<float>();
        foreach(var n in c.data.notes)
        {
            events.Add(TimeOf(c.data,n.beat));
            if(n.kind==MouseModeNoteKind.Wheel)events.Add(TimeOf(c.data,n.endBeat));
        }
        events.Sort();return events;
    }
    private static float PeakRate(List<float> values,float width)
    {
        int left=0,max=0;
        for(int right=0;right<values.Count;right++)
        {
            while(left<right&&values[right]-values[left]>=width)left++;
            max=Math.Max(max,right-left+1);
        }
        return max/width;
    }
    private static void Measure(Candidate c)
    {
        c.noteCount=c.data.notes.Count;c.wheelCount=c.data.notes.Count(n=>n.kind==MouseModeNoteKind.Wheel);c.attackCount=c.data.attacks.Count;
        var times=Events(c);
        c.peakNps=PeakRate(times,1f);c.peakFourSecondNps=PeakRate(times,4f);
        c.minimumInterval=times.Count<2?0:Enumerable.Range(1,times.Count-1).Min(i=>times[i]-times[i-1]);
        foreach(var a in c.attacks)
        {
            var during=times.Where(t=>t>=a.firstDanger&&t<=a.lastDanger).ToList();
            a.notesDuringDanger=during.Count;a.peakRhythmRate=PeakRate(during,1f);
            c.peakNpsDuringDanger=Mathf.Max(c.peakNpsDuringDanger,a.peakRhythmRate);
        }
    }
    private static bool ValidateGeometry(Candidate c,Geometry g)
    {
        if(c.data.notes.Any(n=>n==null))return false;
        var list=c.data.notes.OrderBy(n=>n.beat).ToList();
        var ids=new HashSet<int>();
        Func<Vector2,bool> bounded=v=>v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1;
        Func<Vector2,Vector2> ui=v=>Vector2.Scale(v,g.field*.84f);
        foreach(var n in list)
        {
            if(!ids.Add(n.id)||!bounded(n.position))return false;
            if(n.kind==MouseModeNoteKind.Wheel&&(n.path==null||n.path.Count!=2||n.path[0]!=n.position||!n.path.All(bounded)||n.endBeat<=n.beat))return false;
        }
        for(int i=0;i<list.Count;i++)
        {
            var x=list[i];float end=TimeOf(c.data,x.kind==MouseModeNoteKind.Wheel?x.endBeat:x.beat);
            Vector2 a=ui(x.position),b=ui(x.kind==MouseModeNoteKind.Wheel?x.path[1]:x.position);
            for(int j=i+1;j<list.Count;j++)
            {
                var y=list[j];
                if(TimeOf(c.data,y.beat)-g.lead>end+g.good)break;
                Vector2 u=ui(y.position),v=ui(y.kind==MouseModeNoteKind.Wheel?y.path[1]:y.position);
                if(MouseModeBulletDirector.DistanceBetweenSegments(a,b,u,v)<g.diameter-.01f)return false;
            }
        }
        return true;
    }

    private static bool Validate(Candidate c,float duration,Profile p)
    {
        if(c.data.notes.Count==0||c.data.attacks.Count==0||c.notes.Count!=c.data.notes.Count||c.attacks.Count!=c.data.attacks.Count)return false;
        var events=Events(c);
        for(int i=0;i<events.Count;i++)
        {
            if(events[i]<0||events[i]>duration-.10f||float.IsNaN(events[i]))return false;
            if(i>0&&events[i]-events[i-1]<p.gap-.002f)return false;
        }
        var ordered=c.attacks.OrderBy(a=>a.firstLaunch).ToArray();
        for(int i=0;i<ordered.Length;i++)
        {
            var a=ordered[i];
            if(a.warningSeconds<p.reaction-.01f||a.route.Count<2||a.narrowRoute.Count<2||a.minimumClearance<p.margin-.01f||
                a.lastExit>duration||a.peakRhythmRate>Mathf.Ceil(1f/p.dodgeGap)+.01f)return false;
            if(i>0&&ordered[i-1].lastExit>=a.firstLaunch)return false;
            if(c.data.notes.Any(n=>n.kind==MouseModeNoteKind.Wheel&&TimeOf(c.data,n.endBeat)+.18f>=a.firstDanger-p.reaction&&
                TimeOf(c.data,n.beat)-.18f<=a.lastDanger+.26f))return false;
        }
        return true;
    }

    private void ApplySelected()
    {
        var work=candidates.Where(c=>selected.Contains(c.guid)&&c.ready).ToList();
        if(work.Count==0)return;
        if(!EditorUtility.DisplayDialog("검토용 채보 적용","선택 "+work.Count+"곡의 노트·탄막만 교체합니다. 기존 기록 및 메타데이터는 유지됩니다. 실제 플레이 검수 전 후보이며 원본 백업을 생성합니다.","적용","취소"))return;
        var pairs=new List<KeyValuePair<MouseModeChartAsset,Candidate>>();
        try
        {
            string scene=SceneHash();
            Geometry geometry=ReadGeometry();
            // Check every source first; never partly apply a stale batch.
            foreach(var c in work)
            {
                string path=AssetDatabase.GUIDToAssetPath(c.guid);
                var asset=AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(path);
                if(asset==null||asset.song==null||DataHash(asset.data)!=c.originalDataHash||asset.data.songId!=c.songId||
                    asset.data.level!=c.level||scene!=c.sceneHash||AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(asset.song)).ToString()!=c.audioHash)
                    throw new InvalidOperationException(c.title+": 원본/음원/씬 변경 감지. 다시 분석하세요.");
                if(!Validate(c,asset.song.length,Profile.For(c.level))||!ValidateGeometry(c,geometry))throw new InvalidOperationException(c.title+": 후보 데이터 정적 검사 실패.");
                pairs.Add(new KeyValuePair<MouseModeChartAsset,Candidate>(asset,c));
            }
            string folder=Path.Combine(Root,"Backups",DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff",Inv));
            Directory.CreateDirectory(folder);
            var originals=new List<MouseModeChartData>();
            foreach(var pair in pairs)
            {
                MouseModeChartData original=Clone(pair.Key.data);originals.Add(original);
                var replacement=Clone(original);replacement.notes=pair.Value.data.notes;replacement.attacks=pair.Value.data.attacks;
                var backup=new Backup{guid=pair.Value.guid,original=original,appliedDataHash=DataHash(replacement)};
                File.WriteAllText(Path.Combine(folder,backup.guid+".backup.json"),JsonUtility.ToJson(backup,true),new UTF8Encoding(false));
            }
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Apply audio-driven chart candidates");
            try
            {
                foreach(var pair in pairs)
                {
                    Undo.RecordObject(pair.Key,"Audio-driven chart candidate");
                    pair.Key.data.notes=Clone(pair.Value.data).notes;
                    pair.Key.data.attacks=Clone(pair.Value.data).attacks;
                    EditorUtility.SetDirty(pair.Key);
                }
                AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(group);
            }
            catch
            {
                for(int i=0;i<pairs.Count;i++){pairs[i].Key.data=originals[i];EditorUtility.SetDirty(pairs[i].Key);}
                AssetDatabase.SaveAssets();throw;
            }
            lastMessage="적용 "+pairs.Count+"곡. 백업: "+folder+". 기존 채보 편집기와 실제 게임에서 검수하세요.";
            Debug.Log("[Audio Chart] "+lastMessage);
        }
        catch(Exception e){lastMessage=e.Message;Debug.LogException(e);}
    }

    private void Restore()
    {
        Directory.CreateDirectory(Root);
        string path=EditorUtility.OpenFilePanel("원본 백업 선택",Path.GetFullPath(Root),"json");
        if(string.IsNullOrEmpty(path))return;
        try
        {
            var b=JsonUtility.FromJson<Backup>(File.ReadAllText(path));
            if(b==null||b.original==null||string.IsNullOrEmpty(b.guid))throw new InvalidOperationException("백업 형식 아님.");
            var a=AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(AssetDatabase.GUIDToAssetPath(b.guid));
            if(a==null||DataHash(a.data)!=b.appliedDataHash||a.data.songId!=b.original.songId)
                throw new InvalidOperationException("현재 차트가 백업 적용 이후 수정됐거나 대상이 다릅니다. 자동 복구를 중지합니다.");
            if(!EditorUtility.DisplayDialog("복구",a.displayTitle+"의 원본 노트·탄막으로 복구할까요?","복구","취소"))return;
            Undo.RecordObject(a,"Restore original chart");
            a.data=Clone(b.original);EditorUtility.SetDirty(a);AssetDatabase.SaveAssets();
            lastMessage=a.displayTitle+" 원본 차트 복구 완료.";
        }
        catch(Exception e){lastMessage=e.Message;Debug.LogException(e);}
    }

    // Pure synthetic smoke tests, invoked by EditMode via reflection.
    // They test the analysis and swept path implementation, not real songs.
    public static void RunSyntheticChecks()
    {
        const int rate=22050;
        var pcm=new float[rate*12];
        for(int beat=1;beat<22;beat++)
        {
            int start=Mathf.RoundToInt(beat*.5f*rate);
            for(int i=0;i<rate*.075f;i++)
                pcm[start+i]+=.7f*Mathf.Sin(i*2f*Mathf.PI*180f/rate)*Mathf.Exp(-i/(rate*.012f));
        }
        var prior=new MouseModeChartData{bpm=120f,beatZeroSeconds=0};
        var a=RuruAudioChartAnalysis.AnalyzePcm(pcm,rate,prior);
        if(a.onsets.Count<18||a.bpmCandidates.Count==0||
            !a.bpmCandidates.Any(x=>Mathf.Abs(x.bpm-120)<4)||a.observedBeatFraction<.55f)
            throw new Exception("Synthetic 120 BPM transient recovery failed.");
        for(int beat=1;beat<22;beat++)
            if(RuruAudioChartAnalysis.Nearest(a,beat*.5f,.055f)==null)throw new Exception("Synthetic onset missing "+beat);
        var silence=RuruAudioChartAnalysis.AnalyzePcm(new float[rate*2],rate,prior);
        if(silence.onsets.Count!=0)throw new Exception("Silence generated fake notes.");
        // Crossings between endpoints must fail even when endpoint
        // separations are large. Uses game's swept-relative-distance code.
        var f=new Flight{start=0};
        for(int i=0;i<Substeps;i++)f.frames.Add(new List<Segment>());
        f.frames[0].Add(new Segment{a=new Vector2(0,-100),b=new Vector2(0,100),bounds=Rect.MinMaxRect(-.001f,-100,.001f,100)});
        if(SafeSegment(f,0,Vector2.zero,Vector2.zero,15f))throw new Exception("Swept crossing not detected.");
        if(!SafeSegment(f,0,new Vector2(100,0),new Vector2(100,0),15f))throw new Exception("Safe path falsely blocked.");
        foreach(int level in new[]{4,5,8,9,13,14,15})
        {
            var profile=Profile.For(level);
            if(profile.dodgeGap<profile.gap||profile.gap<.13f||profile.moveFraction>=1f||profile.reaction<.4f)
                throw new Exception("Unsafe authoring profile.");
        }
    }
}
#endif
