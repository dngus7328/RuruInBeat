using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class LuluCoreScenesEditModeTests
{
    private static readonly string[] CoreScenes =
    {
        "Assets/Scene/TitleScene.unity",
        "Assets/Scene/SongSelectScene.unity",
        "Assets/Scene/Mouse.unity"
    };

    [Test]
    public void MainMenuAndSharedMouseScenesExistInBuild()
    {
        string[] enabled = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        foreach (string scene in CoreScenes)
        {
            Assert.Contains(scene, enabled,
                "A required scene is not enabled in Build Settings: " + scene);
            Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(scene),
                "The scene asset is missing: " + scene);
        }
    }

    [Test]
    public void LegacySongSpecificScenesStayDisabled()
    {
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.path.StartsWith("Assets/Scene/Mouse_",
                StringComparison.OrdinalIgnoreCase))
                Assert.IsFalse(scene.enabled,
                    "Legacy song-specific scene should not be built: " +
                    scene.path);
        }
    }

    [Test]
    public void ChartCatalogReferencesRealChartAssets()
    {
        var catalog = AssetDatabase.LoadMainAssetAtPath(
            "Assets/Resources/SongSelectChartCatalog.asset");
        Assert.IsNotNull(catalog, "Song selection chart catalog is missing.");

        var serialized = new SerializedObject(catalog);
        SerializedProperty charts = serialized.FindProperty("chartFiles");
        Assert.IsNotNull(charts, "Chart catalog has no chartFiles array.");
        Assert.GreaterOrEqual(charts.arraySize, 6,
            "Expected at least six chart entries in the song catalog.");

        for (int i = 0; i < charts.arraySize; i++)
            Assert.IsNotNull(
                charts.GetArrayElementAtIndex(i).objectReferenceValue,
                "Chart catalog entry " + i + " refers to a missing asset.");
    }

    [TestCase("Assets/Scene/Mouse.unity")]
    [TestCase("Assets/Scene/Tutorial.unity")]
    public void PauseMenuMaintainsCompactPanelAndReadableHitAreas(string path)
    {
        // Unity 2022.3 does not expose OpenPreviewScene as a public API.
        // Reuse an already loaded scene; never close or save the user's scene.
        var scene = SceneManager.GetSceneByPath(path);
        bool wasPresent = scene.IsValid();
        bool openedForTest = !wasPresent || !scene.isLoaded;
        var previousActive = SceneManager.GetActiveScene();
        if (openedForTest)
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var panel = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RectTransform>(true))
                .Single(t => t.name == "PauseSideMenu" && t.parent != null && t.parent.name == "PausePanel");
            Assert.That(panel.sizeDelta.x, Is.EqualTo(400f).Within(.01f));
            Assert.That(panel.sizeDelta.y, Is.EqualTo(320f).Within(.01f));
            // Mouse has later manually authored placement; Tutorial retains
            // its compact original. Test the real layout, not obsolete offsets.
            bool isMouse = path.EndsWith("/Mouse.unity", System.StringComparison.Ordinal);
            Assert.That(panel.anchoredPosition.x, Is.EqualTo(isMouse ? -9f : -86f).Within(.01f));
            Assert.That(panel.sizeDelta.x * panel.sizeDelta.y / (1920f * 1080f), Is.LessThan(.08f));
            Assert.That(panel.pivot.x, Is.EqualTo(1f).Within(.01f));
            Assert.IsNull(panel.Find("PauseBorder"), "A floating menu card must not return.");
            var shade=panel.parent.Find("PauseEdgeShade") as RectTransform;
            Assert.IsNotNull(shade);
            Assert.That(shade.anchorMin.y,Is.EqualTo(0f));
            Assert.That(shade.anchorMax.y,Is.EqualTo(1f));
            var names = new[] { "ResumeFromPause", "RestartFromPause", "SongSelectFromPause" };
            var labels = new[] { "계속하기", "다시 도전", "곡 선택" };
            float previousBottom = float.PositiveInfinity;
            for (int i = 0; i < names.Length; i++)
            {
                var row = panel.Find(names[i]) as RectTransform;
                Assert.IsNotNull(row, names[i]);
                Vector2 size = Vector2.Scale(row.anchorMax - row.anchorMin, panel.sizeDelta) + row.sizeDelta;
                Assert.That(size.x, Is.EqualTo(336f).Within(.01f));
                Assert.That(size.y, Is.EqualTo(60f).Within(.01f));
                if (isMouse)
                {
                    float[] authoredY = { 12f, -164f, -324f };
                    Assert.That(row.anchoredPosition.x, Is.EqualTo(39f).Within(.01f));
                    Assert.That(row.anchoredPosition.y, Is.EqualTo(authoredY[i]).Within(.01f));
                }
                else
                    Assert.That(row.anchorMin.y * panel.sizeDelta.y, Is.EqualTo(172f - 76f * i).Within(.01f));
                // A larger hit rectangle may extend outside the menu's own
                // empty bounds but cannot extend outside the 1920x1080 canvas
                // or overlap the preceding actionable row.
                Vector2 anchor = new Vector2(
                    Mathf.Lerp(row.anchorMin.x,row.anchorMax.x,row.pivot.x),
                    Mathf.Lerp(row.anchorMin.y,row.anchorMax.y,row.pivot.y));
                Vector2 center = Vector2.Scale(anchor - panel.pivot,panel.sizeDelta) + row.anchoredPosition;
                Vector2 low = center - Vector2.Scale(size,row.pivot);
                Vector2 high = low + size;
                Assert.That(panel.anchoredPosition.x + high.x, Is.LessThanOrEqualTo(.01f));
                Assert.That(panel.anchoredPosition.x + low.x, Is.GreaterThanOrEqualTo(-1920f));
                Assert.That(panel.anchoredPosition.y + high.y, Is.LessThanOrEqualTo(540f));
                Assert.That(panel.anchoredPosition.y + low.y, Is.GreaterThanOrEqualTo(-540f));
                Assert.That(high.y, Is.LessThanOrEqualTo(previousBottom + .01f), "Pause hit areas overlap");
                previousBottom = low.y;
                Assert.IsNotNull(row.GetComponent("Button"));
                var visual = row.Find("RowVisual") as RectTransform;
                Assert.IsNotNull(visual);
                Vector2 artSize = Vector2.Scale(visual.anchorMax - visual.anchorMin, size) + visual.sizeDelta;
                Assert.That(artSize.x, Is.EqualTo(224f).Within(.01f));
                Assert.That(artSize.y, Is.EqualTo(48f).Within(.01f));
                var visualImage = visual.GetComponent("Image");
                Assert.IsNotNull(visualImage);
                Assert.IsFalse(new SerializedObject(visualImage).FindProperty("m_RaycastTarget").boolValue);
                var label = row.Find("ButtonText");
                Assert.IsNotNull(label);
                var tmp = label.GetComponent("TextMeshProUGUI");
                Assert.IsNotNull(tmp);
                var serialized = new SerializedObject(tmp);
                Assert.AreEqual(labels[i], serialized.FindProperty("m_text").stringValue);
                Assert.That(serialized.FindProperty("m_fontSize").floatValue, Is.EqualTo(28f).Within(.01f));
                Assert.That(serialized.FindProperty("m_characterSpacing").floatValue,Is.EqualTo(4f));
                Assert.That(serialized.FindProperty("m_wordSpacing").floatValue,Is.EqualTo(12f));
            }
        }
        finally
        {
            if (openedForTest && scene.IsValid() && scene.isLoaded)
                EditorSceneManager.CloseScene(scene, !wasPresent);
            if (previousActive.IsValid() && previousActive.isLoaded && SceneManager.GetActiveScene() != previousActive)
                SceneManager.SetActiveScene(previousActive);
        }
    }

    [TestCase(1280f,720f,.6666667f)]
    [TestCase(1920f,1080f,1f)]
    [TestCase(2560f,1440f,1.3333333f)]
    [TestCase(2560f,1080f,1.1547005f)]
    [TestCase(1440f,1080f,.8660254f)]
    public void PauseMenuFitScalePreservesUniformReferenceSize(float width,float height,float canvasScale)
    {
        var type=Type.GetType("RuruPauseMenuVisual, Assembly-CSharp");
        Assert.IsNotNull(type);
        var method=type.GetMethod("CalculateFitScale");
        Assert.IsNotNull(method);
        float fit=(float)method.Invoke(null,new object[]{width,height,canvasScale});
        float expected=Mathf.Min(width/1920f,height/1080f);
        Assert.That(fit*canvasScale,Is.EqualTo(expected).Within(.001f));
    }
    [Test]
    public void TutorialStoryUsesSeparatePerspectivesAndValidOriginalExpressions()
    {
        var asset=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/TutorialStory.asset");
        Assert.IsNotNull(asset);
        var so=new SerializedObject(asset);
        foreach(string name in new[]{"opening","closing"})
        {
            var lines=so.FindProperty(name);
            Assert.IsNotNull(lines);
            Assert.Greater(lines.arraySize, name=="opening"?30:5);
            for(int i=0;i<lines.arraySize;i++)
            {
                var line=lines.GetArrayElementAtIndex(i);
                string who=line.FindPropertyRelative("speaker").stringValue;
                Assert.That(who,Is.EqualTo("루루").Or.EqualTo("피노"));
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.FindPropertyRelative("text").stringValue));
                bool pino=who=="피노";
                Assert.AreEqual(pino,line.FindPropertyRelative("hideLeft").boolValue);
                Assert.AreEqual(!pino,line.FindPropertyRelative("hideRight").boolValue);
                Assert.That(line.FindPropertyRelative("expression").intValue,Is.InRange(0,pino?4:3));
            }
        }
    }


    [TestCase("Assets/Scene/TitleScene.unity")]
    [TestCase("Assets/Scene/SongSelectScene.unity")]
    [TestCase("Assets/Scene/Mouse.unity")]
    [TestCase("Assets/Scene/Tutorial.unity")]
    [TestCase("Assets/Scene/StoryScene.unity")]
    public void ReleasedScenesHaveNoMissingBehaviourReferences(string path)
    {
        var scene=SceneManager.GetSceneByPath(path);
        bool wasPresent=scene.IsValid();
        bool openedForTest=!wasPresent||!scene.isLoaded;
        var previousActive=SceneManager.GetActiveScene();
        if(openedForTest)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            var missing=new System.Collections.Generic.List<string>();
            foreach(var root in scene.GetRootGameObjects())
            foreach(var item in root.GetComponentsInChildren<Transform>(true))
            {
                int count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject);
                if(count==0)continue;
                string hierarchy=item.name;
                for(var parent=item.parent;parent!=null;parent=parent.parent)
                    hierarchy=parent.name+"/"+hierarchy;
                missing.Add(hierarchy+" ("+count+")");
            }
            Assert.IsEmpty(missing,path+" has missing scripts: "+string.Join(", ",missing));
        }
        finally
        {
            if(openedForTest&&scene.IsValid()&&scene.isLoaded)
                EditorSceneManager.CloseScene(scene,!wasPresent);
            if(previousActive.IsValid()&&previousActive.isLoaded&&SceneManager.GetActiveScene()!=previousActive)
                SceneManager.SetActiveScene(previousActive);
        }
    }

    [Test]
    public void TutorialWheelGuideMatchesEndpointOnlyJudgement()
    {
        var asset=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/TutorialStory.asset");
        Assert.IsNotNull(asset);
        var so=new SerializedObject(asset);
        var type=Type.GetType("MouseTutorialController, Assembly-CSharp");
        Assert.IsNotNull(type);
        const System.Reflection.BindingFlags flags=
            System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
        foreach(var pair in new[]{new[]{"chapterGuides","ChapterGuides"},new[]{"chapterLead","ChapterLead"}})
        {
            var property=so.FindProperty(pair[0]);
            Assert.IsNotNull(property);
            var field=type.GetField(pair[1],flags);
            Assert.IsNotNull(field);
            var fallback=(string[])field.GetValue(null);
            Assert.AreEqual(fallback[3],property.GetArrayElementAtIndex(3).stringValue);
            StringAssert.Contains("시작과 끝에서",fallback[3]);
            StringAssert.Contains("한 번씩",fallback[3]);
            StringAssert.DoesNotContain("끝까지",fallback[3]);
        }
        StringAssert.Contains("이동 중에는 돌릴 필요 없어",so.FindProperty("chapterLead")
            .GetArrayElementAtIndex(3).stringValue);
    }
}
