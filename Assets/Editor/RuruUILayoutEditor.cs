#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

// Capture the actual composed screen, not a screenshot. The result is a
// normal editable prefab with RectTransforms, Images, text and buttons.
public sealed class RuruUILayoutEditor : EditorWindow
{
    const string Folder="Assets/Resources/RuruUILayouts";
    [MenuItem("Tools/Lulu In Beat/UI 편집 프리팹")]
    public static void Open(){GetWindow<RuruUILayoutEditor>("UI 편집");}

    private Vector2 inspectorScroll;
    private string elementSearch = "";
    private bool showElementList;

    private void OnGUI()
    {
        var scene=SceneManager.GetActiveScene();
        string path=Folder+"/"+scene.name+".prefab";
        EditorGUILayout.LabelField("현재 씬",scene.name);
        EditorGUILayout.HelpBox("Play 중 편집할 화면을 띄운 뒤 'UI 프리팹 만들기'를 누르세요. Play를 끝내고 저장된 프리팹을 열어 Hierarchy 및 Inspector에서 편집합니다. 게임 동작은 기존 코드가 담당하고, 프리팹에서 바꾼 값만 실제 화면에 반영됩니다.",MessageType.Info);
        using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            if(GUILayout.Button("전체 화면 편집 준비 / 갱신",GUILayout.Height(36)))RuruUILayoutAutoPrepare.Begin();
        using(new EditorGUI.DisabledScope(!Application.isPlaying))
            if(GUILayout.Button("현재 씬 UI 프리팹 만들기 / 업데이트",GUILayout.Height(34)))Capture(scene,path);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        using(new EditorGUI.DisabledScope(prefab==null||Application.isPlaying))
            if(GUILayout.Button("UI 프리팹 편집",GUILayout.Height(32)))AssetDatabase.OpenAsset(prefab);
        if(prefab!=null)EditorGUILayout.ObjectField("편집용 프리팹",prefab,typeof(GameObject),false);
        if(!Application.isPlaying && AssetDatabase.IsValidFolder(Folder))
        {
            EditorGUILayout.LabelField("저장된 모든 화면",EditorStyles.boldLabel);
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{Folder}))
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if(asset!=null && GUILayout.Button(asset.name+" 편집"))AssetDatabase.OpenAsset(asset);
            }
        }
        showElementList = EditorGUILayout.Foldout(showElementList, "현재 씬 / 프리팹 Text · Image 목록", true);
        if (showElementList)
        {
            elementSearch = EditorGUILayout.TextField("검색", elementSearch);
            inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll, GUILayout.Height(260));
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var roots = stage != null ? new[]{stage.prefabContentsRoot} : scene.GetRootGameObjects();
            foreach (var root in roots)
                foreach (var g in root.GetComponentsInChildren<Graphic>(true))
                {
                    if (!(g is TMP_Text || g is Text || g is Image || g is RawImage)) continue;
                    string entry = g.gameObject.name + "  [" + g.GetType().Name + "]";
                    if (!string.IsNullOrEmpty(elementSearch) &&
                        entry.IndexOf(elementSearch, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (GUILayout.Button(entry, EditorStyles.miniButton))
                    {
                        Selection.activeGameObject = g.gameObject;
                        EditorGUIUtility.PingObject(g.gameObject);
                    }
                }
            EditorGUILayout.EndScrollView();
        }
        EditorGUILayout.HelpBox("노트, 탄환, 판정 이펙트처럼 계속 생기는 물체는 채보/탄막 에디터와 해당 컴포넌트의 Inspector에서 수정합니다. 정적 UI는 숨겨진 패널까지 개별 Text/Image로 저장합니다. 스토리와 로딩도 포함됩니다. 버튼 동작이나 점수 데이터는 복제하지 않습니다.",MessageType.None);
    }

    private static bool Skip(string name)
    {
        return name.StartsWith("MouseNote_")||name.StartsWith("Judge_")||
            name.StartsWith("AdvancedBullet")||name.StartsWith("Enemy01_")||
            name.StartsWith("AttackWarning")||name.StartsWith("JudgementVfx")||
            name.StartsWith("TapPulse")||name.StartsWith("PinoHIT_")||
            name.StartsWith("Bullet_")||name.StartsWith("Projectile_")||
            name=="StartCountdown"||
            name.StartsWith("ScreenPowerOverlay")||name.StartsWith("WheelRail_");
    }

    internal static void Capture(Scene scene,string path)
    {
        if(!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources","RuruUILayouts");
        var previous=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var old=new Dictionary<string,RuruUILayoutElement>();
        if(previous!=null)
            foreach(var e in previous.GetComponentsInChildren<RuruUILayoutElement>(true))old[e.TargetPath]=e;
        var sourceCanvases=new List<Canvas>();
        if(path==Folder+"/Loading.prefab")
        {
            var loading=SceneLoadingTransition.PrepareLayoutForEditor();
            if(loading!=null)sourceCanvases.Add(loading);
        }
        else
        {
            foreach(var root in scene.GetRootGameObjects())
                foreach(var canvas in root.GetComponentsInChildren<Canvas>(true))
                    if(canvas.isRootCanvas)sourceCanvases.Add(canvas);
        }
        if(sourceCanvases.Count==0){EditorUtility.DisplayDialog("UI 편집","이 씬에는 Canvas가 없습니다.","확인");return;}
        Canvas.ForceUpdateCanvases();
        var temp=new GameObject(scene.name+"_UILayout",typeof(RectTransform));
        try
        {
            foreach(var canvas in sourceCanvases)
            {
                var rect=Clone(canvas.transform as RectTransform,temp.transform,old);
                if(rect==null)continue;
                var c=rect.gameObject.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;
                c.sortingOrder=canvas.sortingOrder;
                var from=canvas.GetComponent<CanvasScaler>();
                if(from!=null)
                {
                    var scaler=rect.gameObject.AddComponent<CanvasScaler>();
                    scaler.uiScaleMode=from.uiScaleMode;scaler.referenceResolution=from.referenceResolution;
                    scaler.screenMatchMode=from.screenMatchMode;scaler.matchWidthOrHeight=from.matchWidthOrHeight;
                    scaler.referencePixelsPerUnit=from.referencePixelsPerUnit;scaler.scaleFactor=from.scaleFactor;
                }
            }
            // Never silently delete an edited element if its lazy-built panel
            // has not been opened in this capture.
            var captured=new HashSet<string>();
            foreach(var element in temp.GetComponentsInChildren<RuruUILayoutElement>(true))captured.Add(element.TargetPath);
            foreach(var prior in old.Keys)
                if(!captured.Contains(prior) && !RetiredHudPath(prior))
                {
                    EditorUtility.DisplayDialog("기존 UI 보존","이전에 저장한 UI 일부가 현재 화면에 없습니다. 해당 메뉴를 먼저 열어 주세요. 기존 프리팹은 그대로 유지됩니다.","확인");
                    return;
                }
            var saved=PrefabUtility.SaveAsPrefabAsset(temp,path);
            if(saved==null)throw new System.Exception("프리팹 저장 실패");
            AssetDatabase.SaveAssets();
            Selection.activeObject=saved;
            EditorGUIUtility.PingObject(saved);
        }
        finally{DestroyImmediate(temp);}
    }

    private static bool RetiredHudPath(string path)
    {
        // Removed gameplay reward and result statistic.
        if(path.Contains("/GrazeFeedback#"))return true;
        if(path.Contains("/ResultStatisticsCard#") &&
            (path.Contains("/DetailCaption2#") || path.Contains("/DetailValue2#")))return true;
        if(!path.Contains("/HUD_Readouts#"))return false;
        foreach(string name in new[]{"StabilityStatus_Runtime","StabilityPercent","StabilityWing","SongTime","SongProgressTrack","ReadoutSeparator","HUDLowerEdge"})
            if(path.Contains("/"+name+"#"))return true;
        return false;
    }

    private static RectTransform Clone(RectTransform source,Transform parent,Dictionary<string,RuruUILayoutElement> old)
    {
        if(source==null||Skip(source.name))return null;
        var go=new GameObject(source.name,typeof(RectTransform));
        var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
        rt.anchorMin=source.anchorMin;rt.anchorMax=source.anchorMax;rt.pivot=source.pivot;
        rt.sizeDelta=source.sizeDelta;rt.anchoredPosition3D=source.anchoredPosition3D;
        rt.localScale=source.localScale;rt.localRotation=source.localRotation;
        var fromImage=source.GetComponent<Image>();
        if(fromImage!=null){
            var i=go.AddComponent<Image>();
            if(fromImage.sprite!=null&&EditorUtility.IsPersistent(fromImage.sprite))i.sprite=fromImage.sprite;
            i.color=fromImage.color;i.type=fromImage.type;i.preserveAspect=fromImage.preserveAspect;
            i.raycastTarget=false;i.fillMethod=fromImage.fillMethod;i.fillAmount=fromImage.fillAmount;i.fillOrigin=fromImage.fillOrigin;i.fillClockwise=fromImage.fillClockwise;i.enabled=fromImage.enabled;
        }
        var fromText=source.GetComponent<TMP_Text>();
        if(fromText!=null){
            var t=go.AddComponent<TextMeshProUGUI>();
            t.font=fromText.font;t.text=fromText.text;t.color=fromText.color;t.fontSize=fromText.fontSize;
            t.fontSizeMin=fromText.fontSizeMin;t.fontSizeMax=fromText.fontSizeMax;
            t.enableAutoSizing=fromText.enableAutoSizing;t.enableWordWrapping=fromText.enableWordWrapping;
            t.alignment=fromText.alignment;t.fontStyle=fromText.fontStyle;t.overflowMode=fromText.overflowMode;t.raycastTarget=false;
            t.enabled=fromText.enabled;t.characterSpacing=fromText.characterSpacing;t.margin=fromText.margin;
        }
        var legacy=source.GetComponent<Text>();
        if(legacy!=null && fromText==null){
            var t=go.AddComponent<Text>();
            t.font=legacy.font;t.fontSize=legacy.fontSize;t.text=legacy.text;t.color=legacy.color;t.alignment=legacy.alignment;t.fontStyle=legacy.fontStyle;t.enabled=legacy.enabled;t.raycastTarget=false;
        }
        var raw=source.GetComponent<RawImage>();
        if(raw!=null){
            var i=go.AddComponent<RawImage>();if(raw.texture!=null&&EditorUtility.IsPersistent(raw.texture))i.texture=raw.texture;i.uvRect=raw.uvRect;i.color=raw.color;i.enabled=raw.enabled;i.raycastTarget=false;
        }
        var aspect=source.GetComponent<AspectRatioFitter>();
        if(aspect!=null){var fit=go.AddComponent<AspectRatioFitter>();fit.aspectMode=aspect.aspectMode;fit.aspectRatio=aspect.aspectRatio;}
        var fromButton=source.GetComponent<Button>();
        if(fromButton!=null){
            var b=go.AddComponent<Button>();b.targetGraphic=go.GetComponent<Graphic>();
            b.colors=fromButton.colors;b.transition=fromButton.transition;
        }
        go.SetActive(source.gameObject.activeSelf);
        var element=go.AddComponent<RuruUILayoutElement>();
        string path=RuruUILayoutElement.PathOf(source);
        element.CaptureBaseline(path);
        if(old.TryGetValue(path,out var existing)){existing.ApplyTo(rt);element.PreserveEditedBaseline(existing);}
        foreach(Transform child in source)Clone(child as RectTransform,rt,old);
        go.SetActive(source.gameObject.activeSelf);
        return rt;
    }
}

