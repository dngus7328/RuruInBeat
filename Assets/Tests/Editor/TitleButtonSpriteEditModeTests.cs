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
    public void ProvidedSfxGainUsesExactlyMasterAndEffects()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        var gain=type.GetMethod("MixGain");
        Assert.NotNull(gain);
        foreach(float master in new[]{0f,.5f,1f})
            foreach(float effects in new[]{0f,.5f,1f})
                Assert.AreEqual(master*effects*.4f,
                    (float)gain.Invoke(null,new object[]{master,effects,.4f}),.0001f);
    }

    [Test]
    public void SuppliedSfxResourcesExistAndUseDecompressedAudio()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        Type cue=type.GetNestedType("Cue");
        Assert.NotNull(cue);
        var names=Enum.GetNames(cue);
        Assert.AreEqual(13,names.Length);
        foreach(string name in names)
        {
            var clip=Resources.Load<AudioClip>("RuruSfx/"+name);
            Assert.NotNull(clip,"Missing sound: "+name);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad,clip.loadType,name);
        }
        var specs=(Array)type.GetField("Specs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var typing=specs.GetValue(Convert.ToInt32(Enum.Parse(cue,"DialogueType")));
        Assert.AreEqual(.35f,(float)typing.GetType().GetField("gain").GetValue(typing),.0001f);
    }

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
            Assert.IsNull(buttons[0].transform.parent.Find("StoryButton"));
            var ordered=buttons.OrderByDescending(b=>((RectTransform)b.transform).anchoredPosition.y).ToArray();
            var captions=new[]{"게임 시작","설정","종료"};
            Type tmpType=Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
            Assert.IsNotNull(tmpType);
            for(int i=0;i<ordered.Length;i++)
            {
                var label=ordered[i].GetComponentInChildren(tmpType,true);
                Assert.IsNotNull(label);
                Assert.AreEqual(captions[i],new SerializedObject(label).FindProperty("m_text").stringValue);
                if(i==0)continue;
                var upper=(RectTransform)ordered[i-1].transform;
                var lower=(RectTransform)ordered[i].transform;
                Assert.GreaterOrEqual(upper.anchoredPosition.y-lower.anchoredPosition.y,176f);
                Assert.Greater(upper.anchoredPosition.y-upper.rect.height*.5f,
                    lower.anchoredPosition.y+lower.rect.height*.5f);
            }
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
