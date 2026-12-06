using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using LuluInBeat.MouseMode.ChartSystem;

// Shared by the game and chart editor. All positions are normalized (top-left origin).
// Every speed is measured in stage-heights PER BEAT, independent of BPM.
public static class MouseModeBulletPatternLibrary
{
    [Serializable]
    public struct Pellet
    {
        public float atBeat, lifeBeats;
        public Vector2 origin;
        public float angle, speed, acceleration;
        public float wave, waveCycles, wavePhase;
        public float turnBeat, turnDegrees;
        public float pauseStart, pauseLength;
        public int color;
        public bool aimAtPino;
        public bool splitFragment;
        // Choreographed paths preserve normalized geometry on different aspect ratios.
        public bool referenceAspect;
        public float boostBeat, boostSpeed, boostWarn;
    }

    public static readonly string[] Ids = {
        "adv_helix", "adv_flower", "adv_vortex", "adv_accel", "adv_brake",
        "adv_turn", "adv_wave", "adv_lattice", "adv_gateflow", "adv_chain",
        "adv_orbit", "adv_ribbon", "adv_crossfire", "adv_clock",
        "pop_twinfan", "pop_echo", "pop_pendulum", "pop_ribbon", "pop_gate",
        "pop_pinwheel", "pop_aim", "pop_pulse", "pop_seedflower",
        "boot_pulse", "boot_answer", "boot_gate", "boot_sync",
        "mix_arc", "mix_cross", "mix_gate", "mix_sweep",
        "mix_echo", "mix_comet", "mix_ribbon",
        "fh_beat", "fh_curtain", "fh_cross", "fh_gate",
        "fh_sweep", "fh_orbit", "fh_comet", "fh_finale", "adv_chargefan", "music_fan"
    };
    public static readonly string[] Labels = {
        "이중 나선", "꽃잎 방사", "회전 소용돌이", "가속탄 편대", "감속 후 재가속",
        "박자 방향전환", "S자 물결", "엇갈림 격자", "이동하는 회피 문", "연쇄 분열",
        "원궤도 물결", "리듬 리본", "교차 발사원", "시계바늘 탄막",
        "팝 투윈 부채꼴", "팝 반향", "팝 진자", "팝 리본", "팝 회피문",
        "팝 바람개비", "팝 대각 조준형", "팝 맥박", "팝 씨앗 꽃",
        "시작의 박동: 이중 박동", "시작의 박동: 좌우 응답",
        "시작의 박동: 이동 회피문", "시작의 박동: 엇박 연속탄",
        "열리는 부채", "교차 대각선", "움직이는 틈새", "박자 쓸기",
        "응답의 파동", "분열하는 별", "흐르는 리본",
        "Full-Band Hit: 양쪽 박동", "Full-Band Hit: 열린 커튼",
        "Full-Band Hit: 대각 응답", "Full-Band Hit: 완만한 회피문",
        "Full-Band Hit: 왕복 쓸기", "Full-Band Hit: 유선형 흐름",
        "Full-Band Hit: 분열 신호", "Full-Band Hit: 피날레", "충전 후 가속 부채꼴", "음악 악센트 전폭 부채꼴"
    };

    private static MouseCustomBulletPattern[] runtimePatterns;
    public static MouseCustomBulletPattern[] CustomPatterns()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
            return Resources.LoadAll<MouseCustomBulletPattern>("MouseBulletPatterns");
#endif
        return runtimePatterns ?? (runtimePatterns = Resources.LoadAll<MouseCustomBulletPattern>("MouseBulletPatterns"));
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCustomPatterns() { runtimePatterns = null; RiskArrivalCache.Clear(); }
    public static MouseCustomBulletPattern FindCustom(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        id = id.Split('|')[0];
        if (!id.StartsWith("custom_", StringComparison.Ordinal)) return null;
        foreach (var pattern in CustomPatterns())
            if (pattern != null && pattern.Id == id) return pattern;
        return null;
    }
    public static bool AlignDanger(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        var custom = FindCustom(id);
        return custom != null ? custom.alignFirstImpact :
            id.StartsWith("fh_", StringComparison.Ordinal) ||
            id.StartsWith("mix_", StringComparison.Ordinal) ||
            id.StartsWith("boot_", StringComparison.Ordinal);
    }
    public static bool IsSupported(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        id = id.Split('|')[0];
        for (int i = 0; i < Ids.Length; i++) if (Ids[i] == id) return true;
        return FindCustom(id) != null;
    }

    public static float GetParameter(string encoded, string key, float fallback)
    {
        if (string.IsNullOrEmpty(encoded)) return fallback;
        string[] parts = encoded.Split('|');
        for (int i = 1; i < parts.Length; i++)
        {
            string[] pair = parts[i].Split('=');
            if (pair.Length != 2 || pair[0] != key) continue;
            float value;
            if (float.TryParse(pair[1], NumberStyles.Float,
                CultureInfo.InvariantCulture, out value)) return value;
        }
        return fallback;
    }

    public static string SetParameter(string encoded, string key, float value)
    {
        string[] parts = (encoded ?? "").Split('|');
        var output = new List<string>();
        output.Add(parts[0]);
        for (int i = 1; i < parts.Length; i++)
            if (!parts[i].StartsWith(key + "=", StringComparison.Ordinal)) output.Add(parts[i]);
        output.Add(key + "=" + value.ToString("0.###", CultureInfo.InvariantCulture));
        return string.Join("|", output.ToArray());
    }

    // Used by BOTH the projectile layout and the actual pre-impact cue.
    // Never show a safe-gate hint that disagrees with the damaging pellets.
    public static int SharedGateSafeStart(
        string patternId, int row)
    {
        row = Mathf.Clamp(row, 0, 2);
        string id = (patternId ?? "").Split('|')[0];
        if (id == "boot_gate" || id == "mix_gate")
            return row == 1 ? 3 : 2;
        return -1;
    }

    public static int FullBandHitGateOpenLanes(string encodedId)
    {
        return Mathf.Clamp(Mathf.RoundToInt(
            GetParameter(encodedId, "open", 2f)), 2, 3);
    }

    public static int FullBandHitGateSafeStart(
        int row, bool mirror, int openLanes)
    {
        row = Mathf.Clamp(row, 0, 2);
        openLanes = Mathf.Clamp(openLanes, 2, 3);
        // Three-lane tutorial gate has a stationary middle opening before
        // shifting one lane; expert gate shifts each row.
        if (openLanes == 3)
            return Mathf.Clamp(mirror ? (3 - (row == 2 ? 1 : 0))
                : (2 + (row == 2 ? 1 : 0)), 0, 7 - openLanes);
        return Mathf.Clamp(mirror ? 4 - row : 2 + row,
            0, 7 - openLanes);
    }

    // The chart attack beat is the FIRST dangerous lower-field crossing.
    // Determine how early a musical volley must begin from its real movement
    // curve, rather than assuming every emitter moves at the same speed.
    // Cached because the gate-warning UI also asks for this beat offset.
    private static readonly Dictionary<string, float> RiskArrivalCache =
        new Dictionary<string, float>();

    public static float FirstRiskCrossingBeat(string encodedId)
    {
        if (string.IsNullOrEmpty(encodedId)) return 0f;
        float cached;
        if (!encodedId.StartsWith("custom_", StringComparison.Ordinal) && RiskArrivalCache.TryGetValue(encodedId, out cached))
            return cached;

        // Match Position() using the same normalized geometry as the game.
        const float width = 900f;
        const float height = 450f;
        const float riskY = -height * .22f;
        float earliest = float.PositiveInfinity;
        foreach (Pellet pellet in Generate(encodedId))
        {
            int frames = Mathf.CeilToInt(pellet.lifeBeats / .05f);
            for (int sample = 0; sample <= frames; sample++)
            {
                float beat = Mathf.Min(pellet.lifeBeats, sample * .05f);
                if (Position(pellet, beat, width, height).y > riskY)
                    continue;
                earliest = Mathf.Min(earliest, pellet.atBeat + beat);
                break;
            }
        }
        // Do not invent an impact time for a motif which never crosses
        // the lower risk line (for example a deliberately upper-only effect).
        float lead = float.IsInfinity(earliest) ? 0f : earliest;
        RiskArrivalCache[encodedId] = lead;
        return lead;
    }

