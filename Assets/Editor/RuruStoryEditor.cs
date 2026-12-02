using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RuruStoryEditor
{
    [MenuItem("Tools/Lulu In Beat/스토리/1. 튜토리얼 대사 편집")]
    public static void OpenTutorial()
    {
        Select("Assets/Resources/TutorialStory.asset");
    }

    [MenuItem("Tools/Lulu In Beat/스토리/2. 새 스토리 만들기")]
    public static void NewStory()
    {
        string path = EditorUtility.SaveFilePanelInProject("새 스토리 만들기", "NewStory", "asset",
            "스토리 데이터가 저장될 위치를 선택하세요.");
        if (string.IsNullOrEmpty(path)) return;
        var story = ScriptableObject.CreateInstance<StoryData>();
        story.title = System.IO.Path.GetFileNameWithoutExtension(path);
        story.storyId = System.Guid.NewGuid().ToString("N");
        story.lines = new[] { new StoryLine() };
        AssetDatabase.CreateAsset(story, path);
        AssetDatabase.SaveAssets();
        Selection.activeObject = story;
        EditorGUIUtility.PingObject(story);
    }

    [MenuItem("Tools/Lulu In Beat/스토리/3. 스토리 연결 설정")]
    public static void OpenRoutes()
    {
        Select("Assets/Resources/StoryFlowSettings.asset");
    }

    [MenuItem("Tools/Lulu In Beat/스토리/4. 스토리 씬 열기 및 UI 편집 준비")]
    public static void OpenStoryScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        const string path = "Assets/Scene/StoryScene.unity";
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        StorySceneController controller = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            controller = root.GetComponentInChildren<StorySceneController>(true);
            if (controller != null) break;
        }
        if (controller == null)
        {
            Debug.LogError("StorySceneController가 없습니다.");
            return;
        }
        var serialized = new SerializedObject(controller);
        if (serialized.FindProperty("storyCanvas").objectReferenceValue == null)
        {
            Undo.RegisterFullObjectHierarchyUndo(controller.gameObject, "스토리 UI 만들기");
            controller.BuildUI();
            serialized.Update();
            var canvas = serialized.FindProperty("storyCanvas").objectReferenceValue as Canvas;
            if (canvas != null) Undo.RegisterCreatedObjectUndo(canvas.gameObject, "스토리 Canvas 만들기");
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
        }
        Selection.activeGameObject = controller.gameObject;
        EditorGUIUtility.PingObject(controller);
    }

    [MenuItem("Tools/Lulu In Beat/스토리/배경 연결 검사")]
    public static void CheckBackgrounds()
    {
        string report="";
        foreach(string name in new[]{"Story_Lulu","Story_Pino"})
        {
            string path="Assets/Resources/RuruArt/Story/"+name+".png";
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)
            {
                report+=name+": 파일을 찾지 못했습니다. "+path+"\n";
                continue;
            }
            if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single)
            {
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.mipmapEnabled=false;
                importer.SaveAndReimport();
            }
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            report+=name+(sprite!=null?": 연결 정상":": Sprite 변환 실패")+"\n";
        }
        EditorUtility.DisplayDialog("스토리 배경 연결 검사",report,"확인");
    }

    private static void Select(string path)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset == null) { Debug.LogError("스토리 에셋이 없습니다: " + path); return; }
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }
}

[CustomEditor(typeof(StoryData))]
public sealed class RuruStoryDataInspector : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        Field("storyId", "스토리 고유 ID");
        Field("title", "스토리 제목");
        Field("background", "기본 배경");
        Field("music", "배경 음악");
        Field("secondsPerCharacter", "한 글자 표시 시간 (초)");
        EditorGUILayout.HelpBox("Lines의 Size 또는 + / - 버튼으로 대사를 추가·삭제하고, 순서를 바꾸세요. Speaker는 화자, Text는 대사, Expression은 표정 번호입니다. Left/Right Portrait에 직접 이미지를 넣으면 공용 표정 대신 표시합니다.", MessageType.Info);
        Field("lines", "대사 목록");
        serializedObject.ApplyModifiedProperties();
    }

    private void Field(string name, string label)
    {
        EditorGUILayout.PropertyField(serializedObject.FindProperty(name), new GUIContent(label), true);
    }
}

