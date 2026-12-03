using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Checks the authored BOOTBEAT demo chart and attack choreography.
/// Editor data checks complement (not replace) actual Play Mode balancing.
/// </summary>
public sealed class BootbeatRechartedGameplayTests
{
    private const string Path =
        "Assets/MouseMode/ChartSystem/Charts/BOOTBEAT_MOUSE_LV6.asset";

    private struct Cue
    {
        public int Id;
        public int Kind;
        public float Beat;
        public float EndBeat;
        public Vector2 Position;
        public List<Vector2> Path;
    }

    private static SerializedProperty Data()
    {
        UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(Path);
        Assert.IsNotNull(asset, "The selected BOOTBEAT LV6 chart is missing.");
        SerializedObject obj = new SerializedObject(asset);
        SerializedProperty data = obj.FindProperty("data");
        Assert.IsNotNull(data);
        return data;
    }

    // The EditMode test assembly may not reference Assembly-CSharp directly.
    // Calculate timestamps from the serialized tempo map instead.
    private static double BeatToSeconds(SerializedProperty data, float beat)
    {
        double bpm = Math.Max(1d, data.FindPropertyRelative("bpm").floatValue);
        double seconds = data.FindPropertyRelative("beatZeroSeconds").floatValue;
        SerializedProperty changes = data.FindPropertyRelative("tempoChanges");
        if (beat <= 0f || changes == null || changes.arraySize == 0)
            return seconds + beat * 60d / bpm;

        double previousBeat = 0d;
        for (int i = 0; i < changes.arraySize; i++)
        {
            SerializedProperty change = changes.GetArrayElementAtIndex(i);
            double changeBeat = change.FindPropertyRelative("beat").floatValue;
            double changeBpm = change.FindPropertyRelative("bpm").floatValue;
            if (changeBeat <= previousBeat || changeBpm <= 0d)
                continue;
            if (changeBeat >= beat)
                break;
            seconds += (changeBeat - previousBeat) * 60d / bpm;
            previousBeat = changeBeat;
            bpm = changeBpm;
        }
        return seconds + (beat - previousBeat) * 60d / bpm;
    }

    private static List<Cue> Notes()
    {
        SerializedProperty notes = Data().FindPropertyRelative("notes");
        Assert.IsNotNull(notes);
        var result = new List<Cue>();
        for (int i = 0; i < notes.arraySize; i++)
        {
            SerializedProperty item = notes.GetArrayElementAtIndex(i);
            result.Add(new Cue {
                Id = item.FindPropertyRelative("id").intValue,
                Kind = item.FindPropertyRelative("kind").enumValueIndex,
                Beat = item.FindPropertyRelative("beat").floatValue,
                EndBeat = item.FindPropertyRelative("endBeat").floatValue,
                Position = item.FindPropertyRelative("position").vector2Value,
                Path = ReadPath(item.FindPropertyRelative("path"))
            });
        }
        return result;
    }

    private static List<Vector2> ReadPath(SerializedProperty property)
    {
        var path = new List<Vector2>();
        if (property == null) return path;
        for (int i = 0; i < property.arraySize; i++)
            path.Add(property.GetArrayElementAtIndex(i).vector2Value);
        return path;
    }

    private static Vector2 UiPoint(Vector2 normalized, float width, float height)
    {
        // Match MouseModeChartPlayer.ToUI: real note diameter is 92 * 1.45.
        const float diameter = 133.4f;
        float pad = diameter * .62f;
        return new Vector2(
            Mathf.Clamp((normalized.x - .5f) * width,
                -width * .5f + pad, width * .5f - pad),
            Mathf.Clamp((.5f - normalized.y) * height,
                -height * .5f + pad, height * .5f - pad));
    }

