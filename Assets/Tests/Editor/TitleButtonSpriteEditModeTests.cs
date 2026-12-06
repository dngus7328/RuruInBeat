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
    public void TitleSelectionSurvivesLostFocusAndModalInputLock()
    {
        Type animation=Type.GetType("TitleButtonAnimation, Assembly-CSharp");
        Type controller=Type.GetType("TitleMenuController, Assembly-CSharp");
        Type button=Type.GetType("UnityEngine.UI.Button, UnityEngine.UI");
        Type image=Type.GetType("UnityEngine.UI.Image, UnityEngine.UI");
        Assert.NotNull(animation);Assert.NotNull(controller);
        Assert.NotNull(button);Assert.NotNull(image);
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
        var root=new GameObject("SelectionRegression");
        try
        {
            var owner=root.AddComponent(controller);
            var buttons=Array.CreateInstance(button,3);
            var views=new Component[3];
            for(int n=0;n<3;n++)
            {
                var go=new GameObject("TestButton"+n,typeof(RectTransform),image,button);
                go.transform.SetParent(root.transform,false);
                buttons.SetValue(go.GetComponent(button),n);
                views[n]=go.AddComponent(animation);
                animation.GetMethod("Awake",fields).Invoke(views[n],null);
            }
            controller.GetField("menuButtons",fields).SetValue(owner,buttons);
            var index=controller.GetField("currentIndex",fields);
            var apply=controller.GetMethod("ApplyMenuSelection",fields);
            var selected=animation.GetField("selected",fields);
            for(int chosen=0;chosen<3;chosen++)
            {
                index.SetValue(owner,chosen);
                apply.Invoke(owner,null);
                for(int n=0;n<3;n++)
                {
                    button.GetProperty("interactable").SetValue(buttons.GetValue(n),false);
                    animation.GetMethod("OnDeselect").Invoke(views[n],new object[]{null});
                    Assert.AreEqual(n==chosen,(bool)selected.GetValue(views[n]));
                }
            }
            views[2].gameObject.SetActive(false);
            apply.Invoke(owner,null);
            Assert.IsTrue((bool)selected.GetValue(views[0]));
            Assert.IsFalse((bool)selected.GetValue(views[1]));
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    [Test]
    public void TitleFrameAssetAndSceneReferenceArePresentAndBehindMenu()
    {
        const string path="Assets/Scene/TitleScene.unity";
        var sprite=Resources.Load<Sprite>("RuruArt/UI/Ruru_Title_Frame");
        Assert.NotNull(sprite,"Title frame must be included in the player.");
        Assert.AreEqual(1920f,sprite.rect.width);
        Assert.AreEqual(1080f,sprite.rect.height);
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            var root=scene.GetRootGameObjects().Single(x=>x.name=="Canvas").transform;
            var frame=root.Find("TitleFrame");
            Assert.NotNull(frame,"Title scene must deserialize its frame.");
            var imageType=Type.GetType("UnityEngine.UI.Image, UnityEngine.UI");
            var image=frame.GetComponent(imageType);
            Assert.NotNull(image);
            Assert.AreSame(sprite,imageType.GetProperty("sprite").GetValue(image));
            Assert.IsFalse((bool)imageType.GetProperty("raycastTarget").GetValue(image));
            Assert.IsTrue(frame.gameObject.activeSelf);
            Assert.Less(root.Find("Background").GetSiblingIndex(),frame.GetSiblingIndex());
            Assert.Less(frame.GetSiblingIndex(),root.Find("Logo").GetSiblingIndex());
            Assert.Less(frame.GetSiblingIndex(),root.Find("MenuRoot").GetSiblingIndex());
        }
        finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }

    [Test]
    public void TitleFrameRuntimeBindingRecoversMissingLayerWithoutChangingLogo()
    {
        var root=new GameObject("FrameTest",typeof(RectTransform));
        try
        {
            var background=new GameObject("Background",typeof(RectTransform));
            background.transform.SetParent(root.transform,false);
            var logo=new GameObject("Logo",typeof(RectTransform)).GetComponent<RectTransform>();
            logo.SetParent(root.transform,false);
            logo.anchoredPosition=new Vector2(590,284);logo.sizeDelta=new Vector2(630,360);
            var type=Type.GetType("TitleIntroAnimation, Assembly-CSharp");
            var ensure=type.GetMethod("EnsureTitleFrame");
            var first=(Component)ensure.Invoke(null,new object[]{logo});
            var second=(Component)ensure.Invoke(null,new object[]{logo});
            Assert.AreSame(first,second);
            Assert.AreEqual(3,root.transform.childCount);
            Assert.AreEqual(1,first.transform.GetSiblingIndex());
            Assert.AreEqual(new Vector2(590,284),logo.anchoredPosition);
            Assert.AreEqual(new Vector2(630,360),logo.sizeDelta);
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    [Test]
    public void LogoFloatIsCenteredBoundedAndPeriodic()
    {
        Type type=Type.GetType("TitleIntroAnimation, Assembly-CSharp");
        Assert.NotNull(type);
        var f=type.GetMethod("LogoFloatOffset");
        Assert.NotNull(f);
        Func<float,float> offset=x=>(float)f.Invoke(null,new object[]{x});
        Assert.AreEqual(0f,offset(0f),.001f);
        Assert.AreEqual(8f,offset(.6f),.001f);
        Assert.AreEqual(0f,offset(1.2f),.001f);
        Assert.AreEqual(-8f,offset(1.8f),.001f);
        Assert.AreEqual(0f,offset(2.4f),.001f);
        for(int n=0;n<100;n++)Assert.LessOrEqual(Mathf.Abs(offset(n*.037f)),8.001f);
    }

    [Test]
    public void TitleUsesTheSuppliedMainBgmAndMusicVolume()
    {
        const string path="Assets/Scene/TitleScene.unity";
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try
        {
            Type type=Type.GetType("TitleMenuController, Assembly-CSharp");
            Assert.NotNull(type);
            var controllers=scene.GetRootGameObjects()
                .SelectMany(root=>root.GetComponentsInChildren(type,true)).ToArray();
            Assert.AreEqual(1,controllers.Length);
            var clip=(AudioClip)type.GetField("mainBgm",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(controllers[0]);
            Assert.NotNull(clip);
            Assert.AreEqual("Assets/Song/메인BGM.mp3",AssetDatabase.GetAssetPath(clip));
            Assert.AreEqual(90f,clip.length,.2f);
            var gain=type.GetMethod("TitleMusicGain");
            foreach(float master in new[]{0f,.5f,1f})
                foreach(float music in new[]{0f,.5f,1f})
                    foreach(float fade in new[]{0f,.5f,1f})
                        Assert.AreEqual(master*music*fade,(float)gain.Invoke(null,new object[]{master,music,fade}),.0001f);
        }
        finally
        {
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }

    [TestCase(false,false,false,false)]
    [TestCase(false,true,false,false)]
    [TestCase(false,true,true,false)]
    [TestCase(true,false,false,true)]
    [TestCase(true,true,false,false)]
    [TestCase(true,true,true,true)]
    public void TitleMusicWaitsForCompletedMenu(bool complete,bool loading,bool revealing,bool expected)
    {
        Type type=Type.GetType("TitleMenuController, Assembly-CSharp");
        Assert.NotNull(type);
        var method=type.GetMethod("TitleMusicVisible");
        Assert.NotNull(method);
        Assert.AreEqual(expected,(bool)method.Invoke(null,new object[]{complete,loading,revealing}));
    }

    [Test]
    public void TitleIntroCompletionOpensMusicGateIndependentlyOfInputLock()
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        Type menu=Type.GetType("TitleMenuController, Assembly-CSharp");
        Type intro=Type.GetType("TitleIntroAnimation, Assembly-CSharp");
        Assert.NotNull(menu);Assert.NotNull(intro);
        var root=new GameObject("TitleMusicGateTest");
        root.SetActive(false);
        try
        {
            var owner=root.AddComponent(menu);
            var animation=root.AddComponent(intro);
            intro.GetField("menuController",flags).SetValue(animation,owner);
            var gate=menu.GetField("titleIntroComplete",flags);
            menu.GetMethod("SetTitleIntroComplete",flags).Invoke(owner,new object[]{false});
            Assert.IsFalse((bool)gate.GetValue(owner));
            menu.GetMethod("SetInputEnabled").Invoke(owner,new object[]{true});
            Assert.IsFalse((bool)gate.GetValue(owner),"Input unlock alone must not start music.");
            intro.GetMethod("CompleteIntro",flags).Invoke(animation,null);
            Assert.IsTrue((bool)gate.GetValue(owner));
            menu.GetMethod("SetInputEnabled").Invoke(owner,new object[]{false});
            Assert.IsTrue((bool)gate.GetValue(owner),"Modal input lock must not interrupt music.");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    [Test]
    public void TitleButtonRevealPcmIsShortCleanAndDistinct()
    {
        Type type=Type.GetType("TitleIntroAnimation, Assembly-CSharp");
        Assert.NotNull(type);
        var build=type.GetMethod("BuildButtonRevealSamples");
        Assert.NotNull(build);
        float[][] samples=new float[3][];
        for(int row=0;row<3;row++)
        {
            var pcm=(float[])build.Invoke(null,new object[]{row});
            samples[row]=pcm;
            Assert.AreEqual(4080,pcm.Length);
            Assert.AreEqual(0f,pcm[0],.000001f);
            Assert.AreEqual(0f,pcm[pcm.Length-1],.000001f);
            Assert.IsTrue(pcm.All(v=>!float.IsNaN(v)&&!float.IsInfinity(v)));
            Assert.AreEqual(.68f,pcm.Max(v=>Mathf.Abs(v)),.0001f);
            Assert.Greater(pcm.Take(480).Max(v=>Mathf.Abs(v)),.1f);
            Assert.Less(pcm.Skip(3600).Max(v=>Mathf.Abs(v)),.08f);
        }
        Assert.IsFalse(samples[0].SequenceEqual(samples[1]));
        Assert.IsFalse(samples[1].SequenceEqual(samples[2]));
        var progress=type.GetMethod("ReturnElementProgress");
        for(int row=0;row<3;row++)
        {
            float end=.34f+row*.15f;
            Assert.AreEqual(1f,(float)progress.Invoke(null,new object[]{end+.001f,row,true}),.00001f);
            Assert.Less((float)progress.Invoke(null,new object[]{end-.10f,row,true}),1f);
        }
    }

    [Test]
    public void TitleReturnWaitsForRevealAndUsesVisibleLandingProgress()
    {
        var type=Type.GetType("TitleIntroAnimation, Assembly-CSharp",true);
        var progress=type.GetMethod("ReturnElementProgress");
        for(int row=0;row<3;row++)
        {
            float begin=.04f+row*.15f;
            Assert.AreEqual(0f,(float)progress.Invoke(null,new object[]{begin,row,true}),.00001f);
            Assert.Less((float)progress.Invoke(null,new object[]{begin+.15f,row,true}),1f);
            Assert.AreEqual(1f,(float)progress.Invoke(null,new object[]{begin+.301f,row,true}),.00001f);
        }
    }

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
    public void CommonClickUsesTheReplacementSourceAndShortAttack()
    {
        const string path="Assets/Resources/RuruSfx/Click.mp3";
        using(var sha=System.Security.Cryptography.SHA256.Create())
        {
            string actual=BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
            Assert.AreEqual("c0abf4a6e8910bbe86d2bb96ed2b1c6b221757e9e9b6f2292b93fea0db908dbf",actual);
        }
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        var specs=(Array)type.GetField("Specs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var click=specs.GetValue(0);
        Assert.AreEqual(.092f,(float)click.GetType().GetField("start").GetValue(click),.0001f);
        Assert.AreEqual(.19f,(float)click.GetType().GetField("end").GetValue(click),.0001f);
        Assert.AreEqual(.33f,(float)click.GetType().GetField("gain").GetValue(click),.0001f);
        Assert.AreEqual(.045f,(float)click.GetType().GetField("gap").GetValue(click),.0001f);
    }

    [Test]
    public void CountdownUsesOnlyThreeNumbersAndGo()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        var resolve=type.GetMethod("TryGetCountdownCue");
        Assert.NotNull(resolve);
        foreach(string label in new[]{"READY","","4","0"})
        {
            var args=new object[]{label,null};
            Assert.IsFalse((bool)resolve.Invoke(null,args),label);
        }
        foreach(string label in new[]{"3","2","1","GO","GO!"})
        {
            var args=new object[]{label,null};
            Assert.IsTrue((bool)resolve.Invoke(null,args),label);
            Assert.AreEqual(label.StartsWith("GO")?"Go":"Countdown",args[1].ToString());
        }
        var specs=(Array)type.GetField("Specs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var count=specs.GetValue(7);
        Assert.AreEqual(.20f,(float)count.GetType().GetField("end").GetValue(count)-
            (float)count.GetType().GetField("start").GetValue(count),.0001f);
        var barrage=specs.GetValue(11);
        Assert.AreEqual(.95f,(float)barrage.GetType().GetField("gain").GetValue(barrage),.0001f);
        Assert.AreEqual(.085f,(float)barrage.GetType().GetField("gap").GetValue(barrage),.0001f);
    }

    [Test]
    public void BarrageHasDedicatedGainAndPriorityWithoutChangingOtherCues()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        Type cue=type.GetNestedType("Cue");
        var peakLimit=type.GetMethod("PeakLimit");
        var gain=type.GetMethod("NormalizationGain");
        var priority=type.GetMethod("VoicePriority");
        var mix=type.GetMethod("MixGain");
        foreach(string name in Enum.GetNames(cue))
        {
            object value=Enum.Parse(cue,name);
            bool barrage=name=="Barrage";
            float limit=(barrage||name=="Laser")?.85f:.70f;
            Assert.AreEqual(limit,(float)peakLimit.Invoke(null,new[]{value}),.0001f,name);
            foreach(float input in new[]{.01f,.2f,.6f,1.4f})
            {
                float g=(float)gain.Invoke(null,new object[]{value,input});
                Assert.LessOrEqual(g*input,limit+.0001f,name);
                Assert.LessOrEqual(g,barrage?4f:2.5f,name);
            }
            int expected=name=="Bomb"?70:(barrage||name=="Laser")?80:name=="Hit"?160:100;
            Assert.AreEqual(expected,(int)priority.Invoke(null,new[]{value}),name);
        }
        Assert.AreEqual(0f,(float)mix.Invoke(null,new object[]{1f,0f,.95f}),.0001f);
        Assert.AreEqual(.2375f,(float)mix.Invoke(null,new object[]{.5f,.5f,.95f}),.0001f);
    }

    [Test]
    public void AttackEmphasisLiftsOnlyTheBarrageAndLaserTransient()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        Type cue=type.GetNestedType("Cue");
        var shape=type.GetMethod("EmphasizeAttack");
        float Sample(string name,float level,float time)=>(float)shape.Invoke(null,
            new object[]{Enum.Parse(cue,name),level,time});
        foreach(string name in new[]{"Barrage","Laser"})
        {
            Assert.Greater(Sample(name,.2f,.01f),.2f);
            Assert.Less(Sample(name,-.2f,.01f),-.2f);
            Assert.AreEqual(.85f,Sample(name,.85f,.01f),.00001f);
            Assert.AreEqual(.2f,Sample(name,.2f,.07f),.00001f);
        }
        Assert.AreEqual(.2f,Sample("Bomb",.2f,.01f),.00001f);
        Assert.AreEqual(.2f,Sample("Hit",.2f,.01f),.00001f);
    }

    [Test]
    public void BombOnsetAlignmentRemovesQuietLeadWithoutCuttingAttack()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Assert.NotNull(type);
        var onset=type.GetMethod("BombAttackFrame");
        Assert.NotNull(onset);
        const int rate=10000,channels=2;
        float[] pcm=new float[rate*channels];
        for(int n=0;n<900;n++)for(int c=0;c<channels;c++)pcm[n*channels+c]=.001f;
        for(int n=900;n<1400;n++)for(int c=0;c<channels;c++)pcm[n*channels+c]=.5f;
        int start=(int)onset.Invoke(null,new object[]{pcm,channels,rate});
        Assert.AreEqual(890,start);
        Assert.AreEqual(0,(int)onset.Invoke(null,new object[]{new float[rate*channels],channels,rate}));
        var raw=Resources.Load<AudioClip>("RuruSfx/Bomb");
        Assert.NotNull(raw);
        var samples=new float[raw.samples*raw.channels];
        Assert.IsTrue(raw.GetData(samples,0));
        int measured=(int)onset.Invoke(null,new object[]{samples,raw.channels,raw.frequency});
        Assert.Greater(measured,0);
        Assert.Less(measured/(float)raw.frequency,.30f);
        var specs=(Array)type.GetField("Specs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var laser=specs.GetValue(10);
        var bomb=specs.GetValue(12);
        Assert.AreEqual(.85f,(float)laser.GetType().GetField("gain").GetValue(laser),.0001f);
        Assert.AreEqual(.65f,(float)bomb.GetType().GetField("gain").GetValue(bomb),.0001f);
        Assert.AreEqual(0f,(float)bomb.GetType().GetField("gap").GetValue(bomb),.0001f);
    }

    [Test]
    public void BombSoundBelongsOnlyToTheDetonationFlash()
    {
        Type type=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.NotNull(type);
        var due=type.GetMethod("ShouldPlayBombExplosion");
        Assert.NotNull(due);
        Assert.IsFalse((bool)due.Invoke(null,new object[]{1.99d,2d}));
        Assert.IsTrue((bool)due.Invoke(null,new object[]{2d,2d}));
        Assert.IsTrue((bool)due.Invoke(null,new object[]{2.016d,2d}));
        Assert.IsFalse((bool)due.Invoke(null,new object[]{2.30d,2d}));
    }

    [Test]
    public void BarrageCueAllowsFirstPlayableFrameButRejectsOldLaunches()
    {
        Type type=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.NotNull(type);
        var due=type.GetMethod("ShouldPlayBarrageLaunch");
        Assert.NotNull(due);
        Assert.IsFalse((bool)due.Invoke(null,new object[]{-.01d,-.4d}));
        Assert.IsTrue((bool)due.Invoke(null,new object[]{.015d,-.4d}));
        Assert.IsFalse((bool)due.Invoke(null,new object[]{1d,-.4d}));
        Assert.IsFalse((bool)due.Invoke(null,new object[]{1.99d,2d}));
        Assert.IsTrue((bool)due.Invoke(null,new object[]{2d,2d}));
        Assert.IsTrue((bool)due.Invoke(null,new object[]{2.16d,2d}));
        Assert.IsFalse((bool)due.Invoke(null,new object[]{2.30d,2d}));
    }

    [Test]
    public void VirusWarningContinuesOnlyThroughTheAuthoredReaction()
    {
        Type type=Type.GetType("RuruSfx, Assembly-CSharp");
        Type lineType=Type.GetType("StoryLine, Assembly-CSharp");
        Assert.NotNull(type);
        Assert.NotNull(lineType);
        var match=type.GetMethod("IsErrorLine");
        Assert.NotNull(match);
        var asset=Resources.Load("TutorialStory");
        Assert.NotNull(asset);
        var lines=(Array)asset.GetType().GetField("opening").GetValue(asset);
        var text=lineType.GetField("text");
        int trigger=-1;
        for(int i=0;i<lines.Length;i++)
            if((string)text.GetValue(lines.GetValue(i))=="이건… 바이러스 반응?!")trigger=i;
        Assert.Greater(trigger,0);
        Assert.Less(trigger+2,lines.Length);
        Assert.IsFalse((bool)match.Invoke(null,new object[]{lines.GetValue(trigger-1),false}));
        Assert.IsTrue((bool)match.Invoke(null,new object[]{lines.GetValue(trigger),false}));
        Assert.IsTrue((bool)match.Invoke(null,new object[]{lines.GetValue(trigger+1),true}));
        Assert.IsFalse((bool)match.Invoke(null,new object[]{lines.GetValue(trigger+1),false}));
        Assert.IsFalse((bool)match.Invoke(null,new object[]{lines.GetValue(trigger+2),true}));
        Assert.IsFalse((bool)match.Invoke(null,new object[]{null,true}));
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
                Assert.GreaterOrEqual(upper.anchoredPosition.y-lower.anchoredPosition.y,156f);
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