    public static Vector2 Position(Pellet s, float elapsedBeats, float width, float height)
    {
        float t = Mathf.Max(0f, elapsedBeats);
        float movingT = t;
        if (s.pauseLength > 0f && t > s.pauseStart)
            movingT -= Mathf.Min(s.pauseLength, t - s.pauseStart);
        movingT = Mathf.Max(0f, movingT);
        float turnT = s.turnBeat > 0f ? Mathf.Min(movingT, s.turnBeat) : movingT;
        float afterTurn = s.turnBeat > 0f ? Mathf.Max(0f, movingT - s.turnBeat) : 0f;
        float distance1 = s.speed * turnT + 0.5f * s.acceleration * turnT * turnT;
        // The new charge motif is straight and uses a continuous distance
        // integral with a beat-locked change of velocity.
        if(s.boostBeat>0f&&s.boostSpeed>0f)
            distance1=s.speed*Mathf.Min(turnT,s.boostBeat)+s.boostSpeed*Mathf.Max(0f,turnT-s.boostBeat);
        float velocityAtTurn = Mathf.Max(.015f, s.speed + s.acceleration * turnT);
        float distance2 = velocityAtTurn * afterTurn + .5f * s.acceleration * afterTurn * afterTurn;
        distance1 = Mathf.Max(0f, distance1);
        distance2 = Mathf.Max(0f, distance2);
        float a = s.angle * Mathf.Deg2Rad;
        float b = (s.angle + s.turnDegrees) * Mathf.Deg2Rad;
        Vector2 d1 = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 d2 = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
        Vector2 local = new Vector2((s.origin.x - .5f) * width, (.5f - s.origin.y) * height)
                        + (d1 * distance1 + d2 * distance2) * height;
        if (Mathf.Abs(s.wave) > .0001f)
        {
            Vector2 side = new Vector2(-d1.y, d1.x);
            float offset = s.wave * Mathf.Sin(movingT * s.waveCycles * Mathf.PI * 2f + s.wavePhase);
            // Begin at the specified origin even when phase is nonzero.
            offset -= s.wave * Mathf.Sin(s.wavePhase);
            local += side * offset * height;
        }
        if (s.referenceAspect && height > .001f)
        {
            float originX=(s.origin.x-.5f)*width;
            local.x=originX+(local.x-originX)*(width/(height*2f));
        }
        return local;
    }

    public static float ChargeWarningProgress(Pellet pellet,float elapsedBeats)
    {
        if(pellet.boostBeat<=0f||pellet.boostSpeed<=0f)return 0f;
        return Mathf.Clamp01((elapsedBeats-pellet.boostBeat+Mathf.Max(.01f,pellet.boostWarn))/
            Mathf.Max(.01f,pellet.boostWarn));
    }

    private static void Add(List<Pellet> list, float beat, float x, float y,
        float angle, float speed, int color = 0, float life = 13f,
        float accel = 0f, float wave = 0f, float freq = 0f, float phase = 0f,
        float turn = 0f, float bend = 0f, float pause = 0f, float pauseLen = 0f,
        bool splitFragment = false)
    {
        list.Add(new Pellet
        {
            atBeat = beat,
            lifeBeats = life,
            origin = new Vector2(x, y),
            angle = angle,
            speed = speed,
            acceleration = accel,
            wave = wave,
            waveCycles = freq,
            wavePhase = phase,
            turnBeat = turn,
            turnDegrees = bend,
            pauseStart = pause,
            pauseLength = pauseLen,
            splitFragment = splitFragment,
            color = color
        });
    }

    // Pop'n Dash clicks are GLOBAL timed button inputs, not positions
    // where the mouse cursor must travel. Never delete projectiles because
    // a visual note icon happens to occupy their trajectory. That old
    // position-based filter made the same attack play differently depending
    // on unrelated artwork coordinates. Keep each authored motif intact.
    //
    // Preserve the existing quarter-beat emission grid so pop_* barrage
    // gestures remain musically predictable. Editor and runtime both use
    // this method, with the same deterministic pellet list.
    public static List<Pellet> GenerateForChart(
        string encodedId, float attackBeat, MouseModeChartData chart)
    {
        List<Pellet> pellets = Generate(encodedId);
        if (!string.IsNullOrEmpty(encodedId) &&
            encodedId.StartsWith("pop_", StringComparison.Ordinal))
        {
            for (int i = 0; i < pellets.Count; i++)
            {
                Pellet shot = pellets[i];
                shot.atBeat = Mathf.Round(shot.atBeat * 4f) * .25f;
                pellets[i] = shot;
            }
        }
        // Song-authored offsets are applied only after the legacy chart
        // schedule has been generated (including pop quarter-beat snapping).
        // Each simultaneous volley stays intact; trajectory/lifetime are
        // unchanged. The editor and live director share this method.
        if (!ApplyAuthoredWaveTiming(encodedId, pellets))
            Debug.LogError("Invalid authored wavesync: " + encodedId);
        // Explicit, chart-authored rhythm-focus relief. Keep all authored
        // release groups, original risk lead and retained trajectories.
        // Generate() is deliberately unchanged for lead calculation.
        ApplyRhythmFocusRelief(pellets,GetParameter(encodedId,"relief",1f));
        return pellets;
    }

    public static void ApplyRhythmFocusRelief(List<Pellet> pellets,float fraction)
    {
        if(pellets==null||pellets.Count==0||fraction>=.999f)return;
        fraction=Mathf.Clamp(fraction,.15f,1f);
        var waves=new SortedDictionary<float,List<Pellet>>();
        foreach(Pellet pellet in pellets)
        {
            if(!waves.TryGetValue(pellet.atBeat,out var group))
            {
                group=new List<Pellet>();
                waves.Add(pellet.atBeat,group);
            }
            group.Add(pellet);
        }
        pellets.Clear();
        foreach(var wave in waves.Values)
        {
            // Even sampling retains the occupied angular extent without
            // filling any previously open sector. At least one shot remains.
            wave.Sort((a,b)=>a.angle.CompareTo(b.angle));
            int keep=Mathf.Clamp(Mathf.RoundToInt(wave.Count*fraction),1,wave.Count);
            if(keep==1){pellets.Add(wave[wave.Count/2]);continue;}
            for(int i=0;i<keep;i++)
                pellets.Add(wave[Mathf.RoundToInt(i*(wave.Count-1f)/(keep-1))]);
        }
    }

    public static bool ApplyAuthoredWaveTiming(string encodedId,List<Pellet> pellets)
    {
        if(string.IsNullOrEmpty(encodedId))return true;
        string value=null;
        foreach(string part in encodedId.Split('|'))
            if(part.StartsWith("wavesync=",StringComparison.Ordinal))
                value=part.Substring("wavesync=".Length);
        if(value==null)return true;
        var groups=new SortedSet<float>();
        foreach(Pellet p in pellets)groups.Add(p.atBeat);
        string[] fields=value.Split(',');
        if(fields.Length!=groups.Count)return false;
        var map=new Dictionary<float,float>();
        int i=0;float previous=float.NegativeInfinity;
        foreach(float at in groups)
        {
            if(!float.TryParse(fields[i++],NumberStyles.Float,CultureInfo.InvariantCulture,out float shift)||
                float.IsNaN(shift)||float.IsInfinity(shift)||Mathf.Abs(shift)>4f)
                return false;
            float next=at+shift;
            if(next<0f||next<=previous+.00001f)return false;
            map.Add(at,next);
            previous=next;
        }
        for(int p=0;p<pellets.Count;p++)
        {
            Pellet shot=pellets[p];
            shot.atBeat=map[shot.atBeat];
            pellets[p]=shot;
        }
        return true;
    }

