using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// This project uses an Editor test asmdef, so resolve the gameplay assembly
// through reflection, consistently with MouseModeResultFlowEditModeTests.
public sealed class RuruFlowPolishEditModeTests
{
    private static Type RuntimeType(string name)
    {
        Type type = Type.GetType(name + ", Assembly-CSharp");
        Assert.IsNotNull(type, name);
        return type;
    }

    [TestCase("08_Jacket_Selected")]
    [TestCase("09_Jacket_Normal")]
    public void RankAuraUsesPaddedOriginalAlphaDistanceSprite(string frameName)
    {
        var type=RuntimeType("SongSelectMenuUI");
        var sprite=(Sprite)type.GetMethod("RecordAuraDistanceSprite").Invoke(null,new object[]{frameName});
        Assert.IsNotNull(sprite);
        Assert.AreEqual(480f,sprite.rect.width);
        Assert.AreEqual(480f,sprite.rect.height);
        Assert.AreEqual(Vector4.zero,UnityEngine.Sprites.DataUtility.GetPadding(sprite));
        var importer=(UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(UnityEditor.AssetDatabase.GetAssetPath(sprite));
        Assert.IsNotNull(importer);
        Assert.IsFalse(importer.sRGBTexture);
        Assert.AreEqual(UnityEditor.TextureImporterCompression.Uncompressed,importer.textureCompression);
    }

    [TestCase(975000,"975,000")]
    [TestCase(1000000,"1,000,000")]
    public void BestRecordKeepsWhiteCaptionSeparateFromDigitStyle(int score,string digits)
    {
        var type=RuntimeType("SongSelectMenuUI");
        var format=(string)type.GetMethod("FormatCarouselBestRecord").Invoke(null,new object[]{score});
        StringAssert.Contains(digits,format);
        StringAssert.Contains("<color=#FFFFFF>BEST</color>",format);
        StringAssert.EndsWith(digits,format);
        Assert.AreEqual(format.IndexOf("<color",StringComparison.Ordinal),format.LastIndexOf("<color",StringComparison.Ordinal));
        var gradient=type.GetMethod("BestRecordGradientColor");
        Color top=(Color)gradient.Invoke(null,new object[]{score,true});
        Color bottom=(Color)gradient.Invoke(null,new object[]{score,false});
        Assert.Greater(top.grayscale-bottom.grayscale,.54f);
        // SS fill must stay distinctly coloured instead of washing out
        // into the white stroke on a bright jacket background.
        Color.RGBToHSV(top,out float topH,out float topS,out float topV);
        Color.RGBToHSV(bottom,out float bottomH,out float bottomS,out float bottomV);
        Assert.Greater(topS,.18f);
        Assert.Greater(bottomS,.75f);
        Assert.Less(Mathf.Abs(topH-bottomH),.035f);
        if(score==1000000){Assert.Greater(top.b,top.r);Assert.Greater(bottom.b,bottom.r);}
        else{Assert.Greater(top.r,top.g);Assert.Greater(bottom.r,bottom.g);Assert.Greater(bottom.g,bottom.b);}
    }

    [Test]
    public void GoldAndPerfectBestUseSharedNativeDigitStencilAndExcludePrefix()
    {
        var song=RuntimeType("SongSelectMenuUI");
        var style=song.GetMethod("UsesSharedPerfectScoreStyle");
        Assert.IsTrue((bool)style.Invoke(null,new object[]{1000000}));
        Assert.IsTrue((bool)style.Invoke(null,new object[]{999999}));
        Assert.IsTrue((bool)style.Invoke(null,new object[]{950000}));
        Assert.IsFalse((bool)style.Invoke(null,new object[]{949999}));
        Assert.IsFalse((bool)style.Invoke(null,new object[]{0}));
        var layers=RuntimeType("RuruPerfectScoreLayers");
        var glyph=layers.GetMethod("IsRewardGlyph");
        foreach(char c in "BEST ")
        {
            Assert.IsFalse((bool)glyph.Invoke(null,new object[]{c,true}));
            Assert.IsTrue((bool)glyph.Invoke(null,new object[]{c,false}));
        }
        foreach(char c in "1,000,000")
            Assert.IsTrue((bool)glyph.Invoke(null,new object[]{c,true}));
    }

    [TestCase(950000,true,255,240,179)]
    [TestCase(975000,false,255,202,72)]
    [TestCase(999999,true,255,240,179)]
    [TestCase(1000000,true,190,164,239)]
    [TestCase(1000000,false,211,250,232)]
    public void NativeRecordFaceColorsPreserveGoldAndPerfectRankBoundary(int score,bool upper,int r,int g,int b)
    {
        var method=RuntimeType("SongSelectMenuUI").GetMethod("BestRecordNativeFaceColor");
        Color32 actual=(Color32)(Color)method.Invoke(null,new object[]{score,upper});
        Assert.AreEqual(new Color32((byte)r,(byte)g,(byte)b,255),actual);
    }

    [Test]
    public void ExistingNativeScoreFacesChangePaletteWithoutReplacingChildren()
    {
        var tmp=Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro",true);
        var layers=RuntimeType("RuruPerfectScoreLayers");
        var parent=new GameObject("RecordPaletteQA",typeof(RectTransform));
        parent.SetActive(false);
        try
        {
            var source=parent.AddComponent(tmp);
            var renderer=parent.AddComponent(layers);
            var upperObject=new GameObject("Upper",typeof(RectTransform));
            upperObject.transform.SetParent(parent.transform,false);
            var upperText=upperObject.AddComponent(tmp);
            var lowerObject=new GameObject("Lower",typeof(RectTransform));
            lowerObject.transform.SetParent(parent.transform,false);
            var lowerText=lowerObject.AddComponent(tmp);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            layers.GetField("lavender",flags).SetValue(renderer,upperText);
            layers.GetField("mint",flags).SetValue(renderer,lowerText);
            var init=layers.GetMethod("InitializeDigits");
            var palette=RuntimeType("SongSelectMenuUI").GetMethod("BestRecordNativeFaceColor");
            var color=tmp.GetProperty("color");
            foreach(int score in new[]{975000,1000000,950000,1000000})
            {
                Color upper=(Color)palette.Invoke(null,new object[]{score,true});
                Color lower=(Color)palette.Invoke(null,new object[]{score,false});
                init.Invoke(renderer,new object[]{source,(Color)new Color32(36,25,50,255),upper,lower});
                Assert.AreEqual(upper,(Color)color.GetValue(upperText));
                Assert.AreEqual(lower,(Color)color.GetValue(lowerText));
                Assert.AreSame(upperText,layers.GetField("lavender",flags).GetValue(renderer));
                Assert.AreSame(lowerText,layers.GetField("mint",flags).GetValue(renderer));
            }
        }
        finally{UnityEngine.Object.DestroyImmediate(parent);}
    }

    [TestCase(949999,0,255,255,255)]
    [TestCase(950000,0,200,134,19)]
    [TestCase(975000,1,255,202,72)]
    [TestCase(999999,2,255,240,179)]
    [TestCase(1000000,0,121,59,203)]
    [TestCase(1000000,1,185,137,241)]
    [TestCase(1000000,2,242,221,255)]
    public void BestScoreCelPalettePreservesRankBoundary(int score,int band,int r,int g,int b)
    {
        var method=RuntimeType("SongSelectMenuUI").GetMethod("BestRecordCelColor");
        Color32 actual=(Color32)(Color)method.Invoke(null,new object[]{score,band});
        Assert.AreEqual(new Color32((byte)r,(byte)g,(byte)b,255),actual);
    }

    [Test]
    public void BestScoreCelShaderIsPackagedWithTmpProperties()
    {
        var shader=Resources.Load<Shader>("RuruBestScoreCel");
        Assert.IsNotNull(shader);
        Assert.AreEqual("Ruru/Best Score Cel SDF",shader.name);
        var mat=new Material(shader);
        try
        {
            foreach(string property in new[]{"_RuruCelEnabled","_RuruCelBounds","_RuruCelTop","_RuruCelMid","_RuruCelBottom","_MainTex","_OutlineColor","_UnderlayColor","_StencilComp"})
                Assert.IsTrue(mat.HasProperty(property),property);
            Assert.AreEqual(0f,mat.GetFloat("_RuruCelEnabled"));
        }
        finally{UnityEngine.Object.DestroyImmediate(mat);}
    }

    [TestCase(0f,1f)]
    [TestCase(.16f,1f)]
    [TestCase(.34f,.5f)]
    [TestCase(.52f,0f)]
    [TestCase(2f,0f)]
    public void CompletedSettingsPracticeFadesSmoothly(float elapsed,float expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("CompletionOpacity");
        Assert.AreEqual(expected,(float)method.Invoke(null,new object[]{elapsed}),.001f);
    }

    [Test]
    public void SettingsPracticeReferencePcmAndNotesShareExactSampleGrid()
    {
        var type=RuntimeType("RuruSettingsPlayPreview");
        int rate=(int)type.GetField("PracticeSampleRate").GetRawConstantValue();
        float period=(float)type.GetField("PracticePeriod").GetRawConstantValue();
        float lead=(float)type.GetField("InitialLeadIn").GetRawConstantValue();
        var loop=(float[])type.GetMethod("BuildReferenceSamples").Invoke(null,null);
        Assert.AreEqual(48000,rate);
        Assert.AreEqual(5f,period);
        Assert.AreEqual(2f,lead);
        Assert.AreEqual(4,type.GetField("CountInBeats").GetRawConstantValue());
        Assert.AreEqual(4,type.GetField("NotesPerRound").GetRawConstantValue());
        Assert.AreEqual(2,type.GetField("RestBeats").GetRawConstantValue());
        Assert.AreEqual(rate*5,loop.Length);
        var noteTime=type.GetMethod("PracticeNoteTimeForRound");
        for(int beat=0;beat<4;beat++)
        {
            int onset=beat*rate/2;
            if(onset>0)Assert.AreEqual(0f,loop[onset-1]);
            Assert.AreEqual(0f,loop[onset]);
            float peak=0f;
            for(int k=1;k<rate/100;k++)peak=Mathf.Max(peak,Mathf.Abs(loop[onset+k]));
            Assert.Greater(peak,.1f);
            Assert.Less(peak,1f);
            for(int k=rate*12/100;k<rate/2;k++)Assert.AreEqual(0f,loop[onset+k]);
            for(int round=0;round<10000;round+=137)
            {
                double seconds=(double)noteTime.Invoke(null,new object[]{beat,round});
                Assert.AreEqual(lead+round*5d+beat*.5d,seconds,.0000001d);
            }
        }
        // The four input beats and two rest beats must be silent in the
        // metronome PCM. Gameplay judgement sounds are separate.
        for(int i=rate*2;i<loop.Length;i++)Assert.AreEqual(0f,loop[i]);
    }

    [TestCase(0,0,2.12,0f,1)]
    [TestCase(3,0,3.64,0f,1)]
    [TestCase(0,0,12.00,0f,2)]
    [TestCase(0,0,12.30,0f,3)]
    [TestCase(0,4,22.30,-.15f,5)]
    public void SettingsPracticeAdvancesOnFixedCountTapRestGrid(int index,int round,double elapsed,float offset,int expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("NextPracticeRound");
        Assert.AreEqual(expected,method.Invoke(null,new object[]{index,round,elapsed,offset,.13f}));
    }

    [TestCase(-.001d,false)]
    [TestCase(0d,false)]
    [TestCase(.5d,false)]
    [TestCase(1d,false)]
    [TestCase(1.5d,false)]
    [TestCase(1.574d,false)]
    [TestCase(1.576d,true)]
    [TestCase(2d,true)]
    [TestCase(3.5d,true)]
    [TestCase(3.999d,true)]
    [TestCase(4d,false)]
    [TestCase(4.5d,false)]
    [TestCase(5d,false)]
    [TestCase(6.574d,false)]
    [TestCase(6.576d,true)]
    [TestCase(50006.574d,false)]
    [TestCase(50006.576d,true)]
    public void SettingsPracticeBlocksNotesAndInputDuringCountInAndRest(double time,bool expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("IsPracticeInputPhase");
        Assert.AreEqual(expected,method.Invoke(null,new object[]{time}));
    }

    [TestCase(0d,-1d,true,false)]
    [TestCase(20d,20d,true,false)]
    [TestCase(20.79d,20d,true,false)]
    [TestCase(20.81d,20d,true,true)]
    [TestCase(23d,20d,false,false)]
    [TestCase(23d,20d,true,true)]
    public void SettingsPracticeWaitsForStableStartupAndLoadedAudio(double now,double since,bool loaded,bool expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("PracticeStartupReady");
        Assert.AreEqual(expected,method.Invoke(null,new object[]{now,since,loaded}));
    }

    [Test]
    public void SettingsPracticeRequiresExplicitStartAndDoesNotRearmOnRepeatedClick()
    {
        var type=RuntimeType("RuruSettingsPlayPreview");
        var host=new GameObject("PracticeStartGateQA",typeof(RectTransform));
        host.SetActive(false);
        try
        {
            var preview=host.AddComponent(type);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var request=type.GetMethod("RequestPracticeStart",flags);
            var stop=type.GetMethod("StopPractice",flags);
            var requested=type.GetField("startRequested",flags);
            var since=type.GetField("readySince",flags);
            Assert.IsFalse((bool)requested.GetValue(preview));
            Assert.IsFalse((bool)type.GetMethod("Restart",flags).Invoke(preview,null));
            Assert.IsTrue((bool)request.Invoke(preview,new object[]{20d}));
            Assert.IsTrue((bool)requested.GetValue(preview));
            Assert.IsFalse((bool)request.Invoke(preview,new object[]{20.5d}));
            Assert.AreEqual(20d,since.GetValue(preview));
            stop.Invoke(preview,null);
            Assert.IsFalse((bool)requested.GetValue(preview));
            Assert.AreEqual(-1d,since.GetValue(preview));
            Assert.IsTrue((bool)request.Invoke(preview,new object[]{30d}));
            Assert.AreEqual(30d,since.GetValue(preview));
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void SettingsPracticeFourthCountIsSampleIdenticalAndNotTruncated()
    {
        var type=RuntimeType("RuruSettingsPlayPreview");
        int rate=(int)type.GetField("PracticeSampleRate").GetRawConstantValue();
        float tone=(float)type.GetField("CountInToneDuration").GetRawConstantValue();
        var pcm=(float[])type.GetMethod("BuildReferenceSamples").Invoke(null,null);
        int length=Mathf.RoundToInt(tone*rate);
        for(int beat=1;beat<4;beat++)
            for(int n=0;n<length;n++)
                Assert.AreEqual(pcm[n],pcm[beat*rate/2+n]);
        Assert.AreEqual(0f,pcm[3*rate/2+length-1]);
        for(int n=3*rate/2+length;n<pcm.Length;n++)Assert.AreEqual(0f,pcm[n]);
    }

    [TestCase(0f,1f,0f)]
    [TestCase(1f,0f,0f)]
    [TestCase(.5f,.5f,.1375f)]
    [TestCase(1f,1f,.55f)]
    public void SettingsPracticeReferenceRespectsMasterAndEffects(float master,float effects,float expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("ReferenceGain");
        Assert.AreEqual(expected,(float)method.Invoke(null,new object[]{master,effects}),.0001f);
    }

    [TestCase(2.90f,false,true,true,0)]
    [TestCase(3.40f,true,true,true,1)]
    [TestCase(3.40f,false,true,true,-1)]
    [TestCase(2.90f,false,false,true,-1)]
    [TestCase(3.40f,true,true,false,-1)]
    [TestCase(3.02f,false,true,true,0)]
    [TestCase(3.04f,false,true,true,-1)]
    public void SettingsPracticeSelectsMatchingTapByTimeNotPointerPosition(float time,bool right,bool first,bool second,int expected)
    {
        var method=RuntimeType("RuruSettingsPlayPreview").GetMethod("FindTapIndex");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{time,right,new[]{2.9f,3.4f},new[]{false,true},new[]{first,second},.13f}));
    }

    [Test]
    public void SettingsPracticeHasSharedProductionNoteBodyAndTextureFactories()
    {
        var player=RuntimeType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.NotNull(player.GetMethod("CreateNoteBody"));
        Assert.NotNull(player.GetMethod("MakeTexture"));
        Assert.NotNull(player.GetMethod("MakeApproachTexture"));
    }

    [Test]
    public void ReturningFromGameplayPreservesLastBrowsedChart()
    {
        Type state = RuntimeType("MouseModeSongSelection");
        Type chartType = RuntimeType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartAsset");
        PropertyInfo current = state.GetProperty("CurrentChart");
        PropertyInfo remembered = state.GetProperty("LastBrowsedChart");
        Assert.IsNotNull(current);
        Assert.IsNotNull(remembered);
        object oldCurrent = current.GetValue(null);
        object oldRemembered = remembered.GetValue(null);
        var first = ScriptableObject.CreateInstance(chartType);
        var second = ScriptableObject.CreateInstance(chartType);
        try
        {
            MethodInfo choose = state.GetMethod("Choose");
            MethodInfo browse = state.GetMethod("RememberBrowse");
            choose.Invoke(null, new object[] { first });
            Assert.AreSame(first, current.GetValue(null));
            Assert.AreSame(first, remembered.GetValue(null));
            choose.Invoke(null, new object[] { null });
            Assert.IsNull(current.GetValue(null));
            Assert.AreSame(first, remembered.GetValue(null));
            browse.Invoke(null, new object[] { second });
            Assert.IsNull(current.GetValue(null), "Browsing must not set the active play chart.");
            Assert.AreSame(second, remembered.GetValue(null));
            browse.Invoke(null, new object[] { null });
            Assert.AreSame(second, remembered.GetValue(null), "Empty search must not erase selection.");
        }
        finally
        {
            current.GetSetMethod(true).Invoke(null, new object[] { oldCurrent });
            remembered.GetSetMethod(true).Invoke(null, new object[] { oldRemembered });
            UnityEngine.Object.DestroyImmediate(first);
            UnityEngine.Object.DestroyImmediate(second);
        }
    }

    [TestCase(false, false, false, false)]
    [TestCase(true, false, false, true)]
    [TestCase(true, true, false, true)]
    [TestCase(false, true, false, true)]
    [TestCase(true, true, true, false)]
    public void HudRevealIsIndependentOfGameplayStart(bool opening, bool complete, bool closing, bool expected)
    {
        var host = new GameObject("HudRevealTest", typeof(RectTransform));
        host.SetActive(false);
        try
        {
            Type type = RuntimeType("MouseBootSequenceUI");
            var boot = host.AddComponent(type);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetField("hudRevealStarted", flags).SetValue(boot, opening);
            type.GetField("bootCompleted", flags).SetValue(boot, complete);
            type.GetField("shutdownStarted", flags).SetValue(boot, closing);
            Assert.AreEqual(expected, type.GetProperty("IsHudRevealed").GetValue(boot));
            Assert.IsFalse((bool)type.GetProperty("IsGameplayStarted").GetValue(boot));
            Assert.IsFalse((bool)type.GetProperty("IsInitialGoFinished").GetValue(boot));
            Assert.AreEqual(complete && !closing, type.GetProperty("IsDisplayPowered").GetValue(boot));
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(599999)]
    public void FailedScoresCannotCreateClearRecords(int score)
    {
        // An inactive host avoids running SaveManager.Awake or loading real saves.
        var host = new GameObject("RuruPolishSaveTest");
        host.SetActive(false);
        try
        {
            Type type = RuntimeType("SaveManager");
            Component manager = host.AddComponent(type);
            MethodInfo record = type.GetMethod("RecordClearedSong");
            Assert.IsFalse((bool)record.Invoke(manager,
                new object[] { "__RuruPolish_Invalid_Test__", score, 100 }));
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    [TestCase(-.1f, 0f)]
    [TestCase(0f, 0f)]
    [TestCase(.09f, .5f)]
    [TestCase(.18f, 1f)]
    [TestCase(.75f, 1f)]
    [TestCase(1.28f, 1f)]
    [TestCase(1.39f, .5f)]
    [TestCase(1.5f, 0f)]
    [TestCase(2f, 0f)]
    public void SongIntroductionUsesBoundedFadeAndReadableHold(float seconds, float expected)
    {
        var method = RuntimeType("MouseBootSequenceUI").GetMethod("SongIntroOpacity",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method);
        float opacity = (float)method.Invoke(null, new object[] { seconds, .18f, 1.10f, .22f });
        Assert.AreEqual(expected, opacity, .001f);
    }

    [TestCase(0f, 0f)]
    [TestCase(.09f, 0f)]
    [TestCase(.189f, .5f)]
    [TestCase(.279f, 1f)]
    [TestCase(.75f, 1f)]
    [TestCase(1.28f, 1f)]
    [TestCase(1.39f, .5f)]
    [TestCase(1.5f, 0f)]
    public void SongIntroductionInformationFollowsBackgroundAndSharesExit(float seconds, float expected)
    {
        var method = RuntimeType("MouseBootSequenceUI").GetMethod("SongIntroForegroundOpacity",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method);
        Assert.AreEqual(expected, (float)method.Invoke(null,
            new object[] { seconds, .18f, 1.10f, .22f }), .001f);
    }

    [Test]
    public void LemonSodaTutorialUsesItsOwnImportedArt()
    {
        var chart = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
            "Assets/MouseMode/ChartSystem/Charts/TUTORIAL_MOUSE.asset");
        Assert.IsNotNull(chart);
        var illustration = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
            "Assets/Image2/SongIllust/Lemon_Soda.png");
        var jacket = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
            "Assets/Image2/SongJaket/Lemon_Soda_J.png");
        Assert.IsNotNull(illustration);
        Assert.IsNotNull(jacket);
        Assert.AreSame(illustration, chart.GetType().GetField("backgroundImage").GetValue(chart));
        Assert.AreSame(jacket, chart.GetType().GetField("songSelectJacket").GetValue(chart));
    }


    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void SongIntroLayoutKeepsCompactCenteredStack(bool hasJacket, bool hasArtist)
    {
        var method = RuntimeType("MouseBootSequenceUI").GetMethod("SongIntroLayout",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method);
        var slots = (Rect[])method.Invoke(null, new object[] { hasJacket, hasArtist });
        Assert.AreEqual(4, slots.Length);
        int first = hasJacket ? 0 : 1;
        int last = hasArtist ? 3 : 2;
        for (int i = first; i <= last; i++)
        {
            Assert.AreEqual(.5f, slots[i].center.x, .0001f);
            Assert.GreaterOrEqual(slots[i].xMin, 0f);
            Assert.LessOrEqual(slots[i].xMax, 1f);
            Assert.GreaterOrEqual(slots[i].yMin, 0f);
            Assert.LessOrEqual(slots[i].yMax, 1f);
            if (i > first)
                Assert.GreaterOrEqual(slots[i - 1].yMin, slots[i].yMax - .0001f);
        }
        if (hasJacket)
        {
            Assert.AreEqual(440f, slots[0].width * 1920f, .01f);
            Assert.AreEqual(440f, slots[0].height * 1080f, .01f);
        }
        else Assert.AreEqual(Rect.zero, slots[0]);
        if (!hasArtist) Assert.AreEqual(Rect.zero, slots[3]);
        Assert.AreEqual(.5f, (slots[first].yMax + slots[last].yMin) * .5f, .035f);
    }

    [Test]
    public void SongIntroductionUsesNeutralFrameAndPrintedCaption()
    {
        var type=RuntimeType("MouseBootSequenceUI");
        var build=type.GetMethod("BuildSongIntroJacket",BindingFlags.Static|BindingFlags.NonPublic);
        Assert.IsNotNull(build);
        var host=new GameObject("IntroArtTest",typeof(RectTransform));
        try
        {
            var jacket=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image2/SongJaket/Lemon_Soda_J.png");
            Assert.IsNotNull(jacket);
            build.Invoke(null,new object[]{host.transform,new Rect(.3f,.3f,.4f,.4f),jacket});
            var frame=host.transform.Find("TrackIntroductionJacket/JacketFrame").GetComponent("Image");
            var art=host.transform.Find("TrackIntroductionJacket/JacketArtwork").GetComponent("Image");
            Assert.AreEqual("Assets/Resources/RuruArt/UI/SongSelect/09_Jacket_Normal.png",
                UnityEditor.AssetDatabase.GetAssetPath(frame.GetType().GetProperty("sprite").GetValue(frame) as Sprite));
            Assert.AreSame(jacket,art.GetType().GetProperty("sprite").GetValue(art));
            Assert.IsFalse((bool)frame.GetType().GetProperty("raycastTarget").GetValue(frame));
            Assert.IsFalse((bool)art.GetType().GetProperty("raycastTarget").GetValue(art));
            var layout=(Rect[])type.GetMethod("SongIntroLayout").Invoke(null,new object[]{true,true});
            type.GetMethod("BuildSongIntroCaption",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{host.transform,layout,true});
            var caption=(RectTransform)host.transform.Find("TrackIntroductionCaption");
            Assert.IsNotNull(caption);
            Assert.Less(caption.anchorMin.y,layout[3].yMin);
            Assert.Greater(caption.anchorMax.y,layout[1].yMax);
            Assert.Less(caption.anchorMax.y,layout[0].yMin);
            var plate=caption.GetComponent("Image");
            Assert.AreEqual("Assets/Resources/RuruArt/UI/Result/07_Outcome.png",
                UnityEditor.AssetDatabase.GetAssetPath(plate.GetType().GetProperty("sprite").GetValue(plate) as Sprite));
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [TestCase(0f,true,true,true,false)]
    [TestCase(110f,false,true,true,false)]
    [TestCase(110f,true,false,true,false)]
    [TestCase(110f,true,true,false,false)]
    [TestCase(109.99f,true,true,true,false)]
    [TestCase(110f,true,true,true,true)]
    [TestCase(300f,true,true,true,true)]
    public void TutorialMovementAndDialogueMustBothFinishBeforeSong(float distance,bool dialogue,bool neutral,bool focused,bool expected)
    {
        var method=RuntimeType("MouseTutorialController").GetMethod("MovementPreludeCanStartSong");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{distance,dialogue,neutral,focused}));
    }

    [TestCase(88d,90d,1f)]
    [TestCase(89d,90d,1f)]
    [TestCase(89.5d,90d,.5f)]
    [TestCase(90d,90d,0f)]
    [TestCase(91d,90d,0f)]
    public void TutorialTailFadeOnlyChangesGainDuringFinalSecond(double seconds,double duration,float expected)
    {
        var method=RuntimeType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer").GetMethod("TutorialTailGain");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,(float)method.Invoke(null,new object[]{seconds,duration}),.0001f);
    }

    [Test]
    public void PinoProfileUsesEqualFaceSizeAndEyeAnchor()
    {
        var method=RuntimeType("RuruDialogueLayout").GetMethod("PinoProfilePlacement");
        Assert.IsNotNull(method);
        float[] eyeX={551,560,557,551,548},eyeY={477,444,475,447,454},head={411,377,405,381,388};
        for(int i=0;i<5;i++)
        {
            var rect=(Vector4)method.Invoke(null,new object[]{i,new Vector2(1086f,1448f)});
            Assert.AreEqual(84f,rect.y*head[i]/1448f,.001f);
            Assert.AreEqual(0f,rect.z+(eyeX[i]/1086f-.5f)*rect.x,.001f);
            Assert.AreEqual(-6.5f,rect.w-(eyeY[i]/1448f-.5f)*rect.y,.001f);
        }
    }

    [Test]
    public void MovementProfileIsReadableAt1080And720()
    {
        var type=RuntimeType("MouseTutorialController");
        float width=(float)type.GetField("MovementProfileWidth").GetRawConstantValue();
        float height=(float)type.GetField("MovementProfileHeight").GetRawConstantValue();
        float diameter=(float)type.GetField("MovementProfileDiameter").GetRawConstantValue();
        float body=(float)type.GetField("MovementProfileBodySize").GetRawConstantValue();
        Assert.AreEqual(736f,width);
        Assert.AreEqual(180f,height);
        Assert.AreEqual(129f,diameter);
        Assert.GreaterOrEqual(body*2f/3f,20f);
        Assert.Less(64f+width,1920f-64f-440f);
        Assert.Less(diameter,height);
    }

    [TestCase("저 움직임… 입력 신호랑 내 움직임이 연결된 건가?", "저 움직임… 입력\n신호랑 내 움직임이\n연결된 건가?")]
    [TestCase("잘됐어! 이 신호를 이용하면 이상 데이터를 처리할 수 있겠는데?", "잘됐어! 이 신호를\n이용하면 이상 데이터를\n처리할 수 있겠는데?")]
    public void MovementDialogueWrapsAtWordBoundaries(string source,string expected)
    {
        var method=RuntimeType("MouseTutorialController").GetMethod("WrapMovementProfileWords");
        Assert.IsNotNull(method);
        var measured=(Func<string,float>)(value=>value.Length);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{source,12f,measured}));
    }

    [TestCase(0,false,false,0f,"클릭 / Space 다음 · A 자동")]
    [TestCase(0,true,false,0f,"마우스를 움직여 보세요")]
    [TestCase(1,false,false,110f,"")]
    [TestCase(1,true,false,110f,"다음 ›")]
    [TestCase(1,false,true,110f,"자동 진행 · A 해제")]
    public void MovementDialogueShowsOnlyRelevantInputHint(int line,bool finished,bool auto,float distance,string expected)
    {
        var method=RuntimeType("MouseTutorialController").GetMethod("MovementProfileHint");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{line,finished,auto,distance}));
    }

    [Test]
    public void TutorialSettingsReplayRequestIsOneShot()
    {
        var type=RuntimeType("MouseTutorialController");
        var request=type.GetMethod("RequestStoryFreeReplay");
        var consume=type.GetMethod("ConsumeStoryFreeReplay");
        try
        {
            request.Invoke(null,new object[]{true});
            Assert.IsTrue((bool)consume.Invoke(null,null));
            Assert.IsFalse((bool)consume.Invoke(null,null));
            request.Invoke(null,new object[]{true});
            request.Invoke(null,new object[]{false});
            Assert.IsFalse((bool)consume.Invoke(null,null));
        }
        finally{request.Invoke(null,new object[]{false});}
    }

    [TestCase(null,false)]
    [TestCase(" ",false)]
    [TestCase(" Lulu In Beat ",false)]
    [TestCase("RURU IN BEAT",false)]
    [TestCase("루루 인 비트",false)]
    [TestCase("루루인비트",false)]
    [TestCase("External Artist",true)]
    public void SongIntroOnlySuppressesProjectBrand(string artist,bool visible)
    {
        var method=RuntimeType("MouseBootSequenceUI").GetMethod("ShouldShowSongIntroArtist");
        Assert.IsNotNull(method);
        Assert.AreEqual(visible,method.Invoke(null,new object[]{artist}));
    }


    [TestCase(null,null,"","",true)]
    [TestCase("","","","ㅅ",true)]
    [TestCase("","ㅅ","","소",true)]
    [TestCase("","소","","솜",true)]
    [TestCase("","솜","솜","ㄱ",true)]
    [TestCase("솜","ㄱ","솜","겨",true)]
    [TestCase("솜","겨","솜","",true)]
    [TestCase("솜","겨","솜","겨",false)]
    [TestCase("","か","","かな",true)]
    [TestCase("","かな","","仮名",true)]
    [TestCase("","ni","","你",true)]
    [TestCase("Beat ","","Beat ","박",true)]
    [TestCase("A","","AB","",true)]
    [TestCase("AB","","AB","",false)]
    public void SongSearchRefreshesOnUncommittedCompositionChanges(string before,string composingBefore,
        string after,string composingAfter,bool expected)
    {
        var method=RuntimeType("SongSelectBrowseUI").GetMethod("SearchLabelNeedsRefresh");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{before,composingBefore,after,composingAfter}));
    }

    [TestCase("","솜",1,"솜")]
    [TestCase("솜","결",2,"솜결")]
    [TestCase("","か",1,"か")]
    [TestCase("","仮名",2,"仮名")]
    [TestCase("","你",1,"你")]
    [TestCase("Beat","",4,"Beat")]
    [TestCase("Beat","박",3,"Be박at")]
    [TestCase("솜결","",2,"솜결")]
    [TestCase("Beat","a",0,"aBeat")]
    [TestCase("A😀B","한",3,"A한😀B")]
    public void SongSearchUsesVisibleUncommittedText(string committed,string composing,int anchor,string expected)
    {
        var method=RuntimeType("SongSelectBrowseUI").GetMethod("ComposeLiveSearchQuery");
        Assert.IsNotNull(method);
        Assert.AreEqual(expected,method.Invoke(null,new object[]{committed,composing,anchor}));
    }

    [TestCase(1920f,1080f,16f,10f,172f,102f)]
    [TestCase(1280f,720f,10.666667f,6.666667f,114.666667f,68f)]
    [TestCase(2560f,1440f,21.333333f,13.333333f,229.333333f,136f)]
    [TestCase(2560f,1080f,336f,10f,172f,102f)]
    [TestCase(1024f,768f,8.533333f,101.333333f,91.733333f,54.4f)]
    public void StoryBackGeometryUsesIdenticalFittedStage(float width,float height,float x,float y,float w,float h)
    {
        var type=RuntimeType("RuruConsoleUI");
        float bx=(float)type.GetField("StoryBackX").GetRawConstantValue();
        float by=(float)type.GetField("StoryBackY").GetRawConstantValue();
        float bw=(float)type.GetField("StoryBackWidth").GetRawConstantValue();
        float bh=(float)type.GetField("StoryBackHeight").GetRawConstantValue();
        var method=type.GetMethod("StoryReferenceRect");
        Assert.IsNotNull(method);
        var rect=(Rect)method.Invoke(null,new object[]{new Vector2(width,height),new Rect(bx,by,bw,bh)});
        Assert.AreEqual(x,rect.x,.001f);
        Assert.AreEqual(y,rect.y,.001f);
        Assert.AreEqual(w,rect.width,.001f);
        Assert.AreEqual(h,rect.height,.001f);
    }

    [TestCase(20f,20f,.18f)]
    [TestCase(100f,20f,.18f)]
    [TestCase(132f,20f,.59f)]
    [TestCase(164f,20f,1f)]
    [TestCase(-84f,20f,1f)]
    [TestCase(20f,132f,.59f)]
    public void TutorialPanelFadesNearActualPinoBounds(float x,float y,float expected)
    {
        var method=RuntimeType("MouseTutorialController").GetMethod("PracticePanelTargetAlpha");
        Assert.IsNotNull(method);
        var panel=new Rect(0f,0f,100f,100f);
        var pino=new Rect(x,y,20f,20f);
        Assert.AreEqual(expected,(float)method.Invoke(null,new object[]{panel,pino}),.0001f);
    }

    [Test]
    public void PolishCurvesHaveExactEndpointsAndBoundedTravel()
    {
        var type=RuntimeType("RuruMenuMotion");
        var travel=type.GetMethod("TravelProgress");
        var browse=type.GetMethod("BrowseProgress");
        var landing=type.GetMethod("LandingProgress");
        foreach(var curve in new[]{travel,browse})
        {
            float prior=-1f;
            for(int i=0;i<=100;i++)
            {
                float v=(float)curve.Invoke(null,new object[]{i/100f});
                Assert.GreaterOrEqual(v,prior-.00001f);
                Assert.That(v,Is.InRange(0f,1.00001f));
                prior=v;
            }
            Assert.AreEqual(0f,(float)curve.Invoke(null,new object[]{0f}),.00001f);
            Assert.AreEqual(1f,(float)curve.Invoke(null,new object[]{1f}),.00001f);
        }
        Assert.AreEqual(0f,(float)landing.Invoke(null,new object[]{0f,.04f}));
        Assert.AreEqual(1.04f,(float)landing.Invoke(null,new object[]{.70f,.04f}),.00001f);
        Assert.AreEqual(1f,(float)landing.Invoke(null,new object[]{1f,.04f}));
    }

    [TestCase(false,true,2.302f)]
    [TestCase(true,true,.796f)]
    [TestCase(false,false,1.30f)]
    [TestCase(true,false,.662f)]
    public void SongIntroSeparatesViewingAndRetryPacing(bool retry,bool effects,float expected)
    {
        var type=RuntimeType("MouseBootSequenceUI");
        var timing=type.GetMethod("SongIntroTiming");
        var v=(Vector3)timing.Invoke(null,new object[]{.18f,1.10f,.22f,retry,effects});
        Assert.AreEqual(expected,v.x+v.y+v.z,.003f);
        var layer=type.GetMethod("IntroLayerProgress");
        Assert.AreEqual(0f,(float)layer.Invoke(null,new object[]{.10f,.15f,.45f}),.00001f);
        Assert.AreEqual(1f,(float)layer.Invoke(null,new object[]{.60f,.15f,.45f}),.00001f);
    }

    [TestCase("TitleScene","SongSelectScene",.78f,.92f)]
    [TestCase("SongSelectScene","StoryScene",.70f,.85f)]
    [TestCase("Mouse","SongSelectScene",.70f,.85f)]
    [TestCase("SongSelectScene","Mouse",.48f,.48f)]
    [TestCase("Mouse","Mouse",.36f,.36f)]
    [TestCase("TitleScene","Tutorial",.48f,.48f)]
    public void SceneTransitionUsesDeliberateNavigationPacing(string from,string to,float closing,float opening)
    {
        var type=RuntimeType("SceneLoadingTransition");
        var profile=type.GetMethod("TransitionProfile",BindingFlags.Public|BindingFlags.Static);
        var seconds=type.GetMethod("TransitionSeconds",BindingFlags.Public|BindingFlags.Static);
        Assert.IsNotNull(profile);
        Assert.IsNotNull(seconds);
        int p=(int)profile.Invoke(null,new object[]{from,to});
        Assert.AreEqual(closing,(float)seconds.Invoke(null,new object[]{p,false}),.0001f);
        Assert.AreEqual(opening,(float)seconds.Invoke(null,new object[]{p,true}),.0001f);
    }

    [TestCase(1920f,1080f)]
    [TestCase(1280f,720f)]
    [TestCase(2560f,1440f)]
    [TestCase(2560f,1080f)]
    [TestCase(1024f,768f)]
    [TestCase(720f,1280f)]
    public void SingleWipePlateCoversViewportAndHasExactEndpoints(float width,float height)
    {
        var type=RuntimeType("SceneLoadingTransition");
        var sizeMethod=type.GetMethod("SinglePlateSize",BindingFlags.Public|BindingFlags.Static);
        var positionMethod=type.GetMethod("SinglePlatePosition",BindingFlags.Public|BindingFlags.Static);
        Assert.IsNotNull(sizeMethod);
        Assert.IsNotNull(positionMethod);
        var viewport=new Vector2(width,height);
        var size=(Vector2)sizeMethod.Invoke(null,new object[]{viewport});
        Assert.GreaterOrEqual(size.y,height);
        // Dark ink is the intersection of top and bottom edges of the
        // reference SVG. It must cover the viewport without relying on lips.
        float inkLeft=size.x*(423f/2950f-.5f);
        float inkRight=size.x*(2517f/2950f-.5f);
        Assert.LessOrEqual(inkLeft,-width*.5f);
        Assert.GreaterOrEqual(inkRight,width*.5f);
        foreach(int direction in new[]{-1,1})
        {
            System.Func<float,bool,float> pos=(t,opening)=>
                (float)positionMethod.Invoke(null,new object[]{viewport,t,opening,direction});
            float extent=(width+size.x)*.5f;
            Assert.Greater(direction*pos(0f,false),extent);
            Assert.AreEqual(0f,pos(1f,false),.001f);
            Assert.AreEqual(0f,pos(0f,true),.001f);
            Assert.Less(direction*pos(1f,true),-extent);
            // A stalled frame can overshoot the whole animation; clamping
            // still reaches the exact fully covered/fully transparent pose.
            Assert.AreEqual(0f,pos(2.5f,false),.001f);
            Assert.AreEqual(pos(1f,true),pos(2.5f,true),.001f);
            float previous=direction*pos(0f,false);
            for(int i=1;i<=30;i++)
            {
                float next=direction*pos(i/30f,false);
                Assert.LessOrEqual(next,previous+.001f);
                previous=next;
            }
            previous=direction*pos(0f,true);
            for(int i=1;i<=30;i++)
            {
                float next=direction*pos(i/30f,true);
                Assert.LessOrEqual(next,previous+.001f);
                previous=next;
            }
        }
    }
}
