using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Regression guards for rhythm-first barrage variety. This is a deterministic
/// geometry check; Play Mode and human mouse-play testing are still required.
/// </summary>
public sealed class MouseBulletMotifVarietyTests
{
    private static readonly string[] NewMotifs =
    {
        "mix_arc", "mix_cross", "mix_gate", "mix_sweep",
        "mix_echo", "mix_comet", "mix_ribbon"
    };

    private static Type PatternType
    {
        get
        {
            Type value = Type.GetType(
                "MouseModeBulletPatternLibrary, Assembly-CSharp");
            Assert.IsNotNull(value, "Shared bullet pattern library must compile.");
            return value;
        }
    }

    [Test]
    public void AuthoredWaveOffsetsPreserveVolleyGeometryAndRejectInvalidSchedule()
    {
        var generate=PatternType.GetMethod("Generate");
        var apply=PatternType.GetMethod("ApplyAuthoredWaveTiming");
        string id="mix_arc|choreo=1|shape=2|waves=3|lanes=7|cadence=2|flight=4.5|source=0.5";
        var original=(IList)generate.Invoke(null,new object[]{id});
        var adjusted=(IList)generate.Invoke(null,new object[]{id});
        Assert.IsFalse((bool)apply.Invoke(null,new object[]{id+"|wavesync=0,0",adjusted}));
        for(int i=0;i<original.Count;i++)Assert.AreEqual(original[i],adjusted[i]);
        Assert.IsTrue((bool)apply.Invoke(null,new object[]{id+"|wavesync=0,0.125,-0.125",adjusted}));
        var field=original[0].GetType().GetField("atBeat");
        for(int i=0;i<original.Count;i++)
        {
            float before=(float)field.GetValue(original[i]);
            float after=(float)field.GetValue(adjusted[i]);
            Assert.AreEqual(before+(before==0f?0f:before==2f?.125f:-.125f),after,.0001f);
            object restored=adjusted[i];
            field.SetValue(restored,before);
            Assert.AreEqual(original[i],restored,"Only release timing may change.");
        }
    }

    [Test]
    public void RhythmFocusReliefPreservesEveryReleaseAndExistingTrajectory()
    {
        var generate=PatternType.GetMethod("GenerateForChart",BindingFlags.Public|BindingFlags.Static);
        var lead=PatternType.GetMethod("FirstRiskCrossingBeat",BindingFlags.Public|BindingFlags.Static);
        string id="mix_arc|choreo=1|shape=0|waves=3|lanes=9|cadence=2|flight=4.5|source=0.5|mass=2.1|wavesync=0,0.125,-0.125";
        var original=(IList)generate.Invoke(null,new object[]{id,16f,null});
        var adjusted=(IList)generate.Invoke(null,new object[]{id+"|relief=0.35",16f,null});
        Assert.Greater(adjusted.Count,0);
        Assert.Less(adjusted.Count,original.Count);
        var field=original[0].GetType().GetField("atBeat");
        var before=new HashSet<float>();var after=new HashSet<float>();
        foreach(object shot in original)before.Add((float)field.GetValue(shot));
        foreach(object shot in adjusted)
        {
            Assert.IsTrue(original.Contains(shot),"Relief cannot create a new hazard or move a shot.");
            after.Add((float)field.GetValue(shot));
        }
        Assert.IsTrue(before.SetEquals(after),"No musical release may disappear.");
        Assert.AreEqual((float)lead.Invoke(null,new object[]{id}),
            (float)lead.Invoke(null,new object[]{id+"|relief=0.35"}),.0001f);
    }

    [Test]
    public void DenseMusicalCurtainKeepsReleaseTimesAndOpensActualGap()
    {
        var generate=PatternType.GetMethod("Generate");
        string id="mix_cross|choreo=1|shape=0|waves=4|lanes=9|flight=4|cadence=1.5|source=0.5";
        var before=(IList)generate.Invoke(null,new object[]{id});
        var after=(IList)generate.Invoke(null,new object[]{id+"|mass=2.1"});
        Assert.Greater(after.Count,before.Count*1.5f);
        var type=after[0].GetType();
        var pos=PatternType.GetMethod("Position");
        var beats=new HashSet<float>();
        foreach(object item in before)beats.Add((float)type.GetField("atBeat").GetValue(item));
        float lo=1f,hi=0f;
        foreach(object item in after)
        {
            float beat=(float)type.GetField("atBeat").GetValue(item);
            Assert.IsTrue(beats.Contains(beat));
            if(beat!=0f)continue;
            var v=(Vector2)pos.Invoke(null,new object[]{item,4f,1800f,900f});
            float x=v.x/1800f+.5f;
            lo=Mathf.Min(lo,x);hi=Mathf.Max(hi,x);
            Assert.IsFalse(x>.18f&&x<.43f,"Authored three-lane opening must not be filled.");
        }
        Assert.Less(lo,.05f);Assert.Greater(hi,.95f);
        var graphic=Type.GetType("RuruBarrageLaunchGraphic, Assembly-CSharp");
        Assert.IsNotNull(graphic);
        var cue=graphic.GetMethod("CueCenter");
        var origin=new Vector2(50f,200f);
        Assert.AreEqual(origin,(Vector2)cue.Invoke(null,new object[]{origin,Vector2.down,true}));
        Assert.Less(Vector2.Distance(origin,(Vector2)cue.Invoke(null,new object[]{origin,Vector2.down,false})),44f);
    }

    [Test]
    public void BombArrivalHasArmingTimeAndNoCoinSizedBody()
    {
        var graphic=Type.GetType("RuruBombTelegraphGraphic, Assembly-CSharp");
        Assert.IsNotNull(graphic);
        var travel=graphic.GetMethod("FlightProgress");
        var armed=graphic.GetMethod("ArmedProgress");
        var diameter=graphic.GetMethod("BombSize");
        var sample=graphic.GetMethod("BombSample");
        Assert.AreEqual(0f,(float)travel.Invoke(null,new object[]{0f,.6f}),.001f);
        Assert.AreEqual(1f,(float)travel.Invoke(null,new object[]{.6f,.6f}),.001f);
        Assert.AreEqual(1f,(float)travel.Invoke(null,new object[]{.78f,1f}),.001f);
        Assert.AreEqual(0f,(float)armed.Invoke(null,new object[]{.4f,.6f}),.001f);
        Assert.AreEqual(.5f,(float)armed.Invoke(null,new object[]{.8f,.6f}),.001f);
        Assert.AreEqual(1f,(float)armed.Invoke(null,new object[]{1f,1f}),.001f);
        Assert.Greater((float)diameter.Invoke(null,new object[]{34f}),80f);
        Assert.AreEqual(0f,((Color)sample.Invoke(null,new object[]{.99f,.99f})).a,.001f);
        Assert.AreEqual(1f,((Color)sample.Invoke(null,new object[]{0f,-.09f})).a,.001f);
        Assert.Greater(((Color)sample.Invoke(null,new object[]{0f,.85f})).a,.9f);
    }

    [Test]
    public void LaserEnergySurfaceAndSmoothShoulderAreContinuous()
    {
        var graphic=Type.GetType("RuruLaserSweepWarning, Assembly-CSharp");
        Assert.IsNotNull(graphic);
        var profile=graphic.GetMethod("HalfWidthAt");
        var flare=graphic.GetMethod("FlareLength");
        var sample=graphic.GetMethod("EnergySample");
        float distance=(float)flare.Invoke(null,new object[]{600f,1200f});
        float At(float x)=>(float)profile.Invoke(null,new object[]{600f,1200f,x});
        Assert.AreEqual(11f,At(0f),.001f);
        Assert.AreEqual(300f,At(distance),.001f);
        Assert.AreEqual(300f,At(distance+30f),.001f);
        Assert.Less(At(distance)-At(distance-1f),.3f);
        Assert.Greater(At(distance*.5f),200f);
        Color a=(Color)sample.Invoke(null,new object[]{.35f,0f});
        Color b=(Color)sample.Invoke(null,new object[]{.35f,1f});
        Assert.AreEqual(a.r,b.r,.0001f);
        Assert.AreEqual(a.g,b.g,.0001f);
        Assert.AreEqual(a.b,b.b,.0001f);
        Assert.AreEqual(a.a,b.a,.0001f);
        Color middle=(Color)sample.Invoke(null,new object[]{0f,.35f});
        Color outer=(Color)sample.Invoke(null,new object[]{1f,.35f});
        Assert.Greater(middle.a,.85f);
        Assert.AreEqual(0f,outer.a,.001f);
    }

