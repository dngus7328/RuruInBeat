using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using System.Linq;
using UnityEditor;

public sealed class MouseModeResultFlowEditModeTests
{
    // EditMode tests live in their own asmdef. The game script is in the
    // predefined Assembly-CSharp, so resolve it by reflection instead of
    // adding an impossible asmdef -> predefined assembly reference.
    private static string CallResultMethod(string methodName, object argument)
    {
        Type type = Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.IsNotNull(type, "The result flow must compile into Assembly-CSharp.");

        MethodInfo method = type.GetMethod(methodName,
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method, "Missing public result method: " + methodName);

        return method.Invoke(null, new[] { argument }) as string;
    }

    [Test]
    public void PerfectScoreColorSweepsOnlyAtMillionAndFromLeftToRight()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
        var clock=type.GetMethod("ResultPresentationElapsed");
        Assert.AreEqual(1.10f,(float)clock.Invoke(null,new object[]{1.65f,true}),.00001f);
        Assert.AreEqual(1.65f,(float)clock.Invoke(null,new object[]{1.65f,false}),.00001f);
        var progress=type.GetMethod("PerfectScoreSweepProgress");
        var tint=type.GetMethod("PerfectScoreVertexColor");
        Assert.AreEqual(-1f,(float)progress.Invoke(null,new object[]{999999,999999,1f,true}));
        Assert.AreEqual(-1f,(float)progress.Invoke(null,new object[]{1000000,999999,1f,true}));
        Assert.AreEqual(-1f,(float)progress.Invoke(null,new object[]{1000000,1000000,-.001f,true}));
        Assert.AreEqual(-1f,(float)progress.Invoke(null,new object[]{1000000,1000000,-.001f,false}));
        Assert.AreEqual(0f,(float)progress.Invoke(null,new object[]{1000000,1000000,0f,true}));
        Assert.AreEqual(.5f,(float)progress.Invoke(null,new object[]{1000000,1000000,.55f,true}),.00001f);
        Assert.AreEqual(1f,(float)progress.Invoke(null,new object[]{1000000,1000000,1.10f,true}));
        var start=type.GetMethod("PerfectScoreSweepStart");
        Assert.AreEqual(2.205f,(float)start.Invoke(null,new object[]{1.65f,.44f,.26f,true}),.00001f);
        Assert.AreEqual(2.365f,(float)start.Invoke(null,new object[]{1.65f,.44f,.60f,true}),.00001f);
        Assert.AreEqual(new Color32(190,164,239,255),(Color32)(Color)tint.Invoke(null,new object[]{1f,0f,1f}));
        Assert.AreEqual(new Color32(211,250,232,255),(Color32)(Color)tint.Invoke(null,new object[]{1f,0f,0f}));
        Assert.AreEqual(1f,(float)progress.Invoke(null,new object[]{1000000,1000000,0f,false}));
        Color ink=(Color)tint.Invoke(null,new object[]{-1f,0f,.5f});
        Color final=(Color)tint.Invoke(null,new object[]{1f,0f,.5f});
        Assert.AreNotEqual(ink,final);
        Assert.AreEqual(final,(Color)tint.Invoke(null,new object[]{.5f,0f,.5f}));
        Assert.AreEqual(ink,(Color)tint.Invoke(null,new object[]{.5f,1f,.5f}));
        Assert.AreEqual(final,(Color)tint.Invoke(null,new object[]{1f,1f,.5f}));
        for(int i=0;i<=100;i++)
        {
            Color32 value=(Color32)(Color)tint.Invoke(null,new object[]{1f,.5f,i/100f});
            Assert.IsTrue(value.Equals(new Color32(190,164,239,255))||value.Equals(new Color32(211,250,232,255)));
        }
        var layers=Type.GetType("RuruPerfectScoreLayers, Assembly-CSharp",true);
        var seam=layers.GetMethod("SeamHeight");
        Assert.AreEqual(.28f,(float)seam.Invoke(null,new object[]{0f}),.00001f);
        Assert.AreEqual(.56f,(float)seam.Invoke(null,new object[]{1f}),.00001f);
        var strip=layers.GetMethod("MintStrip");
        var a=(Vector4)strip.Invoke(null,new object[]{Rect.MinMaxRect(10,20,40,120),8f,42f,false});
        var b=(Vector4)strip.Invoke(null,new object[]{Rect.MinMaxRect(90,20,120,120),88f,122f,false});
        Assert.AreEqual(48f,a.z,.001f);Assert.AreEqual(76f,a.w,.001f);
        Assert.AreEqual(a.z,b.z,.001f);Assert.AreEqual(a.w,b.w,.001f);
        Assert.AreEqual(42f,(a.z+a.w)*.5f-20f,.001f);
        var front=layers.GetMethod("SweepFront");
        Assert.Less((float)front.Invoke(null,new object[]{0f}),0f);
        Assert.AreEqual(.5f,(float)front.Invoke(null,new object[]{.5f}),.00001f);
        Assert.Greater((float)front.Invoke(null,new object[]{1f}),1f);
    }

    [Test]
    public void PerfectScoreMintStencilHasRendererThroughoutRealMaskLifecycle()
    {
        // Execute the same factory as the result animation, with an active
        // Canvas and a RectMask2D parent, rather than only testing color math.
        var host=new GameObject("PerfectScoreMaskLifecycleQA",typeof(RectTransform),typeof(Canvas));
        try
        {
            var layers=Type.GetType("RuruPerfectScoreLayers, Assembly-CSharp",true);
            var graphic=Type.GetType("RuruPerfectScoreMintMask, Assembly-CSharp",true);
            var component=host.AddComponent(layers);
            var factory=layers.GetMethod("MaskRect",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.IsNotNull(factory);
            var parent=(RectTransform)factory.Invoke(component,new object[]{"Paint",host.transform,false});
            parent.sizeDelta=new Vector2(800,160);
            var seam=(RectTransform)factory.Invoke(component,new object[]{"MintRankSeam",parent,true});
            seam.sizeDelta=parent.sizeDelta;
            Assert.IsNotNull(seam.GetComponent(graphic));
            Assert.IsNotNull(seam.GetComponent("Mask"));
            Assert.IsNotNull(seam.GetComponent<CanvasRenderer>());
            Canvas.ForceUpdateCanvases();
            for(int i=0;i<3;i++)
            {
                parent.gameObject.SetActive(false);
                parent.gameObject.SetActive(true);
                Canvas.ForceUpdateCanvases();
                Assert.IsNotNull(seam.GetComponent<CanvasRenderer>());
            }
            parent.gameObject.SetActive(false);
            // Also verify the component contract for other construction paths.
            var standalone=new GameObject("StandaloneMint",typeof(RectTransform));
            standalone.transform.SetParent(host.transform,false);
            standalone.SetActive(false);
            standalone.AddComponent(graphic);
            Assert.IsNotNull(standalone.GetComponent<CanvasRenderer>());
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void FailedNoticeHandsOffToOnePersistentResultCaption()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
        var heading=type.GetMethod("FailedHeadingAlpha");
        var outcome=type.GetMethod("OutcomeCaptionAlpha");
        for(int i=0;i<=100;i++)
        {
            float q=i/100f;
            float a=(float)heading.Invoke(null,new object[]{true,true,1f,q});
            float b=(float)outcome.Invoke(null,new object[]{true,true,q});
            Assert.IsTrue(a==0f||b==0f,"Two simultaneous FAILED captions at "+q);
        }
        Assert.AreEqual(1f,(float)heading.Invoke(null,new object[]{true,true,1f,0f}));
        Assert.AreEqual(0f,(float)heading.Invoke(null,new object[]{true,true,1f,1f}));
        Assert.AreEqual(1f,(float)outcome.Invoke(null,new object[]{true,true,1f}));
        Assert.AreEqual(0f,(float)heading.Invoke(null,new object[]{true,false,1f,0f}));
    }

    [Test]
    public void PatternBrowserSeparatesLibrarySongAndCustomAndSearchesFullEncoding()
    {
        var browser=Type.GetType("RuruDeveloperQAWindow, Assembly-CSharp-Editor");
        Assert.IsNotNull(browser);
        var match=browser.GetMethod("PatternBrowserMatches");
        Assert.IsNotNull(match);
        bool Matches(int source,int song,int category,bool boss,int requestedSource,int requestedSong,
            int requestedCategory,string query)
        {
            return (bool)match.Invoke(null,new object[]{source,song,category,boss,
                "좌→우 회전 레이저","laser|sweep=104|width=0.045","레이저 · 8박",
                requestedSource,requestedSong,requestedCategory,query});
        }
        Assert.IsTrue(Matches(0,-1,2,true,0,0,1,"회전 SWEEP=104"));
        Assert.IsFalse(Matches(0,-1,2,true,1,0,0,""));
        Assert.IsTrue(Matches(1,2,2,false,1,2,2,"8박"));
        Assert.IsFalse(Matches(1,2,2,false,1,1,0,""));
        Assert.IsFalse(Matches(1,2,2,false,1,2,3,""));
        Assert.IsFalse(Matches(2,-1,2,false,0,0,0,""));
        Assert.IsTrue(Matches(2,-1,2,false,2,0,0,""));
        Assert.IsFalse(Matches(0,-1,2,true,0,0,0,"없는 패턴"));
    }

    [Test]
    public void PatternPreviewPreservesSourceAndSchedulesOneEventPerPattern()
    {
        var runner=Type.GetType("RuruEditorQARunner, Assembly-CSharp");
        var dataType=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartData, Assembly-CSharp");
        Assert.IsNotNull(runner);
        Assert.IsNotNull(dataType);
        var source=Activator.CreateInstance(dataType);
        dataType.GetField("songId").SetValue(source,"ORIGINAL");
        var sourceAttacks=(System.Collections.IList)dataType.GetField("attacks").GetValue(source);
        var method=runner.GetMethod("BuildPatternPreviewData");
        Assert.IsNotNull(method);
        var ids=new[]{"laser|x=0.35|warning=1.5","laser|x=0.65|warning=1.5","laser|x=0.35|warning=1.5"};
        var data=method.Invoke(null,new object[]{source,ids,120f,0f});
        Assert.AreNotSame(source,data);
        Assert.AreEqual(0,sourceAttacks.Count);
        Assert.AreEqual(0,((System.Collections.IList)dataType.GetField("notes").GetValue(data)).Count);
        var attacks=(System.Collections.IList)dataType.GetField("attacks").GetValue(data);
        Assert.AreEqual(3,attacks.Count);
        var aType=attacks[0].GetType();
        float first=(float)aType.GetField("beat").GetValue(attacks[0]);
        Assert.Greater(first,1.5f);
        for(int i=0;i<3;i++)
        {
            Assert.AreEqual(ids[i],aType.GetField("patternId").GetValue(attacks[i]));
            Assert.AreEqual(first,(float)aType.GetField("beat").GetValue(attacks[i]),.0001f);
        }
        var spaced=method.Invoke(null,new object[]{source,ids,120f,1.5f});
        var list=(System.Collections.IList)dataType.GetField("attacks").GetValue(spaced);
        Assert.AreEqual(3f,(float)aType.GetField("beat").GetValue(list[1])-
            (float)aType.GetField("beat").GetValue(list[0]),.0001f);
        Assert.AreEqual("ORIGINAL",dataType.GetField("songId").GetValue(source));
    }

    [TestCase(1000000, "SS")]
    [TestCase(999999, "SS")]
    [TestCase(950000, "SS")]
    [TestCase(949999, "S")]
    [TestCase(900000, "S")]
    [TestCase(899999, "A")]
    [TestCase(800000, "A")]
    [TestCase(799999, "B")]
    [TestCase(700000, "B")]
    [TestCase(699999, "C")]
    [TestCase(600000, "C")]
    [TestCase(599999, "FAILED")]
    [TestCase(0, "FAILED")]
    [TestCase(-5, "FAILED")]
    [TestCase(1500000, "SS")]
    public void ScoreRanksFollowGameThresholds(int score, string expected)
    {
        Assert.AreEqual(expected, CallResultMethod("RankForScore", score));
    }

    [TestCase(0f, "00:00")]
    [TestCase(-2f, "00:00")]
    [TestCase(59.99f, "00:59")]
    [TestCase(125.9f, "02:05")]
    [TestCase(600f, "10:00")]
    public void PlayDurationIsDisplayedAsMinutesAndSeconds(
        float seconds, string expected)
    {
        Assert.AreEqual(expected, CallResultMethod("FormatTime", seconds));
    }
    [TestCase(0,"0")]
    [TestCase(772927,"772,927")]
    [TestCase(1000000,"1,000,000")]
    public void ResultScoreUsesReadableThousandsSeparators(int score,string expected)
    {
        Assert.AreEqual(expected,CallResultMethod("FormatScoreDisplay",score));
    }

    [TestCase("SS")]
    [TestCase("S")]
    [TestCase("A")]
    [TestCase("B")]
    [TestCase("C")]
    [TestCase("F")]
    public void ResultPortraitReferencesExactUserSuppliedRankSprite(string rank)
    {
        var type=Type.GetType("RuruOriginalUITheme, Assembly-CSharp");
        Assert.IsNotNull(type);
        var theme=Resources.Load("RuruOriginalUITheme",type);
        Assert.IsNotNull(theme);
        var expected=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image2/피노_"+rank+".png");
        Assert.IsNotNull(expected,"Original rank sprite must be imported");
        var actual=(Sprite)type.GetMethod("GetPinoResultPortrait").Invoke(theme,new object[]{rank});
        Assert.AreSame(expected,actual,"No dialogue or background substitute is permitted.");
        Assert.AreEqual("Assets/Image2/피노_"+rank+".png",AssetDatabase.GetAssetPath(actual));
    }

    [TestCase(1000000, "AP")]
    [TestCase(999999, "SS")]
    [TestCase(950000, "SS")]
    [TestCase(949999, "S")]
    [TestCase(900000, "S")]
    [TestCase(899999, "A")]
    [TestCase(800000, "A")]
    [TestCase(799999, "B")]
    [TestCase(700000, "B")]
    [TestCase(699999, "C")]
    [TestCase(600000, "C")]
    [TestCase(599999, null)]
    [TestCase(0, null)]
    public void SongSelectRankUsesOriginalBadgeAndSharedScoreThresholds(int score,string assetName)
    {
        var type=Type.GetType("RuruOriginalUITheme, Assembly-CSharp");
        Assert.IsNotNull(type);
        var theme=Resources.Load("RuruOriginalUITheme",type);
        Assert.IsNotNull(theme);
        var actual=(Sprite)type.GetMethod("GetSongSelectRank").Invoke(theme,new object[]{score});
        if(assetName==null){Assert.IsNull(actual);return;}
        string path="Assets/Image2/Rank_"+assetName+".png";
        var expected=AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Assert.IsNotNull(expected);
        Assert.AreSame(expected,actual);
        Assert.AreEqual(path,AssetDatabase.GetAssetPath(actual));
    }

    [TestCase(0,0,false,0)]
    [TestCase(1,0,true,1000000)]
    [TestCase(1,1,true,950000)]
    [TestCase(1,2,true,850000)]
    [TestCase(1,3,true,750000)]
    [TestCase(1,4,true,650000)]
    [TestCase(1,5,true,0)]
    [TestCase(1,6,true,1000000)]
    [TestCase(2,0,true,0)]
    [TestCase(3,4,true,1000000)]
    [TestCase(4,4,true,925000)]
    [TestCase(8,4,true,975000)]
    [TestCase(5,4,true,850000)]
    [TestCase(6,4,true,750000)]
    [TestCase(7,4,true,650000)]
    public void SongSelectQaSampleScoreIsDisplayOnly(int mode,int ordinal,bool expectedOverride,int expectedScore)
    {
        var type=Type.GetType("RuruEditorQARunner, Assembly-CSharp");
        Assert.IsNotNull(type);
        var method=type.GetMethod("TrySampleSongRankScore");
        Assert.IsNotNull(method);
        object[] args={mode,ordinal,0};
        Assert.AreEqual(expectedOverride,method.Invoke(null,args));
        Assert.AreEqual(expectedScore,args[2]);
    }

    [Test]
    public void EveryResultReactionCanResolveKoreanGlyphs()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        var console=Type.GetType("RuruConsoleUI, Assembly-CSharp");
        var font=console.GetMethod("Font").Invoke(null,new object[]{false});
        Assert.IsNotNull(font);
        var unique=new System.Collections.Generic.HashSet<string>();
        foreach(string rank in new[]{"SS","S","A","B","C","F"})
        {
            var lines=(string[])type.GetMethod("ReactionLines").Invoke(null,new object[]{rank});
            Assert.AreEqual(10,lines.Length);
            foreach(string line in lines)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(line));
                Assert.LessOrEqual(line.Length,32,"Keep result reactions short: "+line);
                Assert.IsFalse(line.StartsWith("피노 ·")||line.StartsWith("피노  ·"));
                Assert.IsTrue(unique.Add(line),"Duplicate result reaction: "+line);
                Assert.IsTrue((bool)console.GetMethod("EnsureGlyphs").Invoke(null,new[]{font,line}),rank+": "+line);
            }
        }
        Assert.AreEqual(60,unique.Count);
    }

    [Test]
    public void ConsoleArtUsesSeparateNineSliceSprites()
    {
        Type type=Type.GetType("RuruConsoleUI, Assembly-CSharp");
        Assert.IsNotNull(type);
        Sprite previous=null;
        foreach(string name in new[]{"Shell","Inset","MainKey","AltKey"})
        {
            Sprite sprite=(Sprite)type.GetProperty(name).GetValue(null);
            Assert.IsNotNull(sprite,name);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/RuruArt/UI/"+sprite.name+".png"),sprite,name+" must use imported artwork");
            Assert.Greater(sprite.border.x, 0, name);
            Assert.Greater(sprite.border.y, 0, name);
            Assert.Greater(sprite.border.z, 0, name);
            Assert.Greater(sprite.border.w, 0, name);
            Assert.Less(sprite.border.x + sprite.border.z, sprite.rect.width, name);
            Assert.Less(sprite.border.y + sprite.border.w, sprite.rect.height, name);
            Assert.AreNotSame(previous,sprite);
            previous=sprite;
        }
    }

    [TestCase(772927,0f,0)]
    [TestCase(772927,1.35f,772927)]
    [TestCase(1000000,1.35f,999999)]
    [TestCase(1000000,1.52f,999999)]
    [TestCase(1000000,1.54f,1000000)]
    [TestCase(999999,1.35f,999999)]
    [TestCase(0,.1f,0)]
    public void DisplayScoreCountsToCapturedFinalValue(int score,float elapsed,int expected)
    {
        Type type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        var m=type.GetMethod("ScoreAtRevealTime");
        Assert.AreEqual(expected,(int)m.Invoke(null,new object[]{score,elapsed}));
        int last=0;
        for(int i=0;i<=180;i++)
        {
            int value=(int)m.Invoke(null,new object[]{score,i*.01f});
            Assert.GreaterOrEqual(value,last);
            Assert.LessOrEqual(value,score);
            last=value;
        }
    }

    [Test]
    public void PerfectMillionHoldsThenLandsBeforeRankAndSkipsCleanly()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
        var scale=type.GetMethod("PerfectScoreLandingScale");
        float Scale(int score,float elapsed,bool effects)
            =>(float)scale.Invoke(null,new object[]{score,elapsed,effects});
        Assert.AreEqual(1f,Scale(1000000,1f,true));
        Assert.Less(Scale(1000000,1.50f,true),1f);
        Assert.Greater(Scale(1000000,1.54f,true),1.04f);
        Assert.AreEqual(1f,Scale(1000000,1.76f,true));
        Assert.AreEqual(1f,Scale(999999,1.54f,true));
        Assert.AreEqual(1f,Scale(1000000,1.54f,false));
        var host=new GameObject("PerfectLandingSequenceQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("finalScore",flags).SetValue(flow,1000000);
            type.GetField("finalRank",flags).SetValue(flow,"SS");
            type.GetField("fullMotion",flags).SetValue(flow,true);
            var apply=type.GetMethod("ApplyReveal",flags);
            var score=(Component)type.GetField("scoreLabel",flags).GetValue(flow);
            var rank=(CanvasGroup)type.GetField("rankReveal",flags).GetValue(flow);
            var text=score.GetType().GetProperty("text");
            float start=(float)type.GetMethod("RankStart",flags).Invoke(flow,null);
            Assert.AreEqual(2.05f,start,.0001f);
            apply.Invoke(flow,new object[]{1.70f});
            Assert.AreEqual("999,999",text.GetValue(score));
            Assert.AreEqual(0f,rank.alpha);
            apply.Invoke(flow,new object[]{1.74f});
            Assert.AreEqual("1,000,000",text.GetValue(score));
            Assert.Greater(score.transform.localScale.x,1.04f);
            Assert.AreEqual(0f,rank.alpha);
            apply.Invoke(flow,new object[]{start});
            Assert.AreEqual(Vector3.one,score.transform.localScale);
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            Assert.AreEqual("1,000,000",text.GetValue(score));
            Assert.AreEqual(Vector3.one,score.transform.localScale);
            Assert.AreEqual(1f,rank.alpha);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [TestCase("SS",.44f)]
    [TestCase("S",.36f)]
    [TestCase("A",.30f)]
    [TestCase("B",.26f)]
    [TestCase("C",.34f)]
    [TestCase("F",.38f)]
    public void RankRevealUsesDistinctMotion(string rank,float duration)
    {
        Type type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.AreEqual(duration,(float)type.GetMethod("RankRevealDuration").Invoke(null,new object[]{rank}),.001f);
        var scale=type.GetMethod("RankRevealScale");
        Assert.AreEqual(1f,(float)scale.Invoke(null,new object[]{rank,1f}),.001f);
        float initial=(float)scale.Invoke(null,new object[]{rank,0f});
        if(rank=="SS"||rank=="S"||rank=="A")Assert.Greater(initial,1f);
        else Assert.Less(initial,1f);
    }

    [TestCase("SS",1f)]
    [TestCase("S",.72f)]
    [TestCase("A",.40f)]
    [TestCase("B",0f)]
    [TestCase("C",0f)]
    [TestCase("F",0f)]
    public void RankLandingContactAndReboundRemainLocalAndSettle(string rank,float weight)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
        var scale=type.GetMethod("RankRevealScale");
        var offset=type.GetMethod("RankLandingOffset");
        var pulse=type.GetMethod("RankLandingPulse");
        float S(float p)=>(float)scale.Invoke(null,new object[]{rank,p});
        Vector2 O(float p)=>(Vector2)offset.Invoke(null,new object[]{rank,p});
        float P(float p)=>(float)pulse.Invoke(null,new object[]{rank,p});
        Assert.AreEqual(0f,P(.419f));
        Assert.AreEqual(weight,P(.42f),.00001f);
        Assert.AreEqual(0f,P(1f));
        Assert.AreEqual(1f,S(1f),.00001f);
        Assert.AreEqual(Vector2.zero,O(1f));
        Assert.AreEqual(Vector2.zero,O(.42f));
        if(weight>0f)
        {
            Assert.Greater(O(.20f).y,0f);
            Assert.Less(S(.42f),1f);
            Assert.Greater(S(.42f+.58f*.38f),1f);
            Assert.Less(O(.60f).y,0f);
            Assert.Less(P(.75f),weight);
        }
        else
        {
            Assert.AreEqual(Vector2.zero,O(.20f));
            Assert.AreEqual(Vector2.zero,O(.60f));
            Assert.AreEqual(0f,P(.75f));
        }
    }

    [TestCase(false,100,100,0,0,0,0,0,100,"ALL PERFECT!")]
    [TestCase(false,100,100,0,0,0,0,1,100,"PERFECT COMBO!")]
    [TestCase(false,100,80,10,10,0,0,2,100,"FULL COMBO!")]
    [TestCase(false,100,99,0,0,1,0,0,99,"CLEAR")]
    [TestCase(false,100,100,0,0,0,1,0,99,"CLEAR")]
    [TestCase(false,100,99,0,0,0,0,0,99,"CLEAR")]
    [TestCase(false,0,0,0,0,0,0,0,0,"CLEAR")]
    [TestCase(true,100,100,0,0,0,0,0,100,"FAILED")]
    public void AchievementUsesCompleteActualJudgements(bool failed,int total,int perfect,int great,
        int good,int miss,int empty,int hit,int combo,string expected)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.AreEqual(expected,type.GetMethod("AchievementForResult").Invoke(null,
            new object[]{failed,total,perfect,great,good,miss,empty,hit,combo}));
    }

    [TestCase("ALL PERFECT!",.55f)]
    [TestCase("PERFECT COMBO!",.44f)]
    [TestCase("FULL COMBO!",.34f)]
    [TestCase("FAILED",.40f)]
    [TestCase("CLEAR",.25f)]
    public void AchievementMotionSettlesWithoutOffset(string outcome,float duration)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.AreEqual(duration,(float)type.GetMethod("AchievementDuration").Invoke(null,new object[]{outcome}),.001f);
        var end=(Vector2)type.GetMethod("AchievementOffset").Invoke(null,new object[]{outcome,1f});
        Assert.Less(end.magnitude,.001f);
    }

    [TestCase("ALL PERFECT!",2)]
    [TestCase("PERFECT COMBO!",2)]
    [TestCase("FULL COMBO!",1)]
    [TestCase("CLEAR",1)]
    [TestCase("FAILED",1)]
    public void ResultBeatUsesBoundedTimedPulses(string outcome,int count)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        var pulse=type.GetMethod("ResultBeatPulse");
        var offset=type.GetMethod("ResultBeatOffset");
        float duration=(float)type.GetMethod("AchievementDuration").Invoke(null,new object[]{outcome});
        Assert.AreEqual(count,(int)type.GetMethod("ResultBeatCount").Invoke(null,new object[]{outcome}));
        Assert.AreEqual(0f,(float)pulse.Invoke(null,new object[]{outcome,-.1f}));
        Assert.AreEqual(0f,(float)pulse.Invoke(null,new object[]{outcome,duration}));
        for(int i=0;i<count;i++)
        {
            float start=(float)offset.Invoke(null,new object[]{outcome,i});
            Assert.Less(start+.045f,duration);
            Assert.Greater((float)pulse.Invoke(null,new object[]{outcome,start+.045f}),0f);
        }
        for(int i=0;i<=100;i++)
        {
            float value=(float)pulse.Invoke(null,new object[]{outcome,duration*i/100f});
            Assert.That(value,Is.InRange(0f,1f));
        }
    }

    [Test]
    public void AchievementImpactExpandsWithoutLeavingItsOwnRow()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        var extent=type.GetMethod("ResultImpactExtent");
        float previous=0f;
        for(int i=0;i<=100;i++)
        {
            float value=(float)extent.Invoke(null,new object[]{i/100f});
            Assert.That(value,Is.InRange(.12f,.44f));
            Assert.GreaterOrEqual(value,previous);
            previous=value;
        }
    }

    [Test]
    public void ResultBeatDoesNotCreateSyntheticAudio()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.IsNotNull(type);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        Assert.IsNull(type.GetMethod("PlayBeatCue",flags));
        Assert.IsNull(type.GetField("resultBeatSource",flags));
        Assert.IsNull(type.GetField("resultBeatClip",flags));
        string source=System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath,
            "Scripts/MousePlay/MouseModeResultFlow.cs"));
        StringAssert.DoesNotContain("AudioClip.Create(",source);
        StringAssert.DoesNotContain("ResultBeatAudio",source);
    }

    [Test]
    public void AllPerfectUsesPearlRatherThanGoldAndClearStaysFlat()
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        var gradient=type.GetMethod("ResultGradientColor");
        Color top=(Color)gradient.Invoke(null,new object[]{"ALL PERFECT!",true});
        Color bottom=(Color)gradient.Invoke(null,new object[]{"ALL PERFECT!",false});
        Assert.Greater(top.b,top.g);
        Assert.Greater(bottom.g,bottom.r);
        Assert.AreNotEqual(bottom,(Color)type.GetMethod("RankColor").Invoke(null,new object[]{"SS"}));
        Assert.AreEqual(gradient.Invoke(null,new object[]{"CLEAR",true}),gradient.Invoke(null,new object[]{"CLEAR",false}));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ResultActionsUnlockAfterRevealAndReleaseWithoutSlidingDeadline(bool holdSkip)
    {
        var host=new GameObject("ResultInputGateTest",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            Assert.IsNotNull(type);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            var buttons=(Array)type.GetField("resultKeyboardButtons",flags).GetValue(flow);
            var gate=type.GetMethod("TryUnlockResultActions",flags);
            var deadline=type.GetField("unlockAfterFrame",flags);
            Assert.IsNotNull(gate);
            Assert.AreEqual(false,gate.Invoke(flow,new object[]{99,false}),"No actions before reveal");
            type.GetField("finalScore",flags).SetValue(flow,772927);
            type.GetField("finalRank",flags).SetValue(flow,"B");
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            deadline.SetValue(flow,101);
            Assert.AreEqual(false,gate.Invoke(flow,new object[]{101,false}));
            Assert.AreEqual(101,deadline.GetValue(flow),"An idle wait must not extend the deadline");
            int last=101;
            if(holdSkip)
            {
                for(int frame=102;frame<=112;frame++)
                {
                    Assert.AreEqual(false,gate.Invoke(flow,new object[]{frame,true}));
                    foreach(var button in buttons)
                        Assert.IsFalse((bool)button.GetType().GetProperty("interactable").GetValue(button));
                }
                last=113;
                Assert.AreEqual(false,gate.Invoke(flow,new object[]{last,false}),"Consume release frame");
                Assert.AreEqual(last,deadline.GetValue(flow));
            }
            Assert.AreEqual(true,gate.Invoke(flow,new object[]{last+1,false}));
            foreach(var button in buttons)
                Assert.IsTrue((bool)button.GetType().GetProperty("interactable").GetValue(button),
                    "Retry and song select must both become available");
            Assert.IsTrue((bool)type.GetField("actionsReady",flags).GetValue(flow));
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    [TestCase("SS",0f)]
    [TestCase("S",-.055f)]
    [TestCase("A",-.055f)]
    [TestCase("B",0f)]
    [TestCase("C",0f)]
    [TestCase("F",0f)]
    public void ResultPortraitOnlyLowersCroppedOriginals(string rank,float expected)
    {
        var host=new GameObject("PortraitPlacementTest",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
            var flow=host.AddComponent(type);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            var portrait=(RectTransform)host.transform.Find("ResultPanel_Runtime/ResultConsoleStage/PinoMonitor/PortraitWell");
            Assert.IsNotNull(portrait);
            var originalMin=portrait.anchorMin;
            var originalMax=portrait.anchorMax;
            var originalRest=portrait.anchoredPosition;
            var originalSize=portrait.sizeDelta;
            var place=type.GetMethod("ApplyResultPortraitPlacement",flags);
            // Repeated result/refresh calls must not accumulate displacement.
            place.Invoke(flow,new object[]{rank});
            place.Invoke(flow,new object[]{rank});
            Assert.That(portrait.anchorMin.y,Is.EqualTo(originalMin.y+expected).Within(.0001f));
            Assert.That(portrait.anchorMax.y,Is.EqualTo(originalMax.y+expected).Within(.0001f));
            Assert.AreEqual(originalMin.x,portrait.anchorMin.x);
            Assert.AreEqual(originalMax.x,portrait.anchorMax.x);
            Assert.AreEqual(originalSize,portrait.sizeDelta);
            Assert.AreEqual(originalRest,portrait.anchoredPosition);
            if(expected<0)
            {
                var strip=(RectTransform)portrait.parent.Find("ReactionStrip");
                // The foreground band covers the lower edge even with
                // the square art's fit margin and 3px idle bob.
                float parentHeight=.81f*1080f;
                float fitMargin=(parentHeight*(portrait.anchorMax.y-portrait.anchorMin.y)
                    -.39f*1920f*(portrait.anchorMax.x-portrait.anchorMin.x))*.5f;
                float artEdge=portrait.anchorMin.y*parentHeight+Mathf.Max(0f,fitMargin);
                // S/A original bottom transparent margin is under 4%.
                float edgeWithMargin=artEdge+(.39f*1920f*1.04f)*.04f+3f;
                Assert.Less(edgeWithMargin,strip.anchorMax.y*parentHeight);
            }
            place.Invoke(flow,new object[]{"SS"});
            Assert.AreEqual(originalMin,portrait.anchorMin);
            Assert.AreEqual(originalMax,portrait.anchorMax);
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    [TestCase(0,true,.20f)]
    [TestCase(450000,true,1.55f)]
    [TestCase(973280,true,1.55f)]
    [TestCase(1000000,true,1.73f)]
    [TestCase(0,false,.12f)]
    [TestCase(450000,false,.12f)]
    [TestCase(1000000,false,.12f)]
    public void ResultMusicWaitsForFinalScoreFill(int score,bool motion,float expected)
    {
        var host=new GameObject("ResultMusicTimingQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("fullMotion",flags).SetValue(flow,motion);
            type.GetField("finalScore",flags).SetValue(flow,score);
            type.GetField("finalRank",flags).SetValue(flow,type.GetMethod("RankForScore").Invoke(null,new object[]{score}));
            float cue=(float)type.GetMethod("ResultMusicStartTime").Invoke(null,new object[]{score,motion});
            Assert.AreEqual(expected,cue,.00001f);
            float rankStart=(float)type.GetMethod("RankStart",flags).Invoke(flow,null);
            Assert.LessOrEqual(cue,rankStart);
            var apply=type.GetMethod("ApplyReveal",flags);
            var fill=(RectTransform)type.GetField("scoreFill",flags).GetValue(flow);
            apply.Invoke(flow,new object[]{cue+.001f});
            Assert.AreEqual(score/1000000f,fill.anchorMax.x,.000001f);
            apply.Invoke(flow,new object[]{0f});
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            Assert.AreEqual(score/1000000f,fill.anchorMax.x,.000001f);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void ResultMusicSeparatesOutcomeAndUsesMusicVolume()
    {
        var libraryType=Type.GetType("RuruResultMusicLibrary, Assembly-CSharp",true);
        var musicType=Type.GetType("RuruResultMusic, Assembly-CSharp",true);
        var library=ScriptableObject.CreateInstance(libraryType);
        var success=AudioClip.Create("곡_성공",100,1,44100,false);
        var failure=AudioClip.Create("곡_실패",100,1,44100,false);
        var host=new GameObject("ResultMusicQA");
        host.SetActive(false);
        try
        {
            libraryType.GetField("success").SetValue(library,success);
            libraryType.GetField("failure").SetValue(library,failure);
            var select=libraryType.GetMethod("Select");
            Assert.AreSame(success,select.Invoke(library,new object[]{false}));
            Assert.AreSame(failure,select.Invoke(library,new object[]{true}));
            var mix=musicType.GetMethod("MixGain");
            Assert.AreEqual(1f,(float)mix.Invoke(null,new object[]{1f,1f}),.00001f);
            Assert.AreEqual(.25f,(float)mix.Invoke(null,new object[]{.5f,.5f}),.00001f);
            Assert.AreEqual(0f,(float)mix.Invoke(null,new object[]{1f,0f}));
            Assert.AreEqual(0f,(float)mix.Invoke(null,new object[]{0f,1f}));
            Assert.AreEqual(1f,(float)mix.Invoke(null,new object[]{2f,2f}),.00001f);
            var music=host.AddComponent(musicType);
            var voice=host.GetComponent<AudioSource>();
            Assert.IsNotNull(voice);
            musicType.GetMethod("Prepare").Invoke(music,new object[]{false});
            Assert.IsFalse(voice.playOnAwake);
            Assert.IsTrue(voice.loop);
            Assert.AreEqual(0f,voice.spatialBlend);
            voice.clip=success;
            musicType.GetMethod("StopMusic").Invoke(music,null);
            Assert.IsNull(voice.clip);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(library);
            UnityEngine.Object.DestroyImmediate(success);
            UnityEngine.Object.DestroyImmediate(failure);
        }
    }

    [TestCase(768261,"B",true)]
    [TestCase(1000000,"SS",true)]
    [TestCase(768261,"B",false)]
    [TestCase(1000000,"SS",false)]
    public void NewRecordIsLastAndSkipRestoresFinalState(int score,string rank,bool motion)
    {
        var host=new GameObject("NewRecordSequenceQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp",true);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("finalScore",flags).SetValue(flow,score);
            type.GetField("finalRank",flags).SetValue(flow,rank);
            type.GetField("fullMotion",flags).SetValue(flow,motion);
            var record=(Component)type.GetField("newRecordLabel",flags).GetValue(flow);
            var text=record.GetType().GetProperty("text");
            var color=record.GetType().GetProperty("color");
            var apply=type.GetMethod("ApplyNewRecord",flags);
            float TimeOf(string method)=>(float)type.GetMethod(method,flags).Invoke(flow,null);
            float Alpha()=>((Color)color.GetValue(record)).a;
            float main=TimeOf("MainRevealDuration");
            Assert.AreEqual(main,TimeOf("RevealDuration"),.00001f);
            text.SetValue(record,"NEW RECORD!");
            float start=TimeOf("NewRecordStart"),end=TimeOf("RevealDuration");
            Assert.GreaterOrEqual(start,main);
            Assert.Greater(end,start);
            apply.Invoke(flow,new object[]{main});
            Assert.AreEqual(0f,Alpha(),.00001f);
            apply.Invoke(flow,new object[]{start});
            Assert.AreEqual(0f,Alpha(),.00001f);
            apply.Invoke(flow,new object[]{(start+end)*.5f});
            Assert.That(Alpha(),Is.InRange(.49f,.51f));
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            Assert.AreEqual(1f,Alpha(),.00001f);
            Assert.AreEqual(Vector3.one,record.transform.localScale);
            text.SetValue(record,string.Empty);
            apply.Invoke(flow,new object[]{end+1f});
            Assert.AreEqual(0f,Alpha(),.00001f);
            Assert.AreEqual(main,TimeOf("RevealDuration"),.00001f);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void ResultConsoleSeparatesLiveStatisticsAndActions()
    {
        var host=new GameObject("ResultTest",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            Type type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(flow,null);
            var panel=host.transform.Find("ResultPanel_Runtime");
            Assert.IsNotNull(panel);
            Assert.IsFalse(panel.gameObject.activeSelf);
            var stage=panel.Find("ResultConsoleStage");
            var visual=(RectTransform)stage.Find("PinoMonitor");
            var portrait=(RectTransform)visual.Find("PortraitWell");
            var strip=(RectTransform)visual.Find("ReactionStrip");
            var reaction=(RectTransform)visual.Find("PinoReaction");
            Assert.IsNotNull(portrait);
            Assert.Less(portrait.GetSiblingIndex(),strip.GetSiblingIndex(),"Dialogue must cover the portrait's lower edge");
            Assert.Less(strip.GetSiblingIndex(),reaction.GetSiblingIndex());
            var image=strip.GetComponent("Image");
            Assert.IsNotNull(image);
            const string art="Assets/Resources/RuruArt/UI/Result/";
            void AssertArt(Transform node,string name)
            {
                Assert.IsNotNull(node,name);
                var component=node.GetComponent("Image");
                Assert.IsNotNull(component,name);
                var sprite=component.GetType().GetProperty("sprite").GetValue(component) as Sprite;
                Assert.IsNotNull(sprite,name);
                Assert.AreEqual(art+name+".png",AssetDatabase.GetAssetPath(sprite));
            }
            AssertArt(stage.Find("InformationSurface"),"01_InformationSurface");
            AssertArt(stage.Find("HeaderArtwork"),"02_Header");
            AssertArt(stage.Find("FooterArtwork"),"03_Footer");
            AssertArt(strip,"04_Reaction");
            AssertArt(stage.Find("ResultRetry"),"05_Retry");
            AssertArt(stage.Find("ResultSongSelect"),"06_SongSelect");
            AssertArt(stage.Find("ResultStatisticsCard/Outcome/OutcomePlate"),"07_Outcome");
            AssertArt(stage.Find("ResultStatisticsCard/Judgment_PERFECT/JudgmentAccent"),"08_JudgmentAccent");
            AssertArt(stage.Find("ResultStatisticsCard/ScoreDisplay/ScoreTrack"),"09_ScoreTrack");
            var reactionText=reaction.GetComponent("TextMeshProUGUI");
            Assert.IsNotNull(reactionText);
            Assert.AreEqual("Center",reactionText.GetType().GetProperty("alignment").GetValue(reactionText).ToString());
            Assert.GreaterOrEqual(reaction.anchorMin.y,strip.anchorMin.y);
            Assert.LessOrEqual(reaction.anchorMax.y,strip.anchorMax.y);
            Assert.Less(portrait.anchorMin.y,strip.anchorMax.y,"Portrait overlaps upper dialogue face");
            float visualWidth=(visual.anchorMax.x-visual.anchorMin.x)*1920f;
            float visualHeight=(visual.anchorMax.y-visual.anchorMin.y)*1080f;
            float fit=Mathf.Min(visualWidth*(portrait.anchorMax.x-portrait.anchorMin.x),
                visualHeight*(portrait.anchorMax.y-portrait.anchorMin.y));
            Assert.GreaterOrEqual(fit,700f);
            var scoreValue=stage.Find("ResultStatisticsCard/ScoreDisplay/ScoreValue").GetComponent("TextMeshProUGUI");
            Assert.That(((Color)scoreValue.GetType().GetProperty("color").GetValue(scoreValue)).grayscale,Is.LessThan(.2f));
            Assert.IsNotNull(stage.Find("SongArtwork"));
            Assert.IsNull(stage.Find("BeatResonance"),"The header must stay static");
            var wave=stage.Find("ResultStatisticsCard/Outcome/BeatResonance");
            Assert.IsNotNull(wave);
            Assert.AreEqual(6,wave.childCount);
            foreach(Transform segment in wave)
            {
                var graphic=segment.GetComponent("Image");
                Assert.IsFalse((bool)graphic.GetType().GetProperty("raycastTarget").GetValue(graphic));
            }
            Assert.AreEqual(0f,stage.Find("ResultStatisticsCard/ScoreDisplay/RankBadge").GetComponent<CanvasGroup>().alpha);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var buttons=(Array)type.GetField("resultKeyboardButtons",flags).GetValue(flow);
            foreach(var button in buttons)
                Assert.IsFalse((bool)button.GetType().GetProperty("interactable").GetValue(button));
            type.GetField("finalScore",flags).SetValue(flow,772927);
            type.GetField("finalRank",flags).SetValue(flow,"B");
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            var scoreText=type.GetField("scoreLabel",flags).GetValue(flow);
            Assert.AreEqual("772,927",scoreText.GetType().GetProperty("text").GetValue(scoreText));
            Assert.AreEqual(1f,stage.Find("ResultStatisticsCard/ScoreDisplay/RankBadge").GetComponent<CanvasGroup>().alpha);
            foreach(Transform segment in wave)
            {
                var graphic=segment.GetComponent("Image");
                Assert.IsFalse((bool)graphic.GetType().GetProperty("enabled").GetValue(graphic));
            }
            // Completing/skip must not enable actions on the same input frame.
            foreach(var button in buttons)
                Assert.IsFalse((bool)button.GetType().GetProperty("interactable").GetValue(button));
            var stats=stage.Find("ResultStatisticsCard");
            Assert.IsNull(stage.Find("Outcome"),"Do not detach the result status from the statistics group");
            var outcome=(RectTransform)stats.Find("Outcome");
            var title=(RectTransform)stats.Find("SongTitle");
            Assert.IsNotNull(outcome);
            Assert.IsNotNull(outcome.Find("Label"));
            Assert.IsNull(stats.Find("ScoreDisplay/NewRecord"));
            var record=(RectTransform)stats.Find("NewRecord");
            Assert.IsNotNull(record);
            Assert.Greater(record.anchorMin.y,outcome.anchorMax.y);
            Assert.AreEqual(outcome.anchorMin.x,record.anchorMin.x);
            Assert.AreEqual(outcome.anchorMax.x,record.anchorMax.x);
            Assert.AreEqual(1f,outcome.GetComponent<CanvasGroup>().alpha);
            Assert.IsNotNull(title);
            Assert.IsNull(stats.Find("ResultJacket"),"Result header must not contain the introduction jacket");
            Assert.That(title.anchorMin.x,Is.EqualTo(.135f).Within(.0001f));
            Assert.AreEqual(title.anchorMin.y,outcome.anchorMin.y,.0001f);
            Assert.AreEqual(title.anchorMax.y,outcome.anchorMax.y,.0001f);
            Assert.Less(title.anchorMax.x,outcome.anchorMin.x,"Song title and result status need separate space");
            var scoreStyle=stats.Find("ScoreDisplay/ScoreValue").GetComponent("TextMeshProUGUI");
            var rankStyle=stats.Find("ScoreDisplay/RankBadge/RankValue").GetComponent("TextMeshProUGUI");
            var scoreCaption=stats.Find("ScoreDisplay/ScoreCaption").GetComponent("TextMeshProUGUI");
            Assert.AreEqual("Normal",scoreStyle.GetType().GetProperty("fontStyle").GetValue(scoreStyle).ToString());
            StringAssert.Contains("Italic",rankStyle.GetType().GetProperty("fontStyle").GetValue(rankStyle).ToString());
            Assert.Greater((float)rankStyle.GetType().GetProperty("fontSizeMax").GetValue(rankStyle),
                (float)scoreStyle.GetType().GetProperty("fontSizeMax").GetValue(scoreStyle));
            Assert.Greater((float)scoreCaption.GetType().GetProperty("characterSpacing").GetValue(scoreCaption),
                (float)scoreStyle.GetType().GetProperty("characterSpacing").GetValue(scoreStyle));
            var counts=new[]{"PERFECT","GREAT","GOOD","MISS","HIT"};
            for(int i=0;i<counts.Length;i++)
            {
                var cell=(RectTransform)stats.Find("Judgment_"+counts[i]);
                Assert.IsNotNull(cell);
                Assert.IsNotNull(cell.Find("Value"));
                Assert.LessOrEqual(cell.anchorMax.x,1f);
                if(i>0)
                    Assert.Less(((RectTransform)stats.Find("Judgment_"+counts[i-1])).anchorMax.x,cell.anchorMin.x);
            }
            var details=new[]{"MAX COMBO","정확도","최고 기록"};
            for(int i=0;i<details.Length;i++)
            {
                var caption=stats.Find("DetailCaption"+i).GetComponent("TextMeshProUGUI");
                Assert.AreEqual(details[i],caption.GetType().GetProperty("text").GetValue(caption));
                Assert.IsNotNull(stats.Find("DetailValue"+i));
            }
            Assert.IsNull(stats.Find("DetailCaption3"));
            Assert.IsNull(stats.Find("DetailValue3"));
            CollectionAssert.AreEqual(new[]{133,36,22,21,1},
                (int[])type.GetMethod("DisplayedJudgments").Invoke(null,new object[]{133,36,22,14,7,1}));
            CollectionAssert.AreEqual(new[]{205,0,0,0,0},
                (int[])type.GetMethod("DisplayedJudgments").Invoke(null,new object[]{205,0,0,0,0,0}));
            Assert.AreEqual(2,stage.GetComponentsInChildren<Component>(true).Count(c=>c!=null && c.GetType().FullName=="UnityEngine.UI.Button"));
            foreach(RectTransform rt in stats.GetComponentsInChildren<RectTransform>(true))
            {
                Assert.LessOrEqual(rt.anchorMin.x,rt.anchorMax.x,rt.name);
                Assert.LessOrEqual(rt.anchorMin.y,rt.anchorMax.y,rt.name);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }
    [Test]
    public void EditorQAProtectsRealSaveFileFromTestWrites()
    {
        const string key="Ruru.QA.Active";
        bool previous=SessionState.GetBool(key,false);
        string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".json");
        var go=new GameObject("IsolatedQASaveTest");
        go.SetActive(false);
        try
        {
            var type=Type.GetType("SaveManager, Assembly-CSharp");
            Assert.IsNotNull(type);
            var save=go.AddComponent(type);
            type.GetField("savePath",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(save,path);
            System.IO.File.WriteAllText(path,"unchanged");
            SessionState.SetBool(key,true);
            type.GetMethod("Save").Invoke(save,null);
            Assert.AreEqual("unchanged",System.IO.File.ReadAllText(path));
            SessionState.SetBool(key,false);
            type.GetMethod("Save").Invoke(save,null);
            Assert.AreNotEqual("unchanged",System.IO.File.ReadAllText(path));
        }
        finally
        {
            SessionState.SetBool(key,previous);
            UnityEngine.Object.DestroyImmediate(go);
            if(System.IO.File.Exists(path))System.IO.File.Delete(path);
        }
    }

    [Test]
    public void DeveloperWindowIsEditorOnlyAndRuntimeBridgeHasCompileGuard()
    {
        var assemblies=UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Player);
        Assert.IsFalse(assemblies.SelectMany(a=>a.sourceFiles).Any(f=>f.Replace('\\','/').EndsWith("/RuruDeveloperQAWindow.cs")));
        string bridge=System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath,"Scripts/UI/RuruEditorQARunner.cs")).Trim();
        Assert.IsTrue(bridge.StartsWith("#if UNITY_EDITOR",StringComparison.Ordinal));
        Assert.IsTrue(bridge.EndsWith("#endif",StringComparison.Ordinal));
    }

    [TestCase(1,"FULL COMBO!")]
    [TestCase(2,"PERFECT COMBO!")]
    [TestCase(3,"ALL PERFECT!")]
    public void DeveloperAchievementSamplesUseActualOutcomeAndRank(int mode,string expected)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Assert.IsNotNull(type);
        const int count=200;
        int[] values=(int[])type.GetMethod("EditorQAAchievementCounts").Invoke(null,new object[]{count,mode});
        Assert.AreEqual(count,values[0]+values[1]+values[2]);
        Assert.AreEqual(expected,type.GetMethod("AchievementForResult").Invoke(null,
            new object[]{false,count,values[0],values[1],values[2],0,0,values[3],count}));
        int baseScore=UnityEngine.Mathf.RoundToInt(1000000f*(values[0]+.8f*values[1]+.5f*values[2])/count);
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(director);
        int score=(int)director.GetMethod("CalculateBattleScore").Invoke(null,new object[]{baseScore,values[3]});
        Assert.AreEqual(mode==1?940000:mode==2?990000:1000000,score);
        Assert.AreEqual(mode==1?"S":"SS",type.GetMethod("RankForScore").Invoke(null,new object[]{score}));
    }

    [TestCase(949999,false)]
    [TestCase(950000,true)]
    [TestCase(999999,true)]
    [TestCase(1000000,true)]
    public void RewardAuraThreshold(int score,bool visible)
    {
        var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
        Color color=(Color)type.GetMethod("ScoreTierColor").Invoke(null,new object[]{score});
        Assert.AreEqual(visible,color.a>0f);
        if(score==1000000)Assert.Greater(color.b,color.r);
        else if(visible)Assert.Greater(color.r,color.b);
    }

    [TestCase("GREAT",-15d,true,true)]
    [TestCase("GREAT",15d,true,true)]
    [TestCase("PERFECT",14.9d,true,false)]
    [TestCase("MISS",100d,true,false)]
    [TestCase("GREAT",45d,false,false)]
    [TestCase("GOOD",-45d,false,false)]
    public void FastLateVisibilityDoesNotChangeJudgement(string grade,double error,bool enabled,bool expected)
    {
        var type=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(type);
        Assert.AreEqual(expected,type.GetMethod("ShouldShowTimingDeviation").Invoke(null,new object[]{grade,error,enabled}));
    }

    [TestCase("PERFECT",-15d,-1)]
    [TestCase("GREAT",15d,1)]
    [TestCase("GOOD",-14.99d,0)]
    [TestCase("MISS",-100d,0)]
    [TestCase("PERFECT",double.NaN,0)]
    [TestCase("GOOD",double.PositiveInfinity,0)]
    public void ResultTimingDirectionCountsOnlyActualDeviations(string grade,double error,int expected)
    {
        var type=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.AreEqual(expected,type.GetMethod("TimingDirection").Invoke(null,new object[]{grade,error}));
    }

    [Test]
    public void ResultTimingSummaryUsesActualCountsAndSevenJudgmentCells()
    {
        var host=new GameObject("TimingSummaryQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetMethod("ApplyTimingVisibility",flags).Invoke(flow,new object[]{true});
            type.GetMethod("SetTimingSummary",flags).Invoke(flow,new object[]{12,34});
            var fast=(Component)type.GetField("fastLabel",flags).GetValue(flow);
            var late=(Component)type.GetField("lateLabel",flags).GetValue(flow);
            Assert.AreEqual("12",fast.GetType().GetProperty("text").GetValue(fast));
            Assert.AreEqual("34",late.GetType().GetProperty("text").GetValue(late));
            var stats=fast.transform.parent.parent;
            Assert.AreEqual("Judgment_FAST",fast.transform.parent.name);
            Assert.AreEqual("Judgment_LATE",late.transform.parent.name);
            var names=new[]{"PERFECT","GREAT","GOOD","MISS","HIT","FAST","LATE"};
            var groups=(CanvasGroup[])type.GetField("judgmentGroups",flags).GetValue(flow);
            Assert.AreEqual(7,groups.Length);
            float previous=0f;
            float expectedWidth=-1f;
            foreach(var name in names)
            {
                var cell=(RectTransform)stats.Find("Judgment_"+name);
                Assert.IsNotNull(cell);
                Assert.Greater(cell.anchorMin.x,previous);
                Assert.LessOrEqual(cell.anchorMax.x,1.00001f);
                Assert.AreEqual(.253f,cell.anchorMin.y,.00001f);
                Assert.AreEqual(.45f,cell.anchorMax.y,.00001f);
                float width=cell.anchorMax.x-cell.anchorMin.x;
                if(expectedWidth<0f)expectedWidth=width;
                else Assert.AreEqual(expectedWidth,width,.00001f);
                previous=cell.anchorMax.x;
                var caption=cell.Find("Caption").GetComponent("TextMeshProUGUI");
                var value=cell.Find("Value").GetComponent("TextMeshProUGUI");
                Assert.AreEqual(name,caption.GetType().GetProperty("text").GetValue(caption));
                Assert.AreEqual(63f,(float)value.GetType().GetProperty("fontSizeMax").GetValue(value),.00001f);
                Assert.IsNotNull(cell.Find("JudgmentAccent"));
            }
            Assert.IsNull(stats.Find("ScoreDisplay/FastCount"));
            Assert.IsNull(stats.Find("ScoreDisplay/LateCount"));
            Assert.AreEqual(5,((Array)type.GetField("judgmentValues",flags).GetValue(flow)).Length);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void ResultTimingOffHidesBothCellsAndRestoresOriginalFiveColumns()
    {
        var host=new GameObject("TimingVisibilityQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            var groups=(CanvasGroup[])type.GetField("judgmentGroups",flags).GetValue(flow);
            var visibility=type.GetMethod("ApplyTimingVisibility",flags);
            var summary=type.GetMethod("SetTimingSummary",flags);
            summary.Invoke(flow,new object[]{12,34});
            visibility.Invoke(flow,new object[]{false});
            for(int i=0;i<7;i++)
            {
                Assert.AreEqual(i<5,groups[i].gameObject.activeSelf);
                if(i>=5)continue;
                var cell=(RectTransform)groups[i].transform;
                Assert.AreEqual(.047f+i*.193f,cell.anchorMin.x,.00001f);
                Assert.AreEqual(.047f+i*.193f+.181f,cell.anchorMax.x,.00001f);
            }
            visibility.Invoke(flow,new object[]{true});
            foreach(var group in groups)Assert.IsTrue(group.gameObject.activeSelf);
            Assert.AreEqual("12",groups[5].transform.Find("Value").GetComponent("TextMeshProUGUI").GetType().GetProperty("text").GetValue(groups[5].transform.Find("Value").GetComponent("TextMeshProUGUI")));
            Assert.AreEqual("34",groups[6].transform.Find("Value").GetComponent("TextMeshProUGUI").GetType().GetProperty("text").GetValue(groups[6].transform.Find("Value").GetComponent("TextMeshProUGUI")));
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void SharedMusicGainClampsSettingsAndCompensation()
    {
        var type=Type.GetType("RuruMusicMix, Assembly-CSharp");
        var method=type.GetMethod("CombinedGain");
        Assert.AreEqual(.125f,(float)method.Invoke(null,new object[]{.5f,.5f,.5f}),.00001f);
        Assert.AreEqual(0f,(float)method.Invoke(null,new object[]{1f,0f,.7f}));
        Assert.AreEqual(1f,(float)method.Invoke(null,new object[]{2f,2f,2f}));
        var normalization=type.GetMethod("Compensation");
        Assert.AreEqual(.501187f,(float)normalization.Invoke(null,new object[]{-12d,-18d}),.00001f);
        Assert.AreEqual(1f,(float)normalization.Invoke(null,new object[]{-25d,-18d}));
    }

    [TestCase(949999)]
    [TestCase(950000)]
    [TestCase(1000000)]
    public void ResultUsesSameOriginalSpriteAsSongSelect(int score)
    {
        var host=new GameObject("RankArtQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("finalScore",flags).SetValue(flow,score);
            type.GetField("finalRank",flags).SetValue(flow,type.GetMethod("RankForScore").Invoke(null,new object[]{score}));
            type.GetMethod("ConfigureRankStamp",flags).Invoke(flow,new object[]{false});
            var themeType=Type.GetType("RuruOriginalUITheme, Assembly-CSharp");
            var theme=Resources.Load("RuruOriginalUITheme",themeType);
            var expected=themeType.GetMethod("GetSongSelectRank").Invoke(theme,new object[]{score});
            var image=type.GetField("rankArt",flags).GetValue(flow);
            Assert.AreSame(expected,image.GetType().GetProperty("sprite").GetValue(image));
            Assert.IsTrue((bool)image.GetType().GetProperty("enabled").GetValue(image));
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ResultStagesCompleteInOrderAndSkipSettlesAll(bool motion)
    {
        var host=new GameObject("ResultRevealSequenceQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("fullMotion",flags).SetValue(flow,motion);
            type.GetField("finalScore",flags).SetValue(flow,973280);
            type.GetField("finalRank",flags).SetValue(flow,"SS");
            type.GetMethod("ConfigureRankStamp",flags).Invoke(flow,new object[]{false});
            var apply=type.GetMethod("ApplyReveal",flags);
            var rank=(CanvasGroup)type.GetField("rankReveal",flags).GetValue(flow);
            var groups=(CanvasGroup[])type.GetField("judgmentGroups",flags).GetValue(flow);
            float rankStart=(float)type.GetMethod("RankStart",flags).Invoke(flow,null);
            float judgments=(float)type.GetMethod("JudgmentStart",flags).Invoke(flow,null);
            float details=(float)type.GetMethod("DetailStart",flags).Invoke(flow,null);
            float duration=(float)type.GetMethod("RevealDuration",flags).Invoke(flow,null);
            Assert.Less(rankStart,judgments);
            Assert.LessOrEqual(judgments,details);
            Assert.Less(details,duration);
            apply.Invoke(flow,new object[]{rankStart-.001f});
            Assert.AreEqual(0f,rank.alpha);
            foreach(var g in groups)Assert.AreEqual(0f,g.alpha);
            if(motion)
            {
                Assert.Greater(duration,2.5f);
                Assert.Less(duration,3.1f);
                apply.Invoke(flow,new object[]{judgments+.08f});
                Assert.Greater(groups[0].alpha,0f);
                Assert.AreEqual(0f,groups[1].alpha);
            }
            else Assert.Less(duration,.65f);
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            Assert.AreEqual(1f,rank.alpha);
            foreach(var g in groups)Assert.AreEqual(1f,g.alpha);
            var halo=type.GetField("rankHalo",flags).GetValue(flow);
            Assert.IsFalse((bool)halo.GetType().GetProperty("enabled").GetValue(halo));
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [TestCase(973280,"SS",true)]
    [TestCase(1000000,"SS",true)]
    [TestCase(850000,"A",true)]
    [TestCase(650000,"C",true)]
    [TestCase(0,"F",true)]
    [TestCase(973280,"SS",false)]
    [TestCase(0,"F",false)]
    public void PinoAndDialogueShareRankRevealClock(int score,string rankName,bool motion)
    {
        var host=new GameObject("PinoRankSyncQA",typeof(RectTransform),typeof(Canvas));
        host.SetActive(false);
        try
        {
            var type=Type.GetType("MouseModeResultFlow, Assembly-CSharp");
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var flow=host.AddComponent(type);
            type.GetMethod("BuildFallbackPanel",flags).Invoke(flow,null);
            type.GetField("fullMotion",flags).SetValue(flow,motion);
            type.GetField("finalScore",flags).SetValue(flow,score);
            type.GetField("finalRank",flags).SetValue(flow,rankName);
            var apply=type.GetMethod("ApplyReveal",flags);
            var rank=(CanvasGroup)type.GetField("rankReveal",flags).GetValue(flow);
            var portrait=(CanvasGroup)type.GetField("portraitReveal",flags).GetValue(flow);
            var strip=type.GetField("reactionStrip",flags).GetValue(flow);
            var dialogue=type.GetField("reactionLabel",flags).GetValue(flow);
            var stripColor=strip.GetType().GetProperty("color");
            var dialogueColor=dialogue.GetType().GetProperty("color");
            float start=(float)type.GetMethod("RankStart",flags).Invoke(flow,null);
            float duration=(float)type.GetMethod("RevealDuration",flags).Invoke(flow,null);
            foreach(float time in new[]{0f,start-.001f,start,start+.015f,start+.08f,duration+.001f})
            {
                apply.Invoke(flow,new object[]{time});
                Assert.AreEqual(rank.alpha,portrait.alpha,.00001f);
                Assert.AreEqual(rank.alpha,((Color)stripColor.GetValue(strip)).a,.00001f);
                Assert.AreEqual(rank.alpha,((Color)dialogueColor.GetValue(dialogue)).a,.00001f);
                if(time<=start)Assert.AreEqual(0f,portrait.alpha);
                else Assert.Greater(portrait.alpha,0f);
            }
            apply.Invoke(flow,new object[]{0f});
            type.GetMethod("CompleteReveal",flags).Invoke(flow,null);
            Assert.AreEqual(1f,rank.alpha);
            Assert.AreEqual(1f,portrait.alpha);
            Assert.AreEqual(1f,((Color)stripColor.GetValue(strip)).a);
            Assert.AreEqual(1f,((Color)dialogueColor.GetValue(dialogue)).a);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }
}
