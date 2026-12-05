using System;
using System.Reflection;
using NUnit.Framework;

/// <summary>
/// Pure runtime rules that must continue working without any PNG or prefab.
/// All tested methods are invoked from the game logic, not copied formulas.
/// </summary>
public sealed class MouseRuntimeRulesEditModeTests
{
    private static Type Resolve(string fullName)
    {
        Type type = Type.GetType(fullName + ", Assembly-CSharp");
        Assert.IsNotNull(type, "Missing runtime type " + fullName);
        return type;
    }

    private static object Call(Type type, string name, params object[] args)
    {
        MethodInfo method = type.GetMethod(name,
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method, "Missing method " + name);
        return method.Invoke(null, args);
    }

    [TestCase(0d,"PERFECT")]
    [TestCase(79.9d,"PERFECT")]
    [TestCase(-79.9d,"PERFECT")]
    [TestCase(80.1d,"GREAT")]
    [TestCase(-80.1d,"GREAT")]
    [TestCase(104.9d,"GREAT")]
    [TestCase(-104.9d,"GREAT")]
    [TestCase(105.1d,"GOOD")]
    [TestCase(-105.1d,"GOOD")]
    [TestCase(129.9d,"GOOD")]
    [TestCase(-129.9d,"GOOD")]
    [TestCase(130.1d,"MISS")]
    [TestCase(-130.1d,"MISS")]
    public void PlayerTimingAllowanceIsSymmetricAndIndependentOfChartSync(double errorMs,string expected)
    {
        var player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        float perfect=(float)player.GetField("DefaultPerfectWindow").GetRawConstantValue();
        float great=(float)player.GetField("DefaultGreatWindow").GetRawConstantValue();
        float good=(float)player.GetField("DefaultGoodWindow").GetRawConstantValue();
        Assert.AreEqual(.080f,perfect);
        Assert.AreEqual(.105f,great);
        Assert.AreEqual(.130f,good);
        Assert.AreEqual(expected,Call(player,"GradeForTimingError",errorMs/1000d,perfect,great,good));
    }

    [Test]
    public void ProjectilesFollowTempoMapChangesInsteadOfFrozenOpeningBpm()
    {
        Type chartType = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartData");
        Type markerType = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeTempoChange");
        object chart = Activator.CreateInstance(chartType);
        chartType.GetField("bpm").SetValue(chart, 120f);
        chartType.GetField("beatZeroSeconds").SetValue(chart, 0f);

        object marker = Activator.CreateInstance(markerType);
        markerType.GetField("beat").SetValue(marker, 4f);
        markerType.GetField("bpm").SetValue(marker, 240f);
        System.Collections.IList changes = (System.Collections.IList)
            chartType.GetField("tempoChanges").GetValue(chart);
        changes.Add(marker);

        // Beat 3 at 1.5s, beat 4 at 2.0s, beat 6 at 2.5s.
        // A frozen 120 BPM would advance only two beats in one second;
        // the true tempo map advances three.
        Type director = Resolve("MouseModeBulletDirector");
        float elapsed = (float)Call(director, "ProjectileBeatAtTime",
            chart, 3f, 2.5d, 1.5d, .5f);
        Assert.AreEqual(3f, elapsed, .0001f);

        float oldChartFallback = (float)Call(director,
            "ProjectileBeatAtTime", null, 3f, 2.5d, 1.5d, .5f);
        Assert.AreEqual(2f, oldChartFallback, .0001f);
    }

    [Test]
    public void FastPinoCrossingCannotTunnelThroughSlowBullet()
    {
        Type director = Resolve("MouseModeBulletDirector");
        UnityEngine.Vector2 left = new UnityEngine.Vector2(-100f, 0f);
        UnityEngine.Vector2 right = new UnityEngine.Vector2(100f, 0f);
        UnityEngine.Vector2 origin = UnityEngine.Vector2.zero;
        float through = (float)Call(director, "SweptRelativeDistance",
            left, right, origin, origin);
        Assert.AreEqual(0f, through, .00001f);
        float dodge = (float)Call(director, "SweptRelativeDistance",
            new UnityEngine.Vector2(-100f, 80f),
            new UnityEngine.Vector2(100f, 80f), origin, origin);
        Assert.AreEqual(80f, dodge, .00001f);
        float movingShot = (float)Call(director, "SweptRelativeDistance",
            left, right, new UnityEngine.Vector2(50f, 0f),
            new UnityEngine.Vector2(-50f, 0f));
        Assert.AreEqual(0f, movingShot, .00001f);
    }

    [Test]
    public void LiveLaserDetectsPinoCrossingBetweenFrames()
    {
        Type director = Resolve("MouseModeBulletDirector");
        float crossing = (float)Call(director, "DistanceBetweenSegments",
            new UnityEngine.Vector2(-90f, 0f),
            new UnityEngine.Vector2(90f, 0f),
            new UnityEngine.Vector2(0f, -100f),
            new UnityEngine.Vector2(0f, 100f));
        Assert.AreEqual(0f, crossing, .00001f);
        float parallel = (float)Call(director, "DistanceBetweenSegments",
            new UnityEngine.Vector2(-90f, 30f),
            new UnityEngine.Vector2(90f, 30f),
            new UnityEngine.Vector2(-90f, 0f),
            new UnityEngine.Vector2(90f, 0f));
        Assert.AreEqual(30f, parallel, .00001f);
    }

    [TestCase(0, false, 0)]
    [TestCase(1, false, 1)]
    [TestCase(2, false, 2)]
    [TestCase(3, false, 3)]
    [TestCase(0, true, 2)]
    [TestCase(1, true, 2)]
    public void BulletVisualsStayDistinctByAttackRole(
        int colorIndex, bool fragment, int expected)
    {
        Type director = Resolve("MouseModeBulletDirector");
        int key = (int)Call(director, "ProjectileSilhouetteKey",
            colorIndex, fragment);
        Assert.AreEqual(expected, key);
    }

    [TestCase("PERFECT", true, 1)]
    [TestCase("GREAT", true, 0)]
    [TestCase("GOOD", true, -1)]
    [TestCase("MISS", true, -4)]
    [TestCase("MISS", false, 0)]
    public void RealRhythmNotesAdjustStabilityButEmptyClicksDoNot(
        string judgement, bool realNoteMiss, int expected)
    {
        Type director = Resolve("MouseModeBulletDirector");
        int value = (int)Call(director, "JudgementStabilityDelta",
            judgement, realNoteMiss, 1, 0, 1, 4);
        Assert.AreEqual(expected, value);
    }