    [TestCase(-70f)]
    [TestCase(-24f)]
    [TestCase(0f)]
    [TestCase(24f)]
    [TestCase(70f)]
    public void FullWidthLaserCapCannotStopWithinViewport(float degrees)
    {
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        var exit=director.GetMethod("FullWidthLaserExit");
        Assert.IsNotNull(exit);
        var rect=new Rect(-900f,-500f,1800f,1000f);
        float angle=degrees*Mathf.Deg2Rad;
        var direction=new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
        var normal=new Vector2(-direction.y,direction.x);
        foreach(float width in new[]{100f,630f,900f})
        {
            var end=(Vector2)exit.Invoke(null,new object[]{rect,new Vector2(0f,350f),direction,width});
            for(int i=0;i<=20;i++)
                Assert.IsFalse(rect.Contains(end+normal*width*(i/20f-.5f)));
        }
    }

    [Test]
    public void WideLaserFlareMatchesCollisionInsteadOfInvisibleRectangle()
    {
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        var contact=director.GetMethod("TaperedBeamContact");
        Assert.IsNotNull(contact);
        var origin=Vector2.zero;
        var end=new Vector2(0f,-900f);
        bool Hits(Vector2 point)=>(bool)contact.Invoke(null,new object[]{origin,end,400f,point,point,5f});
        Assert.IsFalse(Hits(new Vector2(120f,-5f)));
        Assert.IsTrue(Hits(new Vector2(0f,-5f)));
        Assert.IsTrue(Hits(new Vector2(120f,-400f)));
        Assert.IsFalse(Hits(new Vector2(220f,-400f)));
        Assert.IsTrue((bool)contact.Invoke(null,new object[]{origin,end,400f,
            new Vector2(-250f,-500f),new Vector2(250f,-500f),5f}));
    }

    [Test]
    public void PinoColliderOffsetFollowsRuntimePivotWithoutChangingAuthoredCenter()
    {
        var type=Type.GetType("PinoMouseCursorUI, Assembly-CSharp");
        Assert.IsNotNull(type);
        var rebase=type.GetMethod("RebaseHitboxOffset");
        Assert.IsNotNull(rebase);
        Vector2 Rebase(Vector2 offset,Vector2 oldCenter,Vector2 newCenter)=>
            (Vector2)rebase.Invoke(null,new object[]{offset,oldCenter,newCenter});
        var authored=new Vector2(-30f,-42.39f);
        var corrected=Rebase(authored,new Vector2(-30f,-40f),Vector2.zero);
        Assert.AreEqual(0f,corrected.x,.0001f);
        Assert.AreEqual(-2.39f,corrected.y,.0001f);
        Assert.AreEqual(corrected,Rebase(corrected,Vector2.zero,Vector2.zero));
        Assert.AreEqual(new Vector2(4f,-3f),
            Rebase(new Vector2(-26f,-43f),new Vector2(-30f,-40f),Vector2.zero));
    }

    [Test]
    public void LiveFullWidthLaserUsesOnlyPinoRadiusBeyondVisibleBeam()
    {
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(director);
        var contact=director.GetMethod("SweptFullWidthLaserContact");
        Assert.IsNotNull(contact);
        Rect viewport=new Rect(-900f,-500f,1800f,1000f);
        Vector2 origin=new Vector2(0f,300f);
        bool Hits(float x,float y)
        {
            Vector2 p=new Vector2(x,y);
            return (bool)contact.Invoke(null,new object[]{viewport,origin,0f,0f,p,p,7f,400f});
        }
        Assert.IsTrue(Hits(206f,-300f));
        Assert.IsFalse(Hits(208f,-300f));
        Assert.IsFalse(Hits(120f,295f));
        Assert.IsTrue(Hits(0f,295f));
    }

    [Test]
    public void SweepingLaserTracksBothDirectionAndMovingCollision()
    {
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        var parse=director.GetMethod("ParseAttack");
        var encode=director.GetMethod("EncodeAttack");
        var spec=parse.Invoke(null,new object[]{"laser|angle=-50|sweep=100|width=0.30"});
        Assert.AreEqual(.30f,(float)spec.GetType().GetField("width").GetValue(spec),.001f);
        StringAssert.Contains("sweep=100",(string)encode.Invoke(null,new[]{spec}));
        var angle=director.GetMethod("LaserAngleAtProgress");
        Assert.AreEqual(0f,(float)angle.Invoke(null,new object[]{-50f,100f,.5f}),.001f);
        var contact=director.GetMethod("SweptLaserContact");
        Rect field=new Rect(-900f,-500f,1800f,1000f);
        Vector2 origin=new Vector2(0f,300f),pino=new Vector2(0f,-200f);
        Assert.AreEqual(true,contact.Invoke(null,new object[]{field,origin,-50f,50f,pino,pino,10f}));
        Assert.AreEqual(false,contact.Invoke(null,new object[]{field,origin,-50f,-40f,pino,pino,10f}));
        Assert.AreEqual(true,contact.Invoke(null,new object[]{field,origin,0f,0f,new Vector2(-100f,-200f),new Vector2(100f,-200f),10f}));
    }

    [Test]
    public void ChargeFanHasContinuousDistanceAndAdvanceWarning()
    {
        var pellets=(IList)PatternType.GetMethod("Generate").Invoke(null,new object[]{"adv_chargefan|boost=2.5|warn=1.1|slow=0.05|fast=0.25"});
        Assert.Greater(pellets.Count,0);
        object pellet=pellets[0];
        var pos=PatternType.GetMethod("Position");
        var warn=PatternType.GetMethod("ChargeWarningProgress");
        Vector2 At(float beat)=>(Vector2)pos.Invoke(null,new object[]{pellet,beat,1800f,900f});
        Assert.AreEqual(0f,(float)warn.Invoke(null,new object[]{pellet,1f}),.001f);
        Assert.Greater((float)warn.Invoke(null,new object[]{pellet,2f}),.3f);
        Assert.AreEqual(1f,(float)warn.Invoke(null,new object[]{pellet,2.5f}),.001f);
        Assert.AreEqual(45f,Vector2.Distance(At(1.5f),At(2.5f)),.01f);
        Assert.AreEqual(225f,Vector2.Distance(At(2.5f),At(3.5f)),.01f);
        Assert.Less(Vector2.Distance(At(2.499f),At(2.501f)),.3f);
    }

    [Test]
    public void LaserSourceMatchesEnemyChoreographyAndResidualFades()
    {
        var director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(director);
        var source=director.GetMethod("LaserSourceNormalized");
        var residual=director.GetMethod("LaserResidualAlpha");
        Assert.IsNotNull(source);
        Assert.IsNotNull(residual);
        var y=(float)PatternType.GetField("ChoreographySourceY").GetValue(null);
        foreach(float x in new[]{.14f,.5f,.86f})
        {
            var v=(Vector2)source.Invoke(null,new object[]{x});
            Assert.AreEqual(x,v.x,.00001f);
            Assert.AreEqual(y,v.y,.00001f);
            Assert.Greater(v.y,.10f,"Beam originates inside the playfield, not at the top edge.");
        }
        float previous=1f;
        for(int i=0;i<=100;i++)
        {
            float a=(float)residual.Invoke(null,new object[]{i/100f});
            Assert.That(a,Is.InRange(0f,1f));
            Assert.LessOrEqual(a,previous+.00001f);
            previous=a;
        }
        Assert.AreEqual(0f,previous,.00001f);
    }

    [Test]
    public void ProjectileExitUsesVisibleViewportRatherThanInsetChartBounds()
    {
        Type director=Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(director);
        var visible=director.GetMethod("ProjectileIntersectsViewport");
        var rayExit=director.GetMethod("ProjectileRayExit");
        Assert.IsNotNull(visible);
        Assert.IsNotNull(rayExit);
        // Mouse scene at 1920x1080: BulletLayer centered 34.36px below
        // the canvas center and inset 127.46px horizontally / 220.74px vertically.
        var viewport=Rect.MinMaxRect(-961.06836f,-505.63538f,958.93164f,574.36462f);
        const float extent=20f;
        foreach(var center in new[]{new Vector2(920f,0f),new Vector2(0f,-480f),
            new Vector2(0f,550f),new Vector2(-930f,0f),
            new Vector2(0f,viewport.yMin-extent+1f)})
            Assert.AreEqual(true,visible.Invoke(null,new object[]{viewport,center,extent}));
        foreach(var center in new[]{new Vector2(0f,viewport.yMin-extent-1f),
            new Vector2(viewport.xMax+extent+1f,0f),
            new Vector2(viewport.xMin-extent-1f,0f),new Vector2(0f,viewport.yMax+extent+1f)})
            Assert.AreEqual(false,visible.Invoke(null,new object[]{viewport,center,extent}));
        var origin=new Vector2(0f,400f);
        Vector2 bottom=(Vector2)rayExit.Invoke(null,new object[]{viewport,origin,Vector2.down});
        Assert.AreEqual(viewport.yMin,bottom.y,.001f);
        Vector2 side=(Vector2)rayExit.Invoke(null,new object[]{viewport,origin,new Vector2(1f,-.1f)});
        Assert.AreEqual(viewport.xMax,side.x,.001f);
        Vector2 left=(Vector2)rayExit.Invoke(null,new object[]{viewport,origin,new Vector2(-1f,-.1f)});
        Assert.AreEqual(viewport.xMin,left.x,.001f);
    }