    private static Vector2 WheelUIAt(Cue cue, double now,
        double hit, double end, float width, float height)
    {
        if (cue.Kind != 2 || cue.Path == null ||
            cue.Path.Count < 2 || now <= hit)
            return UiPoint(cue.Position, width, height);
        float progress = Mathf.Clamp01((float)((now - hit) /
            Math.Max(.001d, end - hit)));
        var path = new List<Vector2>();
        foreach (Vector2 point in cue.Path)
            path.Add(UiPoint(point, width, height));
        // Use the same two-pass open Chaikin rounding as the runtime.
        for (int pass=0; pass<2 && path.Count>=3; pass++)
        {
            var rounded = new List<Vector2> { path[0] };
            for(int i=1;i<path.Count;i++)
            {
                rounded.Add(Vector2.Lerp(path[i-1],path[i],.25f));
                rounded.Add(Vector2.Lerp(path[i-1],path[i],.75f));
            }
            rounded.Add(path[path.Count-1]);
            path=rounded;
        }
        float total = 0f;
        for (int i = 1; i < path.Count; i++)
            total += Vector2.Distance(path[i - 1], path[i]);
        float left = total * progress;
        for (int i = 1; i < path.Count; i++)
        {
            float len = Vector2.Distance(path[i - 1], path[i]);
            if (left <= len || i == path.Count - 1)
                return Vector2.Lerp(path[i - 1], path[i],
                    len > .0001f ? Mathf.Clamp01(left / len) : 1f);
            left -= len;
        }
        return path[path.Count - 1];
    }

    [Test]
    public void DifficultyReflectsActualChartLoadNotTheSongTitle()
    {
        var chart=Data();
        Assert.AreEqual(4,chart.FindPropertyRelative("level").intValue);
        var notes=Notes();
        Assert.AreEqual(notes.Count,new HashSet<int>(notes.ConvertAll(n=>n.Id)).Count);
        Assert.AreEqual(7,notes.FindAll(n=>n.Kind==2).Count);
        notes.Sort((a,b)=>a.Beat.CompareTo(b.Beat));
        int chords=0;
        for(int i=1;i<notes.Count;i++)
        {
            double gap=BeatToSeconds(chart,notes[i].Beat)-BeatToSeconds(chart,notes[i-1].Beat);
            if(gap<.0001)
            {
                Assert.AreNotEqual(notes[i].Kind,notes[i-1].Kind);
                Assert.Less(notes[i].Kind,2);Assert.Less(notes[i-1].Kind,2);
                chords++;
            }
            else Assert.GreaterOrEqual(gap,.18d,"Do not hide difficulty in compressed timings.");
        }
        Assert.AreEqual(4,chords,"Measured accents support simultaneous L/R.");
    }

    [Test]
    public void BeginnerSongHasLearnableRecurringMusicalPhrases()
    {
        var notes=Notes();var chart=Data();
        int FastAlternations(double start,double end)
        {
            var run=notes.FindAll(n=>n.Kind!=2&&BeatToSeconds(chart,n.Beat)>=start&&BeatToSeconds(chart,n.Beat)<=end);
            int count=0;
            for(int i=1;i<run.Count;i++)
            {
                double gap=BeatToSeconds(chart,run[i].Beat)-BeatToSeconds(chart,run[i-1].Beat);
                if(gap>.17&&gap<.29&&run[i].Kind!=run[i-1].Kind)count++;
            }
            return count;
        }
        Assert.GreaterOrEqual(FastAlternations(21.28,21.86),2);
        Assert.GreaterOrEqual(FastAlternations(112.16,112.72),2);
        Assert.Greater(chart.FindPropertyRelative("tempoChanges").arraySize,20);
    }

    [Test]
    public void NoUnintendedDeadAirOrOneSidedMouseInput()
    {
        var notes=Notes();var chart=Data();
        int left=notes.FindAll(n=>n.Kind==0).Count,right=notes.FindAll(n=>n.Kind==1).Count;
        Assert.That((double)left/Math.Max(1,left+right),Is.InRange(.40d,.60d));
        int Count(double start,double end)=>notes.FindAll(n=>n.Kind!=2&&
            BeatToSeconds(chart,n.Beat)>=start&&BeatToSeconds(chart,n.Beat)<=end).Count;
        Assert.LessOrEqual(Count(73.40,77.20),2);
        Assert.LessOrEqual(Count(118.50,122.40),2);
        Assert.LessOrEqual(Count(54.20,58.30),3);
        Assert.Greater(Count(100,112),12,"Surrounding rhythm section must remain active.");
    }