    public static List<Pellet> Generate(string id)
    {
        string encoded = id ?? "";
        id = encoded.Split('|')[0];
        var custom = FindCustom(id);
        if (custom != null) return custom.Build();
        if(id=="music_fan")return GenerateMusicFan(encoded);
        if (UsesChoreography(encoded)) return GenerateChoreography(encoded);
        var s = new List<Pellet>(220);
        const float v = .112f;
        switch (id)
        {
            case "adv_chargefan":
            {
                int count=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"count",13f)),5,39);
                int waves=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"waves",2f)),1,6);
                float source=Mathf.Clamp(GetParameter(encoded,"source",.5f),.12f,.88f);
                float chargeWaveSpacing=Mathf.Clamp(GetParameter(encoded,"spacing",1.5f),.5f,8f);
                float delay=Mathf.Clamp(GetParameter(encoded,"boost",2.5f),1.5f,8f);
                float warning=Mathf.Clamp(GetParameter(encoded,"warn",1.1f),1f,delay);
                float slow=Mathf.Clamp(GetParameter(encoded,"slow",.055f),.025f,.10f);
                float fast=Mathf.Clamp(GetParameter(encoded,"fast",.25f),slow*1.5f,.40f);
                float chargeFanSpread=Mathf.Clamp(GetParameter(encoded,"spread",106f),40f,150f);
                for(int waveIndex=0;waveIndex<waves;waveIndex++)
                    for(int i=0;i<count;i++)
                    {
                        float angle=-90f+Mathf.Lerp(-chargeFanSpread*.5f,chargeFanSpread*.5f,i/(float)(count-1))+
                            (waveIndex%2==0?-5f:5f);
                        // Two deliberately offset openings rather than a
                        // uniform wall. Actual route still requires playtest.
                        if(i==count/3||i==count/3+1)continue;
                        s.Add(new Pellet{atBeat=waveIndex*chargeWaveSpacing,lifeBeats=24f,
                            origin=new Vector2(source,ChoreographySourceY),angle=angle,
                            speed=slow,boostBeat=delay,boostSpeed=fast,boostWarn=warning,
                            color=0});
                    }
                break;
            }
            // BOOTBEAT: musical waves that cannot be bypassed by
            // camping at the initial center position.
            // Outer exits remain visible; avoid unavoidable full-width walls.
            case "boot_pulse":
                // Four clearly separated accents across the full playfield.
                // Rhythm-first: no central triplets after every volley.
                for (int pulse = 0; pulse < 4; pulse++)
                {
                    float direction = pulse % 2 == 0 ? 5f : -5f;
                    for (int wing = 0; wing < 4; wing++)
                    {
                        float laneX = .16f + wing * .22f;
                        float fan = (wing - 1.5f) * 6f;
                        Add(s, pulse * 1.25f, laneX, .05f,
                            -90f + fan + direction, v * 1.12f,
                            pulse % 2, 9f);
                    }
                }
                // One deliberate center-area pressure beat. Moving Pino
                // matters, but the player can still concentrate on notes.
                Add(s, 1.75f, .467f, .05f, -90f,
                    v * 1.12f, 2, 9f);
                break;
            case "boot_answer":
                // Alternating left and right calls, not simultaneous walls.
                for (int call = 0; call < 4; call++)
                {
                    bool fromLeft = call % 2 == 0;
                    for (int wing = -1; wing <= 1; wing++)
                    {
                        Add(s, call * 1.25f,
                            fromLeft ? .21f : .79f, .05f,
                            -90f + (fromLeft ? 18f : -18f) + wing * 16f,
                            v * 1.10f, call % 2, 9f);
                    }
                }
                Add(s, 2.0f, .467f, .055f, -90f,
                    v * 1.15f, 2, 9f);
                break;
            case "boot_gate":
                // Three readable gates instead of five packed 11-lane rows.
                // Each has a two-lane opening; the opening changes sides.
                for (int row = 0; row < 3; row++)
                {
                    int openFrom = SharedGateSafeStart("boot_gate", row);
                    for (int lane = 0; lane < 8; lane++)
                    {
                        if (lane >= openFrom && lane < openFrom + 2)
                            continue;
                        Add(s, row * 1.75f, .10f + lane * .114f,
                            .045f, -90f, v * 1.12f, row % 2, 9f);
                    }
                }
                Add(s, 4.25f, .467f, .045f, -90f,
                    v * 1.12f, 2, 9f);
                break;
            case "boot_sync":
                // Offbeats stay distinct. Left/right pairs occupy different
                // parts of the board and leave the middle mostly open.
                float[] syncHits = { 0f, .75f, 1.50f, 2.50f, 3.25f, 4.25f };
                for (int i = 0; i < syncHits.Length; i++)
                {
                    bool fromLeft = i % 2 == 0;
                    for (int wing = -1; wing <= 1; wing += 2)
                    {
                        Add(s, syncHits[i],
                            fromLeft ? .23f : .77f, .05f,
                            -90f + (fromLeft ? 17f : -17f) + wing * 11f,
                            v * 1.10f, i % 2, 9f);
                    }
                }
                Add(s, 1.75f, .467f, .05f, -90f,
                    v * 1.12f, 2, 9f);
                Add(s, 3.75f, .535f, .05f, -90f,
                    v * 1.12f, 2, 9f);
                break;

            // Full-Band Hit: eight deliberately different dodge gestures.
            // The chart is click-timed globally; note graphic positions do NOT
            // constrain the Pino's cursor path. Keep the centre/side escapes
            // readable and send accents in short musical groups.
            // Each pellet begins just above the playfield, not on the Pino.
            case "fh_beat":
                // Left/right 2-shot calls. The gap is on the opposite side.
                for (int call = 0; call < 4; call++)
                {
                    bool left = call % 2 == 0;
                    for (int wing = -1; wing <= 1; wing += 2)
                        Add(s, call * 1.25f, left ? .20f : .80f, -.055f,
                            -90f + (left ? 12f : -12f) + wing * 9f,
                            .174f, call % 2, 10f);
                }
                // An audible center accent asks a stationary Pino to dodge,
                // while the wide side lanes remain open.
                Add(s, 2.5f, .50f, -.055f, -90f, .174f, 2, 10f);
                break;
            case "fh_curtain":
                // Three clean curtains separated by ample movement time.
                // The broad central hole drifts only one narrow step.
                for (int row = 0; row < 3; row++)
                {
                    float shift = row == 1 ? .055f : row == 2 ? -.055f : 0f;
                    float[] lanes = { .12f, .29f, .71f, .88f };
                    for (int lane = 0; lane < lanes.Length; lane++)
                        Add(s, row * 2.50f, lanes[lane] + shift, -.055f,
                            -90f, .170f, row % 2, 9f);
                }
                break;
            case "fh_cross":
                // Two symmetric slants, alternating in three separated beats.
                // Aim is never homing; the middle changes pressure gradually.
                for (int wave = 0; wave < 3; wave++)
                {
                    float bend = wave == 1 ? 4f : 0f;
                    Add(s, wave * 1.75f, .17f, -.055f,
                        -75f + bend, .175f, 0, 10f);
                    Add(s, wave * 1.75f, .83f, -.055f,
                        -105f - bend, .175f, 1, 10f);
                }
                // A predictable middle pulse prevents permanent safe camping.
                Add(s, 1.75f, .50f, -.055f, -90f, .175f, 2, 10f);
                break;
            case "fh_gate":
                // Authored safe channel with a previewable passage.
                // The wheel-section variant widens it to three lanes and
                // delays the move; the later challenge keeps two lanes.
                bool mirrorGate = GetParameter(encoded, "mirror", 0f) > .5f;
                int openLanes = FullBandHitGateOpenLanes(encoded);
                for (int row = 0; row < 3; row++)
                {
                    int safeStart = FullBandHitGateSafeStart(
                        row, mirrorGate, openLanes);
                    for (int lane = 0; lane < 7; lane++)
                    {
                        if (lane >= safeStart &&
                            lane < safeStart + openLanes) continue;
                        Add(s, row * 2.50f, .11f + lane * .13f, -.055f,
                            -90f, .171f, row % 2, 10f);
                    }
                }
                break;
            case "fh_sweep":
                // One stroke left-to-right, then an answering return.
                // Individual accents do not form an instant solid wall.
                for (int step = 0; step < 8; step++)
                {
                    int lane = step < 4 ? step : 7 - step;
                    Add(s, step * .75f,
                        step == 4 ? .50f : .18f + lane * .20f, -.055f,
                        -90f + (step < 4 ? 4f : -4f), .176f,
                        step < 4 ? 0 : 1, 10f);
                }
                break;
            case "fh_orbit":
                // Small, predictable sine motion; fewer shots than a rain grid.
                // This is a moving stream, not a screen-filling spiral.
                for (int step = 0; step < 10; step++)
                {
                    float phase = step * .64f;
                    Add(s, step * .75f,
                        .50f + .22f * Mathf.Sin(phase), -.055f,
                        step == 0 ? -90f : -90f + 7f * Mathf.Cos(phase), .171f,
                        step % 2, 9f, 0f, .024f, .17f, step * .22f);
                }
                break;
            case "fh_comet":
                // A visible seed separates into four children after two beats.
                // Children appear at the actual split point (no teleport).
                for (int seed = 0; seed < 2; seed++)
                {
                    float start = seed * 3.25f;
                    Add(s, start, seed == 0 ? .28f : .72f, -.055f,
                        -90f, .169f, 3, 2f);
                    Pellet parent = s[s.Count - 1];
                    Vector2 split = Position(parent, 2f, 1f, 1f);
                    for (int wing = -2; wing <= 2; wing++)
                    {
                        if (wing == 0) continue;
                        Add(s, start + 2f, split.x + .5f,
                            .5f - split.y, -90f + wing * 14f,
                            .180f, 3, 9f, splitFragment: true);
                    }
                }
                // Short central seed makes the splitting wings a dodge choice
                // instead of leaving a permanently empty centre.
                Add(s, 1.75f, .5f, -.055f, -90f, .169f, 3, 10f);
                break;
            case "fh_finale":
                // Open -> answer -> central accent -> parting fan.
                // Different screen regions take turns; no all-lane flood.
                float[] finalBeats = { 0f, 1.5f, 3.0f, 4.5f };
                for (int phase = 0; phase < finalBeats.Length; phase++)
                {
                    float[] positions = phase == 0 ?
                        new float[] { .22f, .78f } :
                        phase == 1 ? new float[] { .12f, .26f, .40f } :
                        phase == 2 ? new float[] { .50f } :
                        new float[] { .60f, .74f, .88f };
                    foreach (float x in positions)
                        Add(s, finalBeats[phase], x, -.055f,
                            phase == 2 ? -90f : -90f + (x < .5f ? 5f : -5f),
                            .178f, phase % 3, 10f);
                }
                break;

            // Readable mixed-mode motifs. Each has a different dodge rule
            // (fan, cross, gap, sweep, echo, split, moving ribbon).
            // Max ~16 projectiles per event, no procedural random walls.
            case "mix_arc":
                // Alternating four-shot fans from distinct left/right sources.
                for (int volley = 0; volley < 3; volley++)
                {
                    bool left = volley % 2 == 0;
                    float x = left ? .23f : .77f;
                    for (int wing = -2; wing <= 2; wing++)
                    {
                        if (wing == 0) continue;
                        Add(s, volley * 1.50f, x, .055f,
                            -90f + (left ? 13f : -13f) + wing * 10f,
                            v * 1.08f, volley % 2, 10f);
                    }
                }
                break;
            case "mix_cross":
                // Mirrored diagonal pairs alternate; the middle stays readable.
                for (int wave = 0; wave < 3; wave++)
                {
                    float outward = wave % 2 == 0 ? 0f : 7f;
                    for (int wing = 0; wing < 2; wing++)
                    {
                        Add(s, wave * 1.50f,
                            .14f, .06f, -90f + 24f + outward + wing * 12f,
                            v * 1.05f, 1, 10f);
                        Add(s, wave * 1.50f + .50f,
                            .86f, .06f, -90f - 24f - outward - wing * 12f,
                            v * 1.05f, 0, 10f);
                    }
                }
                break;
            case "mix_gate":
                // Three lanes of deliberately open corridors; openings shift.
                for (int row = 0; row < 3; row++)
                    for (int lane = 0; lane < 7; lane++)
                    {
                        int openFrom = SharedGateSafeStart("mix_gate", row);
                        if (lane >= openFrom &&
                            lane < openFrom + 2) continue;
                        Add(s, row * 1.75f, .11f + lane * .13f, .045f,
                            -90f, v * 1.06f, row % 2, 9f);
                    }
                break;
            case "mix_sweep":
                // A single wave moves right, then answers from the left.
                for (int step = 0; step < 10; step++)
                {
                    float x = step < 5 ? .15f + step * .16f :
                        .85f - (step - 5) * .16f;
                    Add(s, step * .50f, x, .05f,
                        -90f + (step < 5 ? 8f : -8f),
                        v * 1.12f, step < 5 ? 1 : 0, 9f);
                }
                break;
            case "mix_echo":
                // Call and response: three notes left, then three right.
                for (int call = 0; call < 3; call++)
                {
                    bool left = call % 2 == 0;
                    for (int wing = -1; wing <= 1; wing++)
                        Add(s, call * 1.75f,
                            left ? .29f : .71f, .055f,
                            -90f + (left ? 18f : -18f) + wing * 12f,
                            v * 1.10f, call % 2, 9f);
                }
                break;
            case "mix_comet":
                // A slow seed splits into four readable diagonal children.
                for (int seed = 0; seed < 2; seed++)
                {
                    float start = seed * 2.25f;
                    float sourceX = seed == 0 ? .30f : .70f;
                    Add(s, start, sourceX, .05f, -90f,
                        v * .76f, 3, 2.0f);
                    Pellet parent = s[s.Count - 1];
                    Vector2 splitPoint = Position(parent, 2.0f, 1f, 1f);
                    for (int wing = -2; wing <= 2; wing++)
                    {
                        if (wing == 0) continue;
                        Add(s, start + 2f, splitPoint.x + .5f,
                            .5f - splitPoint.y, -90f + wing * 17f,
                            v * 1.05f, 3, 9f, splitFragment: true);
                    }
                }
                break;
            case "mix_ribbon":
                // A quiet sine-like stream, visibly curving without tracking.
                for (int step = 0; step < 12; step++)
                {
                    float x = .50f + .27f * Mathf.Sin(step * .50f);
                    Add(s, step * .50f, x, .055f,
                        -90f + 10f * Mathf.Cos(step * .50f),
                        v * 1.08f, step % 2, 10f,
                        0f, .035f, .21f, step * .4f);
                }
                break;

            // Pop'n Dash: nine chart-authored motifs. The editor and runtime
            // consume the same deterministic trajectories; no random spawns.
            // Each has a recognizable rhythm and open routes for mouse notes.
            case "pop_twinfan":
                for (int volley = 0; volley < 3; volley++)
                    for (int side = 0; side < 2; side++)
                        for (int wing = -1; wing <= 1; wing++)
                        {
                            if (wing == 0) continue;
                            float sourceX = side == 0 ? .30f : .70f;
                            float heading = -90f + wing * 12f + (side == 0 ? -8f : 8f);
                            Add(s, volley * 1.65f + side * .30f,
                                sourceX, .075f, heading, v * .94f,
                                side, 13f);
                        }
                break;
            case "pop_echo":
                for (int phrase = 0; phrase < 3; phrase++)
                {
                    bool left = phrase % 2 == 0;
                    float sourceX = left ? .28f : .72f;
                    for (int echo = 0; echo < 2; echo++)
                        for (int wing = -1; wing <= 1; wing++)
                            Add(s, phrase * 1.85f + echo * .28f,
                                sourceX, .07f,
                                -90f + wing * 15f + (left ? 8f : -8f),
                                v * (.86f + echo * .06f), 1, 12f);
                }
                break;
            case "pop_pendulum":
                for (int step = 0; step < 9; step++)
                {
                    float sourceX = .50f + .23f * Mathf.Sin(step * .48f);
                    for (int side = -1; side <= 1; side += 2)
                        Add(s, step * .62f,
                            sourceX, .06f, -90f + side * 14f,
                            v * .94f, 2, 12f);
                }
                break;
            case "pop_ribbon":
                for (int step = 0; step < 16; step++)
                {
                    float sourceX = .50f + .21f * Mathf.Sin(step * .33f);
                    Add(s, step * .34f, sourceX, .035f,
                        -90f + 9f * Mathf.Cos(step * .33f),
                        v * .96f, 2, 12f, 0f,
                        .040f, .29f, step * .38f);
                }
                break;
            case "pop_gate":
                for (int row = 0; row < 4; row++)
                {
                    // Every wall has a two-column opening; it drifts gradually.
                    int gap = 2 + Mathf.RoundToInt(1.1f * Mathf.Sin(row * .45f));
                    for (int lane = 0; lane < 8; lane++)
                    {
                        if (Mathf.Abs(lane - gap) <= 1) continue;
                        Add(s, row * 1.3f, .10f + lane * .113f,
                            .035f, -90f, v * .86f, 0, 12f);
                    }
                }
                break;
            case "pop_pinwheel":
                for (int tick = 0; tick < 12; tick++)
                    for (int arm = 0; arm < 2; arm++)
                    {
                        float a = -90f + tick * 30f + arm * 180f;
                        Add(s, tick * .50f, .50f, .12f, a,
                            v * .78f, 1, 11f);
                    }
                break;
            case "pop_aim":
                // Readable diagonal fan, with its direction locked at launch.
                // Unlike an invisible homing attack, no trajectory changes.
                for (int volley = 0; volley < 5; volley++)
                {
                    bool left = volley % 2 == 0;
                    for (int wing = -1; wing <= 1; wing++)
                        Add(s, volley * 1.4f,
                            left ? .30f : .70f, .07f,
                            -90f + (left ? -17f : 17f) + wing * 11f,
                            v * .96f, 3, 12f);
                }
                break;
            case "pop_pulse":
                for (int pulse = 0; pulse < 5; pulse++)
                    for (int wing = -2; wing <= 2; wing++)
                    {
                        if (wing == 0) continue;
                        Add(s, pulse * 1.05f,
                            .50f, .09f, -90f + wing * 12.5f,
                            v * (pulse % 2 == 0 ? .82f : .97f), 2, 12f);
                    }
                break;
            case "pop_seedflower":
                for (int seed = 0; seed < 3; seed++)
                {
                    float start = seed * 2.0f;
                    float sourceX = .30f + seed * .20f;
                    Add(s, start, sourceX, .05f, -90f,
                        v * .66f, 3, 2.2f);
                    Pellet parent = s[s.Count - 1];
                    Vector2 split = Position(parent, 2.2f, 1f, 1f);
                    for (int wing = -2; wing <= 2; wing++)
                    {
                        if (wing == 0) continue;
                        Add(s, start + 2.2f, split.x + .5f, .5f - split.y,
                            -90f + wing * 16f, v * .91f, 3, 10f, splitFragment: true);
                    }
                }
                break;
            case "adv_helix":
                for (int k = 0; k < 36; k++) for (int arm = 0; arm < 2; arm++)
                        Add(s, k * .25f, .5f, .13f, -90f + k * 15f + arm * 180f, v * .80f, arm, 15f);
                break;
            case "adv_flower":
                for (int volley = 0; volley < 5; volley++) for (int i = 0; i < 24; i++)
                    {
                        float a = i * 15f + volley * 9f;
                        // A fan-shaped missing petal centered downward makes an entrance.
                        if (Mathf.Abs(Mathf.DeltaAngle(a, -90f + volley * 5f)) < 23f) continue;
                        Add(s, volley * 1.5f, .5f, .18f, a, v * (.63f + .12f * Mathf.Sin(i * Mathf.PI / 6f)), 2);
                    }
                break;
            case "adv_vortex":
                for (int k = 0; k < 48; k++)
                {
                    float a = -90f + k * 16f;
                    Add(s, k * .1875f, .5f + .13f * Mathf.Sin(k * .14f), .12f, a, v * .72f, 1,
                        15f, 0f, .035f, .30f, k * .34f);
                }
                break;
            case "adv_accel":
                for (int wave = 0; wave < 9; wave++) for (int j = -2; j <= 2; j++)
                        Add(s, wave * .75f, .5f, .08f, -90f + j * 10f + Mathf.Sin(wave * .8f) * 12f,
                            v * .30f, 3, 13f, v * .015f);
                break;
            case "adv_brake":
                for (int wave = 0; wave < 7; wave++) for (int j = -3; j <= 3; j++)
                        Add(s, wave * .85f, .5f, .075f, -90f + j * 12f, v * .74f, 2, 15f,
                            0f, 0f, 0f, 0f, 0f, 0f, 1.7f, 1.0f);
                break;
            case "adv_turn":
                for (int wave = 0; wave < 7; wave++) for (int j = -3; j <= 3; j++)
                        Add(s, wave * 1f, .5f, .09f, -90f + j * 8f, v * .89f, 0, 14f,
                            0f, 0f, 0f, 0f, 2.5f, (wave % 2 == 0 ? 34f : -34f));
                break;
            case "adv_wave":
                for (int wave = 0; wave < 10; wave++) for (int j = -2; j <= 2; j++)
                        Add(s, wave * .6f, .5f, .08f, -90f + j * 10f, v * .84f, 1, 14f,
                            0f, .075f, .23f, ((wave + j) % 4) * .60f);
                break;
            case "adv_lattice":
                for (int row = 0; row < 9; row++) for (int col = 0; col < 9; col++)
                    {
                        if (Mathf.Abs(col - (row % 2 == 0 ? 3 : 5)) <= 1) continue;
                        Add(s, row * .75f, .10f + col * .10f, .025f, -90f, v * .93f, 0, 13f);
                    }
                break;
            case "adv_gateflow":
                for (int row = 0; row < 12; row++)
                {
                    int gap = 3 + Mathf.RoundToInt(1.5f * Mathf.Sin(row * .40f));
                    for (int col = 0; col < 11; col++)
                    {
                        if (Mathf.Abs(col - gap) <= 2) continue;
                        Add(s, row * .65f, .07f + col * .086f, .025f, -90f, v * .92f, 2, 13f);
                    }
                }
                break;
            case "adv_chain":
                for (int seed = 0; seed < 6; seed++)
                {
                    float x = .17f + seed * .13f;
                    Add(s, seed * .9f, x, .04f, -90f, v * .62f, 3, 2f);
                    Pellet parent = s[s.Count - 1];
                    Vector2 split = Position(parent, 2f, 1f, 1f);
                    for (int j = -2; j <= 2; j++)
                        Add(s, seed * .9f + 2f, split.x + .5f, .5f - split.y, -90f + j * 17f, v * .79f, 3, 12f, splitFragment: true);
                }
                break;
            case "adv_orbit":
                for (int row = 0; row < 16; row++) for (int j = -2; j <= 2; j++)
                        Add(s, row * .5f, .5f, .11f, -90f + j * 9f, v * .72f, 1, 14f,
                            0f, .055f, .43f, row * .38f);
                break;
            case "adv_ribbon":
                for (int row = 0; row < 26; row++)
                {
                    float x = .5f + .26f * Mathf.Sin(row * .28f);
                    for (int j = -1; j <= 1; j++)
                        Add(s, row * .32f, x + j * .026f, .04f, -90f + (j * 9f), v * .85f, 2, 14f);
                }
                break;
            case "adv_crossfire":
                for (int volley = 0; volley < 10; volley++)
                {
                    bool left = volley % 2 == 0;
                    for (int j = -2; j <= 2; j++)
                        Add(s, volley * .75f, left ? .07f : .93f, .10f,
                            left ? -45f + j * 9f : -135f + j * 9f, v * .80f, 0, 14f);
                }
                break;
            case "adv_clock":
                for (int tick = 0; tick < 12; tick++)
                {
                    float a = -90f + tick * 30f;
                    for (int j = -2; j <= 2; j++)
                        Add(s, tick * .75f, .5f, .18f, a + j * 6f, v * .75f, 3, 14f);
                }
                break;
        }
        float speed = Mathf.Clamp(GetParameter(encoded, "speed", 1f), .40f, 1.6f);
        float spacing = Mathf.Clamp(GetParameter(encoded, "spacing", 1f), .55f, 1.8f);
        float rotation = Mathf.Clamp(GetParameter(encoded, "rotation", 0f), -90f, 90f);
        float sourceCenterX = Mathf.Clamp(GetParameter(encoded, "x", .5f), .2f, .8f);
        float spread = Mathf.Clamp(GetParameter(encoded, "spread", 1f), .7f, 1.7f);
        float density = Mathf.Clamp(GetParameter(encoded, "density", 1f), .35f, 1f);
        for (int i = 0; i < s.Count; i++)
        {
            Pellet pellet = s[i];
            pellet.speed *= speed;
            pellet.acceleration *= speed;
            pellet.atBeat *= spacing;
            // Spread is spatial (not temporal). Preserve downwards firing as the
            // centerline and fan out deviations from it.
            float heading = Mathf.DeltaAngle(-90f, pellet.angle);
            pellet.angle = -90f + heading * spread + rotation;
            pellet.origin.x = Mathf.Clamp(sourceCenterX + (pellet.origin.x - .5f) * spread, .035f, .965f);
            s[i] = pellet;
        }
        // Density is deterministic so preview and runtime select identical shots.
        // Density 1 retains the exact original pattern; smaller values omit
        // some projectiles without increasing speed or changing music timing.
        if (density < .999f)
            for (int i = s.Count - 1; i >= 0; i--)
            {
                float choice = ((i * 73 + 19) % 101) / 101f;
                if (choice >= density) s.RemoveAt(i);
            }
        AppendPopFanWings(s, encoded, id);
        AppendMusicalReply(s, encoded, id);
        AppendAttackPhrases(s, encoded, id);
        return s;
    }



    // Explicit pulse offsets come from the original audio timeline.
    // Unlike impact-aligned legacy motifs, this event beat is a release.
    private static List<Pellet> GenerateMusicFan(string encoded)
    {
        var result=new List<Pellet>(120);
        float defaultSource=Mathf.Clamp(GetParameter(encoded,"source",.5f),.12f,.88f);
        int lanes=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"lanes",13f)),5,41);
        int pulses=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"pulses",3f)),1,12);
        float flight=Mathf.Clamp(GetParameter(encoded,"flight",4f),2f,9f);
        float initialGap=Mathf.Clamp(GetParameter(encoded,"gapx",.5f),.12f,.88f);
        float opening=Mathf.Clamp(GetParameter(encoded,"gapwidth",.26f),.10f,.70f);
        float drift=Mathf.Clamp(GetParameter(encoded,"drift",.10f),-.35f,.35f);
        float lo=Mathf.Clamp(GetParameter(encoded,"lo",.04f),.015f,.80f);
        float hi=Mathf.Clamp(GetParameter(encoded,"hi",.96f),lo+.15f,.985f);
        int defaultForm = Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded, "form", 0f)), 0, 3);
        float previous=0f;
        for(int row=0;row<pulses;row++)
        {
            float at=row==0?0f:Mathf.Clamp(GetParameter(encoded,"p"+row,previous+1f),previous+.125f,32f);
            previous=at;
            int form = Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded, "f"+row, defaultForm)), 0, 3);
            float volleyFlight = Mathf.Clamp(GetParameter(encoded,"flight"+row,flight),2f,9f);
            float source=Mathf.Clamp(GetParameter(encoded,"s"+row,defaultSource),.12f,.88f);
            // Per-volley openings allow a musical response to turn the dodge
            // route back across the field without altering release times.
            float gap=Mathf.Clamp(GetParameter(encoded,"g"+row,initialGap+row*drift),.12f,.88f);
            // A side volley uses the gap on the vertical axis.
            float side = GetParameter(encoded, "side"+row, 0f);
            bool fromSide = side != 0f;
            float originX = fromSide ? (side < 0f ? .065f : .935f) : source;
            float originY = fromSide ? (side < 0f ? .48f : .58f) : ChoreographySourceY;
            for(int i=0;i<lanes;i++)
            {
                float target=Mathf.Lerp(lo,hi,i/(float)(lanes-1));
                if(Mathf.Abs(target-gap)<opening*.5f)continue;
                float targetX = fromSide ? 1f - originX : target;
                float targetY = fromSide ? target : .72f;
                float dx = (targetX - originX) * 2f;
                float dy = fromSide ? originY - targetY : -.54f;
                // The authored release beat and target gap are shared, but
                // each form has a different silhouette and arrival rhythm.
                // form=0 preserves the original equal-arrival trajectory.
                float distance=Mathf.Sqrt(dx*dx+dy*dy);
                float travel=volleyFlight;
                float curve=Mathf.Clamp(GetParameter(encoded,"curve",0f),-.075f,.075f);
                if(fromSide) curve=0f;
                else if(form==1) // radial: same speed, spreading circular wavefront
                    travel=volleyFlight*distance/.78f;
                else if(form==2) // echo: alternating fast and slow lanes
                    travel=volleyFlight*((i+row)%2==0?.88f:1.16f);
                else if(form==3) // two opposed flowing ribbons
                    curve=(target<gap?-1f:1f)*((row%2==0)?1f:-1f)*
                        Mathf.Max(.025f,Mathf.Abs(curve));
                Add(result,at,originX,originY,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg,
                    distance/travel,row%2,Mathf.Max(volleyFlight,travel)*3f,
                    wave:curve, freq:1f/travel);
            }
        }
        return NormalizeChoreography(result);
    }

    // Song-authored v2 gestures use one visible emitter. The target lanes
    // are at the same lower-field reference line used by the existing audit.
    // Travel time is selected per cue from its tempo, not per frame.
    public static bool UsesChoreography(string encoded)
    {
        return GetParameter(encoded,"choreo",0f) >= .5f &&
            !string.IsNullOrEmpty(encoded) && !encoded.Split('|')[0].Contains("gate");
    }

    public const float ChoreographySourceY = .18f;
    public static float ChoreographySourceX(string encoded)
    {
        return Mathf.Clamp(GetParameter(encoded,"source",.5f),.30f,.70f);
    }

    private static List<Pellet> GenerateChoreography(string encoded)
    {
        if (GetParameter(encoded,"phrase",0f) >= .5f)
            return GenerateMusicalPhrase(encoded);
        var result = new List<Pellet>(64);
        int shape = Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"shape",0f)),0,4);
        int waves = Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"waves",4f)),2,9);
        int lanes = Mathf.RoundToInt(GetParameter(encoded,"lanes",7f)) >= 9 ? 9 : 7;
        bool mirror = GetParameter(encoded,"flip",0f) >= .5f;
        float cadence = Mathf.Clamp(GetParameter(encoded,"cadence",1.5f),1f,4f);
        float flight = Mathf.Clamp(GetParameter(encoded,"flight",4f),3f,9f);
        float sourceX = ChoreographySourceX(encoded);
        int gesture=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"gesture",0f)),0,7);
        if(gesture!=0)
            return GenerateFlowGesture(gesture,waves,lanes,cadence,flight,sourceX,mirror);
        float mass=Mathf.Clamp(GetParameter(encoded,"mass",1f),1f,2.5f);
        int last = lanes-1;
        for (int wave=0;wave<waves;wave++)
        {
            float beat = wave*cadence;
            int gapStart;
            int center;
            switch(shape)
            {
                case 0: // Alternate a wide opening, then return.
                    gapStart = (wave/2)%2==0 ? 1 : last-3;
                    center = -1;
                    break;
                case 1: // Sweep one cluster across the field and back.
                    int span = last-2;
                    int sweep = (wave*2)%(span*2);
                    center = 1+(sweep<=span?sweep:span*2-sweep);
                    gapStart = -1;
                    break;
                case 2: // Closing wings, then a center answer.
                    center = -1;
                    gapStart = -1;
                    break;
                case 3: // Left/right call-and-response fans.
                    center = wave%2==0 ? 1 : last-1;
                    gapStart = -1;
                    break;
                default: // A slowly moving open fan, not random scatter.
                    int route = wave%(2*(last-2));
                    gapStart = route<=last-2 ? route : 2*(last-2)-route;
                    center = -1;
                    break;
            }

            var activeLanes=new List<int>(lanes);
            for(int lane=0;lane<lanes;lane++)
            {
                bool fire;
                if(shape==2)
                {
                    int distance = Mathf.Min(lane,last-lane);
                    fire = wave%3==2 ? Mathf.Abs(lane-last/2)<=1 :
                        (wave%3==0 ? distance<=1 : distance==1 || distance==2);
                }
                else if(center>=0)
                    fire = Mathf.Abs(lane-center) <= (lanes==9?2:1);
                else
                    fire = lane<gapStart || lane>=gapStart+3;

                if(fire)activeLanes.Add(lane);
            }
            // Densify between occupied neighbors, never across the intended
            // open lanes. Widen coverage while retaining equal arrival beat.
            float edge=mass>1.01f?.035f:.09f;
            void Emit(float lane)
            {
                float targetLane=mirror?last-lane:lane;
                float targetX=edge+(1f-2f*edge)*targetLane/last;
                float dx=(targetX-sourceX)*2f,dy=-(.72f-ChoreographySourceY);
                float speed=Mathf.Sqrt(dx*dx+dy*dy)/flight;
                Add(result,beat,sourceX,ChoreographySourceY,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg,
                    speed,shape==2?2:shape==4?1:0,flight*2.2f);
            }
            for(int i=0;i<activeLanes.Count;i++)
            {
                int lane=activeLanes[i];
                Emit(lane);
                if(mass>1.01f&&i+1<activeLanes.Count&&activeLanes[i+1]==lane+1)
                {
                    Emit(lane+.5f);
                    if(mass>=2.1f){Emit(lane+.25f);Emit(lane+.75f);}
                }
                // A small isolated cluster has no neighboring lane to fill.
                // Extend within its own lane, never into a removed lane.
                if(mass>1.01f&&(i==0||activeLanes[i-1]!=lane-1)&&(i+1==activeLanes.Count||activeLanes[i+1]!=lane+1))
                {
                    if(lane>0)Emit(lane-.20f);
                    if(lane<last)Emit(lane+.20f);
                }
            }
        }
        return NormalizeChoreography(result);
    }

    private static List<Pellet> NormalizeChoreography(List<Pellet> pellets)
    {
        for(int i=0;i<pellets.Count;i++)
        {
            Pellet p=pellets[i];
            p.referenceAspect=true;
            pellets[i]=p;
        }
        return pellets;
    }

    // Unlike equal-arrival lane patterns, these gestures have different
    // velocities, silhouettes and timing. Each originates at the visible
    // virus and follows a deterministic, non-homing trajectory.
    private static List<Pellet> GenerateFlowGesture(int gesture,int waves,
        int lanes,float cadence,float flight,float x,bool mirror)
    {
        var result=new List<Pellet>(96);
        float sign=mirror?-1f:1f;
        float v=.54f/flight;
        float y=ChoreographySourceY;
        for(int row=0;row<waves;row++)
        {
            float t=row*cadence;
            switch(gesture)
            {
                case 1: // Rotating fan: follow the opening between successive arms.
                    float sweep=-90f+sign*36f*Mathf.Sin(row*.85f-.65f);
                    int wings=lanes==9?2:1;
                    for(int i=-wings;i<=wings;i++)
                        Add(result,t,x,y,sweep+i*15f,v*1.08f,0,flight*2.6f);
                    break;
                case 2: // Curved ribbons: bend continuously, not suddenly at the player.
                    float center=-90f+sign*22f*Mathf.Sin(row*.72f);
                    int ribbons=lanes==9?2:1;
                    for(int i=-ribbons;i<=ribbons;i++)
                        Add(result,t,x,y,center+i*17f,v*1.04f,1,flight*2.7f,
                            0f,sign*.075f,.75f/flight,row*.53f+i*.38f);
                    break;
                case 3: // Echo: first fan and staggered second pulse, distinct speeds.
                    float side=sign*(row%2==0?-1f:1f);
                    for(int i=-1;i<=1;i++)
                        Add(result,t,x,y,-90f+side*27f+i*17f,v*1.08f,0,flight*2.5f);
                    float echo=t+Mathf.Round(cadence*.45f*4f)*.25f;
                    for(int i=-1;i<=1;i+=2)
                        Add(result,echo,x,y,-90f+side*15f+i*12f,v*.87f,2,flight*2.9f);
                    break;
                case 5: // Three interleaved spiral arms. Rotation is in launch direction, not homing.
                    for(int tick=0;tick<3;tick++)
                    {
                        float a=-90f+sign*(row*32f+tick*11f);
                        float at=t+Mathf.Round(cadence*tick/3f*4f)*.25f;
                        for(int arm=0;arm<3;arm++)
                            Add(result,at,x,y,a+arm*120f,v*1.06f,arm%2,flight*3f);
                    }
                    break;
                case 6: // Opening/closing petals with a broad center escape and alternating side.
                    float opening=26f+15f*Mathf.Sin(row*.85f);
                    for(int wing=-1;wing<=1;wing+=2)
                        for(int spoke=0;spoke<(lanes==9?4:3);spoke++)
                            Add(result,t,x,y,-90f+wing*(opening+spoke*12f)+
                                sign*9f*Mathf.Sin(row*.9f),v*(.94f+spoke*.045f),wing>0?1:0,flight*2.8f);
                    break;
                case 7: // Two distinct speed layers; visible stream followed by an answering fan.
                    for(int tick=0;tick<3;tick++)
                        Add(result,t+Mathf.Round(cadence*tick/3f*4f)*.25f,x,y,
                            -90f+sign*40f*Mathf.Sin((row*3+tick)*.35f),v*.96f,1,flight*3f,
                            0f,sign*.035f,.55f/flight,row*.25f);
                    if(row%2==0)
                        for(int wing=-2;wing<=2;wing++)
                            Add(result,t,x,y,-90f+wing*21f,v*1.24f,2,flight*2.6f);
                    break;
                default: // Rotating radial crown: a moving open wedge, no aimed shots.
                    int spokes=lanes==9?12:10;
                    float turn=sign*row*12f;
                    float open=-90f+sign*36f*Mathf.Sin(row*.62f);
                    for(int i=0;i<spokes;i++)
                    {
                        float angle=-90f+turn+i*360f/spokes;
                        if(Mathf.Abs(Mathf.DeltaAngle(angle,open))<42f)continue;
                        Add(result,t,x,y,angle,v*1.12f,2,flight*2.8f);
                    }
                    break;
            }
        }
        return NormalizeChoreography(result);
    }


    // Musical attacks are complete multi-volley phrases. The angular gaps
    // move continuously, rather than using synchronized fixed landing lanes.
    // Each release starts at the virus. No homing or surprise lower-field spawn.
    private static List<Pellet> GenerateMusicalPhrase(string encoded)
    {
        var result=new List<Pellet>(160);
        int phrase=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"phrase",1f)),1,6);
        int waves=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"waves",5f)),2,12);
        int spokes=Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"spokes",11f)),7,17);
        float mass=Mathf.Clamp(GetParameter(encoded,"mass",1f),1f,2.5f);
        // Preserve authored escape wedge size; sample denser occupied arcs.
        int arcSpokes=Mathf.Clamp(Mathf.RoundToInt(spokes*mass),spokes,41);
        float cadence=Mathf.Clamp(GetParameter(encoded,"cadence",1.5f),.75f,4f);
        float flight=Mathf.Clamp(GetParameter(encoded,"flight",4f),3f,9f);
        float x=ChoreographySourceX(encoded), y=ChoreographySourceY;
        float flip=GetParameter(encoded,"flip",0f)>.5f?-1f:1f;
        float v=.54f/flight, life=flight*2.9f;
        float left=Mathf.Atan2(-.54f,2f*(.035f-x))*Mathf.Rad2Deg;
        float right=Mathf.Atan2(-.54f,2f*(.965f-x))*Mathf.Rad2Deg;
        float opening=spokes<=9?.22f:spokes<=11?.19f:.17f;
        for(int row=0;row<waves;row++)
        {
            float time=row*cadence;
            float gap=.5f+flip*.28f*Mathf.Sin(row*.70f-.9f);
            switch(phrase)
            {
                case 1: // Rotating open arc: read the opening and follow it.
                    PhraseArc(result,time,x,y,left,right,arcSpokes,gap,opening,
                        v*(row%2==0?1f:1.06f),row%2,life);
                    break;
                case 2: // Petal pairs: outside wings close, then an inside answer.
                    if(row%3!=2)
                    {
                        float center=.23f+flip*.08f*Mathf.Sin(row*.8f);
                        PhraseCluster(result,time,x,y,left,right,center,
                            spokes>=13?5:3,11f,v*.94f,0,life,.035f*flip,.6f/flight,mass);
                        PhraseCluster(result,time,x,y,left,right,1f-center,
                            spokes>=13?5:3,11f,v*1.04f,1,life,-.035f*flip,.6f/flight,mass);
                    }
                    else
                        PhraseCluster(result,time,x,y,left,right,.5f+flip*.10f,
                            spokes>=13?5:3,13f,v*1.10f,2,life,0f,0f,mass);
                    break;
                case 3: // Braid: alternating narrow streams traverse the field.
                    for(int tick=0;tick<3;tick++)
                    {
                        float at=time+Mathf.Round(cadence*tick/3f*4f)*.25f;
                        float u=.5f+flip*.37f*Mathf.Sin((row*3+tick)*.47f-.8f);
                        PhraseCluster(result,at,x,y,left,right,u,spokes>=13?3:2,
                            9f,v*1.02f,0,life,.038f*flip,.65f/flight,mass);
                        if(spokes>=13 && tick%2==0)
                            PhraseCluster(result,at,x,y,left,right,1f-u,2,
                                11f,v*.89f,1,life,-.038f*flip,.65f/flight,mass);
                    }
                    break;
                case 4: // Call / answer: slow arc followed by a faster accent.
                    PhraseArc(result,time,x,y,left,right,arcSpokes,gap,opening+.03f,
                        v*.93f,0,life);
                    if(row%2==0)
                        PhraseCluster(result,time+Mathf.Round(cadence*.5f*4f)*.25f,
                            x,y,left,right,1f-gap,spokes>=13?4:3,12f,v*1.19f,2,life,0f,0f,mass);
                    break;
                case 5: // Cascade: staggered speed layers, with a consistent escape side.
                    if(row%2==0)
                        PhraseArc(result,time,x,y,left,right,arcSpokes,gap,opening+.025f,
                            v*.94f,1,life);
                    else
                        for(int tick=0;tick<3;tick++)
                        {
                            float at=time+Mathf.Round(cadence*tick/3f*4f)*.25f;
                            float u=Mathf.Clamp01(1f-gap+flip*(tick-1)*.14f);
                            PhraseCluster(result,at,x,y,left,right,u,spokes>=13?3:2,
                                12f,v*1.13f,2,life,.027f*flip,.5f/flight,mass);
                        }
                    break;
                default: // Finale: a wide opening changes into a fast crossing braid.
                    if(row<waves/2)
                        PhraseArc(result,time,x,y,left,right,arcSpokes,gap,opening,
                            v*(row%2==0?.96f:1.08f),row%2,life);
                    else
                    {
                        for(int tick=0;tick<3;tick++)
                        {
                            float at=time+Mathf.Round(cadence*tick/3f*4f)*.25f;
                            float u=.5f+flip*.36f*Mathf.Sin((row*3+tick)*.52f);
                            PhraseCluster(result,at,x,y,left,right,u,3,
                                10f,v*1.07f,2,life,.025f*flip,.58f/flight,mass);
                            if(tick==1)
                                PhraseCluster(result,at,x,y,left,right,1f-u,2,
                                    12f,v*.91f,1,life,-.025f*flip,.58f/flight,mass);
                        }
                    }
                    break;
            }
        }
        return NormalizeChoreography(result);
    }

    private static void PhraseArc(List<Pellet> result,float at,float x,float y,
        float left,float right,int count,float gap,float opening,float speed,
        int color,float life)
    {
        for(int i=0;i<count;i++)
        {
            float u=(float)i/(count-1);
            if(Mathf.Abs(u-gap)<opening)continue;
            Add(result,at,x,y,Mathf.Lerp(left,right,u),speed,color,life);
        }
    }

    private static void PhraseCluster(List<Pellet> result,float at,float x,float y,
        float left,float right,float center,int count,float step,float speed,
        int color,float life,float curve,float cycles,float mass=1f)
    {
        float axis=Mathf.Lerp(left,right,Mathf.Clamp01(center));
        if(mass<=1.01f)
        {
            for(int i=0;i<count;i++)
                Add(result,at,x,y,Mathf.Clamp(axis+(i-(count-1)*.5f)*step,left-6f,right+6f),
                    speed,color,life,0f,curve,cycles,0f);
            return;
        }
        // Widen a narrow stream into a readable fan; keep exact release
        // times and avoid clamped duplicate bullets on the angular edges.
        int samples=Mathf.Clamp(Mathf.RoundToInt(count*mass),count+1,15);
        float span=Mathf.Max((count-1)*step*1.35f,step*2.6f);
        float lo=Mathf.Max(left-6f,axis-span*.5f),hi=Mathf.Min(right+6f,axis+span*.5f);
        for(int i=0;i<samples;i++)
            Add(result,at,x,y,Mathf.Lerp(lo,hi,i/(float)(samples-1)),speed,color,life,0f,curve,cycles,0f);
    }

    // Explicitly marked Pop'n Dash accents extend the outer wings of an
    // existing fan at the same musical release time. They do not create new
    // attack markers or insert unrelated, randomly timed projectiles.
    private static void AppendPopFanWings(List<Pellet> shots, string encoded, string id)
    {
        if (GetParameter(encoded,"fanwide",0f) < .5f) return;
        if (id != "pop_twinfan" && id != "pop_echo" &&
            id != "pop_pendulum" && id != "pop_aim" && id != "pop_pulse")
            return;
        int originalCount = shots.Count;
        float spread = Mathf.Clamp(GetParameter(encoded,"spread",1f),.7f,1.7f);
        float increment = (id=="pop_echo" ? 15f : id=="pop_pulse" ? 12.5f : 12f)*spread;
        // Find the two angular boundaries for each source and release.
        // Base pellets remain identical and in their original order.
        for (int i=0;i<originalCount;i++)
        {
            Pellet anchor=shots[i];
            bool first=true;
            float min=anchor.angle,max=anchor.angle;
            Pellet lower=anchor,upper=anchor;
            for (int j=0;j<originalCount;j++)
            {
                Pellet p=shots[j];
                if (Mathf.Abs(p.atBeat-anchor.atBeat)>.0001f ||
                    (p.origin-anchor.origin).sqrMagnitude>.0000001f) continue;
                if(j<i) first=false;
                if(p.angle<min){min=p.angle;lower=p;}
                if(p.angle>max){max=p.angle;upper=p;}
            }
            if(!first || max-min<1f) continue;
            lower.angle-=increment;
            upper.angle+=increment;
            shots.Add(lower);
            shots.Add(upper);
        }
    }

    // Optional, explicitly authored attack phrases. Unlike density scaling,
    // the next phrase uses a different recognizable dodge gesture.
    // Gate geometry, base projectiles, existing replies and note data are
    // unchanged. Generate is shared by runtime and the chart editor.
    private static void AppendAttackPhrases(List<Pellet> shots, string encoded, string id)
    {
        int count = Mathf.Clamp(Mathf.RoundToInt(GetParameter(encoded,"encore",0f)),0,2);
        if (count == 0 || shots.Count == 0) return;
        string first, second;
        switch (id)
        {
            case "boot_pulse": first="boot_answer"; second="boot_sync"; break;
            case "boot_answer": first="boot_sync"; second="boot_pulse"; break;
            case "boot_sync": first="boot_answer"; second="boot_pulse"; break;
            case "mix_arc": first="mix_cross"; second="mix_sweep"; break;
            case "mix_cross": first="mix_echo"; second="mix_arc"; break;
            case "mix_echo": first="mix_arc"; second="mix_ribbon"; break;
            case "mix_sweep": first="mix_arc"; second="mix_cross"; break;
            case "mix_ribbon": first="mix_sweep"; second="mix_arc"; break;
            case "mix_comet": first="mix_arc"; second="mix_echo"; break;
            case "pop_twinfan": first="pop_echo"; second="pop_pendulum"; break;
            case "pop_echo": first="pop_twinfan"; second="pop_pulse"; break;
            case "pop_pendulum": first="pop_twinfan"; second="pop_ribbon"; break;
            case "pop_ribbon": first="pop_aim"; second="pop_twinfan"; break;
            case "pop_pinwheel": first="pop_pulse"; second="pop_echo"; break;
            case "pop_aim": first="pop_twinfan"; second="pop_echo"; break;
            case "pop_pulse": first="pop_echo"; second="pop_twinfan"; break;
            case "pop_seedflower": first="pop_twinfan"; second="pop_echo"; break;
            case "fh_beat": first="fh_curtain"; second="fh_cross"; break;
            case "fh_curtain": first="fh_sweep"; second="fh_beat"; break;
            case "fh_cross": first="fh_beat"; second="fh_curtain"; break;
            case "fh_sweep": first="fh_cross"; second="fh_curtain"; break;
            case "fh_orbit": first="fh_beat"; second="fh_cross"; break;
            case "fh_comet": first="fh_cross"; second="fh_sweep"; break;
            case "fh_finale": first="fh_beat"; second="fh_curtain"; break;
            default: return;
        }
        float at = Mathf.Clamp(GetParameter(encoded,"encoreat",8f),6f,16f);
        float step = Mathf.Clamp(GetParameter(encoded,"encorestep",8f),6f,16f);
        bool impactAligned = AlignDanger(id);
        // The base phrase is already present. Compute its first actual risk
        // arrival without recursing into Generate(encoded) on this same ID.
        float baseLead = impactAligned ? FirstRiskOf(shots) : 0f;
        for (int phrase = 0; phrase < count; phrase++)
        {
            string response = phrase == 0 ? first : second;
            // Generate a clean motif, with no recursive encore parameter.
            List<Pellet> part = Generate(response);
            float responseLead = impactAligned ? FirstRiskOf(part) : 0f;
            float offset = Mathf.Max(0f,baseLead+at+phrase*step-responseLead);
            bool mirror = ((phrase + Mathf.RoundToInt(GetParameter(encoded,"encoreside",0f))) & 1) != 0;
            foreach (Pellet source in part)
            {
                Pellet pellet = source;
                pellet.atBeat += offset;
                if (mirror)
                {
                    pellet.origin.x = 1f - pellet.origin.x;
                    pellet.angle = 180f - pellet.angle;
                    pellet.turnDegrees = -pellet.turnDegrees;
                    pellet.wave = -pellet.wave;
                }
                shots.Add(pellet);
            }
        }
    }

    private static float FirstRiskOf(List<Pellet> shots)
    {
        float first = float.PositiveInfinity;
        foreach (Pellet shot in shots)
            for (int i=0;i<=Mathf.CeilToInt(shot.lifeBeats/.05f);i++)
            {
                float t = Mathf.Min(shot.lifeBeats,i*.05f);
                if (Position(shot,t,900f,450f).y > -99f) continue;
                first = Mathf.Min(first,shot.atBeat+t);
                break;
            }
        return float.IsInfinity(first) ? 0f : first;
    }

    // Optional authored second phrase. A reply is timed by its arrival at
    // the shared .72 risk line, rather than by a guessed spawn beat.
    // It does not modify the base motif, its density, or gate geometry.
    private static void AppendMusicalReply(List<Pellet> shots, string encoded, string id)
    {
        int style = Mathf.RoundToInt(GetParameter(encoded, "reply", 0f));
        if (style < 1 || style > 3 || shots.Count == 0) return;
        if (id.Contains("gate")) return;
        float lead = 0f;
        if (!id.StartsWith("pop_", StringComparison.Ordinal))
        {
            float earliest = float.PositiveInfinity;
            foreach (Pellet shot in shots)
            {
                for (int i = 0; i <= Mathf.CeilToInt(shot.lifeBeats / .05f); i++)
                {
                    float b = Mathf.Min(shot.lifeBeats, i * .05f);
                    if (Position(shot, b, 900f, 450f).y > -99f) continue;
                    earliest = Mathf.Min(earliest, shot.atBeat + b);
                    break;
                }
            }
            if (!float.IsInfinity(earliest)) lead = earliest;
        }
        float at = Mathf.Clamp(GetParameter(encoded, "replyat", 4f), 1f, 12f);
        float step = Mathf.Clamp(GetParameter(encoded, "replystep", 2f), 0f, 4f);
        float speed = Mathf.Clamp(GetParameter(encoded, "replyspeed", .15f), .08f, .24f);
        float side = GetParameter(encoded, "replyside", 1f) < 0f ? -1f : 1f;
        if (style == 1)
            AddReply(shots, lead + at, .5f, 0f, speed, 3);
        else if (style == 2)
        {
            AddReply(shots, lead + at, .5f + side * .10f, 0f, speed, 3);
            AddReply(shots, lead + at + step, .5f - side * .035f, 0f, speed, 2);
        }
        else
        {
            AddReply(shots, lead + at, .5f - side * .105f, side * 12f, speed, 3);
            AddReply(shots, lead + at, .5f + side * .16f, -side * 12f, speed, 3);
            AddReply(shots, lead + at + step, .5f, -side * 8f, speed, 2);
        }
    }

    private static void AddReply(List<Pellet> shots, float arrival, float target,
        float tilt, float speed, int color)
    {
        const float rise = .72f - .045f;
        float angle = tilt * Mathf.Deg2Rad;
        float launch = arrival - rise / (speed * Mathf.Cos(angle));
        // Never create a reply that retroactively precedes the original motif.
        if (launch < 0f) return;
        float source = target - Mathf.Tan(angle) * rise * .5f;
        Add(shots, launch, source, .045f, -90f + tilt, speed, color, 12f);
    }
}
