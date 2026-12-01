using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class TitleButtonSpriteEditModeTests
{
    [Test]
    public void ExistingMenuButtonsHaveAllThreeArtworkReferences()
    {
        const string path = "Assets/Scene/TitleScene.unity";
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            Type type = Type.GetType("TitleButtonAnimation, Assembly-CSharp");
            Assert.IsNotNull(type);
            var buttons = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Button>(true))
                .Where(button => button.name == "StartButton" ||
                    button.name == "SettingsButton" || button.name == "ExitButton")
                .Where(button => button.transform.parent != null && button.transform.parent.name == "MenuRoot")
                .ToArray();
            Assert.AreEqual(3, buttons.Length);
            Sprite normal = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image2/Title/Title_Settings.png");
            Sprite selected = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image2/Title/Title_Start.png");
            Sprite burst = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image2/Title/Title_Start_Burst.png");
            Assert.IsNotNull(normal);
            Assert.IsNotNull(selected);
            Assert.IsNotNull(burst);
            foreach (var button in buttons)
            {
                var animation = button.GetComponent(type);
                Assert.IsNotNull(animation, button.name);
                var data = new SerializedObject(animation);
                Assert.AreSame(button.targetGraphic, data.FindProperty("face").objectReferenceValue);
                Assert.AreSame(normal, data.FindProperty("normalSprite").objectReferenceValue);
                Assert.AreSame(selected, data.FindProperty("selectedSprite").objectReferenceValue);
                var image = (Image)data.FindProperty("selectionBurst").objectReferenceValue;
                Assert.IsNotNull(image);
                Assert.AreSame(burst, image.sprite);
                Assert.IsFalse(image.raycastTarget);
                Assert.IsFalse(image.gameObject.activeSelf);
                Assert.AreSame(button.transform, image.transform.parent);
                Assert.AreSame(normal, ((Image)button.targetGraphic).sprite);
                Assert.IsTrue(((Image)button.targetGraphic).preserveAspect);
                Assert.AreEqual(Selectable.Transition.None, button.transition);
            }
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