    [Test]
    public void EveryNewMotifHasReadableDensityAndFullWidthCoverage()
    {
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);

        foreach (string id in NewMotifs)
        {
            IEnumerable shots = generate.Invoke(null,
                new object[] { id }) as IEnumerable;
            Assert.IsNotNull(shots, "Missing generated barrage: " + id);
            int count = 0;
            float left = float.MaxValue;
            float right = float.MinValue;
            foreach (object shot in shots)
            {
                Type type = shot.GetType();
                Vector2 origin = (Vector2)type.GetField("origin").GetValue(shot);
                float atBeat = (float)type.GetField("atBeat").GetValue(shot);
                float life = (float)type.GetField("lifeBeats").GetValue(shot);
                left = Mathf.Min(left, origin.x);
                right = Mathf.Max(right, origin.x);
                Assert.That(atBeat, Is.InRange(0f, 5.5f),
                    id + " should not continue firing into the next phrase.");
                Assert.That(life, Is.InRange(.5f, 12f),
                    id + " has an unreadable lifetime.");
                count++;
            }
            Assert.That(count, Is.InRange(9, 16),
                id + " must not use quantity as its only source of difficulty.");
            Assert.Greater(right - left, .36f,
                id + " piles bullets into one narrow corridor.");
        }
    }

    [Test]
    public void NewMotifsLeaveEscapeSpaceAtTheLowerRiskLine()
    {
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(position);
        foreach (string id in NewMotifs)
        {
            IEnumerable source = generate.Invoke(null, new object[] { id })
                as IEnumerable;
            var shots = new List<object>();
            foreach (object item in source) shots.Add(item);

            // 900 x 450 is an analytical stage, not the actual Unity layout.
            // Check every quarter-beat that at least six horizontal slots
            // remain unblocked. This does not prove a moving dodge route.
            for (float now = 0f; now <= 14f; now += .25f)
            {
                var centers = new List<Vector2>();
                foreach (object shot in shots)
                {
                    float start = (float)shot.GetType().GetField("atBeat")
                        .GetValue(shot);
                    float life = (float)shot.GetType().GetField("lifeBeats")
                        .GetValue(shot);
                    if (now < start || now > start + life) continue;
                    centers.Add((Vector2)position.Invoke(null,
                        new object[] { shot, now - start, 900f, 450f }));
                }

                int safeSlots = 0;
                for (int x = -400; x <= 400; x += 40)
                {
                    Vector2 pino = new Vector2(x, -100f);
                    bool blocked = false;
                    foreach (Vector2 bullet in centers)
                        if (Vector2.Distance(pino, bullet) < 24f)
                        {
                            blocked = true;
                            break;
                        }
                    if (!blocked) safeSlots++;
                }
                Assert.GreaterOrEqual(safeSlots, 6,
                    id + " has no readable open space at beat " + now);
            }
        }
    }

    [TestCase("pop_twinfan", 12)]
    [TestCase("pop_echo", 18)]
    [TestCase("pop_pendulum", 18)]
    [TestCase("pop_ribbon", 16)]
    [TestCase("pop_gate", 20)]
    [TestCase("pop_pinwheel", 24)]
    [TestCase("pop_aim", 15)]
    [TestCase("pop_pulse", 20)]
    [TestCase("pop_seedflower", 15)]
    public void PopSignatureMotifsRemainDistinctWithoutBulletSpam(
        string pattern, int expectedCount)
    {
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        IEnumerable pellets = generate.Invoke(null,
            new object[] { pattern }) as IEnumerable;
        Assert.IsNotNull(pellets);
        int count = 0;
        foreach (object pellet in pellets) count++;
        Assert.AreEqual(expectedCount, count,
            pattern + " should remain expressive without long crowded sprays.");
    }

    [Test]
    public void EncodedMotifSpreadAndDensitySurviveAttackParsing()
    {
        Type director = Type.GetType(
            "MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(director);
        MethodInfo parse = director.GetMethod("ParseAttack",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo encode = director.GetMethod("EncodeAttack",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(parse);
        Assert.IsNotNull(encode);
        string variant = "mix_arc|spread=1.25|density=0.70";
        object attack = parse.Invoke(null, new object[] { variant });
        string stored = (string)attack.GetType().GetField("legacyId")
            .GetValue(attack);
        Assert.AreEqual(variant, stored,
            "A chart's authored attack variation must reach game runtime.");
        Assert.AreEqual(variant,
            encode.Invoke(null, new[] { attack }),
            "Chart editor roundtrip must preserve artist-authored variations.");

        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        IEnumerable baseShots = generate.Invoke(null,
            new object[] { "mix_arc" }) as IEnumerable;
        IEnumerable variantShots = generate.Invoke(null,
            new object[] { variant }) as IEnumerable;
        int baseline = 0;
        int reduced = 0;
        float outerBase = 0f;
        float outerVariant = 0f;
        foreach (object bullet in baseShots)
        {
            baseline++;
            float x = ((Vector2)bullet.GetType().GetField("origin")
                .GetValue(bullet)).x;
            outerBase = Mathf.Max(outerBase, Mathf.Abs(x - .5f));
        }
        foreach (object bullet in variantShots)
        {
            reduced++;
            float x = ((Vector2)bullet.GetType().GetField("origin")
                .GetValue(bullet)).x;
            outerVariant = Mathf.Max(outerVariant, Mathf.Abs(x - .5f));
        }
        Assert.Less(reduced, baseline,
            "Encoded density did not reduce crowded shots.");
        Assert.Greater(outerVariant, outerBase,
            "Encoded spread did not widen the firing area.");
    }

    [Test]
    public void FullBandHitHasEightDistinctRhythmFirstBulletMotifs()
    {
        string[] ids = {
            "fh_beat", "fh_curtain", "fh_cross", "fh_gate",
            "fh_sweep", "fh_orbit", "fh_comet", "fh_finale"
        };
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(position);
        foreach (string id in ids)
        {
            IEnumerable source = generate.Invoke(null, new object[] { id }) as IEnumerable;
            Assert.IsNotNull(source, "Missing Full-Band Hit attack: " + id);
            var shots = new List<object>();
            foreach (object shot in source) shots.Add(shot);
            Assert.That(shots.Count, Is.InRange(6, 16), id + " bullet count");

            // A Pino standing in one place should still have several viable
            // x positions on the lower danger line as the volleys pass.
            // Static gaps alone do NOT establish a viable continuous path.
            for (float now = 0f; now <= 15f; now += .25f)
            {
                int safeSlots = 0;
                for (int x = -400; x <= 400; x += 40)
                {
                    bool blocked = false;
                    foreach (object pellet in shots)
                    {
                        Type pelletType = pellet.GetType();
                        float start = (float)pelletType.GetField("atBeat").GetValue(pellet);
                        float life = (float)pelletType.GetField("lifeBeats").GetValue(pellet);
                        if (now < start || now > start + life) continue;
                        Vector2 point = (Vector2)position.Invoke(null,
                            new object[] { pellet, now - start, 900f, 450f });
                        if (Vector2.Distance(new Vector2(x, -99f), point) < 27f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (!blocked) safeSlots++;
                }
                Assert.GreaterOrEqual(safeSlots, 5,
                    id + " closes the whole escape line at beat " + now);
            }
        }
    }

    [Test]
    public void FullBandHitPatternsHaveContinuousReachableEscapeRoutes()
    {
        // The actual Pino moves with Mouse X delta, at capped speed. This
        // conservative horizontal slice models safe consecutive positions,
        // not just an unconnected snapshot with empty lanes.
        string[] ids = {
            "fh_beat", "fh_curtain", "fh_cross", "fh_gate",
            "fh_sweep", "fh_orbit", "fh_comet", "fh_finale",
            "fh_gate|mirror=1"
        };
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        foreach (string id in ids)
        {
            IEnumerable source = generate.Invoke(null, new object[] { id }) as IEnumerable;
            var shots = new List<object>();
            foreach (object pellet in source) shots.Add(pellet);
            // 41 x positions, 20px apart on a 900x450 analytical stage.
            // One 20px move per quarter-beat is below the 900 UI px/s Pino
            // cap scaled to the actual 1792px-wide reference game area.
            bool[] reachable = new bool[41];
            reachable[20] = true; // Pino initially at centre
            for (float time = 0f; time <= 15f; time += .25f)
            {
                var bullets = new List<Vector2>();
                foreach (object shot in shots)
                {
                    Type t = shot.GetType();
                    float born = (float)t.GetField("atBeat").GetValue(shot);
                    float life = (float)t.GetField("lifeBeats").GetValue(shot);
                    if (time < born || time > born + life) continue;
                    bullets.Add((Vector2)position.Invoke(null,
                        new object[] { shot, time - born, 900f, 450f }));
                }
                var next = new bool[reachable.Length];
                bool canContinue = false;
                for (int i = 0; i < next.Length; i++)
                {
                    bool adjacent = reachable[i] ||
                        (i > 0 && reachable[i - 1]) ||
                        (i + 1 < next.Length && reachable[i + 1]);
                    if (!adjacent) continue;
                    Vector2 candidate = new Vector2(-400f + i * 20f, -99f);
                    bool safe = true;
                    foreach (Vector2 shot in bullets)
                        if (Vector2.Distance(candidate, shot) < 27f)
                        {
                            safe = false;
                            break;
                        }
                    if (!safe) continue;
                    next[i] = true;
                    canContinue = true;
                }
                Assert.IsTrue(canContinue,
                    id + " has no continuously reachable dodge corridor at " +
                    time + " beats.");
                reachable = next;
            }
        }
    }

    [Test]
    public void FullBandHitAttackMotifsCannotAllBeIgnoredAtCenter()
    {
        // Without a target, the previously-authored side fans could be
        // ignored by a Pino standing still at the exact starting position.
        // fh_curtain is intentionally a breather, so it may leave center safe.
        string[] pressureMotifs = {
            "fh_beat", "fh_cross", "fh_gate", "fh_sweep",
            "fh_orbit", "fh_comet", "fh_finale"
        };
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        foreach (string id in pressureMotifs)
        {
            IEnumerable source = generate.Invoke(null, new object[] { id }) as IEnumerable;
            bool threatensCenter = false;
            foreach (object shot in source)
            {
                Type type = shot.GetType();
                float born = (float)type.GetField("atBeat").GetValue(shot);
                float life = (float)type.GetField("lifeBeats").GetValue(shot);
                for (float time = born; time <= born + life; time += .05f)
                {
                    Vector2 point = (Vector2)position.Invoke(null,
                        new object[] { shot, time - born, 900f, 450f });
                    if (point.sqrMagnitude <= 24f * 24f)
                    {
                        threatensCenter = true;
                        break;
                    }
                }
                if (threatensCenter) break;
            }
            Assert.IsTrue(threatensCenter,
                id + " can be ignored completely while standing in the middle.");
        }
    }

    private struct TimedFullBandPellet
    {
        public object pellet;
        public double launch;
        public double end;
        public float secondsPerBeat;
        public float launchBeat;
    }

    private static float DistanceToSegmentForAudit(Vector2 point,
        Vector2 start, Vector2 end)
    {
        Vector2 delta = end - start;
        if (delta.sqrMagnitude < .00001f) return Vector2.Distance(point, start);
        float progress = Mathf.Clamp01(Vector2.Dot(point - start, delta) /
            delta.sqrMagnitude);
        return Vector2.Distance(point, start + progress * delta);
    }

    [Test]
    public void FullBandHitWholeSongKeepsAReachableHorizontalDodgeRoute()
    {
        // Chart-level check rather than independent motif snapshots. Use the
        // real authored attack order, BPM changes and computed risk-line
        // lead from the runtime. Pino rhythm clicks are location-independent.
        // A single horizontal risk-line route is only a conservative model:
        // it cannot replace Play Mode collision, vertical dodges, player
        // reaction time, input stress or audio verification.
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/FullBandHit_MOUSE.asset");
        Assert.IsNotNull(asset);
        FieldInfo dataField = asset.GetType().GetField("data");
        Assert.IsNotNull(dataField);
        object chart = dataField.GetValue(asset);
        Assert.IsNotNull(chart);

        Type timingType = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartTiming, Assembly-CSharp");
        Assert.IsNotNull(timingType);
        MethodInfo beatToSeconds = timingType.GetMethod("BeatToSeconds");
        MethodInfo secondsPerBeat = timingType.GetMethod("SecondsPerBeatAt");
        MethodInfo generate = PatternType.GetMethod("GenerateForChart",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(beatToSeconds);
        Assert.IsNotNull(secondsPerBeat);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(position);
        Type directorType = Type.GetType(
            "MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(directorType);
        MethodInfo exactBeat = directorType.GetMethod("ProjectileBeatAtTime",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(exactBeat);

        IEnumerable attacks = dataField.FieldType.GetField("attacks")
            .GetValue(chart) as IEnumerable;
        Assert.IsNotNull(attacks);
        var timeline = new List<TimedFullBandPellet>();
        int eventCount = 0;
        foreach (object attack in attacks)
        {
            Type type = attack.GetType();
            float beat = (float)type.GetField("beat").GetValue(attack);
            string id = (string)type.GetField("patternId").GetValue(attack);
            Assert.IsTrue(id.StartsWith("fh_", StringComparison.Ordinal));
            MethodInfo impactLead = PatternType.GetMethod(
                "FirstRiskCrossingBeat", BindingFlags.Public |
                BindingFlags.Static);
            Assert.IsNotNull(impactLead);
            float authoredLead = (float)impactLead.Invoke(
                null, new object[] { id });
            float approachBeats = Mathf.Min(authoredLead,
                Mathf.Max(0f, beat));
            float period = (float)(double)secondsPerBeat.Invoke(
                null, new object[] { chart, beat });
            IEnumerable bullets = generate.Invoke(
                null, new object[] { id, beat, chart }) as IEnumerable;
            Assert.IsNotNull(bullets);
            foreach (object pellet in bullets)
            {
                Type pelletType = pellet.GetType();
                float pelletBeat = (float)pelletType.GetField("atBeat")
                    .GetValue(pellet);
                float life = (float)pelletType.GetField("lifeBeats")
                    .GetValue(pellet);
                float launchBeat = beat + pelletBeat - approachBeats;
                double launch = (double)beatToSeconds.Invoke(
                    null, new object[] { chart, launchBeat });
                double end = (double)beatToSeconds.Invoke(
                    null, new object[] { chart, launchBeat + life });
                timeline.Add(new TimedFullBandPellet
                {
                    pellet = pellet, launch = launch, end = end,
                    secondsPerBeat = period, launchBeat = launchBeat
                });
            }
            eventCount++;
        }
        Assert.AreEqual(15, eventCount);
        Assert.Greater(timeline.Count, 90);

        // 900x450 normalized sample of the 1792px-wide reference stage.
        // maxMoveSpeed=900 UI units/s => about 452 analytical units/s.
        // At 0.10s per step, one 40px horizontal move is achievable.
        const float stageWidth = 900f;
        const float stageHeight = 450f;
        const float riskLineY = -99f;
        const float stepSeconds = .10f;
        const float conservativeHitRadius = 27f;
        bool[] reachable = new bool[21];
        reachable[10] = true;
        for (int frame = 0; frame <= 1310; frame++)
        {
            double now = frame * (double)stepSeconds;
            double previous = Math.Max(0d, now - stepSeconds);
            var current = new List<Vector2>();
            var former = new List<Vector2>();
            foreach (TimedFullBandPellet bullet in timeline)
            {
                if (now < bullet.launch || now > bullet.end) continue;
                float elapsed = (float)exactBeat.Invoke(null,
                    new object[] { chart, bullet.launchBeat, now,
                        bullet.launch, bullet.secondsPerBeat });
                Vector2 end = (Vector2)position.Invoke(null,
                    new object[] { bullet.pellet, elapsed, stageWidth, stageHeight });
                Vector2 start = end;
                if (previous >= bullet.launch)
                {
                    float previousElapsed = (float)exactBeat.Invoke(null,
                        new object[] { chart, bullet.launchBeat, previous,
                            bullet.launch, bullet.secondsPerBeat });
                    start = (Vector2)position.Invoke(null,
                        new object[] { bullet.pellet, previousElapsed,
                            stageWidth, stageHeight });
                }
                current.Add(end);
                former.Add(start);
            }

            bool[] next = new bool[reachable.Length];
            bool hasRoute = false;
            for (int i = 0; i < reachable.Length; i++)
            {
                bool canMoveHere = reachable[i] ||
                    (i > 0 && reachable[i - 1]) ||
                    (i + 1 < reachable.Length && reachable[i + 1]);
                if (!canMoveHere) continue;
                Vector2 pino = new Vector2(-400f + i * 40f, riskLineY);
                bool blocked = false;
                for (int k = 0; k < current.Count; k++)
                {
                    if (DistanceToSegmentForAudit(
                        pino, former[k], current[k]) < conservativeHitRadius)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;
                next[i] = true;
                hasRoute = true;
            }
            Assert.IsTrue(hasRoute,
                "Full-Band Hit has no reachable horizontal route at song time " +
                now.ToString("0.00") + "s. Check overlapping authored barrages.");
            reachable = next;
        }
    }

    [TestCase("BOOTBEAT_MOUSE_LV6")]
    [TestCase("RhythmGameTheme_MOUSE")]
    [TestCase("popn_dash")]
    [TestCase("ArcadeGroove_MOUSE")]
    [TestCase("MabatakiNoSenritsu_MOUSE")]
    public void OtherSongsSharedMotifsKeepAReachableHorizontalDodgeRoute(string chartName)
    {
        // Chart-level check rather than independent motif snapshots. Use the
        // real authored attack order, BPM changes and computed risk-line
        // lead from the runtime. Pino rhythm clicks are location-independent.
        // A single horizontal risk-line route is only a conservative model:
        // it cannot replace Play Mode collision, vertical dodges, player
        // reaction time, input stress or audio verification.
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/" + chartName + ".asset");
        Assert.IsNotNull(asset);
        FieldInfo dataField = asset.GetType().GetField("data");
        Assert.IsNotNull(dataField);
        object chart = dataField.GetValue(asset);
        Assert.IsNotNull(chart);

        Type timingType = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartTiming, Assembly-CSharp");
        Assert.IsNotNull(timingType);
        MethodInfo beatToSeconds = timingType.GetMethod("BeatToSeconds");
        MethodInfo secondsPerBeat = timingType.GetMethod("SecondsPerBeatAt");
        MethodInfo generate = PatternType.GetMethod("GenerateForChart",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(beatToSeconds);
        Assert.IsNotNull(secondsPerBeat);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(position);
        Type directorType = Type.GetType(
            "MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(directorType);
        MethodInfo exactBeat = directorType.GetMethod("ProjectileBeatAtTime",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(exactBeat);

        IEnumerable attacks = dataField.FieldType.GetField("attacks")
            .GetValue(chart) as IEnumerable;
        Assert.IsNotNull(attacks);
        var timeline = new List<TimedFullBandPellet>();
        int eventCount = 0;
        foreach (object attack in attacks)
        {
            Type type = attack.GetType();
            float beat = (float)type.GetField("beat").GetValue(attack);
            string id = (string)type.GetField("patternId").GetValue(attack);
            // Legacy aimed shots and special laser/burst/rain require their own scene-specific audit.
            if (!(id.StartsWith("boot_", StringComparison.Ordinal) ||
                  id.StartsWith("mix_", StringComparison.Ordinal) ||
                  id.StartsWith("pop_", StringComparison.Ordinal) ||
                  id.StartsWith("music_fan", StringComparison.Ordinal))) continue;
            MethodInfo impactLead = PatternType.GetMethod(
                "FirstRiskCrossingBeat", BindingFlags.Public |
                BindingFlags.Static);
            Assert.IsNotNull(impactLead);
            float authoredLead = (float)impactLead.Invoke(
                null, new object[] { id });
            float approachBeats = (id.StartsWith("pop_", StringComparison.Ordinal) ||
                id.StartsWith("music_fan",StringComparison.Ordinal)) ? 0f :
                Mathf.Min(authoredLead, Mathf.Max(0f, beat));
            float period = (float)(double)secondsPerBeat.Invoke(
                null, new object[] { chart, beat });
            IEnumerable bullets = generate.Invoke(
                null, new object[] { id, beat, chart }) as IEnumerable;
            Assert.IsNotNull(bullets);
            foreach (object pellet in bullets)
            {
                Type pelletType = pellet.GetType();
                float pelletBeat = (float)pelletType.GetField("atBeat")
                    .GetValue(pellet);
                float life = (float)pelletType.GetField("lifeBeats")
                    .GetValue(pellet);
                float launchBeat = beat + pelletBeat - approachBeats;
                double launch = (double)beatToSeconds.Invoke(
                    null, new object[] { chart, launchBeat });
                double end = (double)beatToSeconds.Invoke(
                    null, new object[] { chart, launchBeat + life });
                timeline.Add(new TimedFullBandPellet
                {
                    pellet = pellet, launch = launch, end = end,
                    secondsPerBeat = period, launchBeat = launchBeat
                });
            }
            eventCount++;
        }
        Assert.Greater(eventCount, 0);
        Assert.Greater(timeline.Count, 0);

        // 900x450 normalized sample of the 1792px-wide reference stage.
        // maxMoveSpeed=900 UI units/s => about 452 analytical units/s.
        // At 0.10s per step, one 40px horizontal move is achievable.
        const float stageWidth = 900f;
        const float stageHeight = 450f;
        const float riskLineY = -99f;
        const float stepSeconds = .10f;
        const float conservativeHitRadius = 27f;
        bool[] reachable = new bool[21];
        reachable[10] = true;
        for (int frame = 0; frame <= 1450; frame++)
        {
            double now = frame * (double)stepSeconds;
            double previous = Math.Max(0d, now - stepSeconds);
            var current = new List<Vector2>();
            var former = new List<Vector2>();
            foreach (TimedFullBandPellet bullet in timeline)
            {
                if (now < bullet.launch || now > bullet.end) continue;
                float elapsed = (float)exactBeat.Invoke(null,
                    new object[] { chart, bullet.launchBeat, now,
                        bullet.launch, bullet.secondsPerBeat });
                Vector2 end = (Vector2)position.Invoke(null,
                    new object[] { bullet.pellet, elapsed, stageWidth, stageHeight });
                Vector2 start = end;
                if (previous >= bullet.launch)
                {
                    float previousElapsed = (float)exactBeat.Invoke(null,
                        new object[] { chart, bullet.launchBeat, previous,
                            bullet.launch, bullet.secondsPerBeat });
                    start = (Vector2)position.Invoke(null,
                        new object[] { bullet.pellet, previousElapsed,
                            stageWidth, stageHeight });
                }
                current.Add(end);
                former.Add(start);
            }

            bool[] next = new bool[reachable.Length];
            bool hasRoute = false;
            for (int i = 0; i < reachable.Length; i++)
            {
                bool canMoveHere = reachable[i] ||
                    (i > 0 && reachable[i - 1]) ||
                    (i + 1 < reachable.Length && reachable[i + 1]);
                if (!canMoveHere) continue;
                Vector2 pino = new Vector2(-400f + i * 40f, riskLineY);
                bool blocked = false;
                for (int k = 0; k < current.Count; k++)
                {
                    if (DistanceToSegmentForAudit(
                        pino, former[k], current[k]) < conservativeHitRadius)
                    {
                        blocked = true;
                        break;
                    }
                }
                if (blocked) continue;
                next[i] = true;
                hasRoute = true;
            }
            Assert.IsTrue(hasRoute,
                chartName + " has no reachable shared-motif horizontal route at song time " +
                now.ToString("0.00") + "s. Check overlapping authored barrages.");
            reachable = next;
        }
    }

    [Test]
    public void FullBandHitGateVisualCueUsesTheSameSafeLanesAsBullets()
    {
        // A gentle three-lane gate accompanies the wheel note. The later
        // challenge uses a narrower mirrored passage. Both must advertise
        // exactly the opening authored by the projectile library.
        MethodInfo open = PatternType.GetMethod("FullBandHitGateOpenLanes",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo start = PatternType.GetMethod("FullBandHitGateSafeStart",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(open);
        Assert.IsNotNull(start);
        Assert.AreEqual(3, open.Invoke(null,
            new object[] { "fh_gate|open=3|spacing=1.1" }));
        Assert.AreEqual(2, open.Invoke(null,
            new object[] { "fh_gate|mirror=1|spacing=1.05" }));
        Assert.AreEqual(2, start.Invoke(null, new object[] { 0, false, 3 }));
        Assert.AreEqual(2, start.Invoke(null, new object[] { 1, false, 3 }));
        Assert.AreEqual(3, start.Invoke(null, new object[] { 2, false, 3 }));
        Assert.AreEqual(4, start.Invoke(null, new object[] { 0, true, 2 }));
        Assert.AreEqual(3, start.Invoke(null, new object[] { 1, true, 2 }));
        Assert.AreEqual(2, start.Invoke(null, new object[] { 2, true, 2 }));

        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/FullBandHit_MOUSE.asset");
        SerializedProperty attacks = new SerializedObject(asset)
            .FindProperty("data.attacks");
        Assert.IsNotNull(attacks);
        Assert.AreEqual("fh_gate|open=3|spacing=1.1",
            attacks.GetArrayElementAtIndex(3)
                .FindPropertyRelative("patternId").stringValue);
        Assert.AreEqual("fh_gate|mirror=1|spacing=1.05",
            attacks.GetArrayElementAtIndex(11)
                .FindPropertyRelative("patternId").stringValue);
    }

    [Test]
    public void AllSixSongsGiveTheirFirstRhythmNoteTimeToBeReadAfterGo()
    {
        // The chart deliberately hides notes during silent READY/3/2/1.
        // Measure the first hit from GO using the runtime silent lead-in
        // plus its authored timestamp relative to the audio.
        Type player = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(player);
        double leadIn = (double)player.GetField("SongStartDelayAfterGo").GetRawConstantValue();
        string[] names =
        {
            "BOOTBEAT_MOUSE_LV6", "ArcadeGroove_MOUSE",
            "FullBandHit_MOUSE", "MabatakiNoSenritsu_MOUSE",
            "RhythmGameTheme_MOUSE", "popn_dash"
        };
        Type timing = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartTiming, Assembly-CSharp");
        Assert.IsNotNull(timing);
        MethodInfo toSeconds = timing.GetMethod("BeatToSeconds",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(toSeconds);
        foreach (string name in names)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
                "Assets/MouseMode/ChartSystem/Charts/" + name + ".asset");
            Assert.IsNotNull(asset, name);
            object data = asset.GetType().GetField("data").GetValue(asset);
            Assert.IsNotNull(data);
            IEnumerable noteList = data.GetType().GetField("notes")
                .GetValue(data) as IEnumerable;
            Assert.IsNotNull(noteList);
            double firstHit = double.PositiveInfinity;
            foreach (object note in noteList)
            {
                float beat = (float)note.GetType().GetField("beat")
                    .GetValue(note);
                double seconds = (double)toSeconds.Invoke(
                    null, new[] { data, (object)beat });
                firstHit = Math.Min(firstHit, seconds);
            }
            Assert.GreaterOrEqual(leadIn + firstHit, 0.65d,
                name + " starts before a player can read the first note.");
        }
    }

    [Test]
    public void FullBandHitLiveChartKeepsFifteenAuthoredAttackCues()
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/FullBandHit_MOUSE.asset");
        Assert.IsNotNull(asset);
        SerializedProperty attacks = new SerializedObject(asset)
            .FindProperty("data.attacks");
        Assert.IsNotNull(attacks);
        Assert.AreEqual(15, attacks.arraySize);

        var ids = new HashSet<string>();
        for (int i = 0; i < attacks.arraySize; i++)
        {
            string pattern = attacks.GetArrayElementAtIndex(i)
                .FindPropertyRelative("patternId").stringValue;
            Assert.IsTrue(pattern.StartsWith("fh_", StringComparison.Ordinal),
                "Old unrelated bullet pattern in Full-Band Hit cue " + i);
            ids.Add(pattern.Split('|')[0]);
        }
        Assert.AreEqual(8, ids.Count);
    }

    [TestCase("boot_pulse")]
    [TestCase("boot_gate")]
    [TestCase("mix_cross")]
    [TestCase("mix_gate")]
    [TestCase("mix_comet")]
    [TestCase("mix_ribbon")]
    public void AuthoredBarrageCueUsesFirstActualLowerFieldImpact(
        string pattern)
    {
        MethodInfo findLead = PatternType.GetMethod("FirstRiskCrossingBeat",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = PatternType.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(findLead);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(position);
        float lead = (float)findLead.Invoke(null, new object[] { pattern });
        Assert.That(lead, Is.InRange(2f, 12f),
            pattern + " cannot have a danger time outside the motif.");

        // After launching lead beats before its event, no pellet should
        // reach the lower danger line more than a sample before the cue.
        bool nearCue = false;
        foreach (object pellet in (IEnumerable)generate.Invoke(null,
            new object[] { pattern }))
        {
            Type t = pellet.GetType();
            float onset = (float)t.GetField("atBeat").GetValue(pellet);
            float life = (float)t.GetField("lifeBeats").GetValue(pellet);
            for (float b = 0f; b <= life; b += .05f)
            {
                Vector2 p = (Vector2)position.Invoke(null, new object[] {
                    pellet, b, 900f, 450f
                });
                if (p.y > -99f) continue;
                Assert.GreaterOrEqual(onset + b - lead, -.051f,
                    pattern + " hits before the announced attack cue.");
                nearCue |= Mathf.Abs(onset + b - lead) <= .06f;
                break;
            }
        }
        Assert.IsTrue(nearCue,
            pattern + " never reaches the announced attack beat.");
    }

    [Test]
    public void OtherSongsGatePatternsMoveOnlyOneLanePerStep()
    {
        MethodInfo gap = PatternType.GetMethod("SharedGateSafeStart",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(gap);
        foreach (string id in new[] { "boot_gate", "mix_gate" })
        {
            int a = (int)gap.Invoke(null, new object[] { id, 0 });
            int b = (int)gap.Invoke(null, new object[] { id, 1 });
            int c = (int)gap.Invoke(null, new object[] { id, 2 });
            Assert.LessOrEqual(Mathf.Abs(a - b), 1, id);
            Assert.LessOrEqual(Mathf.Abs(b - c), 1, id);
            Assert.AreNotEqual(a, b,
                id + " should actually request a dodge movement.");
        }
    }

    [Test]
    public void SongBarrageEmittersUsePredictableQuarterBeatSubdivisions()
    {
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);
        string[] ids = {
            "boot_pulse", "boot_answer", "boot_gate", "boot_sync",
            "mix_arc", "mix_cross", "mix_gate", "mix_sweep",
            "mix_echo", "mix_comet", "mix_ribbon",
            "fh_beat", "fh_curtain", "fh_cross", "fh_gate",
            "fh_sweep", "fh_orbit", "fh_comet", "fh_finale"
        };
        foreach (string id in ids)
        {
            IEnumerable pellets = generate.Invoke(
                null, new object[] { id }) as IEnumerable;
            Assert.IsNotNull(pellets);
            foreach (object pellet in pellets)
            {
                float beat = (float)pellet.GetType()
                    .GetField("atBeat").GetValue(pellet);
                Assert.AreEqual(Mathf.Round(beat * 4f), beat * 4f,
                    .0001f, id + " emission is off a musical subdivision.");
            }
        }
    }

    [Test]
    public void PopnDashProjectilesDoNotDisappearBecauseOfNoteIconPositions()
    {
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/popn_dash.asset");
        Assert.IsNotNull(asset);
        object chart = asset.GetType().GetField("data").GetValue(asset);
        MethodInfo generate = PatternType.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo generateForChart = PatternType.GetMethod(
            "GenerateForChart", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(generateForChart);

        string[] motifs = {
            "pop_twinfan", "pop_echo", "pop_pendulum", "pop_ribbon",
            "pop_gate", "pop_pinwheel", "pop_aim", "pop_pulse",
            "pop_seedflower"
        };
        foreach (string id in motifs)
        {
            IEnumerable source = generate.Invoke(null,
                new object[] { id }) as IEnumerable;
            IEnumerable scheduled = generateForChart.Invoke(
                null, new object[] { id, 64f, chart }) as IEnumerable;
            int planned = 0;
            int actual = 0;
            foreach (object ignored in source) planned++;
            foreach (object item in scheduled)
            {
                actual++;
                float beat = (float)item.GetType()
                    .GetField("atBeat").GetValue(item);
                Assert.That(beat * 4f, Is.EqualTo(
                    Mathf.Round(beat * 4f)).Within(.001f));
            }
            Assert.AreEqual(planned, actual,
                id + " should not have bullets hidden based on note images.");
        }
    }

    [Test]
    public void PopnDashDistributesSpecialAttacksAcrossExistingPhraseCues()
    {
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/popn_dash.asset");
        Assert.IsNotNull(asset);
        SerializedProperty attacks = new SerializedObject(asset)
            .FindProperty("data.attacks");
        Assert.IsNotNull(attacks);
        Assert.AreEqual(19, attacks.arraySize,
            "Do not stack the three additional specials on top of the intro.");
        float previous = -1f;
        int rain = 0;
        int laser = 0;
        int burst = 0;
        var signatures = new HashSet<string>();
        for (int i = 0; i < attacks.arraySize; i++)
        {
            SerializedProperty item = attacks.GetArrayElementAtIndex(i);
            float beat = item.FindPropertyRelative("beat").floatValue;
            string id = item.FindPropertyRelative("patternId").stringValue;
            // The audio-driven final accent is 7.5 beats after the previous
            // cue; the combined trajectory audit tests actual escape space.
            Assert.GreaterOrEqual(beat - previous, 7.5f,
                "Pop'n Dash attacks too closely spaced at cue " + i);
            Assert.GreaterOrEqual(beat, 20f);
            previous = beat;
            string family = id.Split('|')[0];
            if (family.StartsWith("pop_", StringComparison.Ordinal))
                signatures.Add(family);
            if (family == "laser") laser++;
            if (family == "burst") burst++;
            if (family == "rain") rain++;
        }
        Assert.AreEqual(1, laser);
        Assert.AreEqual(1, burst);
        Assert.AreEqual(1, rain);
        Assert.AreEqual(9, signatures.Count,
            "Keep the nine original Pop'n Dash signature mechanics.");
    }

    [Test]
    public void DenseChartsReduceOverlappingRainWithoutMovingNotes()
    {
        UnityEngine.Object arcade = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/ArcadeGroove_MOUSE.asset");
        UnityEngine.Object shunsou = AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/MabatakiNoSenritsu_MOUSE.asset");
        Assert.IsNotNull(arcade);
        Assert.IsNotNull(shunsou);
        SerializedProperty arcadeAttacks = new SerializedObject(arcade)
            .FindProperty("data.attacks");
        SerializedProperty shunsouAttacks = new SerializedObject(shunsou)
            .FindProperty("data.attacks");
        Assert.AreEqual(17, arcadeAttacks.arraySize);
        Assert.AreEqual(16, shunsouAttacks.arraySize);
        string replaced = arcadeAttacks.GetArrayElementAtIndex(10)
            .FindPropertyRelative("patternId").stringValue;
        Assert.IsTrue(replaced.StartsWith("mix_echo", StringComparison.Ordinal),
            "High-density Arcade Groove has a rhythm-first respite at cue 10.");
        int rains = 0;
        for (int i = 0; i < shunsouAttacks.arraySize; i++)
        {
            string pattern = shunsouAttacks.GetArrayElementAtIndex(i)
                .FindPropertyRelative("patternId").stringValue;
            if (!pattern.StartsWith("rain|", StringComparison.Ordinal)) continue;
            rains++;
            Assert.IsTrue(pattern.Contains("rows=4"),
                "SHUNSOU five-row rain overlaps subsequent dodge motifs.");
            Assert.IsTrue(pattern.Contains("duration=3.00"),
                "SHUNSOU rain attacks must leave recovery time.");
        }
        Assert.AreEqual(3, rains);
    }

    [Test]
    public void TutorialChartLimitsAdditionalAimedShots()
    {
        Type type = Type.GetType("MouseModeBulletDirector, Assembly-CSharp");
        Assert.IsNotNull(type);
        MethodInfo getter = type.GetMethod("BootbeatAimedVolleysForLevel",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(getter);
        Assert.AreEqual(1, getter.Invoke(null, new object[] { 4 }));
        Assert.AreEqual(1, getter.Invoke(null, new object[] { 6 }));
        Assert.AreEqual(2, getter.Invoke(null, new object[] { 11 }));
    }

    [Test]
    public void AllNonLegacyMouseChartsNowHaveDistinctAttackChoices()
    {
        string[] chartNames =
        {
            "BOOTBEAT_MOUSE_LV6", "BOOTBEAT_MOUSE_LV11",
            "ArcadeGroove_MOUSE", "FullBandHit_MOUSE",
            "MabatakiNoSenritsu_MOUSE", "RhythmGameTheme_MOUSE",
            "popn_dash", "NewMouseChart 2"
        };
        foreach (string name in chartNames)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(
                "Assets/MouseMode/ChartSystem/Charts/" + name + ".asset");
            Assert.IsNotNull(asset, "Missing chart " + name);
            SerializedProperty data = new SerializedObject(asset)
                .FindProperty("data.attacks");
            Assert.IsNotNull(data, "Missing attack data " + name);

            var ids = new HashSet<string>();
            for (int i = 0; i < data.arraySize; i++)
            {
                string encoded = data.GetArrayElementAtIndex(i)
                    .FindPropertyRelative("patternId").stringValue;
                string key=encoded.Split('|')[0];
                foreach(string part in encoded.Split('|'))
                    if(part.StartsWith("phrase=",StringComparison.Ordinal))
                        key+="|"+part;
                ids.Add(key);
            }
            Assert.GreaterOrEqual(ids.Count, 7,
                name + " must offer multiple ways to dodge, not repeat rain.");
        }
        // BOOTBEAT_EASY is an intentionally legacy rhythm-only chart.
        // Do not silently activate attacks or rewrite its note data.
    }
    [Test]
    public void AuthoredReplyDoesNotShiftFirstDangerOrChangeOriginalMotif()
    {
        var lib = PatternType;
        var generate = lib.GetMethod("Generate", new[] { typeof(string) });
        var lead = lib.GetMethod("FirstRiskCrossingBeat");
        string original = "mix_arc";
        string answer = original + "|reply=3|replyat=4|replystep=2|replyspeed=0.17|replyside=-1";
        var before = (System.Collections.IList)generate.Invoke(null, new object[] { original });
        var after = (System.Collections.IList)generate.Invoke(null, new object[] { answer });
        Assert.AreEqual(before.Count + 3, after.Count);
        for (int i = 0; i < before.Count; i++)
            Assert.AreEqual(before[i], after[i]);
        Assert.AreEqual((float)lead.Invoke(null, new object[] { original }),
            (float)lead.Invoke(null, new object[] { answer }), .051f);
    }


    [Test]
    public void LemonSodaTutorialUsesReadableMultiShotWaves()
    {
        var asset=AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/TUTORIAL_MOUSE.asset");
        Assert.IsNotNull(asset);
        var so=new SerializedObject(asset);
        Assert.AreEqual(1,so.FindProperty("data.level").intValue);
        Assert.AreEqual(51,so.FindProperty("data.notes").arraySize);
        var attacks=so.FindProperty("data.attacks");
        Assert.AreEqual(4,attacks.arraySize);
        var expectedBeats=new[]{89.996111f,99.996111f,119.996111f,135.996111f};
        var expectedCounts=new[]{11,18,6,12};
        var expectedWaves=new[]{3,3,2,3};
        var generate=PatternType.GetMethod("Generate",new[]{typeof(string)});
        var lead=PatternType.GetMethod("FirstRiskCrossingBeat");
        var align=PatternType.GetMethod("AlignDanger");
        var position=PatternType.GetMethod("Position");
        for(int a=0;a<attacks.arraySize;a++)
        {
            var item=attacks.GetArrayElementAtIndex(a);
            Assert.AreEqual(expectedBeats[a],item.FindPropertyRelative("beat").floatValue,.001f);
            string id=item.FindPropertyRelative("patternId").stringValue;
            Assert.IsTrue((bool)align.Invoke(null,new object[]{id}));
            Assert.AreEqual(4.5f,(float)lead.Invoke(null,new object[]{id}),.051f);
            var shots=(IList)generate.Invoke(null,new object[]{id});
            Assert.AreEqual(expectedCounts[a],shots.Count);
            var groups=new Dictionary<float,List<float>>();
            foreach(var shot in shots)
            {
                var t=shot.GetType();
                float at=(float)t.GetField("atBeat").GetValue(shot);
                Assert.IsFalse((bool)t.GetField("aimAtPino").GetValue(shot));
                var p=(Vector2)position.Invoke(null,new object[]{shot,4.5f,1800f,900f});
                Assert.AreEqual(-198f,p.y,.15f);
                if(!groups.ContainsKey(at))groups[at]=new List<float>();
                groups[at].Add(p.x/1800f+.5f);
            }
            Assert.AreEqual(expectedWaves[a],groups.Count);
            foreach(var row in groups.Values)
            {
                Assert.That(row.Count,Is.InRange(3,6));
                row.Sort();
                float gap=row[0];
                for(int j=1;j<row.Count;j++)gap=Mathf.Max(gap,row[j]-row[j-1]);
                gap=Mathf.Max(gap,1f-row[row.Count-1]);
                // The closing-wings shape has two symmetric escape lanes.
                Assert.GreaterOrEqual(gap,a==0?.27f:.34f,"Beginner volley must have a broad open area.");
            }
        }
    }

    [Test]
    public void LemonSodaTutorialUsesDedicatedAudioAndSixOrderedPracticeChapters()
    {
        var asset=AssetDatabase.LoadMainAssetAtPath(
            "Assets/MouseMode/ChartSystem/Charts/TUTORIAL_MOUSE.asset");
        Assert.IsNotNull(asset);
        var so=new SerializedObject(asset);
        Assert.AreEqual("Lemon Soda",so.FindProperty("displayTitle").stringValue);
        Assert.IsTrue(so.FindProperty("hideFromSongSelect").boolValue);
        var clip=so.FindProperty("song").objectReferenceValue as AudioClip;
        Assert.IsNotNull(clip);
        Assert.AreEqual("Assets/Song/Lemon Soda.mp3",AssetDatabase.GetAssetPath(clip));
        Assert.That(clip.length,Is.InRange(90.5f,91f));
        Assert.AreEqual(100f,so.FindProperty("data.bpm").floatValue,.001f);
        Assert.AreEqual(.073f,so.FindProperty("data.beatZeroSeconds").floatValue,.0001f);
        Assert.AreEqual(0,so.FindProperty("data.tempoChanges").arraySize);
        var controller=Type.GetType("MouseTutorialController, Assembly-CSharp");
        Assert.IsNotNull(controller);
        var starts=(float[])controller.GetField("ChapterBeats",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        CollectionAssert.AreEqual(new[]{0f,0f,36f,60f,84f,108f},starts);
        var notes=so.FindProperty("data.notes");
        int[] counts=new int[6];
        int combinedMask=0,judgements=0;
        float previousEnd=-100f;
        for(int n=0;n<notes.arraySize;n++)
        {
            var note=notes.GetArrayElementAtIndex(n);
            int kind=note.FindPropertyRelative("kind").enumValueIndex;
            float beat=note.FindPropertyRelative("beat").floatValue;
            float end=kind==2?note.FindPropertyRelative("endBeat").floatValue:beat;
            Assert.Greater(beat-previousEnd,.5f);
            previousEnd=end;
            int chapter=0;
            while(chapter<5&&beat>=starts[chapter+1])chapter++;
            counts[chapter]++;
            Assert.That(chapter,Is.Not.EqualTo(0).And.Not.EqualTo(4));
            if(chapter>=1&&chapter<=3)Assert.AreEqual(chapter-1,kind);
            if(chapter==5)combinedMask|=1<<kind;
            if(chapter<5)Assert.Less(end,starts[chapter+1]);
            Assert.Less(.073f+.6f*end,clip.length-.13f);
            if(chapter>=2&&counts[chapter]==1)Assert.GreaterOrEqual((beat-starts[chapter])*.6f,2f,"Practice cue must precede first input.");
            judgements+=kind==2?2:1;
        }
        CollectionAssert.AreEqual(new[]{0,20,15,4,0,12},counts);
        Assert.AreEqual(7,combinedMask);
        Assert.AreEqual(56,judgements);
        Assert.AreEqual(4.509444f,notes.GetArrayElementAtIndex(0).FindPropertyRelative("beat").floatValue,.0001f);
        var eventBeats=new List<float>();
        for(int i=0;i<notes.arraySize;i++)
        {
            var item=notes.GetArrayElementAtIndex(i);
            eventBeats.Add(item.FindPropertyRelative("beat").floatValue);
            if(item.FindPropertyRelative("kind").enumValueIndex==2)
                eventBeats.Add(item.FindPropertyRelative("endBeat").floatValue);
        }
        eventBeats.Sort();
        for(int i=1;i<eventBeats.Count;i++)
            Assert.GreaterOrEqual((eventBeats[i]-eventBeats[i-1])*.6f,.4999f);
        for(int i=2;i<eventBeats.Count;i++)
            Assert.GreaterOrEqual((eventBeats[i]-eventBeats[i-2])*.6f,.9999f);
        foreach(float beat in eventBeats)Assert.AreEqual(.5f,beat-Mathf.Floor(beat),.02f,"Lemon Soda measured recurring half-beat phase.");
        Assert.IsNotNull(Type.GetType("MouseBootSequenceUI, Assembly-CSharp")
            .GetMethod("TryCloseForTutorial"));
    }

    [Test]
    public void AuthoredChordsDoNotGroupFastSeparateOnsets()
    {
        Type player=Type.GetType("LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(player);
        var chord=player.GetMethod("IsAuthoredChord");
        var order=player.GetMethod("NextRhythmSequenceNumber");
        Assert.IsTrue((bool)chord.Invoke(null,new object[]{0,10d,1,10d}));
        Assert.IsTrue((bool)chord.Invoke(null,new object[]{1,10d,0,10.0005d}));
        Assert.IsFalse((bool)chord.Invoke(null,new object[]{0,10d,1,10.075d}));
        Assert.IsFalse((bool)chord.Invoke(null,new object[]{0,10d,0,10d}));
        Assert.IsFalse((bool)chord.Invoke(null,new object[]{0,10d,2,10d}));
        Assert.AreEqual(3,(int)order.Invoke(null,new object[]{10d,10d,3}));
        Assert.AreEqual(4,(int)order.Invoke(null,new object[]{10.075d,10d,3}));
    }

    [Test]
    public void MusicFanFormsPreserveAuthoredReleasesAndHaveDistinctMotion()
    {
        var generate=PatternType.GetMethod("Generate");
        string id="music_fan|source=0.5|lanes=17|flight=4|pulses=3|gapx=0.65|gapwidth=0.38|drift=-0.03|p1=0.625|p2=1.75";
        var basis=(IList)generate.Invoke(null,new object[]{id});
        var explicitDefault=(IList)generate.Invoke(null,new object[]{id+"|form=0"});
        Assert.AreEqual(basis.Count,explicitDefault.Count);
        Assert.Greater(basis.Count,0);
        var type=basis[0].GetType();
        var at=type.GetField("atBeat"); var speed=type.GetField("speed");
        var origin=type.GetField("origin"); var wave=type.GetField("wave");
        var angle=type.GetField("angle");
        for(int i=0;i<basis.Count;i++)Assert.AreEqual(basis[i],explicitDefault[i]);
        for(int form=1;form<=3;form++)
        {
            var shots=(IList)generate.Invoke(null,new object[]{id+"|form="+form});
            Assert.AreEqual(basis.Count,shots.Count);
            bool changed=false;
            for(int i=0;i<shots.Count;i++)
            {
                Assert.AreEqual(at.GetValue(basis[i]),at.GetValue(shots[i]));
                Assert.AreEqual(origin.GetValue(basis[i]),origin.GetValue(shots[i]));
                Assert.AreEqual(angle.GetValue(basis[i]),angle.GetValue(shots[i]));
                Assert.Greater((float)speed.GetValue(shots[i]),0f);
                changed |= !speed.GetValue(basis[i]).Equals(speed.GetValue(shots[i])) ||
                    !wave.GetValue(basis[i]).Equals(wave.GetValue(shots[i]));
            }
            Assert.IsTrue(changed,"Form must change the actual motion, not just the name.");
        }
    }

    [Test]
    public void MusicFanCanReverseTheOpeningWithoutRetimingTheVolleys()
    {
        var generate=PatternType.GetMethod("Generate");
        const string id="music_fan|source=.5|lanes=21|pulses=3|gapx=.3|gapwidth=.24|drift=0|p1=.625|p2=1.75";
        var basis=(IList)generate.Invoke(null,new object[]{id});
        var response=(IList)generate.Invoke(null,new object[]{id+"|g1=.7"});
        var remote=(IList)generate.Invoke(null,new object[]{id+"|g1=.7|s1=.2"});
        var type=basis[0].GetType();
        var time=type.GetField("atBeat");
        var angle=type.GetField("angle");
        var origin=type.GetField("origin");
        Assert.AreEqual(basis.Count,response.Count);
        Assert.AreEqual(response.Count,remote.Count);
        bool changed=false;
        for(int i=0;i<basis.Count;i++)
        {
            Assert.AreEqual(time.GetValue(basis[i]),time.GetValue(response[i]));
            Assert.AreEqual(time.GetValue(response[i]),time.GetValue(remote[i]));
            if((float)time.GetValue(basis[i])==.625f)
            {
                changed |= !angle.GetValue(basis[i]).Equals(angle.GetValue(response[i]));
                Assert.AreEqual(.2f,((Vector2)origin.GetValue(remote[i])).x,1e-6f);
            }
            else
            {
                Assert.AreEqual(basis[i],response[i]);
                Assert.AreEqual(response[i],remote[i]);
            }
        }
        Assert.IsTrue(changed);
    }
}
