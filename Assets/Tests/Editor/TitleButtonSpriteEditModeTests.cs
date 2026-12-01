using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
            Type buttonType = Type.GetType("UnityEngine.UI.Button, UnityEngine.UI");
            Assert.IsNotNull(buttonType);
            var buttons = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren(buttonType, true))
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
                var buttonData = new SerializedObject(button);
                var face = (Component)buttonData.FindProperty("m_TargetGraphic").objectReferenceValue;
                Assert.AreSame(face, data.FindProperty("face").objectReferenceValue);
                Assert.AreSame(normal, data.FindProperty("normalSprite").objectReferenceValue);
                Assert.AreSame(selected, data.FindProperty("selectedSprite").objectReferenceValue);
                var image = (Component)data.FindProperty("selectionBurst").objectReferenceValue;
                Assert.IsNotNull(image);
                var imageData = new SerializedObject(image);
                Assert.AreSame(burst, imageData.FindProperty("m_Sprite").objectReferenceValue);
                Assert.IsFalse(imageData.FindProperty("m_RaycastTarget").boolValue);
                Assert.IsFalse(image.gameObject.activeSelf);
                Assert.AreSame(button.transform, image.transform.parent);
                var faceData = new SerializedObject(face);
                Assert.AreSame(normal, faceData.FindProperty("m_Sprite").objectReferenceValue);
                Assert.IsTrue(faceData.FindProperty("m_PreserveAspect").boolValue);
                Assert.AreEqual(0, buttonData.FindProperty("m_Transition").enumValueIndex);
            }
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
