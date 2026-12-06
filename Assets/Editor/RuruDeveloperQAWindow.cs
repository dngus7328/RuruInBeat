using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

[InitializeOnLoad]
public sealed class RuruDeveloperQAWindow : EditorWindow
{
    private static readonly string[] Chapters={"피노 움직이기","왼쪽 클릭","오른쪽 클릭","마우스 휠","탄막 피하기","실전 연습"};
    private static readonly string[] Ranks={"SS","S","A","B","C","F"};
    private static readonly string[] Grades={"PERFECT","GREAT","GOOD","MISS"};
    private MouseModeChartAsset[] charts=Array.Empty<MouseModeChartAsset>();
    private string[] chartLabels=Array.Empty<string>();
    private int selected,chapter,rank,kind;
    [SerializeField] private int songRankPreview=1;
    [SerializeField] private int storyClears=6;
    private static readonly string[] SongRankPreviews={"실제 기록","혼합 (라벤더 SS / 금색 SS / A~C / 미기록)","전곡 미기록","전곡 라벤더 SS","전곡 S","전곡 A","전곡 B","전곡 C","전곡 금색 SS"};
    private float seconds;
    private bool invincible=true,autoJudge,newRecord;
    private Vector2 scroll;
    private sealed class PatternEntry
    {
        public string key,id,label,detail;
        public int source,song,category;
        public bool boss;
    }
    private readonly List<PatternEntry> patternEntries=new List<PatternEntry>();
    private static readonly string[] PatternSources={"공통 패턴","수록곡 공격","사용자 정의"};
    private static readonly string[] PatternCategories={"전체","보스형","레이저","폭탄·폭발","가속","기타 탄막"};
    private const int PatternPageSize=8;
    [SerializeField] private string firstPatternKey="",secondPatternKey="",thirdPatternKey="";
    [SerializeField] private string patternSearch="",patternSongPath="";
    [SerializeField] private int patternSource,patternCategory,patternPage,editingSlot;
    [SerializeField] private bool showRawPatterns;
    [SerializeField] private float patternBpm=132f,patternSpacing=0f;
    [SerializeField] private bool multiplePatterns,thirdEnabled;
    [SerializeField] private string rawFirst="",rawSecond="",rawThird="";

    static RuruDeveloperQAWindow()
    {
        EditorApplication.playModeStateChanged-=OnPlayMode;
        EditorApplication.playModeStateChanged+=OnPlayMode;
    }

    [MenuItem("Tools/Ruru In Beat/개발자 테스트",false,10)]
    public static void Open()
    {
        var window=GetWindow<RuruDeveloperQAWindow>("루루 인 비트 QA");
        window.minSize=new Vector2(380,520);
        window.Show();
    }

    [MenuItem("Tools/Ruru In Beat/누락 스크립트 찾기",false,11)]
    public static void FindMissingScripts()
    {
        // Read-only diagnostic: include inactive scene objects and persistent
        // runtime objects, but never scan or modify unloaded assets.
        int total=0,objects=0;
        var matches=new List<UnityEngine.Object>();
        foreach(var go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if(go==null||EditorUtility.IsPersistent(go)||
                !go.scene.IsValid()||!go.scene.isLoaded||
                UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(go.scene))continue;
            int count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if(count==0)continue;
            string hierarchy=go.name;
            for(var parent=go.transform.parent;parent!=null;parent=parent.parent)
                hierarchy=parent.name+"/"+hierarchy;
            string scene=string.IsNullOrEmpty(go.scene.path)?go.scene.name:go.scene.path;
            Debug.LogWarning("[Ruru Missing Script] "+scene+" / "+hierarchy+" ("+count+")",go);
            total+=count;objects++;matches.Add(go);
        }
        if(total>0)Selection.objects=matches.ToArray();
        Debug.Log("[Ruru Missing Script] 검사 결과: "+objects+"개 오브젝트, "+total+"개 누락 컴포넌트. 자동 삭제하지 않았습니다.");
    }

    private void OnEnable(){RefreshCharts();}
    private void OnInspectorUpdate(){Repaint();}

