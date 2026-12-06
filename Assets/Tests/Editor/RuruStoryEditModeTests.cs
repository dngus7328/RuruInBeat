using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class RuruStoryEditModeTests
{
    private static Type GameType(string name)
    {
        Type type = Type.GetType(name + ", Assembly-CSharp");
        Assert.IsNotNull(type, name);
        return type;
    }

    private static double LinearChannel(byte channel)
    {
        double s=channel/255.0;
        return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);
    }

    private static double Luminance(Color32 color)
        => .2126*LinearChannel(color.r)+.7152*LinearChannel(color.g)+.0722*LinearChannel(color.b);

    private static double Contrast(Color32 a,Color32 b)
    {
        double x=Luminance(a),y=Luminance(b);
        return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }

    [TestCase(true,false,false,"Normal")]
    [TestCase(true,false,true,"Selected")]
    [TestCase(true,true,false,"Read")]
    [TestCase(true,true,true,"Selected")]
    [TestCase(false,false,false,"Locked")]
    [TestCase(false,false,true,"Locked")]
    [TestCase(false,true,false,"Locked")]
    [TestCase(false,true,true,"Locked")]
    public void EpisodeProgressSelectsAuthoredSprite(bool unlocked,bool complete,bool selected,string suffix)
    {
        Type type=GameType("RuruStoryLibraryUI");
        var asset=(string)type.GetMethod("EpisodeRowAsset").Invoke(null,new object[]{unlocked,complete,selected});
        Assert.AreEqual("L04_Row_"+suffix,asset);
        var sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Library/"+asset);
        Assert.NotNull(sprite);
        Assert.AreEqual(new Vector2(595,105),sprite.rect.size);
    }

    [Test]
    public void StoryLibraryAuthoredPartsHaveNativeSizes()
    {
        var sizes=new Dictionary<string,Vector2>{
            {"L01_Background",new Vector2(1920,1080)},
            {"L02_OuterPanel",new Vector2(1804,910)},
            {"L03_DetailPanel",new Vector2(1131,854)},
            {"L04_Row_Hover",new Vector2(595,105)},
            {"L04_Row_Pressed",new Vector2(595,105)},
            {"L05_SelectArrow",new Vector2(63,61)},
            {"L06_BookIcon",new Vector2(82,63)},
            {"L07_LockIcon",new Vector2(68,68)},
            {"L08_RowSeparator",new Vector2(19,56)},
            {"L09_PreviewFrame",new Vector2(1063,448)},
            {"L10_DetailAccent",new Vector2(78,63)},
            {"L11_DetailDivider",new Vector2(1054,6)},
            {"L12_Page_Next",new Vector2(105,61)},
            {"L12_Page_Prev",new Vector2(105,61)},
            {"L13_PageArrowLeft",new Vector2(28,33)},
            {"L14_PageArrowRight",new Vector2(28,33)}};
        foreach(var pair in sizes)
        {
            var sprite=Resources.Load<Sprite>("RuruArt/UI/Story/Library/"+pair.Key);
            Assert.NotNull(sprite,pair.Key);
            Assert.AreEqual(pair.Value,sprite.rect.size,pair.Key);
        }
    }

    [Test]
    public void StoryPreviewMaskFillsAuthoredOpeningWithoutCornerBleed()
    {
        // Read the original PNG without enabling Read/Write on imported sprites.
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            var path="Assets/Resources/RuruArt/UI/Story/Library/L09_PreviewFrame.png";
            Assert.IsTrue(ImageConversion.LoadImage(texture,System.IO.File.ReadAllBytes(path)));
            int w=texture.width,h=texture.height;
            Assert.AreEqual(1063,w);Assert.AreEqual(448,h);
            var pixels=texture.GetPixels32();
            var points=(Vector2[])GameType("RuruStoryPreviewMask")
                .GetMethod("GetReferenceOutline").Invoke(null,null);
            Assert.AreEqual(8,points.Length);

            // Flood from the opening center, stopping at the frame stroke.
            // Index coordinates below use the PNG's top-left origin.
            var inside=new bool[w*h];
            var queue=new Queue<int>();
            int center=h/2*w+w/2;inside[center]=true;queue.Enqueue(center);
            byte Alpha(int index)=>pixels[(h-1-index/w)*w+index%w].a;
            void Visit(int index)
            {
                if(!inside[index]&&Alpha(index)<128){inside[index]=true;queue.Enqueue(index);}
            }
            while(queue.Count>0)
            {
                int i=queue.Dequeue(),x=i%w,y=i/w;
                if(x>0)Visit(i-1);if(x+1<w)Visit(i+1);
                if(y>0)Visit(i-w);if(y+1<h)Visit(i+w);
            }
            int uncovered=0,bleed=0,interiorCount=0;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int index=y*w+x;bool covered=true;
                var sample=new Vector2(x+.5f,y+.5f);
                for(int k=0;k<points.Length;k++)
                {
                    var a=points[k];var b=points[(k+1)%points.Length];
                    if((b.x-a.x)*(sample.y-a.y)-(b.y-a.y)*(sample.x-a.x)<-.0001f)
                    {covered=false;break;}
                }
                if(inside[index]){interiorCount++;if(!covered)uncovered++;}
                if(covered&&!inside[index]&&Alpha(index)==0)bleed++;
            }
            Assert.Greater(interiorCount,450000);
            Assert.AreEqual(0,uncovered,"No gap inside the outline.");
            Assert.AreEqual(0,bleed,"No artwork in the transparent exterior.");
        }
        finally{UnityEngine.Object.DestroyImmediate(texture);}
    }

    [Test]
    public void StoryProgressTintIsDistinctAndLeavesInteractionSpritesUnchanged()
    {
        var method=GameType("RuruStoryLibraryUI").GetMethod("EpisodeRowTint");
        Assert.AreEqual(new Color32(204,241,222,255),method.Invoke(null,new object[]{"L04_Row_Read"}));
        Assert.AreEqual(new Color32(225,202,246,255),method.Invoke(null,new object[]{"L04_Row_Normal"}));
        foreach(string suffix in new[]{"Selected","Hover","Pressed","Locked"})
            Assert.AreEqual(new Color32(255,255,255,255),method.Invoke(null,new object[]{"L04_Row_"+suffix}));
    }

    [Test]
    public void StoryDefaultMusicRespectsAuthoredOverridesAndVolume()
    {
        Type type=GameType("StorySceneController");
        Assert.AreEqual("스토리씬BGM",type.GetField("DefaultMusicResource").GetRawConstantValue());
        var fallback=AudioClip.Create("Default",4410,1,44100,false);
        var authored=AudioClip.Create("Override",4410,1,44100,false);
        try
        {
            var resolve=type.GetMethod("ResolveStoryMusic");
            Assert.AreSame(fallback,resolve.Invoke(null,new object[]{null,fallback}));
            Assert.AreSame(authored,resolve.Invoke(null,new object[]{authored,fallback}));
            Assert.IsNull(resolve.Invoke(null,new object[]{null,null}));
            var episode=type.GetMethod("ResolveEpisodeMusic");
            Assert.IsNull(episode.Invoke(null,new object[]{null,fallback,true}));
            Assert.AreSame(authored,episode.Invoke(null,new object[]{authored,fallback,true}));
            Assert.AreSame(fallback,episode.Invoke(null,new object[]{null,fallback,false}));
            var gain=type.GetMethod("StoryMusicGain");
            foreach(float master in new[]{0f,.5f,1f})
                foreach(float music in new[]{0f,.5f,1f})
                    foreach(float fade in new[]{0f,.5f,1f})
                        Assert.AreEqual(master*music*fade,(float)gain.Invoke(null,new object[]{master,music,fade}),.0001f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(fallback);
            UnityEngine.Object.DestroyImmediate(authored);
        }
    }

    [Test]
    public void StorySceneAndEditableTutorialAssetsAreRegistered()
    {
        Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled &&
            s.path == "Assets/Scene/StoryScene.unity"));
        var asset = AssetDatabase.LoadMainAssetAtPath("Assets/Resources/TutorialStory.asset");
        Assert.IsNotNull(asset);
        var data = new SerializedObject(asset);
        Assert.GreaterOrEqual(data.FindProperty("opening").arraySize, 0);
        Assert.GreaterOrEqual(data.FindProperty("closing").arraySize, 0);
        Assert.IsNotNull(data.FindProperty("chapterNames"));
        Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath("Assets/Resources/StoryFlowSettings.asset"));
        Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath("Assets/Scene/StoryScene.unity"));
    }

    [Test]
    public void RouteSelectionPreservesOrderAndSkipsCompletedOrEmptyStories()
    {
        var settings = ScriptableObject.CreateInstance(GameType("StoryFlowSettings"));
        var first = ScriptableObject.CreateInstance(GameType("StoryData"));
        var second = ScriptableObject.CreateInstance(GameType("StoryData"));
        var empty = ScriptableObject.CreateInstance(GameType("StoryData"));
        Type storyType = first.GetType(), routeType = GameType("StoryRoute"), lineType = GameType("StoryLine");
        try
        {
            storyType.GetField("storyId").SetValue(first, "first");
            storyType.GetField("storyId").SetValue(second, "second");
            storyType.GetField("storyId").SetValue(empty, "empty");
            Array lines = Array.CreateInstance(lineType, 1);
            lines.SetValue(Activator.CreateInstance(lineType), 0);
            storyType.GetField("lines").SetValue(first, lines);
            storyType.GetField("lines").SetValue(second, lines);
            Array routes = Array.CreateInstance(routeType, 4);
            Type triggerType = GameType("StoryTrigger");
            var trigger = Enum.Parse(triggerType, "BeforeTutorial");
            var stories = new[] { first, empty, second, first };
            for (int i = 0; i < stories.Length; i++)
            {
                var route = Activator.CreateInstance(routeType);
                routeType.GetField("story").SetValue(route, stories[i]);
                routeType.GetField("trigger").SetValue(route, trigger);
                routeType.GetField("oncePerSave").SetValue(route, true);
                routes.SetValue(route, i);
            }
            settings.GetType().GetField("routes").SetValue(settings, routes);
            var select = GameType("StoryFlow").GetMethod("SelectRoutes");
            var chosen = (Array)select.Invoke(null, new object[] { settings, trigger, null, new List<string>() });
            Assert.AreEqual(2, chosen.Length);
            Assert.AreSame(first, routeType.GetField("story").GetValue(chosen.GetValue(0)));
            Assert.AreSame(second, routeType.GetField("story").GetValue(chosen.GetValue(1)));
            chosen = (Array)select.Invoke(null, new object[] { settings, trigger, null, new List<string> { "first" } });
            Assert.AreEqual(1, chosen.Length);
            Assert.AreSame(second, routeType.GetField("story").GetValue(chosen.GetValue(0)));
            var other = Enum.Parse(triggerType, "AfterTutorial");
            chosen = (Array)select.Invoke(null, new object[] { settings, other, null, null });
            Assert.AreEqual(0, chosen.Length);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(settings);
            UnityEngine.Object.DestroyImmediate(first);
            UnityEngine.Object.DestroyImmediate(second);
            UnityEngine.Object.DestroyImmediate(empty);
        }
    }

    [Test]
    public void RegisteredEpisodesHaveUniqueIdsAndNarration()
    {
        var asset=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/StoryFlowSettings.asset");
        var so=new SerializedObject(asset);
        var episodes=so.FindProperty("episodes");
        Assert.GreaterOrEqual(episodes.arraySize,6);
        var ids=new HashSet<string>();
        int narration=0;
        for(int i=0;i<episodes.arraySize;i++)
        {
            var ep=episodes.GetArrayElementAtIndex(i);
            var story=ep.FindPropertyRelative("story").objectReferenceValue;
            Assert.IsNotNull(story);
            var ss=new SerializedObject(story);
            var id=ss.FindProperty("storyId").stringValue;
            Assert.IsTrue(ids.Add(id),id);
            string prerequisite=ep.FindPropertyRelative("prerequisiteId").stringValue;
            Assert.IsTrue(string.IsNullOrEmpty(prerequisite)||ids.Contains(prerequisite));
            var lines=ss.FindProperty("lines");
            Assert.Greater(lines.arraySize,0);
            for(int j=0;j<lines.arraySize;j++)
            {
                var line=lines.GetArrayElementAtIndex(j);
                if(line.FindPropertyRelative("kind").enumValueIndex==1)narration++;
                Assert.AreNotEqual(line.FindPropertyRelative("hideLeft").boolValue,
                    line.FindPropertyRelative("hideRight").boolValue);
            }
        }
        Assert.Greater(narration,0);
        Assert.AreSame(episodes.GetArrayElementAtIndex(0).FindPropertyRelative("story").objectReferenceValue,
            so.FindProperty("routes").GetArrayElementAtIndex(0).FindPropertyRelative("story").objectReferenceValue);
    }

    [Test]
    public void EpisodeUnlockRequiresTutorialDistinctClearThresholdAndPredecessor()
    {
        var settings=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/StoryFlowSettings.asset");
        var episodes=(Array)settings.GetType().GetField("episodes").GetValue(settings);
        var ep=episodes.GetValue(2);
        var data=Activator.CreateInstance(GameType("SaveManager+SaveData"));
        var type=data.GetType();
        var check=GameType("StoryFlow").GetMethod("IsUnlocked");
        Assert.IsFalse((bool)check.Invoke(null,new[]{ep,data,(object)6}));
        type.GetField("tutorialCompleted").SetValue(data,true);
        Assert.IsFalse((bool)check.Invoke(null,new[]{ep,data,(object)6}));
        var completed=(List<string>)type.GetField("completedStoryIds").GetValue(data);
        completed.Add("S01-E01");
        Assert.IsFalse((bool)check.Invoke(null,new[]{ep,data,(object)0}));
        Assert.IsTrue((bool)check.Invoke(null,new[]{ep,data,(object)1}));
    }

    [Test]
    public void StorySampleProgressCreatesIndependentDataAndLeavesOriginalUntouched()
    {
        var settings=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/StoryFlowSettings.asset");
        var actual=Activator.CreateInstance(GameType("SaveManager+SaveData"));
        var type=actual.GetType();
        var original=(List<string>)type.GetField("completedStoryIds").GetValue(actual);
        original.Add("real-progress");
        var build=GameType("RuruEditorQARunner").GetMethod("BuildStorySampleData");
        var sample=build.Invoke(null,new object[]{settings,6});
        Assert.AreNotSame(actual,sample);
        Assert.IsTrue((bool)type.GetField("tutorialCompleted").GetValue(sample));
        var sampleIds=(List<string>)type.GetField("completedStoryIds").GetValue(sample);
        Assert.IsNotEmpty(sampleIds);
        Assert.IsFalse(sampleIds.Contains("real-progress"));
        Assert.AreEqual(1,original.Count);
        Assert.AreEqual("real-progress",original[0]);
    }

    [Test]
    public void ClearCountIgnoresDuplicatesFailuresAndUnknownSongs()
    {
        var catalog=AssetDatabase.LoadMainAssetAtPath("Assets/Resources/SongSelectChartCatalog.asset");
        Assert.IsNotNull(catalog);
        var charts=new SerializedObject(catalog).FindProperty("chartFiles");
        string id=null;
        for(int i=0;i<charts.arraySize;i++)
        {
            var obj=charts.GetArrayElementAtIndex(i).objectReferenceValue;
            if(obj==null)continue;
            var chart=new SerializedObject(obj);
            if(chart.FindProperty("hideFromSongSelect").boolValue)continue;
            var p=chart.FindProperty("data").FindPropertyRelative("songId");
            if(p!=null&&!string.IsNullOrEmpty(p.stringValue)){id=p.stringValue;break;}
        }
        Assert.IsNotNull(id);
        var data=Activator.CreateInstance(GameType("SaveManager+SaveData"));
        var records=(System.Collections.IList)data.GetType().GetField("songBestRecords").GetValue(data);
        Type recordType=GameType("SaveManager+SongBestRecord");
        foreach(var pair in new[]{(id,600000),(id,900000),("missing-song",1000000),(id,599999)})
        {
            var record=Activator.CreateInstance(recordType);
            recordType.GetField("songId").SetValue(record,pair.Item1);
            recordType.GetField("bestScore").SetValue(record,pair.Item2);
            records.Add(record);
        }
        Assert.AreEqual(1,GameType("StoryFlow").GetMethod("CountClears").Invoke(null,new[]{data,(object)catalog}));
    }

    [Test]
    public void PinoPortraitRegistrationKeepsBasicFramingAndNormalizesLargeExpressions()
    {
        var method=GameType("RuruDialogueLayout").GetMethod("PinoPortraitRegistration");
        var slot=new Vector2(700,900);
        var art=new Vector2(1086,1448);
        var basic=(Vector3)method.Invoke(null,new object[]{1,slot,art,art});
        Assert.AreEqual(new Vector3(1,0,0),basic);
        var thinking=(Vector3)method.Invoke(null,new object[]{0,slot,art,art});
        var confident=(Vector3)method.Invoke(null,new object[]{2,slot,art,art});
        Assert.AreEqual(377f/411f,thinking.x,.0001f);
        Assert.AreEqual(377f/405f,confident.x,.0001f);
        Assert.Greater(thinking.z,0f);
        Assert.Greater(confident.z,0f);
    }

    [TestCase(1,1000000,true)]
    [TestCase(1,999999,true)]
    [TestCase(1,950000,true)]
    [TestCase(1,949999,false)]
    [TestCase(2,900000,true)]
    [TestCase(2,949999,true)]
    [TestCase(2,950000,false)]
    [TestCase(3,800000,true)]
    [TestCase(4,700000,true)]
    [TestCase(5,600000,true)]
    [TestCase(6,599999,true)]
    [TestCase(6,600000,false)]
    [TestCase(7,0,true)]
    [TestCase(7,999999,false)]
    [TestCase(7,950000,false)]
    [TestCase(7,949999,true)]
    [TestCase(7,1000000,false)]
    [TestCase(0,0,true)]
    public void SongSelectRankFilterUsesSharedRankThresholds(int filter,int score,bool expected)
    {
        var method=GameType("SongSelectMenuUI").GetMethod("MatchesRankFilter");
        Assert.AreEqual(expected,(bool)method.Invoke(null,new object[]{filter,score}));
    }
}