[CustomEditor(typeof(StoryFlowSettings))]
public sealed class RuruStoryFlowInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("BeforeTutorial: 최초 튜토리얼 전 / AfterTutorial: 튜토리얼 종료 후 / AfterSongClear: 곡 클리어 결과에서 곡 선택 버튼을 누를 때. 여러 항목을 추가하면 등록 순서대로 재생됩니다. Story가 비어 있으면 무시합니다. Chart를 비우면 모든 곡에 적용됩니다.", MessageType.Info);
        EditorGUILayout.HelpBox("Episodes: 타이틀 스토리 목록. Required Clears는 서로 다른 일반곡의 클리어 수, Prerequisite Id는 먼저 볼 이야기의 ID. Prologue는 최초 시작용/재감상용. 등록 순서대로 표시됩니다.",MessageType.Info);
        DrawDefaultInspector();
    }
}

[CustomEditor(typeof(TutorialStoryData))]
public sealed class RuruTutorialStoryInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Opening/Closing의 대사는 자유롭게 추가·삭제·정렬할 수 있습니다. ChapterNames/Guides/Success/Lead는 실제 채보의 실습 6단계와 연결되어 있으므로 배열의 순서를 유지하세요. IncompleteClosing을 비우면 실패 여부와 관계없이 첫 종료 대사가 표시됩니다.", MessageType.Info);
        DrawDefaultInspector();
    }
}