    [Test]
    public void NotesReuseReadableCompactMotifsInsteadOfScattering()
    {
        var notes=Notes();
        foreach(var n in notes)
        {
            Assert.That(n.Position.x,Is.InRange(.24f,.76f));
            Assert.That(n.Position.y,Is.InRange(.20f,.67f));
        }
        Assert.Less(new HashSet<Vector2>(notes.ConvertAll(n=>n.Position)).Count,30);
    }

    [Test]
    public void OnScreenNoteBodiesDoNotObscureEachOther()
    {
        var notes = Notes();
        SerializedProperty chart = Data();
        notes.Sort((a, b) => a.Beat.CompareTo(b.Beat));
        // Current compact PC canvas scenario, not the obsolete 750x375 board.
        const float width = 1500f;
        const float height = 720f;
        const float minCenterSpacing = 133.4f;
        const double approachSeconds = 2.2d;
        const double goodWindow = .13d;

        var hit = new double[notes.Count];
        var end = new double[notes.Count];
        var spawn = new double[notes.Count];
        for (int i = 0; i < notes.Count; i++)
        {
            hit[i] = BeatToSeconds(chart, notes[i].Beat);
            end[i] = BeatToSeconds(chart,
                notes[i].Kind == 2 ? notes[i].EndBeat : notes[i].Beat);
            spawn[i] = hit[i] - approachSeconds;
        }

        for (int i = 0; i < notes.Count; i++)
        {
            Assert.That(notes[i].Position.x, Is.InRange(0f, 1f));
            Assert.That(notes[i].Position.y, Is.InRange(0f, 1f));
            for (int j = i + 1; j < notes.Count; j++)
            {
                // A future solid note is already visible 2.2 seconds early.
                // A previous wheel remains visible through its final input.
                if (spawn[j] >= end[i] + goodWindow) break;
                if (spawn[i] >= end[j] + goodWindow) continue;

                double overlapStart = Math.Max(spawn[i], spawn[j]);
                double overlapEnd = Math.Min(
                    end[i] + goodWindow, end[j] + goodWindow);

                // Compare actual UI positions, including edge clamping,
                // throughout the full wheel path. The older 900x450/90px
                // test missed many genuinely overlapping note bodies.
                for (int sample = 0; sample <= 32; sample++)
                {
                    double time = overlapStart +
                        (overlapEnd - overlapStart) * sample / 32d;
                    Vector2 a = WheelUIAt(notes[i], time, hit[i], end[i],
                        width, height);
                    Vector2 b = WheelUIAt(notes[j], time, hit[j], end[j],
                        width, height);
                    Assert.GreaterOrEqual(Vector2.Distance(a, b),
                        minCenterSpacing,
                        "Full-size overlapping note bodies: IDs " +
                        notes[i].Id + "/" + notes[j].Id +
                        ", time " + time.ToString("0.000") + "s.");
                }
            }
        }
    }

    [Test]
    public void WheelScrollWindowsLeaveInputBreathingRoom()
    {
        var notes = Notes();
        foreach (var wheel in notes.FindAll(x => x.Kind == 2))
        {
            var chart=Data();
            double start=BeatToSeconds(chart,wheel.Beat);
            double end=BeatToSeconds(chart,wheel.EndBeat);
            Assert.GreaterOrEqual(end-start,1.65d);
            Assert.GreaterOrEqual(wheel.Path.Count,5);
            foreach (var tap in notes.FindAll(x => x.Kind != 2))
            {
                double time=BeatToSeconds(chart,tap.Beat);
                Assert.IsFalse(time>start-.34d && time<end+.34d,
                    "Keep real-time breathing room around beginner wheel phrases.");
            }
        }
    }