// The user only needs to invoke this once. It enters the actual scenes in
// the Editor, captures their authored layout, then leaves Play mode.
// Existing prefab designs are never overwritten by automatic preparation.
[InitializeOnLoad]
internal static class RuruUILayoutAutoPrepare
{
    private const string Running="Ruru.UI.Prepare.Running";
    private const string OldStart="Ruru.UI.Prepare.OldStart";
    private static readonly string[] Scenes={"TitleScene","SongSelectScene","Tutorial","Mouse","StoryScene","Loading"};
    private static int index,phase;
    private static double due;
    static RuruUILayoutAutoPrepare()
    {
        EditorApplication.playModeStateChanged+=StateChanged;
        EditorApplication.update+=Tick;
    }
    internal static void Begin()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        SessionState.SetString(OldStart,EditorSceneManager.playModeStartScene!=null?
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene):"");
        SessionState.SetBool(Running,true);
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scene/TitleScene.unity");
        EditorApplication.isPlaying=true;
    }
    private static void StateChanged(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Running,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {
            index=0;phase=0;due=EditorApplication.timeSinceStartup+1;
        }
        else if(state==PlayModeStateChange.EnteredEditMode)
        {
            string previous=SessionState.GetString(OldStart,"");
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(previous)?null:
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.SetBool(Running,false);
            EditorApplication.delayCall+=RuruUILayoutEditor.Open;
        }
    }
    private static void Tick()
    {
        if(!EditorApplication.isPlaying||!SessionState.GetBool(Running,false)||
            EditorApplication.timeSinceStartup<due)return;
        if(index>=Scenes.Length){EditorApplication.isPlaying=false;return;}
        string scene=Scenes[index];
        string path="Assets/Resources/RuruUILayouts/"+scene+".prefab";
        if(scene=="Loading")
        {
            try { RuruUILayoutEditor.Capture(SceneManager.GetActiveScene(),path); }
            catch(System.Exception error)
            {
                Debug.LogException(error);
                EditorApplication.isPlaying=false;
                return;
            }
            index++;phase=0;due=EditorApplication.timeSinceStartup+.25;return;
        }
        if(phase==0)
        {
            Time.timeScale=1;AudioListener.pause=false;
            if(SceneManager.GetActiveScene().name!=scene)SceneManager.LoadScene(scene);
            phase=1;due=EditorApplication.timeSinceStartup+(scene=="TitleScene"?4:1.5);return;
        }
        if(phase==1&&scene=="TitleScene")
        {
            var title=Object.FindObjectOfType<TitleMenuController>(true);
            if(title!=null){title.SetInputEnabled(true);title.OpenSettings();}
            phase=2;due=EditorApplication.timeSinceStartup+1;return;
        }
        try
        {
            if(SceneManager.GetActiveScene().name!=scene)
                throw new System.Exception("UI 준비 중 씬 전환 실패: "+scene);
            RuruUILayoutEditor.Capture(SceneManager.GetActiveScene(),path);
        }
        catch(System.Exception error)
        {
            Debug.LogException(error);
            EditorApplication.isPlaying=false;
            return;
        }
        index++;phase=0;due=EditorApplication.timeSinceStartup+.25;
    }
}
#endif