public sealed class RuruStoryWorkspace : EditorWindow
{
    private UnityEngine.Object asset;
    private int section, selected;
    private Vector2 listScroll, detailScroll;
    private RuruOriginalUITheme theme;
    [MenuItem("Tools/Lulu In Beat/스토리/0. 스토리 편집기")]
    public static void Open()
    {
        var window=GetWindow<RuruStoryWorkspace>("스토리 편집기");
        window.minSize=new Vector2(720,420);
        if(window.asset==null)window.asset=AssetDatabase.LoadAssetAtPath<TutorialStoryData>("Assets/Resources/TutorialStory.asset");
        window.Show();
    }
    private void OnGUI()
    {
        if(theme==null)theme=Resources.Load<RuruOriginalUITheme>("RuruOriginalUITheme");
        using(new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            EditorGUI.BeginChangeCheck();
            asset=EditorGUILayout.ObjectField(asset,typeof(ScriptableObject),false);
            if(EditorGUI.EndChangeCheck()){selected=0;section=0;}
            if(GUILayout.Button("튜토리얼",EditorStyles.toolbarButton)){asset=Resources.Load<TutorialStoryData>("TutorialStory");selected=0;section=0;}
            if(GUILayout.Button("등록 목록",EditorStyles.toolbarButton)) RuruStoryEditor.OpenRoutes();
            if(GUILayout.Button("새 이야기",EditorStyles.toolbarButton)) RuruStoryEditor.NewStory();
            if(GUILayout.Button("저장",EditorStyles.toolbarButton))AssetDatabase.SaveAssets();
        }
        if(!(asset is TutorialStoryData)&&!(asset is StoryData)){EditorGUILayout.HelpBox("TutorialStory 또는 StoryData 에셋을 선택하세요.",MessageType.Info);return;}
        var so=new SerializedObject(asset);so.Update();
        if(asset is TutorialStoryData)
        {
            int before=section;section=GUILayout.Toolbar(section,new[]{"도입부","종료 대사","실습 안내"});
            if(before!=section)selected=0;
            if(section==2)
            {
                detailScroll=EditorGUILayout.BeginScrollView(detailScroll);
                foreach(string k in new[]{"chapterNames","chapterGuides","chapterSuccess","chapterLead","checkpointFailure","incompleteClosing"})
                    EditorGUILayout.PropertyField(so.FindProperty(k),true);
                EditorGUILayout.EndScrollView();so.ApplyModifiedProperties();return;
            }
        }
        var lines=so.FindProperty(asset is StoryData?"lines":section==0?"opening":"closing");
        selected=Mathf.Clamp(selected,0,Mathf.Max(0,lines.arraySize-1));
        using(new EditorGUILayout.HorizontalScope())
        {
            using(new EditorGUILayout.VerticalScope(GUILayout.Width(position.width*.43f)))
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("+")){int i=lines.arraySize;lines.InsertArrayElementAtIndex(i);selected=i;var el=lines.GetArrayElementAtIndex(i);el.FindPropertyRelative("speaker").stringValue="루루";el.FindPropertyRelative("text").stringValue="";el.FindPropertyRelative("expression").intValue=1;el.FindPropertyRelative("kind").enumValueIndex=0;el.FindPropertyRelative("motion").enumValueIndex=0;el.FindPropertyRelative("holdSeconds").floatValue=.5f;el.FindPropertyRelative("changeMusic").boolValue=false;el.FindPropertyRelative("music").objectReferenceValue=null;el.FindPropertyRelative("portraitPlacement").enumValueIndex=0;el.FindPropertyRelative("hideLeft").boolValue=false;el.FindPropertyRelative("hideRight").boolValue=true;foreach(string k in new[]{"leftPortrait","rightPortrait","background","sound"})el.FindPropertyRelative(k).objectReferenceValue=null;}
                    using(new EditorGUI.DisabledScope(lines.arraySize==0))
                    {
                        if(GUILayout.Button("복제"))
                        {
                            var src=lines.GetArrayElementAtIndex(selected);
                            string who=src.FindPropertyRelative("speaker").stringValue, words=src.FindPropertyRelative("text").stringValue;
                            int expression=src.FindPropertyRelative("expression").intValue;
                            int placement=src.FindPropertyRelative("portraitPlacement").enumValueIndex;
                            int lineKind=src.FindPropertyRelative("kind").enumValueIndex,motion=src.FindPropertyRelative("motion").enumValueIndex;
                            float hold=src.FindPropertyRelative("holdSeconds").floatValue;
                            bool changeMusic=src.FindPropertyRelative("changeMusic").boolValue;
                            bool left=src.FindPropertyRelative("hideLeft").boolValue,right=src.FindPropertyRelative("hideRight").boolValue;
                            string[] keys={"leftPortrait","rightPortrait","background","sound","music"};
                            var refs=new UnityEngine.Object[keys.Length];
                            for(int i=0;i<keys.Length;i++)refs[i]=src.FindPropertyRelative(keys[i]).objectReferenceValue;
                            lines.InsertArrayElementAtIndex(selected+1);selected++;
                            var dst=lines.GetArrayElementAtIndex(selected);
                            dst.FindPropertyRelative("speaker").stringValue=who;dst.FindPropertyRelative("text").stringValue=words;
                            dst.FindPropertyRelative("expression").intValue=expression;
                            dst.FindPropertyRelative("portraitPlacement").enumValueIndex=placement;
                            dst.FindPropertyRelative("kind").enumValueIndex=lineKind;dst.FindPropertyRelative("motion").enumValueIndex=motion;
                            dst.FindPropertyRelative("holdSeconds").floatValue=hold;dst.FindPropertyRelative("changeMusic").boolValue=changeMusic;
                            dst.FindPropertyRelative("hideLeft").boolValue=left;dst.FindPropertyRelative("hideRight").boolValue=right;
                            for(int i=0;i<keys.Length;i++)dst.FindPropertyRelative(keys[i]).objectReferenceValue=refs[i];
                        }
                        if(GUILayout.Button("삭제")){lines.DeleteArrayElementAtIndex(selected);selected=Mathf.Max(0,selected-1);}
                        if(GUILayout.Button("↑")&&selected>0){lines.MoveArrayElement(selected,selected-1);selected--;}
                        if(GUILayout.Button("↓")&&selected<lines.arraySize-1){lines.MoveArrayElement(selected,selected+1);selected++;}
                    }
                }
                listScroll=EditorGUILayout.BeginScrollView(listScroll);
                for(int i=0;i<lines.arraySize;i++)
                {
                    var el=lines.GetArrayElementAtIndex(i);string text=el.FindPropertyRelative("text").stringValue??"";
                    string who=el.FindPropertyRelative("kind").enumValueIndex==1?"지문":el.FindPropertyRelative("kind").enumValueIndex==2?"대기":el.FindPropertyRelative("speaker").stringValue;
                    if(GUILayout.Toggle(selected==i,(i+1).ToString("00")+"  "+who+"   "+text.Replace("\n"," ").Substring(0,Mathf.Min(text.Length,30)),"Button"))selected=i;
                }
                EditorGUILayout.EndScrollView();
            }
            using(new EditorGUILayout.VerticalScope())
            {
                detailScroll=EditorGUILayout.BeginScrollView(detailScroll);
                if(lines.arraySize>0)
                {
                    selected=Mathf.Clamp(selected,0,lines.arraySize-1);
                    var el=lines.GetArrayElementAtIndex(selected);var who=el.FindPropertyRelative("speaker");
                    if(asset is StoryData)
                    {
                        var kind=el.FindPropertyRelative("kind");
                        kind.enumValueIndex=EditorGUILayout.Popup("줄 유형",kind.enumValueIndex,new[]{"대사","상황 지문","시간 대기"});
                        if(kind.enumValueIndex==1)EditorGUILayout.HelpBox("이름 숨김 및 인물 감광. 화자는 표시되지 않으며 시점/배경을 고르는 내부 값입니다.",MessageType.Info);
                        if(kind.enumValueIndex==2)EditorGUILayout.PropertyField(el.FindPropertyRelative("holdSeconds"),new GUIContent("대기 시간 (초)"));
                        EditorGUILayout.PropertyField(el.FindPropertyRelative("motion"),new GUIContent("인물 행동"));
                        EditorGUILayout.PropertyField(el.FindPropertyRelative("changeMusic"),new GUIContent("BGM 변경"));
                        if(el.FindPropertyRelative("changeMusic").boolValue)EditorGUILayout.PropertyField(el.FindPropertyRelative("music"),new GUIContent("BGM (비움 = 정지)"));
                    }
                    EditorGUILayout.PropertyField(who,new GUIContent("화자 / 시점"));
                    var exp=el.FindPropertyRelative("expression");
                    bool pino=who.stringValue=="피노";
                    string[] names=pino?new[]{"기본값","고민","기본","당당","소개","의문"}:new[]{"기본값","고민","기본","불만","응원"};
                    exp.intValue=EditorGUILayout.Popup("화자 표정",Mathf.Clamp(exp.intValue+1,0,names.Length-1),names)-1;
                    Sprite sprite=theme==null?null:StorySceneController.Portrait(null,pino?theme.pinoDialoguePortraits:theme.luluDialoguePortraits,exp.intValue);
                    if(sprite!=null)
                    {
                        var tex=AssetPreview.GetAssetPreview(sprite);
                        if(tex!=null)GUILayout.Label(tex,GUILayout.Width(145),GUILayout.Height(145));else Repaint();
                    }
                    EditorGUILayout.PropertyField(el.FindPropertyRelative("text"),new GUIContent("대사"));
                    var placementProperty=el.FindPropertyRelative("portraitPlacement");
                    placementProperty.enumValueIndex=EditorGUILayout.Popup("단독 인물 위치",placementProperty.enumValueIndex,new[]{"자동 (루루 오른쪽 / 피노 왼쪽)","왼쪽","중앙","오른쪽"});
                    foreach(string k in new[]{"hideLeft","hideRight","leftPortrait","rightPortrait","background","sound"})EditorGUILayout.PropertyField(el.FindPropertyRelative(k),true);
                    if(string.IsNullOrWhiteSpace(el.FindPropertyRelative("text").stringValue))EditorGUILayout.HelpBox("빈 대사입니다.",MessageType.Warning);
                    if(who.stringValue=="루루"&&!el.FindPropertyRelative("hideRight").boolValue||who.stringValue=="피노"&&!el.FindPropertyRelative("hideLeft").boolValue)
                        EditorGUILayout.HelpBox("현실과 게임 내부를 분리할 경우 상대 인물을 숨기세요.",MessageType.Info);
                }
                EditorGUILayout.EndScrollView();
            }
        }
        so.ApplyModifiedProperties();
    }
}
