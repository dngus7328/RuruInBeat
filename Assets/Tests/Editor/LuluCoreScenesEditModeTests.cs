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
            Assert.That(panel.sizeDelta.x, Is.EqualTo(440f).Within(.01f));
            Assert.That(panel.sizeDelta.y, Is.EqualTo(360f).Within(.01f));
            Assert.That(panel.anchoredPosition.x, Is.EqualTo(-86f).Within(.01f));
            Assert.That(panel.sizeDelta.x * panel.sizeDelta.y / (1920f * 1080f), Is.LessThan(.08f));
            Assert.That(panel.pivot.x, Is.EqualTo(1f).Within(.01f));
            var names = new[] { "ResumeFromPause", "RestartFromPause", "SongSelectFromPause" };
            var labels = new[] { "계속하기", "다시 도전", "곡 선택" };
            for (int i = 0; i < names.Length; i++)
            {
                var row = panel.Find(names[i]) as RectTransform;
                Assert.IsNotNull(row, names[i]);
                Vector2 size = Vector2.Scale(row.anchorMax - row.anchorMin, panel.sizeDelta) + row.sizeDelta;
                Assert.That(size.x, Is.EqualTo(376f).Within(.01f));
                Assert.That(size.y, Is.EqualTo(64f).Within(.01f));
                Assert.That(row.anchorMin.y * panel.sizeDelta.y, Is.EqualTo(196f - 80f * i).Within(.01f));
                Assert.IsNotNull(row.GetComponent("Button"));
                var label = row.Find("ButtonText");
                Assert.IsNotNull(label);
                var tmp = label.GetComponent("TextMeshProUGUI");
                Assert.IsNotNull(tmp);
                var serialized = new SerializedObject(tmp);
                Assert.AreEqual(labels[i], serialized.FindProperty("m_text").stringValue);
                Assert.That(serialized.FindProperty("m_fontSize").floatValue, Is.EqualTo(30f).Within(.01f));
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
}