    [Test]
    public void AuthoredBarragesFollowMeasuredReleaseAndDetonationAccents()
    {
        var chart=Data();var attacks=chart.FindPropertyRelative("attacks");
        var kinds=new HashSet<string>();int pairedBombs=0,pairedFinale=0;
        for(int i=0;i<attacks.arraySize;i++)
        {
            var e=attacks.GetArrayElementAtIndex(i);
            float b=e.FindPropertyRelative("beat").floatValue;
            double t=BeatToSeconds(chart,b);
            string id=e.FindPropertyRelative("patternId").stringValue;
            string kind=id.Split('|')[0];kinds.Add(kind);
            if(Math.Abs(t-73.62)<.002&&kind=="burst")pairedBombs++;
            if(Math.Abs(t-119.17)<.002&&(kind=="laser"||kind=="burst"))pairedFinale++;
            Assert.Greater(t,3d);
            Assert.Less(t,124d);
        }
        Assert.AreEqual(2,pairedBombs);
        Assert.AreEqual(2,pairedFinale);
        Assert.IsTrue(kinds.Contains("music_fan"));
        Assert.IsTrue(kinds.Contains("burst"));
        Assert.IsTrue(kinds.Contains("laser"));
        var library=Type.GetType("MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(library);
        var align=library.GetMethod("AlignDanger");
        Assert.AreEqual(false,align.Invoke(null,new object[]{"music_fan"}));
        var pellets=(IList)library.GetMethod("Generate").Invoke(null,new object[]{"music_fan|pulses=3|p1=0.75|p2=2.25"});
        var releases=new HashSet<float>();
        foreach(object pellet in pellets)releases.Add((float)pellet.GetType().GetField("atBeat").GetValue(pellet));
        Assert.IsTrue(releases.SetEquals(new[]{0f,.75f,2.25f}));
    }

    [Test]
    public void EveryNewAttackMotifBuildsVisibleProjectiles()
    {
        Type library = Type.GetType(
            "MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(library);
        MethodInfo generate = library.GetMethod(
            "Generate", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);
        foreach (string id in new[] {
            "boot_pulse", "boot_answer", "boot_gate", "boot_sync" })
        {
            IEnumerable shots = generate.Invoke(null,
                new object[] { id }) as IEnumerable;
            Assert.IsNotNull(shots);
            int count = 0;
            foreach (object ignored in shots) count++;
            Assert.That(count, Is.InRange(12, 20),
                id + " must keep its motif without overwhelming the rhythm notes.");
        }
    }

    [Test]
    public void BeginnerPatternsSpanARealPlayfieldNotOnlyTheCenter()
    {
        Type library = Type.GetType(
            "MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(library);
        MethodInfo generate = library.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);

        foreach (string pattern in new[] {
            "boot_pulse", "boot_answer", "boot_gate", "boot_sync" })
        {
            IEnumerable pellets = generate.Invoke(null,
                new object[] { pattern }) as IEnumerable;
            Assert.IsNotNull(pellets);
            float left = float.MaxValue;
            float right = float.MinValue;
            foreach (object pellet in pellets)
            {
                Vector2 origin = (Vector2)pellet.GetType()
                    .GetField("origin").GetValue(pellet);
                left = Mathf.Min(left, origin.x);
                right = Mathf.Max(right, origin.x);
            }
            Assert.GreaterOrEqual(right - left, .50f,
                pattern + " must spread the barrage horizontally " +
                "rather than pouring every bullet down the same narrow column.");
        }
    }

    [Test]
    public void BootbeatAttackPatternsDoNotLeaveCenterPinoPermanentlySafe()
    {
        // A static central Pino previously survived every pattern. Verify
        // the actual pellet trajectories cross the lower central play area.
        Type library = Type.GetType(
            "MouseModeBulletPatternLibrary, Assembly-CSharp");
        Assert.IsNotNull(library);
        MethodInfo generate = library.GetMethod("Generate",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo position = library.GetMethod("Position",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(generate);
        Assert.IsNotNull(position);
        foreach (string pattern in new[] {
            "boot_pulse", "boot_answer", "boot_gate", "boot_sync" })
        {
            IEnumerable pellets = generate.Invoke(null,
                new object[] { pattern }) as IEnumerable;
            Assert.IsNotNull(pellets);
            bool centerIsThreatened = false;
            foreach (object pellet in pellets)
            {
                Type pelletType = pellet.GetType();
                float lifetime = (float)pelletType.GetField("lifeBeats").GetValue(pellet);
                for (float t = 0f; t < lifetime; t += .10f)
                {
                    Vector2 at = (Vector2)position.Invoke(null,
                        new object[] { pellet, t, 900f, 450f });
                    // Representative stationary lower-center hitbox location.
                    if (Vector2.Distance(at, new Vector2(-30f, -100f)) < 12f)
                    {
                        centerIsThreatened = true;
                        break;
                    }
                }
                if (centerIsThreatened) break;
            }
            Assert.IsTrue(centerIsThreatened,
                pattern + " leaves the central stationary Pino untouchable.");
        }
    }

    [Test]
    public void NoteAndApproachCircleHonorInspectorScaling()
    {
        Type player = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(player);
        MethodInfo sizeMethod = player.GetMethod("NoteSizeFromInspector",
            BindingFlags.Public | BindingFlags.Static);
        MethodInfo ringMethod = player.GetMethod("ApproachScaleAt",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(sizeMethod);
        Assert.IsNotNull(ringMethod);

        float size = (float)sizeMethod.Invoke(null, new object[] { 160f, 1.40f });
        float start = (float)ringMethod.Invoke(null,
            new object[] { 10d, 8.25d, 1.75f, 3.70f });
        float end = (float)ringMethod.Invoke(null,
            new object[] { 10d, 10d, 1.75f, 3.70f });

        Assert.That(size, Is.EqualTo(224f).Within(.001f),
            "The player deliberately selected a large note body.");
        Assert.That(start, Is.EqualTo(3.70f).Within(.001f),
            "The configured ring size must not be capped.");
        Assert.That(end, Is.EqualTo(1f).Within(.001f),
            "The ring must reach the note on the hit beat.");
    }

    [Test]
    public void VisualHitGuideGetsBrighterAtItsExactHitTime()
    {
        Type player = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(player);
        MethodInfo guide = player.GetMethod("HitGuideOpacityAt",
            BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(guide);

        float atSpawn = (float)guide.Invoke(null,
            new object[] { 10d, 8d, 2f, true });
        float nearHit = (float)guide.Invoke(null,
            new object[] { 10d, 9.8d, 2f, true });
        float atHit = (float)guide.Invoke(null,
            new object[] { 10d, 10d, 2f, true });
        float upcoming = (float)guide.Invoke(null,
            new object[] { 10d, 9.8d, 2f, false });

        Assert.Greater(nearHit, atSpawn,
            "The landing guide should clarify as the beat approaches.");
        Assert.Greater(atHit, nearHit,
            "The most readable visual cue belongs to the actual hit moment.");
        Assert.Less(upcoming, nearHit,
            "Later notes must not compete with the next input.");
    }

    [Test]
    public void PinoMovementStillKeepsTheIntentionalLowerField()
    {
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
            "Assets/Scene/Mouse.unity");
        Assert.IsNotNull(scene);
        // This rework does NOT change the PinoMoveArea scene transform,
        // mouse button judgement or require cursor location for rhythm hits.
        Type player = Type.GetType(
            "LuluInBeat.MouseMode.ChartSystem.MouseModeChartPlayer, Assembly-CSharp");
        Assert.IsNotNull(player);
        Assert.IsNull(player.GetField("requireCursorNearNote",
            BindingFlags.Instance | BindingFlags.NonPublic),
            "The old position-independent rhythm input must stay intact.");
    }
}