    [TestCase(0.000d, "PERFECT")]
    [TestCase(0.050d, "PERFECT")]
    [TestCase(0.070d, "PERFECT")]
    [TestCase(0.115d, "PERFECT")]
    [TestCase(0.145d, "PERFECT")]
    [TestCase(0.165d, "MISS")]
    [TestCase(double.PositiveInfinity, "MISS")]
    public void WheelHoldEndAcceptsSustainedInputWithinExistingBuffer(
        double timeBeforeEnd, string expected)
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        string result = (string)Call(player, "BufferedWheelEndResult",
            timeBeforeEnd, .05f, .09f, .13f, .15f);
        Assert.AreEqual(expected, result);
    }

    [TestCase("PERFECT", true, true, 2.0d, 5, .6f, 3, "PERFECT")]
    [TestCase("PERFECT", true, true, 2.0d, 5, .6f, 2, "PERFECT")]
    [TestCase("PERFECT", true, true, 8.0d, 20, .6f, 0, "PERFECT")]
    [TestCase("GOOD", true, true, 8.0d, 20, .6f, 0, "GOOD")]
    [TestCase("MISS", true, true, 2.0d, 5, .6f, 5, "MISS")]
    [TestCase("GREAT", true, true, 2.0d, 5, .6f, 5, "GREAT")]
    [TestCase("PERFECT", true, true, .8d, 1, .6f, 0, "PERFECT")]
    [TestCase("PERFECT", false, true, 2.0d, 5, .6f, 0, "PERFECT")]
    public void WheelEndIsIndependentOfLegacyMiddleCoverage(
        string timing, bool requireMiddle, bool soften, double duration,
        int segments, float ratio, int covered, string expected)
    {
        Type player = Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(expected, Call(player, "ApplyWheelCoverage",
            timing, requireMiddle, soften, duration, segments, ratio, covered));
    }

    [TestCase(-47d, "FAST 47ms")]
    [TestCase(23d, "LATE 23ms")]
    [TestCase(-0.4d, "0ms")]
    [TestCase(0d, "0ms")]
    [TestCase(double.PositiveInfinity, "")]
    public void JudgementShowsSignedDeviceErrorAroundEachNotesOwnZero(
        double milliseconds, string expected)
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(expected,
            (string)Call(player, "TimingDeviationLabel", milliseconds));
    }

    [Test]
    public void NextNoteOrderLabelsGroupSimultaneousInputs()
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        int first = (int)Call(player, "NextRhythmSequenceNumber",
            10d, double.NegativeInfinity, 0);
        int simultaneous = (int)Call(player, "NextRhythmSequenceNumber",
            10.0005d, 10d, first);
        int next = (int)Call(player, "NextRhythmSequenceNumber",
            10.04d, 10d, simultaneous);
        Assert.AreEqual(1, first);
        Assert.AreEqual(1, simultaneous);
        Assert.AreEqual(2, next);
    }

    [TestCase(0d, 150f, false)]
    [TestCase(.12d, 120f, true)]
    [TestCase(.24d, 224f, true)]
    [TestCase(.28d, 160f, false)]
    [TestCase(.12d, 90f, false)]
    [TestCase(.12d, 300f, false)]
    public void QuickTapLinkOnlyConnectsNearbyConsecutiveOnsets(
        double interval, float separation, bool expected)
    {
        Type player = Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(expected, (bool)Call(player, "IsQuickTapLink", interval, separation, 100f));
    }

    [TestCase(-200, -0.15d)]
    [TestCase(-150, -0.15d)]
    [TestCase(-30, -0.03d)]
    [TestCase(0, 0d)]
    [TestCase(15, 0.015d)]
    [TestCase(30, 0.03d)]
    [TestCase(150, 0.15d)]
    [TestCase(200, 0.15d)]
    public void SavedTimingOffsetUsesMillisecondsAndClamps(
        int offset, double expected)
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        double actual = (double)Call(player,
            "JudgeOffsetMillisecondsToSeconds", offset);
        Assert.AreEqual(expected, actual, 0.0000001d);
    }

    [TestCase(1d, 1.4d, .65d, .75d)]
    [TestCase(0d, 2d, .65d, 0d)]
    [TestCase(1.8d, 2d, .55d, 1.45d)]
    public void BulletTelegraphNeverStartsLaterThanMinimumWarningWindow(
        double proposed, double dangerousTime, double minimumLead, double expected)
    {
        Type director = Resolve("MouseModeBulletDirector");
        double actual = (double)Call(director, "EnsureTelegraphLead",
            proposed, dangerousTime, minimumLead);
        Assert.AreEqual(expected, actual, .0000001d);
    }

    [Test]
    public void PerSongRecordFieldsSurviveUnityJsonSerialization()
    {
        Type saveData = Resolve("SaveManager+SaveData");
        object source = Activator.CreateInstance(saveData);
        string json = UnityEngine.JsonUtility.ToJson(source);
        Assert.IsTrue(json.Contains("songBestRecords"),
            "Song bests must be serialized, not stored in a transient dictionary.");
        object reloaded = UnityEngine.JsonUtility.FromJson(json, saveData);
        Assert.IsNotNull(saveData.GetField("songBestRecords").GetValue(reloaded));
    }

    [Test]
    public void WrongButtonMashHasExplicitMissHandler()
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.IsNotNull(player.GetMethod("TryConsumeWrongButton",
            BindingFlags.NonPublic | BindingFlags.Instance));
    }

    [TestCase(-1.5d, 0.14d, 2.2d, false)]
    [TestCase(-0.81d, 0.14d, 2.2d, false)]
    [TestCase(-0.80d, 0.14d, 2.2d, true)]
    [TestCase(-0.01d, 0.14d, 2.2d, true)]
    [TestCase(-0.80d, 0.14d, 0.70d, false)]
    [TestCase(0d, 0.14d, 2.2d, true)]
    [TestCase(0.14d, 0.14d, 2.2d, true)]
    [TestCase(2d, 3d, 0.70d, false)]
    [TestCase(2.30d, 3d, 0.70d, true)]
    public void NotesCanApproachFromGoBeforeScheduledAudioStart(
        double songSeconds, double hitTime, double lead, bool expected)
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        bool actual = (bool)Call(player, "CanSpawnNoteAfterGo",
            songSeconds, hitTime, lead);
        Assert.AreEqual(expected, actual);
    }

    [TestCase(0.14283d, 0d)]
    [TestCase(0.19d, 0d)]
    [TestCase(0.35d, 0d)]
    [TestCase(0.46d, 0d)]
    [TestCase(0.69666d, 0.09666d)]
    [TestCase(0.80d, 0.20d)]
    [TestCase(1.81631d, 0.5d)]
    [TestCase(0.05d, 0d)]
    [TestCase(double.PositiveInfinity, 0.5d)]
    public void GoOverlayClearsBeforeOpeningNotesWithoutShiftingMusic(
        double firstHit, double expected)
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        double duration = (double)Call(player, "GoVisibleSeconds", firstHit);
        Assert.AreEqual(expected, duration, 0.000001d);
        Assert.IsNotNull(player.GetProperty("HasReachedSongStart",
            BindingFlags.Public | BindingFlags.Instance));
    }

    [TestCase(900000, 0, 900000)]
    [TestCase(900000, 1, 890000)]
    [TestCase(950000, 3, 920000)]
    [TestCase(999999, 0, 999999)]
    [TestCase(1000000, 0, 1000000)]
    [TestCase(1000000, 1, 990000)]
    [TestCase(5000, 1, 0)]
    [TestCase(1000000, int.MaxValue, 0)]
    public void RhythmScoreIsReducedOnlyByHits(
        int baseScore, int hits, int expected)
    {
        Type director = Resolve("MouseModeBulletDirector");
        int actual = (int)Call(director, "CalculateBattleScore",
            baseScore, hits);
        Assert.AreEqual(expected, actual);
        Assert.IsNull(director.GetProperty("GrazeCount"));
    }

    [TestCase("PERFECT",1.34f)]
    [TestCase("GREAT",1.25f)]
    [TestCase("GOOD",1.16f)]
    [TestCase("MISS",1.10f)]
    public void JudgementLabelGrowsBrieflyThenShrinksUntilRemoved(string grade,float peak)
    {
        var player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        float Scale(float x)=>(float)Call(player,"JudgementLabelScale",grade,x);
        Assert.Less(Scale(0f),peak);
        Assert.AreEqual(peak,Scale(.14f),.0001f);
        Assert.AreEqual(peak,Scale(.22f),.0001f);
        float last=peak;
        for(int i=23;i<=100;i++)
        {
            float current=Scale(i/100f);
            Assert.LessOrEqual(current,last+.0001f);
            Assert.GreaterOrEqual(current,.78f-.0001f);
            last=current;
        }
        Assert.AreEqual(.78f,last,.0001f);
    }

    [TestCase(false,20,0)]
    [TestCase(true,0,1)]
    public void EmptyClickPolicyPreservesTutorialComboButPenalizesNormalPlay(
        bool penalize,int expectedCombo,int expectedEmptyClicks)
    {
        var root=new UnityEngine.GameObject("EmptyClickPolicyTest");
        root.SetActive(false);
        try
        {
            var playerType=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
            var player=root.AddComponent(playerType);
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            playerType.GetField("penalizeEmptyClicks",flags).SetValue(player,penalize);
            playerType.GetField("combo",flags).SetValue(player,20);
            playerType.GetMethod("RegisterEmptyClick",flags).Invoke(player,null);
            Assert.AreEqual(expectedCombo,playerType.GetProperty("Combo").GetValue(player));
            Assert.AreEqual(expectedEmptyClicks,playerType.GetProperty("EmptyClickCount").GetValue(player));
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }

    [Test]
    public void OnlyTutorialSceneDisablesEmptyClickPenalty()
    {
        StringAssert.Contains("  penalizeEmptyClicks: 0",
            System.IO.File.ReadAllText("Assets/Scene/Tutorial.unity"));
        StringAssert.Contains("  penalizeEmptyClicks: 1",
            System.IO.File.ReadAllText("Assets/Scene/Mouse.unity"));
    }

    [Test]
    public void JudgementRippleFadeIsContinuousAndMonotone()
    {
        Type player = Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        float previous=1f;
        for(int i=0;i<=100;i++)
        {
            float value=(float)Call(player,"JudgementVfxFade",i/100f);
            Assert.That(value,Is.InRange(0f,1f));
            Assert.LessOrEqual(value,previous+.0001f);
            previous=value;
        }
        Assert.AreEqual(1f,(float)Call(player,"JudgementVfxFade",0f),.0001f);
        Assert.AreEqual(0f,(float)Call(player,"JudgementVfxFade",1f),.0001f);
        Assert.Less((float)Call(player,"JudgementVfxFade",.95f),.02f);
    }

    [Test]
    public void WheelRibbonConsumesBothEdgesAndBodyTogether()
    {
        Type ribbon=Resolve("LuluInBeat.MouseMode.ChartSystem.RuruWheelRibbonGraphic");
        Assert.AreEqual(1f,(float)Call(ribbon,"TrailVisibility",0f,0f,30f),.0001f);
        Assert.AreEqual(0f,(float)Call(ribbon,"TrailVisibility",60f,100f,30f),.0001f);
        Assert.AreEqual(.5f,(float)Call(ribbon,"TrailVisibility",85f,100f,30f),.0001f);
        Assert.AreEqual(1f,(float)Call(ribbon,"TrailVisibility",100f,100f,30f),.0001f);
        Assert.AreEqual(1f,(float)Call(ribbon,"TrailVisibility",150f,100f,30f),.0001f);
    }

    [TestCase("PERFECT", .14f, 1.28f)]
    [TestCase("GREAT", .13f, 1.18f)]
    [TestCase("GOOD", .11f, 1.08f)]
    public void SuccessfulJudgedBodyHasFullSilhouettePunch(string grade,float duration,float peak)
    {
        Type player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(duration,(float)Call(player,"JudgedEchoDuration",grade),.0001f);
        var start=(UnityEngine.Vector2)Call(player,"JudgedEchoScale",grade,0f);
        var maximum=(UnityEngine.Vector2)Call(player,"JudgedEchoScale",grade,.25f);
        var end=(UnityEngine.Vector2)Call(player,"JudgedEchoScale",grade,1f);
        Assert.Greater(start.x,1f);
        Assert.AreEqual(peak,maximum.x,.0001f);
        Assert.AreEqual(maximum.x,maximum.y,.0001f);
        Assert.AreEqual(maximum,Call(player,"JudgedEchoScale",grade,.32f));
        Assert.AreEqual(UnityEngine.Vector2.one,end);
        Assert.AreEqual(1f,(float)Call(player,"JudgedEchoAlpha",grade,.25f),.0001f);
        Assert.AreEqual(0f,(float)Call(player,"JudgedEchoAlpha",grade,1f),.0001f);
    }

    [Test]
    public void MissContractsWithoutSuccessPunch()
    {
        Type player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(.16f,(float)Call(player,"JudgedEchoDuration","MISS"),.0001f);
        var end=(UnityEngine.Vector2)Call(player,"JudgedEchoScale","MISS",1f);
        Assert.AreEqual(.4f,end.x,.0001f);
        Assert.AreEqual(.2f,end.y,.0001f);
        Assert.AreEqual(UnityEngine.Vector2.one,Call(player,"JudgedEchoScale","MISS",0f));
    }

    [TestCase(false, .14f, 3.2f)]
    [TestCase(true, .18f, 4f)]
    public void SpecialAttackBackgroundImpulseIsBoundedAndRestores(bool bomb,float duration,float maximum)
    {
        Type background=Resolve("MouseModeSongBackgroundUI");
        Assert.AreEqual(duration,(float)Call(background,"AttackImpactDuration",bomb),.0001f);
        Assert.AreEqual(UnityEngine.Vector2.zero,Call(background,"AttackImpactOffset",-.01f,bomb));
        Assert.AreEqual(UnityEngine.Vector2.zero,Call(background,"AttackImpactOffset",duration,bomb));
        Assert.Greater(((UnityEngine.Vector2)Call(background,"AttackImpactOffset",0f,bomb)).magnitude,2f);
        for(int i=0;i<100;i++)
            Assert.LessOrEqual(((UnityEngine.Vector2)Call(background,"AttackImpactOffset",duration*i/100f,bomb)).magnitude,maximum+.0001f);
        Type director=Resolve("MouseModeBulletDirector");
        Assert.IsFalse((bool)Call(director,"ShouldPlayAttackImpact",.99d,1d,2d,bomb));
        Assert.IsTrue((bool)Call(director,"ShouldPlayAttackImpact",1d,1d,2d,bomb));
        Assert.IsFalse((bool)Call(director,"ShouldPlayAttackImpact",1.2d,1d,2d,bomb));
        Assert.AreEqual(bomb,(bool)Call(director,"ShouldPlayAttackImpact",1.05d,1d,1.04d,bomb));
    }

    [Test]
    public void LaserLiveEdgeIsOpaqueDarkAndMuzzleContinues()
    {
        var mesh=Resolve("RuruLaserSweepWarning");
        for(int i=0;i<16;i++)
        {
            float v=i/16f;
            var edge=(UnityEngine.Color)Call(mesh,"EnergySample",.96f,v);
            var other=(UnityEngine.Color)Call(mesh,"EnergySample",-.96f,v);
            var core=(UnityEngine.Color)Call(mesh,"EnergySample",0f,v);
            Assert.Greater(edge.a,.97f);
            Assert.Less(edge.r,.2f);
            Assert.Less(other.r,.2f);
            Assert.Greater(core.r,.85f);
            var shoulder=(UnityEngine.Color)Call(mesh,"EnergySample",.80f,v);
            Assert.Greater(shoulder.r,.55f);
        }
        Assert.AreEqual(3f,(float)Call(mesh,"LiveEdgeWidth",100f),.0001f);
        Assert.AreEqual(3f,(float)Call(mesh,"LiveEdgeWidth",300f),.0001f);
        Assert.LessOrEqual((float)Call(mesh,"LiveEdgeWidth",5f),1.1f+.0001f);
        var director=Resolve("MouseModeBulletDirector");
        Assert.AreNotEqual((float)Call(director,"LaserEmitterPulse",1f),
            (float)Call(director,"LaserEmitterPulse",1.04f));
    }

    [Test]
    public void AccentReservesOriginalGainBudgetAndOnlySuccessfulStrongGrades()
    {
        var manager=Resolve("NoteSoundManager");
        var grade=manager.GetNestedType("NoteJudgement");
        foreach(string name in new[]{"Perfect","Great","Good","Miss"})
        {
            object g=Enum.Parse(grade,name);
            float accent=(float)Call(manager,"ImpactAccentGain",.8f,g);
            Assert.That(accent,Is.InRange(0f,.8f));
            Assert.AreEqual(0f,(float)Call(manager,"ImpactAccentGain",0f,g));
            Assert.AreEqual(name=="Perfect"||name=="Great",accent>0f);
        }
    }

    [Test]
    public void ImpactAndCenterComboHaveFastBoundedFeedback()
    {
        var player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.AreEqual(0f,(float)Call(player,"JudgementImpactProgress",0f),.0001f);
        Assert.Greater((float)Call(player,"JudgementImpactProgress",.25f),.70f);
        Assert.AreEqual(1f,(float)Call(player,"JudgementImpactProgress",1f),.0001f);
        var hud=Resolve("MouseGameplayScoreComboHUD");
        Assert.AreEqual(0f,(float)Call(hud,"ComboAlpha",0,.25f,true),.0001f);
        Assert.AreEqual(.25f,(float)Call(hud,"ComboAlpha",1,.25f,true),.0001f);
        Assert.AreEqual(0f,(float)Call(hud,"ComboAlpha",100,1f,false),.0001f);
        Assert.AreEqual(0f,(float)Call(hud,"ComboAlpha",100,0f,true),.0001f);
        Assert.AreEqual(1f,(float)Call(hud,"ComboPulseScale",0f),.0001f);
        Assert.AreEqual(1.13f,(float)Call(hud,"ComboPulseScale",.035f),.0001f);
        Assert.AreEqual(.975f,(float)Call(hud,"ComboPulseScale",.11f),.0001f);
        Assert.AreEqual(1f,(float)Call(hud,"ComboPulseScale",.18f),.0001f);
    }

    [TestCase(800000,0,800000)]
    [TestCase(800000,2,780000)]
    [TestCase(5000,1,0)]
    public void HudReadsTheSameBattleScoreAsResults(int rhythm,int hits,int expected)
    {
        var root=new UnityEngine.GameObject("ScoreReadoutTest");
        root.SetActive(false);
        try
        {
            var playerType=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
            var directorType=Resolve("MouseModeBulletDirector");
            var hudType=Resolve("MouseGameplayScoreComboHUD");
            var player=root.AddComponent(playerType);
            var director=root.AddComponent(directorType);
            var hud=root.AddComponent(hudType);
            const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
            playerType.GetField("totalJudgeCount",fields).SetValue(player,100);
            playerType.GetField("earnedScore",fields).SetValue(player,rhythm/10000f);
            directorType.GetField("chartPlayer",fields).SetValue(director,player);
            directorType.GetProperty("HitCount").GetSetMethod(true).Invoke(director,new object[]{hits});
            hudType.GetField("chartPlayer",fields).SetValue(hud,player);
            hudType.GetField("bulletDirector",fields).SetValue(hud,director);
            int result=(int)directorType.GetProperty("FinalScore").GetValue(director);
            Assert.AreEqual(expected,result);
            Assert.AreEqual(result,hudType.GetMethod("ReadBattleScore",fields).Invoke(hud,null));
            Assert.AreEqual(rhythm,playerType.GetProperty("Score").GetValue(player));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [TestCase(790000,800000,800000,1,0,true)]
    [TestCase(790000,760000,800000,1,0,true)]
    [TestCase(805000,790000,800000,1,0,true)]
    [TestCase(790000,760000,800000,0,0,true)]
    [TestCase(810000,800000,800000,1,1,false)]
    public void HudCancelsScoreRollOnDeductionEvenDuringRapidNotes(
        int score,int visible,int target,int hits,int oldHits,bool expected)
    {
        Assert.AreEqual(expected,Call(Resolve("MouseGameplayScoreComboHUD"),
            "SnapScoreRoll",score,visible,target,hits,oldHits));
    }

    [TestCase(60)]
    [TestCase(120)]
    [TestCase(144)]
    public void HudScoreRollReachesExactTargetAndNeverOvershoots(int fps)
    {
        var hud=Resolve("MouseGameplayScoreComboHUD");
        int Roll(int from,int target,float seconds)
            => (int)Call(hud,"ScoreRollValue",from,target,seconds);
        int previous=125000;
        for(int frame=0;frame<=fps;frame++)
        {
            int score=Roll(125000,137500,frame/(float)fps);
            Assert.That(score,Is.InRange(previous,137500));
            previous=score;
        }
        Assert.AreEqual(137500,previous);
        Assert.That(Roll(125000,137500,.035f),Is.InRange(125001,137499));
        int mid=Roll(125000,137500,.07f);
        Assert.AreEqual(mid,Roll(mid,150000,0f));
        Assert.AreEqual(150000,Roll(mid,150000,.18f));
        Assert.AreEqual(120000,Roll(mid,120000,0f));
        Assert.AreEqual(0,Roll(150000,0,0f));
        Assert.AreEqual(1000000,Roll(994000,1000000,.18f));
    }

    [TestCase(60)]
    [TestCase(120)]
    [TestCase(144)]
    public void HudComboBounceRapidRetriggerIsContinuousAndBounded(int fps)
    {
        var hud=Resolve("MouseGameplayScoreComboHUD");
        float Scale(float t,float start)
            => (float)Call(hud,"ComboBounceScale",t,start);
        float current=1f;
        for(int hit=0;hit<100;hit++)
        {
            float from=current;
            Assert.AreEqual(from,Scale(0f,from),.0001f);
            int frames=hit%4+1;
            for(int frame=1;frame<=frames;frame++)
            {
                current=Scale(frame/(float)fps,from);
                Assert.That(current,Is.InRange(.9749f,1.1301f));
            }
        }
        Assert.AreEqual(1f,Scale(.18f,current),.0001f);
        Assert.AreEqual(1f,Scale(1f,current),.0001f);
    }

    [Test]
    public void SceneTransitionsSelectContextAndCoverBeforeActivation()
    {
        var type=Resolve("SceneLoadingTransition");
        Assert.AreEqual(1,(int)Call(type,"WipeDirection","TitleScene","SongSelectScene"));
        Assert.AreEqual(-1,(int)Call(type,"WipeDirection","Mouse","SongSelectScene"));
        Assert.IsTrue((bool)Call(type,"IsGameplayDestination","Mouse"));
        Assert.IsTrue((bool)Call(type,"IsGameplayDestination","Tutorial"));
        Assert.IsFalse((bool)Call(type,"IsGameplayDestination","SongSelectScene"));
        Assert.AreEqual(0,Call(type,"TransitionProfile","TitleScene","SongSelectScene"));
        Assert.AreEqual(0,Call(type,"TransitionProfile","SongSelectScene","TitleScene"));
        Assert.AreEqual(1,Call(type,"TransitionProfile","SongSelectScene","Mouse"));
        Assert.AreEqual(2,Call(type,"TransitionProfile","Mouse","Mouse"));
        Assert.AreEqual(3,Call(type,"TransitionProfile","SongSelectScene","StoryScene"));
        Assert.AreEqual(3,Call(type,"TransitionProfile","StoryScene","SongSelectScene"));
        Assert.AreEqual(4,Call(type,"TransitionProfile","Mouse","SongSelectScene"));
        Assert.Less((float)Call(type,"TransitionSeconds",2,false),
            (float)Call(type,"TransitionSeconds",1,false));
        Assert.AreEqual(0f,(float)Call(type,"MatteCoverage",0f,false),.0001f);
        Assert.AreEqual(1f,(float)Call(type,"MatteCoverage",1f,false),.0001f);
        Assert.AreEqual(1f,(float)Call(type,"MatteCoverage",0f,true),.0001f);
        Assert.AreEqual(0f,(float)Call(type,"MatteCoverage",1f,true),.0001f);
        float prev=0f;
        for(int i=0;i<=20;i++)
        {
            float v=(float)Call(type,"MatteCoverage",i/20f,false);
            Assert.GreaterOrEqual(v,prev);
            Assert.AreEqual(1f-v,(float)Call(type,"MatteCoverage",i/20f,true),.0001f);
            prev=v;
        }
    }

    [TestCase(1.333333f)]
    [TestCase(1.777778f)]
    [TestCase(2.333333f)]
    public void TransitionMatteMeshHasExactEndpointsAndMonotonicCoverage(float aspect)
    {
        var matte=Resolve("RuruTransitionMatte");
        var vertices=new System.Collections.Generic.List<UnityEngine.Vector2>();
        var colors=new System.Collections.Generic.List<int>();
        float Cross(UnityEngine.Vector2 a,UnityEngine.Vector2 b)
            => a.x*b.y-a.y*b.x;
        bool Contains(UnityEngine.Vector2 p)
        {
            for(int i=0;i<vertices.Count;i+=3)
            {
                var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];
                if(UnityEngine.Mathf.Abs(Cross(b-a,c-a))<1e-8f)continue;
                float x=Cross(b-a,p-a),y=Cross(c-b,p-b),z=Cross(a-c,p-c);
                if((x>=-1e-7f&&y>=-1e-7f&&z>=-1e-7f)||
                    (x<=1e-7f&&y<=1e-7f&&z<=1e-7f))return true;
            }
            return false;
        }
        var origin=new UnityEngine.Vector2(.73f,.24f);
        for(int style=0;style<5;style++)
        foreach(int dir in new[]{-1,1})
        foreach(bool opening in new[]{false,true})
        foreach(bool accent in new[]{false,true})
        {
            Call(matte,"BuildGeometry",style,0f,aspect,dir,opening,accent,origin,vertices,colors);
            Assert.AreEqual(0,vertices.Count);
            var seen=new bool[81];
            for(int step=1;step<=10;step++)
            {
                Call(matte,"BuildGeometry",style,step/10f,aspect,dir,opening,accent,origin,vertices,colors);
                Assert.AreEqual(vertices.Count,colors.Count);
                Assert.AreEqual(0,vertices.Count%3);
                foreach(int palette in colors)Assert.That(palette,Is.InRange(0,accent?1:0));
                for(int i=0;i<81;i++)
                {
                    var point=new UnityEngine.Vector2((i%9)/8f,(i/9)/8f);
                    bool covered=Contains(point);
                    if(seen[i])Assert.IsTrue(covered,"Coverage reopened during closure: "+style);
                    if(step==10)Assert.IsTrue(covered,"Uncovered viewport at activation: "+style);
                    seen[i]=covered;
                }
            }
            Assert.AreEqual(6,vertices.Count,"Full coverage must be one solid quad.");
            foreach(int palette in colors)Assert.AreEqual(0,palette);
        }
    }

    [TestCase(0f,0f)]
    [TestCase(.12f,.83f)]
    [TestCase(.85f,.22f)]
    [TestCase(1f,1f)]
    public void RecordPulseUsesTheSameCapturedOriginForCoverAndReveal(float x,float y)
    {
        var type=Resolve("SceneLoadingTransition");
        var matte=Resolve("RuruTransitionMatte");
        var origin=new UnityEngine.Vector2(x,y);
        var viewport=new UnityEngine.Vector2(1920f,1080f);
        var normalized=(UnityEngine.Vector2)Call(type,"NormalizeOrigin",
            UnityEngine.Vector2.Scale(origin,viewport),viewport);
        Assert.Less(UnityEngine.Vector2.Distance(origin,normalized),.0001f);
        var p=new System.Collections.Generic.List<UnityEngine.Vector2>();
        var colors=new System.Collections.Generic.List<int>();
        Call(matte,"BuildGeometry",0,.10f,16f/9f,1,false,true,origin,p,colors);
        Assert.Greater(p.Count,0);
        bool hasOrigin=false;
        foreach(var v in p)if(UnityEngine.Vector2.Distance(v,origin)<.0001f)hasOrigin=true;
        Assert.IsTrue(hasOrigin,"Cover must expand from the click, not a fixed corner.");
        Call(matte,"BuildGeometry",0,.90f,16f/9f,1,true,true,origin,p,colors);
        foreach(var v in p)
            Assert.Greater(UnityEngine.Vector2.Distance(v,origin),.001f,
                "The reveal must open at the captured origin.");
    }

    [Test]
    public void TransitionPalettesHaveDistinctOpaqueSurfaceAndRim()
    {
        var matte=Resolve("RuruTransitionMatte");
        var used=new System.Collections.Generic.HashSet<UnityEngine.Color32>();
        for(int profile=0;profile<5;profile++)
        {
            var a=(UnityEngine.Color32)Call(matte,"PaletteColor",profile,UnityEngine.Vector2.zero,0);
            var b=(UnityEngine.Color32)Call(matte,"PaletteColor",profile,UnityEngine.Vector2.one,0);
            var rim=(UnityEngine.Color32)Call(matte,"PaletteColor",profile,UnityEngine.Vector2.one,1);
            Assert.AreEqual(255,a.a);Assert.AreEqual(255,b.a);Assert.AreEqual(255,rim.a);
            Assert.AreNotEqual(a,b);Assert.AreNotEqual(b,rim);
            Assert.IsTrue(used.Add(b),"Each transition profile needs a distinct surface palette.");
        }
    }

    [Test]
    public void TapImpactIsMirroredForLeftAndRight()
    {
        var player=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        for(int i=0;i<2;i++)
        {
            float right=(float)Call(player,"TapImpactAngle",1f,i);
            float left=(float)Call(player,"TapImpactAngle",-1f,i);
            Assert.AreEqual(180f,right+left,.0001f);
            Assert.Less(right,90f);Assert.Greater(left,90f);
        }
    }

    [Test]
    public void JudgementGainRespectsGradeAndSilence()
    {
        var manager=Resolve("NoteSoundManager");
        var grade=manager.GetNestedType("NoteJudgement");
        object perfect=Enum.Parse(grade,"Perfect"), great=Enum.Parse(grade,"Great"), good=Enum.Parse(grade,"Good");
        float p=(float)Call(manager,"JudgementGain",.7f,perfect);
        float g=(float)Call(manager,"JudgementGain",.7f,great);
        Assert.Greater(p,g); Assert.Greater(g,(float)Call(manager,"JudgementGain",.7f,good));
        Assert.AreEqual(0f,(float)Call(manager,"JudgementGain",0f,perfect),.0001f);
        Assert.AreEqual(1f,(float)Call(manager,"JudgementGain",1f,perfect),.0001f);
    }

    [TestCase("TitleScene",false,false,false,true)]
    [TestCase("SongSelectScene",false,false,false,true)]
    [TestCase("StoryScene",false,false,false,true)]
    [TestCase("Mouse",false,false,false,false)]
    [TestCase("Mouse",true,false,false,true)]
    [TestCase("Mouse",false,false,true,true)]
    [TestCase("Tutorial",false,false,false,false)]
    [TestCase("Tutorial",false,true,false,true)]
    public void MenuClickEffectsNeverSubstituteForRhythmJudgement(string scene,bool pause,bool dialogue,bool result,bool expected)
    {
        Assert.AreEqual(expected,Call(Resolve("RuruMenuClickFX"),"AllowsScene",scene,pause,dialogue,result));
    }

    [Test]
    public void MenuInputGateRejectsSameFrameAndRapidReentry()
    {
        var gate=Activator.CreateInstance(Resolve("RuruMenuInputGate"));
        var accept=gate.GetType().GetMethod("TryAccept",new[]{typeof(float),typeof(int),typeof(float)});
        Assert.IsTrue((bool)accept.Invoke(gate,new object[]{10f,100,.25f}));
        Assert.IsFalse((bool)accept.Invoke(gate,new object[]{10.5f,100,.25f}));
        Assert.IsFalse((bool)accept.Invoke(gate,new object[]{10.1f,101,.25f}));
        Assert.IsTrue((bool)accept.Invoke(gate,new object[]{10.25f,102,.25f}));
    }

    [TestCase("H","H",36f)]
    [TestCase("ESC","Esc",58f)]
    [TestCase("ENTER","Enter",86f)]
    public void DialogueKeycapsFitCompleteShortcutWithoutEllipsis(string key,string shown,float minimumWidth)
    {
        var host=new UnityEngine.GameObject("KeycapTest",typeof(UnityEngine.RectTransform),
            typeof(UnityEngine.UI.Image),typeof(UnityEngine.UI.Button));
        try
        {
            var caption=new UnityEngine.GameObject("Caption",typeof(UnityEngine.RectTransform),
                typeof(TMPro.TextMeshProUGUI));
            caption.transform.SetParent(host.transform,false);
            var label=caption.GetComponent<TMPro.TextMeshProUGUI>();
            label.fontSize=24f;
            label.fontSizeMax=24f;
            var button=host.GetComponent<UnityEngine.UI.Button>();
            Call(Resolve("RuruDialogueLayout"),"AddShortcutHint",button,label,key);
            var cap=host.transform.Find("ShortcutKey");
            Assert.IsNotNull(cap);
            var face=cap.GetComponent<UnityEngine.UI.Image>();
            var text=cap.Find("Key").GetComponent<TMPro.TMP_Text>();
            var rect=(UnityEngine.RectTransform)cap;
            Assert.GreaterOrEqual(rect.sizeDelta.x,minimumWidth);
            Assert.AreEqual(32f,rect.sizeDelta.y,.001f);
            Assert.IsNotNull(face.sprite);
            Assert.AreEqual(UnityEngine.UI.Image.Type.Sliced,face.type);
            Assert.IsNull(cap.GetComponent<UnityEngine.UI.Outline>());
            Assert.AreEqual(1f,face.color.a);
            Assert.Less(face.color.grayscale,.35f);
            Assert.Greater(text.color.grayscale,.8f);
            Assert.AreEqual(shown,text.text);
            Assert.AreEqual(TMPro.TextOverflowModes.Overflow,text.overflowMode);
            Assert.GreaterOrEqual(rect.sizeDelta.x,text.GetPreferredValues(shown).x+12f);
            Assert.IsFalse(face.raycastTarget);
            Assert.IsFalse(text.raycastTarget);
            Call(Resolve("RuruDialogueLayout"),"AddShortcutHint",button,label,key);
            Assert.AreEqual(2,host.transform.childCount);
        }
        finally{UnityEngine.Object.DestroyImmediate(host);}
    }

    [Test]
    public void DialogueModalHidesAndRestoresUnderlyingPanel()
    {
        var stage=new UnityEngine.GameObject("DialogueStage",typeof(UnityEngine.RectTransform));
        try
        {
            Type layout=Resolve("RuruDialogueLayout");
            object[] buildArgs={stage.transform,null,null};
            var panel=(UnityEngine.RectTransform)layout.GetMethod("Build").Invoke(null,buildArgs);
            var tools=Activator.CreateInstance(Resolve("RuruDialogueTools"),
                new object[]{panel,null,null,null});
            var group=panel.GetComponent<UnityEngine.CanvasGroup>();
            group.alpha=.72f;
            group.interactable=true;
            group.blocksRaycasts=true;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            tools.GetType().GetMethod("HideDialogueForModal",flags).Invoke(tools,null);
            Assert.AreEqual(0f,group.alpha);
            Assert.IsFalse(group.interactable);
            Assert.IsFalse(group.blocksRaycasts);
            tools.GetType().GetMethod("RestoreDialogueAfterModal",flags).Invoke(tools,null);
            Assert.AreEqual(.72f,group.alpha,.0001f);
            Assert.IsTrue(group.interactable);
            Assert.IsTrue(group.blocksRaycasts);
        }
        finally{UnityEngine.Object.DestroyImmediate(stage);}
    }

    [Test]
    public void TutorialGuideKeepsOneTextColumnAcrossAllChapters()
    {
        var type=Resolve("MouseTutorialController");
        Assert.AreEqual(.29f,(float)type.GetField("PracticeGuideTextStart").GetRawConstantValue(),.0001f);
    }

    [Test]
    public void DialogueHistoryResetsBetweenStorySections()
    {
        var stage=new UnityEngine.GameObject("HistorySectionTest",typeof(UnityEngine.RectTransform));
        try
        {
            Type layout=Resolve("RuruDialogueLayout");
            object[] buildArgs={stage.transform,null,null};
            var panel=(UnityEngine.RectTransform)layout.GetMethod("Build").Invoke(null,buildArgs);
            Type type=Resolve("RuruDialogueTools");
            var tools=Activator.CreateInstance(type,new object[]{panel,null,null,null});
            var record=type.GetMethod("Record");
            var reset=type.GetMethod("BeginHistorySection");
            var history=(System.Collections.IList)type.GetField("history",
                BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tools);
            record.Invoke(tools,new object[]{"루루","오늘은 세 곡만 하고 자야지."});
            Assert.AreEqual(1,history.Count);
            reset.Invoke(tools,null);
            Assert.AreEqual(0,history.Count);
            record.Invoke(tools,new object[]{"피노","됐다! 이상 반응이 잠잠해졌어."});
            Assert.AreEqual(1,history.Count);
            StringAssert.StartsWith("피노",(string)history[0]);
            StringAssert.DoesNotContain("오늘은 세 곡만",(string)history[0]);
        }
        finally{UnityEngine.Object.DestroyImmediate(stage);}
    }

    [TestCase("BOOTBEAT","시작의 박동")]
    [TestCase("Cotton Pulse","솜결의 맥박")]
    [TestCase("Pop'n Dash","톡톡 튀는 질주")]
    [TestCase("Oddbeat Shuffle","엇박자의 춤")]
    [TestCase("Full-Band Hit","합주의 일격")]
    [TestCase("Fleeting Melody","찰나의 연주")]
    [TestCase("첫 접속","첫 접속")]
    [TestCase("Lemon Soda","레몬 소다")]
    [TestCase("새로운 한국어 곡","새로운 한국어 곡")]
    public void SharedSongTitleKeepsKoreanDisplayWithoutChangingChartData(string raw,string expected)
    {
        var type=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartAsset");
        var chart=UnityEngine.ScriptableObject.CreateInstance(type);
        try
        {
            type.GetField("displayTitle").SetValue(chart,raw);
            object korean=Enum.Parse(Resolve("SongSelectLanguage"),"Korean");
            Assert.AreEqual(expected,Call(Resolve("SongSelectLocalization"),"DisplayChartTitle",korean,chart));
            Assert.AreEqual(expected,Call(Resolve("MouseModeSongSelection"),"DisplayTitle",chart));
            Assert.AreEqual(raw,type.GetField("displayTitle").GetValue(chart));
        }
        finally{UnityEngine.Object.DestroyImmediate(chart);}
    }

    [Test]
    public void RealNotesHaveDedicatedEventSeparateFromEmptyClickFeedback()
    {
        Type player = Resolve(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        Assert.IsNotNull(player.GetEvent("ChartNoteJudged",
            BindingFlags.Public | BindingFlags.Instance));
        Assert.IsNotNull(player.GetEvent("Judged",
            BindingFlags.Public | BindingFlags.Instance));
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void MenuClickPoolRepairsMissingSlotRootOrImage(int damage)
    {
        Type type=Resolve("RuruMenuClickFX");
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var host=new UnityEngine.GameObject("MenuClickPoolRegression",
            typeof(UnityEngine.RectTransform),typeof(UnityEngine.Canvas));
        try
        {
            var fx=host.AddComponent(type);
            var ensure=type.GetMethod("EnsurePulse",flags);
            var show=type.GetMethod("ShowAtScreenPoint");
            var slots=(Array)type.GetField("pulses",flags).GetValue(fx);
            Assert.IsNotNull(ensure);Assert.IsNotNull(show);
            object original=ensure.Invoke(fx,new object[]{0});
            Assert.IsNotNull(original);
            var pulseType=original.GetType();
            var rootField=pulseType.GetField("root");
            var originalRoot=(UnityEngine.RectTransform)rootField.GetValue(original);
            Assert.IsNotNull(originalRoot);
            if(damage==0)
            {
                UnityEngine.Object.DestroyImmediate(originalRoot.gameObject);
                slots.SetValue(null,0);
            }
            else if(damage==1)
                UnityEngine.Object.DestroyImmediate(originalRoot.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(originalRoot.Find("Ring").gameObject);
            type.GetField("next",flags).SetValue(fx,0);
            UnityEngine.Canvas.ForceUpdateCanvases();
            var point=new UnityEngine.Vector2(UnityEngine.Screen.width*.5f,
                UnityEngine.Screen.height*.5f);
            show.Invoke(fx,new object[]{point,true});
            var repaired=slots.GetValue(0);
            Assert.IsNotNull(repaired);
            Assert.AreNotSame(original,repaired,"A damaged slot must be rebuilt, not skipped.");
            var root=(UnityEngine.RectTransform)rootField.GetValue(repaired);
            Assert.IsTrue(root!=null);
            Assert.AreSame(host.transform,root.parent);
            Assert.AreEqual(9,root.childCount);
            Assert.IsTrue(root.gameObject.activeSelf);
            for(int i=0;i<16;i++)show.Invoke(fx,new object[]{point,i%2==0});
            Assert.AreEqual(8,host.transform.childCount,"A recovered pool must remain bounded.");
            type.GetMethod("Clear",flags).Invoke(fx,null);
            foreach(UnityEngine.Transform child in host.transform)
                Assert.IsFalse(child.gameObject.activeSelf);
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void NewTransitionCoverAndRealLayerMotionHaveExactEndpoints(bool effects)
    {
        var type=Resolve("SceneLoadingTransition");
        Assert.AreEqual(0f,(float)Call(type,"CoverOpacity",0f,false,effects),.0001f);
        Assert.AreEqual(1f,(float)Call(type,"CoverOpacity",1f,false,effects),.0001f);
        Assert.AreEqual(1f,(float)Call(type,"CoverOpacity",0f,true,effects),.0001f);
        Assert.AreEqual(0f,(float)Call(type,"CoverOpacity",1f,true,effects),.0001f);
        float previous=0f;
        for(int j=0;j<=20;j++)
        {
            float t=j/20f;
            float next=(float)Call(type,"CoverOpacity",t,false,effects);
            Assert.GreaterOrEqual(next,previous);
            previous=next;
        }
        foreach(float delay in new[]{0f,.13f,.20f,.25f})
        {
            Assert.AreEqual(0f,(float)Call(type,"LayerProgress",0f,delay),.0001f);
            Assert.AreEqual(1f,(float)Call(type,"LayerProgress",1f,delay),.0001f);
        }
        float near=(float)Call(type,"LayerDelay",new UnityEngine.Vector2(.8f,.25f),new UnityEngine.Vector2(.8f,.25f));
        float far=(float)Call(type,"LayerDelay",new UnityEngine.Vector2(.1f,.75f),new UnityEngine.Vector2(.8f,.25f));
        Assert.Less(near,far);
    }

    [TestCase("TransitionPrint_Main")]
    [TestCase("TransitionPrint_Accent")]
    public void DedicatedTransitionGraphicImportsAtAuthoredResolution(string name)
    {
        var texture=UnityEngine.Resources.Load<UnityEngine.Texture2D>("RuruArt/UI/"+name);
        Assert.IsNotNull(texture);
        Assert.AreEqual(2560,texture.width);
        Assert.AreEqual(1440,texture.height);
    }

    [Test]
    public void LocalStrikeCoreHoldsBrieflyAndDissolvesAtEndpoint()
    {
        var type=Resolve("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer");
        float duration=.106f;
        Assert.AreEqual(1f,(float)Call(type,"StrikeCoreFade",0f,duration),.0001f);
        Assert.AreEqual(1f,(float)Call(type,"StrikeCoreFade",1f/60f,duration),.0001f);
        float previous=1f;
        for(int j=0;j<=100;j++)
        {
            float value=(float)Call(type,"StrikeCoreFade",duration*j/100f,duration);
            Assert.That(value,Is.InRange(0f,1f));
            Assert.LessOrEqual(value,previous+.0001f);
            previous=value;
        }
        Assert.AreEqual(0f,(float)Call(type,"StrikeCoreFade",duration,duration),.0001f);
    }

    [Test]
    public void VirusLifecycleArrivesBeforeFireAndLeavesOnlyAfterLastRelease()
    {
        Type type=Resolve("MouseEnemy01TelegraphUI");
        UnityEngine.Vector2 Sample(double now,double appear=0d,double fire=1d)
        {
            return (UnityEngine.Vector2)Call(type,"LifecycleMotion",now,appear,fire,
                2d,2.4d,.34f,.32f,80f,70f);
        }
        var start=Sample(0d);
        Assert.AreEqual(0f,start.x,.0001f);
        Assert.AreEqual(80f,start.y,.0001f);
        var mid=Sample(.17d);
        Assert.That(mid.x,Is.InRange(.1f,.9f));
        Assert.Greater(mid.y,0f);
        foreach(double now in new[]{.34d,1d,2d})
        {
            Assert.AreEqual(1f,Sample(now).x,.0001f);
            Assert.AreEqual(0f,Sample(now).y,.0001f);
        }
        var departure=Sample(2.24d);
        Assert.That(departure.x,Is.InRange(.1f,.9f));
        Assert.Greater(departure.y,0f);
        Assert.AreEqual(0f,Sample(2.4d).x,.0001f);
        Assert.AreEqual(70f,Sample(2.4d).y,.0001f);
        // A release at music start must not be postponed or hidden.
        Assert.AreEqual(1f,Sample(0d,0d,0d).x,.0001f);
        Assert.AreEqual(0f,Sample(0d,0d,0d).y,.0001f);
    }

    [Test]
    public void VirusAttackPulseUsesRealVolleyTimesAndDoesNotAccumulate()
    {
        Type type=Resolve("MouseEnemy01TelegraphUI");
        double[] shots={1d,1.08d,2d};
        UnityEngine.Vector2 Sample(double now)
        {
            return (UnityEngine.Vector2)Call(type,"AttackMotion",now,shots,.13f,.16f,.20f,true);
        }
        Assert.AreEqual(UnityEngine.Vector2.one,Sample(.5d));
        Assert.Less(Sample(.95d).x,1f);
        Assert.AreEqual(1.20f,Sample(1d).x,.0001f);
        Assert.AreEqual(1.20f,Sample(1.08d).x,.0001f);
        Assert.Less(Sample(1.17d).x,1f);
        Assert.AreEqual(UnityEngine.Vector2.one,Sample(1.5d));
        Assert.AreEqual(1.20f,Sample(2d).x,.0001f);
        Assert.AreEqual(UnityEngine.Vector2.one,Sample(2.2d));
    }

    [Test]
    public void VirusDepartureFadeTravelsFromBottomToTop()
    {
        var type=Resolve("MouseEnemyDepartureImage");
        float Alpha(float y,float progress)
        {
            return (float)Call(type,"DepartureAlpha",y,progress);
        }
        for(int i=0;i<=10;i++)
        {
            float y=i/10f;
            Assert.AreEqual(1f,Alpha(y,0f),.0001f);
            Assert.AreEqual(0f,Alpha(y,1f),.0001f);
        }
        Assert.AreEqual(0f,Alpha(.10f,.5f),.0001f);
        Assert.That(Alpha(.50f,.5f),Is.InRange(.1f,.9f));
        Assert.AreEqual(1f,Alpha(.90f,.5f),.0001f);
        for(int i=0;i<10;i++)
            Assert.LessOrEqual(Alpha(i/10f,.5f),Alpha((i+1)/10f,.5f));
    }
    [Test]
    public void PinoHitTintPreservesOriginalColorsAndFadesWithoutAlphaChange()
    {
        var type=Resolve("PinoHitFeedback");
        var original=new UnityEngine.Color(.8f,.7f,.6f,.4f);
        var red=new UnityEngine.Color(1f,.22f,.28f,1f);
        UnityEngine.Color At(float time,float strength=.25f)=>
            (UnityEngine.Color)Call(type,"HitTintAt",original,red,strength,time,.12f);
        var first=At(0f);
        Assert.AreEqual(original.r,first.r,.0001f);
        Assert.AreEqual(original.g*.805f,first.g,.0001f);
        Assert.AreEqual(original.b*.82f,first.b,.0001f);
        Assert.AreEqual(original.a,first.a,.0001f);
        Assert.AreEqual(first,At(0f,1f));
        var middle=At(.06f);
        Assert.Greater(middle.g,first.g);
        Assert.Less(middle.g,original.g);
        Assert.Greater(middle.b,first.b);
        Assert.AreEqual(original.a,middle.a,.0001f);
        Assert.AreEqual(original,At(.12f));
        Assert.AreEqual(original,At(.2f));
        Assert.AreEqual(original,At(0f,0f));
    }
}