    private static void OnPlayMode(PlayModeStateChange state)
    {
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            string pending=SessionState.GetString(RuruEditorQARunner.PendingKey,"");
            if(string.IsNullOrEmpty(pending))return;
            SessionState.EraseString(RuruEditorQARunner.PendingKey);
            EditorApplication.delayCall+=()=>
            {
                if(EditorApplication.isPlaying)
                    RuruEditorQARunner.Begin(JsonUtility.FromJson<RuruEditorQARunner.Request>(pending));
            };
        }
        else if(state==PlayModeStateChange.EnteredEditMode)
        {
            // Keep disk writes blocked through OnApplicationQuit/OnDisable.
            SessionState.EraseBool(RuruEditorQARunner.ActiveKey);
            SessionState.EraseInt(RuruEditorQARunner.SongRankPreviewKey);
            SessionState.EraseInt("Ruru.QA.StoryClears");
            SessionState.EraseBool(RuruEditorQARunner.StoryUnlockAllKey);
            SessionState.EraseString(RuruEditorQARunner.PendingKey);
            SessionState.SetString(RuruEditorQARunner.StatusKey,"검수 종료 · 일반 저장 복원");
        }
    }

    private void RefreshCharts()
    {
        string previous=charts.Length>selected&&selected>=0?AssetDatabase.GetAssetPath(charts[selected]):"";
        charts=AssetDatabase.FindAssets("t:MouseModeChartAsset")
            .Select(g=>AssetDatabase.LoadAssetAtPath<MouseModeChartAsset>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c=>c!=null&&c.data!=null&&c.song!=null&&!c.hideFromSongSelect&&c.data.level>=1&&c.data.level<=15&&c.data.notes!=null&&c.data.notes.Count>0)
            .GroupBy(c=>c.song)
            .Select(g=>g.OrderByDescending(c=>string.Equals(c.data.difficulty,"MOUSE",StringComparison.OrdinalIgnoreCase)).ThenBy(c=>c.data.level).First())
            .OrderBy(c=>c.data.level).ThenBy(c=>c.displayTitle).ToArray();
        chartLabels=charts.Select(c=>"Lv."+c.data.level+"  "+SongSelectLocalization.DisplayChartTitle(SongSelectLanguage.Korean,c)).ToArray();
        selected=Mathf.Max(0,Array.FindIndex(charts,c=>AssetDatabase.GetAssetPath(c)==previous));
        RefreshPatterns();
    }

    private static string BasePatternId(string id)
    {
        return (id??"").Split('|')[0].Trim().ToLowerInvariant();
    }

    private static int PatternCategory(string id)
    {
        string key=BasePatternId(id);
        if(key=="laser")return 2;
        if(key=="burst"||key.Contains("burst")||key.Contains("seed")||key.Contains("split")||key.Contains("chain"))return 3;
        if(key.Contains("accel")||key.Contains("brake")||key.Contains("chargefan"))return 4;
        return 5;
    }

    private static string FriendlyPatternName(string id)
    {
        string key=BasePatternId(id);
        if(key=="laser")return "레이저";
        if(key=="burst")return "폭탄·방사";
        if(key=="rain")return "비 탄막";
        int i=Array.IndexOf(MouseModeBulletPatternLibrary.Ids,key);
        if(i>=0)return MouseModeBulletPatternLibrary.Labels[i];
        i=Array.IndexOf(MouseModeBulletDirector.AdvancedPatternIds,key);
        if(i>=0)return MouseModeBulletDirector.AdvancedPatternLabels[i];
        var custom=MouseModeBulletPatternLibrary.FindCustom(key);
        if(custom!=null)return custom.displayName;
        switch(key)
        {
            case "basic":return "기본탄";
            case "left":return "왼쪽 발사";
            case "right":return "오른쪽 발사";
            case "split":return "분열";
            case "spread":return "확산";
            case "fan":return "부채꼴";
            case "aim":return "조준탄";
            case "ex_fan":return "부채꼴 연속탄";
            case "ex_weave":return "엇갈림";
            case "ex_cross":return "교차";
            case "ex_gate":return "회피문";
            case "ex_sweep":return "쓸기";
            case "ex_spiral":return "나선";
            case "ex_pincer":return "협공";
            case "ex_aim":return "연속 조준";
            case "ex_burst":return "폭발";
            default:return key;
        }
    }

    private void RefreshPatterns()
    {
        patternEntries.Clear();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        void Add(string id,string label)
        {
            if(string.IsNullOrWhiteSpace(id)||!seen.Add(id))return;
            bool boss=label.StartsWith("[보스]",StringComparison.Ordinal);
            bool custom=label.StartsWith("[사용자]",StringComparison.Ordinal);
            int prefix=label.IndexOf(']');
            string title=prefix>=0?label.Substring(prefix+1).Trim():label;
            patternEntries.Add(new PatternEntry{key="library:"+id,id=id,label=title,
                detail=BasePatternId(id),source=custom?2:0,song=-1,category=PatternCategory(id),boss=boss});
        }
        // Library and authored events are separate namespaces. Library
        // examples remain available even if a song uses the same encoding.
        Add("laser|x=0.35|angle=15|width=0.055|warning=1.5|duration=1.5","[특수] 레이저 · 왼쪽");
        Add("laser|x=0.65|angle=-15|width=0.055|warning=1.5|duration=1.5","[특수] 레이저 · 오른쪽");
        Add("laser|x=0.5|angle=0|width=0.30|warning=3|duration=1","[보스] 대형 와이드 레이저");
        Add("laser|x=0.5|angle=-52|sweep=104|width=0.045|warning=3|duration=5","[보스] 좌→우 회전 레이저");
        Add("laser|x=0.5|angle=52|sweep=-104|width=0.045|warning=3|duration=5","[보스] 우→좌 회전 레이저");
        Add("laser|x=0.22|angle=26|width=0.048|warning=2|duration=0.65","[보스] 연속 레이저 · 좌");
        Add("laser|x=0.50|angle=0|width=0.048|warning=2|duration=0.65","[보스] 연속 레이저 · 중");
        Add("laser|x=0.78|angle=-26|width=0.048|warning=2|duration=0.65","[보스] 연속 레이저 · 우");
        Add("burst|x=0.55|y=0.60|radius=0.32|count=12|warning=1.5|duration=2","[특수] 폭발 방사");
        Add("burst|source=0.28|x=0.64|y=0.53|travel=0.60|radius=0.38|count=30|rings=2|warning=4|duration=2","[보스] 지정 위치 폭탄 · 2중 방사");
        Add("adv_chargefan|source=0.50|waves=2|spacing=1.5|count=15|boost=2.5|warn=1.1|slow=0.055|fast=0.25","[보스] 지연 가속 부채꼴");
        Add("mix_arc|choreo=1|phrase=1|waves=5|spokes=13|cadence=1.5|flight=4|source=0.5|mass=2","[보스] 전폭 다중 파동");
        Add("mix_cross|choreo=1|shape=0|waves=4|lanes=9|cadence=1.5|flight=4|source=0.5|mass=2.1","[보스] 고밀도 열린 커튼");
        Add("mix_echo|choreo=1|phrase=4|waves=5|spokes=15|cadence=1.5|flight=4|source=0.5|mass=2","[보스] 다층 응답 부채꼴");
        Add("rain|rows=7|gap=3|warning=1.5|duration=3","[특수] 비 탄막");
        for(int i=0;i<MouseModeBulletPatternLibrary.Ids.Length;i++)
            Add(MouseModeBulletPatternLibrary.Ids[i],"[공통] "+MouseModeBulletPatternLibrary.Labels[i]);
        for(int i=0;i<MouseModeBulletDirector.AdvancedPatternIds.Length;i++)
            Add(MouseModeBulletDirector.AdvancedPatternIds[i],"[고급] "+MouseModeBulletDirector.AdvancedPatternLabels[i]);
        foreach(var custom in MouseModeBulletPatternLibrary.CustomPatterns())
            if(custom!=null)Add(custom.Id,"[사용자] "+custom.displayName);
        foreach(string id in new[]{"basic","left","right","split","spread","fan","aim","ex_fan",
            "ex_weave","ex_cross","ex_gate","ex_sweep","ex_spiral","ex_pincer","ex_aim","ex_burst"})
            Add(id,"[기존] "+FriendlyPatternName(id));

        // Every chart occurrence is retained, including identical IDs.
        // Time order within the chosen song, never a global flattened menu.
        for(int songIndex=0;songIndex<charts.Length;songIndex++)
        {
            var chart=charts[songIndex];
            if(chart.data.attacks==null)continue;
            string path=AssetDatabase.GetAssetPath(chart);
            int ordinal=0;
            foreach(var attack in chart.data.attacks.Where(a=>a!=null&&!string.IsNullOrWhiteSpace(a.patternId)).OrderBy(a=>a.beat))
            {
                double at=MouseModeChartTiming.BeatToSeconds(chart.data,attack.beat);
                string time=TimeSpan.FromSeconds(Math.Max(0d,at)).ToString(@"mm\:ss\.f");
                string id=attack.patternId;
                patternEntries.Add(new PatternEntry{
                    key="song:"+path+":"+ordinal++ +":"+attack.beat.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+":"+id,
                    id=id,label=time+"  "+FriendlyPatternName(id),
                    detail=BasePatternId(id)+" · "+attack.beat.ToString("0.##")+"박",
                    source=1,song=songIndex,category=PatternCategory(id),boss=false});
            }
        }
        // Stable keys survive page/category changes and play-mode reload.
        // If an asset changed, fall back to a real available library entry.
        firstPatternKey=ValidPatternKey(firstPatternKey,0);
        secondPatternKey=ValidPatternKey(secondPatternKey,1);
        thirdPatternKey=ValidPatternKey(thirdPatternKey,2);
        patternPage=0;
    }

    private string ValidPatternKey(string key,int offset)
    {
        if(FindPattern(key)!=null)return key;
        var options=patternEntries.Where(p=>p.source==0&&p.boss).ToArray();
        if(options.Length==0)options=patternEntries.ToArray();
        return options.Length>0?options[Mathf.Clamp(offset,0,options.Length-1)].key:"";
    }

    private PatternEntry FindPattern(string key)
    {
        return patternEntries.Find(p=>p.key==key);
    }

    private string SlotKey(int slot)
    {
        return slot==0?firstPatternKey:slot==1?secondPatternKey:thirdPatternKey;
    }

    private void SetSlotKey(int slot,string key)
    {
        if(slot==0){firstPatternKey=key;rawFirst="";}
        else if(slot==1){secondPatternKey=key;rawSecond="";}
        else {thirdPatternKey=key;rawThird="";}
    }

    private string EffectivePattern(int slot)
    {
        string raw=slot==0?rawFirst:slot==1?rawSecond:rawThird;
        return !string.IsNullOrWhiteSpace(raw)?raw.Trim():FindPattern(SlotKey(slot))?.id;
    }

    private void DrawPatternSlot(int slot)
    {
        var entry=FindPattern(SlotKey(slot));
        string raw=slot==0?rawFirst:slot==1?rawSecond:rawThird;
        using(new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField((slot+1)+"번",GUILayout.Width(32));
            string title=entry?.label??"미선택";
            if(entry!=null&&entry.source==1&&entry.song>=0&&entry.song<chartLabels.Length)
                title=chartLabels[entry.song]+" · "+title;
            EditorGUILayout.LabelField(string.IsNullOrWhiteSpace(raw)?title:"직접 입력: "+BasePatternId(raw),EditorStyles.wordWrappedLabel);
            if(GUILayout.Button(editingSlot==slot?"선택 중":"변경",GUILayout.Width(62)))
                editingSlot=slot;
        }
    }

    // Pure predicate, used by the browser and EditMode tests.
    public static bool PatternBrowserMatches(int entrySource,int entrySong,int category,bool boss,
        string label,string id,string detail,int requestedSource,int requestedSong,int requestedCategory,string query)
    {
        if(entrySource!=requestedSource||(entrySource==1&&entrySong!=requestedSong))return false;
        if(requestedCategory==1&&!boss)return false;
        if(requestedCategory>=2&&category!=requestedCategory)return false;
        string haystack=(label??"")+" "+(id??"")+" "+(detail??"");
        foreach(string word in (query??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries))
            if(haystack.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return false;
        return true;
    }

    private void DrawPatternBrowser()
    {
        if(!multiplePatterns)editingSlot=0;
        else if(!thirdEnabled)editingSlot=Mathf.Clamp(editingSlot,0,1);
        else editingSlot=Mathf.Clamp(editingSlot,0,2);
        using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("선택한 공격",EditorStyles.boldLabel);
            DrawPatternSlot(0);
            multiplePatterns=EditorGUILayout.ToggleLeft("두 번째 패턴 추가",multiplePatterns);
            if(multiplePatterns)
            {
                DrawPatternSlot(1);
                thirdEnabled=EditorGUILayout.ToggleLeft("세 번째 패턴 추가",thirdEnabled);
                if(thirdEnabled)DrawPatternSlot(2);
            }
            if(!multiplePatterns)editingSlot=0;
            else if(!thirdEnabled)editingSlot=Mathf.Clamp(editingSlot,0,1);
        }
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField((editingSlot+1)+"번 패턴 선택",EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        patternSource=GUILayout.Toolbar(Mathf.Clamp(patternSource,0,2),PatternSources);
        int songIndex=Array.FindIndex(charts,c=>AssetDatabase.GetAssetPath(c)==patternSongPath);
        if(songIndex<0)songIndex=Mathf.Clamp(selected,0,Mathf.Max(0,charts.Length-1));
        if(patternSource==1&&charts.Length>0)
        {
            songIndex=EditorGUILayout.Popup("공격을 볼 곡",songIndex,chartLabels);
            patternSongPath=AssetDatabase.GetAssetPath(charts[songIndex]);
        }
        // Boss is a curated library-only group; don't leave users in an
        // accidentally empty filter when switching to song/custom events.
        if(patternSource!=0&&patternCategory==1)patternCategory=0;
        patternCategory=EditorGUILayout.Popup("종류",Mathf.Clamp(patternCategory,0,PatternCategories.Length-1),PatternCategories);
        if(patternSource!=0&&patternCategory==1)patternCategory=0;
        using(new EditorGUILayout.HorizontalScope())
        {
            patternSearch=EditorGUILayout.TextField("검색",patternSearch??"");
            if(GUILayout.Button("지우기",GUILayout.Width(52)))patternSearch="";
        }
        if(EditorGUI.EndChangeCheck())patternPage=0;
        var visible=patternEntries.Where(p=>PatternBrowserMatches(p.source,p.song,p.category,p.boss,
            p.label,p.id,p.detail,patternSource,songIndex,patternCategory,patternSearch)).ToArray();
        int pages=Mathf.Max(1,(visible.Length+PatternPageSize-1)/PatternPageSize);
        patternPage=Mathf.Clamp(patternPage,0,pages-1);
        EditorGUILayout.LabelField("검색 결과 "+visible.Length+"개",EditorStyles.miniLabel);
        if(visible.Length==0)EditorGUILayout.HelpBox("조건에 맞는 패턴이 없습니다. 종류 또는 검색어를 변경하세요.",MessageType.None);
        foreach(var entry in visible.Skip(patternPage*PatternPageSize).Take(PatternPageSize))
        {
            bool chosen=SlotKey(editingSlot)==entry.key;
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                {
                    EditorGUILayout.LabelField(entry.label,EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField(entry.detail,EditorStyles.miniLabel);
                }
                using(new EditorGUI.DisabledScope(chosen))
                    if(GUILayout.Button(chosen?"선택됨":"선택",GUILayout.Width(62),GUILayout.Height(32)))
                        SetSlotKey(editingSlot,entry.key);
            }
            GUILayout.Space(2);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            using(new EditorGUI.DisabledScope(patternPage<=0))
                if(GUILayout.Button("이전",GUILayout.Width(64)))patternPage--;
            GUILayout.FlexibleSpace();
            GUILayout.Label((patternPage+1)+" / "+pages);
            GUILayout.FlexibleSpace();
            using(new EditorGUI.DisabledScope(patternPage>=pages-1))
                if(GUILayout.Button("다음",GUILayout.Width(64)))patternPage++;
        }
        var chosenEntry=FindPattern(SlotKey(editingSlot));
        showRawPatterns=EditorGUILayout.Foldout(showRawPatterns,"상세 설정 / 직접 입력",true);
        if(showRawPatterns)
        {
            if(chosenEntry!=null)
                EditorGUILayout.SelectableLabel(chosenEntry.id,EditorStyles.wordWrappedMiniLabel,
                    GUILayout.MinHeight(34),GUILayout.MaxHeight(70));
            if(editingSlot==0)rawFirst=EditorGUILayout.TextField("1번 직접 입력",rawFirst);
            else if(editingSlot==1)rawSecond=EditorGUILayout.TextField("2번 직접 입력",rawSecond);
            else rawThird=EditorGUILayout.TextField("3번 직접 입력",rawThird);
            if(GUILayout.Button("현재 슬롯 직접 입력 초기화"))
            {
                if(editingSlot==0)rawFirst="";
                else if(editingSlot==1)rawSecond="";
                else rawThird="";
            }
        }
    }

    private void Launch(string mode, bool unlockAllStories=false, int sampleAchievement=0)
    {
        var request=new RuruEditorQARunner.Request{
            mode=mode,chartPath=charts.Length>0?AssetDatabase.GetAssetPath(charts[selected]):"",
            seconds=seconds,chapter=chapter,rank=Ranks[rank],
            invincible=invincible,autoJudge=autoJudge,newRecord=newRecord,sampleAchievement=sampleAchievement,songRankPreview=songRankPreview,storyClears=storyClears,unlockAllStories=unlockAllStories};
        if(mode=="patterns")
        {
            if(patternEntries.Count==0)return;
            var list=new List<string>{EffectivePattern(0)};
            if(multiplePatterns)list.Add(EffectivePattern(1));
            if(multiplePatterns&&thirdEnabled)list.Add(EffectivePattern(2));
            if(list.Any(string.IsNullOrWhiteSpace))return;
            request.patterns=list.ToArray();
            request.patternBpm=patternBpm;
            request.patternSpacing=patternSpacing;
        }
        if(EditorApplication.isPlaying)
        {
            RuruEditorQARunner.Begin(request);return;
        }
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        SessionState.SetBool(RuruEditorQARunner.ActiveKey,true);
        SessionState.SetString(RuruEditorQARunner.PendingKey,JsonUtility.ToJson(request));
        SessionState.SetString(RuruEditorQARunner.StatusKey,"Play Mode 시작 중");
        EditorApplication.isPlaying=true;
    }

    private void Pair(string a,string modeA,string b,string modeB)
    {
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button(a,GUILayout.Height(28)))Launch(modeA);
            if(GUILayout.Button(b,GUILayout.Height(28)))Launch(modeB);
        }
    }

    private void DrawResultPreview()
    {
        EditorGUILayout.LabelField("결과 · 달성 연출 바로 검수",EditorStyles.boldLabel);
        if(charts.Length>0)selected=EditorGUILayout.Popup("결과 검수곡",selected,chartLabels);
        else EditorGUILayout.LabelField("등록 곡 없음");
        newRecord=EditorGUILayout.Toggle("신기록 표시",newRecord);
        using(new EditorGUI.DisabledScope(charts.Length==0))
        {
            if(GUILayout.Button("FULL COMBO (FC)  ·  풀콤보",GUILayout.Height(30)))
                Launch("result",sampleAchievement:1);
            if(GUILayout.Button("PERFECT COMBO (PC)  ·  퍼펙트 콤보",GUILayout.Height(30)))
                Launch("result",sampleAchievement:2);
            if(GUILayout.Button("ALL PERFECT (AP)  ·  올퍼펙트",GUILayout.Height(30)))
                Launch("result",sampleAchievement:3);
            EditorGUILayout.LabelField("FC: GREAT 포함 / PC: 전부 PERFECT + 피격 1회 / AP: 전부 PERFECT + 무피격",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("기본 랭크 결과");
            rank=GUILayout.SelectionGrid(rank,Ranks,6);
            if(GUILayout.Button("선택 랭크 결과 바로 보기",GUILayout.Height(28)))
                Launch("result");
        }
        using(new EditorGUI.DisabledScope(!RuruEditorQARunner.CanReplayResult))
            if(GUILayout.Button("현재 결과 등장 연출 다시 재생",GUILayout.Height(28)))
                RuruEditorQARunner.ReplayResult();
        EditorGUILayout.LabelField("실제 결과 UI와 연출을 사용하며 샘플 기록은 저장하지 않습니다.",
            EditorStyles.wordWrappedMiniLabel);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("루루 인 비트 · 개발자 검수",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(RuruEditorQARunner.Active?
            "QA 전용 세션. 종료할 때까지 save.json 기록을 차단합니다.":
            "버튼을 누르면 Play Mode에서 실제 화면을 엽니다. 빌드에는 포함되지 않습니다.",
            RuruEditorQARunner.Active?MessageType.Warning:MessageType.Info);
        EditorGUILayout.LabelField(RuruEditorQARunner.Status,EditorStyles.wordWrappedLabel);
        scroll=EditorGUILayout.BeginScrollView(scroll);
        using(new EditorGUI.DisabledScope(RuruEditorQARunner.Busy||
            (EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isPlaying)))
        {
            EditorGUILayout.Space(8);
            DrawResultPreview();
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("화면 바로 이동",EditorStyles.boldLabel);
            Pair("타이틀","title","설정","settings");
            if(GUILayout.Button("스토리 대화 (직접 미리보기)",GUILayout.Height(28)))Launch("story");
            storyClears=EditorGUILayout.IntSlider("스토리 샘플 클리어 수",storyClears,-1,6);
            EditorGUILayout.LabelField(storyClears<0?"실제 기록":"샘플 "+storyClears+"곡 (이전 조건의 화 감상 처리)");
            if(GUILayout.Button("스토리 목록 확인",GUILayout.Height(28)))Launch("storyLibrary");
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("전체 스토리 임시 해금",GUILayout.Height(30)))Launch("storyLibrary",true);
                if(GUILayout.Button("해금 상태로 곡 선택",GUILayout.Height(30)))Launch("songs",true);
            }
            EditorGUILayout.HelpBox("전체 해금은 튜토리얼·클리어 수·이전 화 감상 조건을 QA에서만 건너뜁니다. 실제 기록은 변경하지 않습니다. 다른 개발자 화면을 열거나 Play Mode를 종료하면 해제됩니다.",MessageType.None);
            EditorGUILayout.LabelField("곡 선택 · 랭크 확인",EditorStyles.boldLabel);
            songRankPreview=EditorGUILayout.Popup("기록 상태",songRankPreview,SongRankPreviews);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("곡 선택 (선택한 기록 상태)",GUILayout.Height(30)))Launch("songs");
                if(GUILayout.Button("전곡 SS 즉시 확인",GUILayout.Height(30))){songRankPreview=3;Launch("songs");}
            }
            EditorGUILayout.HelpBox("곡 선택 버튼은 위 기록 상태를 그대로 사용합니다. 전곡 SS 즉시 확인은 라벤더 SS를 표시합니다. 금색 SS는 기록 상태에서 별도 선택합니다. 샘플은 실제 기록에 반영되지 않습니다.",MessageType.None);
            Pair("튜토리얼 시작 대화","tutorial","튜토리얼 종료 대화","closing");
            chapter=EditorGUILayout.Popup("실습 단계",chapter,Chapters);
            if(GUILayout.Button(chapter==0?"이동 실습 (피노 원형 대사창)":"선택 실습부터 시작",GUILayout.Height(28)))Launch("practice");

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("곡 및 탄막 검수",EditorStyles.boldLabel);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(charts.Length>0)selected=EditorGUILayout.Popup("곡",selected,chartLabels);
                else EditorGUILayout.LabelField("등록 곡 없음");
                if(GUILayout.Button("갱신",GUILayout.Width(54)))RefreshCharts();
            }
            float duration=charts.Length>0?charts[selected].song.length:0f;
            seconds=EditorGUILayout.Slider("시작 위치 (초)",seconds,0f,Mathf.Max(0f,duration-.25f));
            EditorGUILayout.LabelField("선택 시각",TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss\.f")+" / "+TimeSpan.FromSeconds(duration).ToString(@"mm\:ss"));
            invincible=EditorGUILayout.Toggle("탄막 피격 무효",invincible);
            autoJudge=EditorGUILayout.Toggle("자동 판정 (시각 검수)",autoJudge);
            EditorGUILayout.HelpBox("중간 진입은 해당 시간부터 시작합니다. 이전 입력/유도탄 상태를 재연하지 않으며 자동 판정은 실제 입력 테스트가 아닙니다.",MessageType.None);
            using(new EditorGUI.DisabledScope(charts.Length==0))Pair("인게임 바로 시작","play","일시정지 확인","pause");

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("바이러스 · 탄막 단독 검수",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("선택곡 배경 + 실제 탄막/적/피노. 노트와 음악은 제외됩니다. 패턴당 적 한 마리, 최대 세 패턴을 겹쳐 확인합니다.",MessageType.Info);
            if(patternEntries.Count>0)
            {
                DrawPatternBrowser();
                if(multiplePatterns)
                    patternSpacing=EditorGUILayout.Slider("공격 기준 간격 (초)",patternSpacing,0f,8f);
                patternBpm=EditorGUILayout.Slider("검수 BPM",patternBpm,60f,220f);
                if(charts.Length>0&&GUILayout.Button("선택곡 BPM 사용"))
                    patternBpm=Mathf.Clamp(charts[selected].data.bpm,60f,220f);
                using(new EditorGUI.DisabledScope(charts.Length==0))
                    if(GUILayout.Button("탄막 재생 / 다시 재생",GUILayout.Height(32)))Launch("patterns");
                EditorGUILayout.HelpBox("위의 피격 무효 옵션을 사용합니다. 0초 간격은 공격 기준 박자를 맞추며 패턴마다 예고/실제 발사 시각은 다를 수 있습니다. 같은 위치의 고정 발사원은 겹칠 수 있습니다. 기록 및 원본 채보에 반영하지 않습니다.",MessageType.None);
            }
            else EditorGUILayout.LabelField("등록된 패턴 없음");
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("타격 효과",EditorStyles.boldLabel);
            kind=EditorGUILayout.Popup("입력 종류",kind,new[]{"L (왼쪽)","R (오른쪽)","W (휠)"});
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||!RuruEditorQARunner.Active))
            using(new EditorGUILayout.HorizontalScope())
            {
                foreach(string grade in Grades)
                    if(GUILayout.Button(grade))
                        RuruEditorQARunner.HitEffect(kind==0?MouseModeNoteKind.Left:kind==1?MouseModeNoteKind.Right:MouseModeNoteKind.Wheel,grade);
            }

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("화면 검수",EditorStyles.boldLabel);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("720p"))SetGameViewSize(1280,720);
                if(GUILayout.Button("1080p"))SetGameViewSize(1920,1080);
                if(GUILayout.Button("1440p"))SetGameViewSize(2560,1440);
                if(GUILayout.Button("4K"))SetGameViewSize(3840,2160);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("16:10"))SetGameViewSize(1920,1200);
                if(GUILayout.Button("21:9"))SetGameViewSize(2560,1080);
                if(GUILayout.Button("4:3"))SetGameViewSize(1440,1080);
            }
            if(GUILayout.Button("Game 뷰 전체 맞춤"))FitCurrentGameView();
            EditorGUILayout.HelpBox("해상도는 실제 렌더 크기, 맞춤은 에디터 표시 배율만 변경합니다. 화면비별 검수는 별도입니다.",MessageType.None);
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||!RuruEditorQARunner.Active))
                if(GUILayout.Button("현재 Game 뷰 PNG 저장"))RuruEditorQARunner.Capture();
            if(GUILayout.Button("캡처 폴더 열기"))
            {
                string folder=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../Library/RuruQA"));
                System.IO.Directory.CreateDirectory(folder);
                EditorUtility.RevealInFinder(folder);
            }
        }
        EditorGUILayout.EndScrollView();
        using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            if(GUILayout.Button("QA 종료 / Play Mode 정지",GUILayout.Height(32)))EditorApplication.isPlaying=false;
    }

    private static void FitCurrentGameView()
    {
        var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if(type==null)return;
        var view=GetWindow(type);
        view.Focus();
        FitGameView(view);
    }

    private static void FitGameView(EditorWindow view)
    {
        try
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
            var type=view.GetType();
            // Unity 2022.3 calculates the target in pixels and available
            // view in points, correctly accounting for editor DPI/toolbar.
            type.GetMethod("ConfigureZoomArea",flags).Invoke(view,null);
            var target=(Vector2)type.GetProperty("targetRenderSize",flags).GetValue(view);
            var area=(Rect)type.GetProperty("viewInWindow",flags).GetValue(view);
            float scale=(float)type.GetMethod("DefaultScaleForTargetInView",flags).Invoke(view,new object[]{target,area.size});
            if(scale<=0f||float.IsNaN(scale)||float.IsInfinity(scale))return;
            var zoom=type.GetField("m_ZoomArea",flags).GetValue(view);
            zoom.GetType().GetMethod("SetTransform",flags,null,new[]{typeof(Vector2),typeof(Vector2)},null)
                .Invoke(zoom,new object[]{Vector2.zero,Vector2.one*scale});
            type.GetField("m_defaultScale",flags).SetValue(view,scale);
            type.GetMethod("EnforceZoomAreaConstraints",flags).Invoke(view,null);
            view.Repaint();
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Ruru QA: 자동 맞춤 실패. Game 뷰 Scale을 직접 조절하세요. "+ex.Message);
        }
    }

    // Unity 2022.3 Editor-only GameView size API. If an Editor upgrade
    // changes internals, fail safely and retain the manual Game view dropdown.
    private static void SetGameViewSize(int width,int height)
    {
        try
        {
            var asm=typeof(EditorWindow).Assembly;
            var viewType=asm.GetType("UnityEditor.GameView");
            var sizesType=asm.GetType("UnityEditor.GameViewSizes");
            var sizeType=asm.GetType("UnityEditor.GameViewSize");
            var kindType=asm.GetType("UnityEditor.GameViewSizeType");
            var groupType=asm.GetType("UnityEditor.GameViewSizeGroupType");
            var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
            const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            var group=sizesType.GetMethod("GetGroup",flags).Invoke(sizes,new[]{Enum.Parse(groupType,"Standalone")});
            var gt=group.GetType();
            int count=(int)gt.GetMethod("GetTotalCount",flags).Invoke(group,null),index=-1;
            var getSize=gt.GetMethod("GetGameViewSize",flags);
            for(int i=0;i<count;i++)
            {
                var size=getSize.Invoke(group,new object[]{i});
                if((int)sizeType.GetProperty("width",flags).GetValue(size)==width&&
                    (int)sizeType.GetProperty("height",flags).GetValue(size)==height&&
                    sizeType.GetProperty("sizeType",flags).GetValue(size).ToString()=="FixedResolution")
                {index=i;break;}
            }
            if(index<0)
            {
                var size=Activator.CreateInstance(sizeType,flags,null,new object[]{
                    Enum.Parse(kindType,"FixedResolution"),width,height,"Ruru QA "+width+"x"+height},null);
                gt.GetMethod("AddCustomSize",flags).Invoke(group,new[]{size});
                index=count;
            }
            var view=GetWindow(viewType);
            // Use the same callback as Unity's GameView resolution dropdown.
            // Setting selectedSizeIndex alone leaves the previous zoom in place.
            viewType.GetMethod("SizeSelectionCallback",flags).Invoke(view,new object[]{index,null});
            view.Repaint();view.Focus();
            FitGameView(view);
            // A docked/maximized window can acquire its final rect on the
            // next editor layout. Refit once, not continuously during use.
            EditorApplication.delayCall+=()=>{if(view!=null)FitGameView(view);};
            SessionState.SetString(RuruEditorQARunner.StatusKey,"Game 뷰 "+width+"×"+height+" · 전체 맞춤");
        }
        catch(Exception ex)
        {
            Debug.LogWarning("Ruru QA: Game 뷰 크기 API 사용 불가. Game 뷰의 해상도 목록에서 직접 선택하세요. "+ex.Message);
            SessionState.SetString(RuruEditorQARunner.StatusKey,"Game 뷰 해상도 목록에서 직접 선택 필요");
        }
    }
}
