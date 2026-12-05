using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One animated Enemy01 per simultaneously active chart attack.
/// This is an advance warning visual: it does not spawn bullets or alter Pino's hitbox.
/// The director provides DSP-based appear/fire/last-shot/depart times.
/// </summary>
[DisallowMultipleComponent]
public sealed class MouseEnemy01TelegraphUI : MonoBehaviour
{
    [Serializable]
    public struct Cue
    {
        public double appearAt;
        public double fireAt;
        public double lastShotAt;
        public double disappearAt;
        public float sourceX;
        public double[] volleyTimes;
        public bool fixedSource;
        public bool showAtViewportEdge;
        public float sizeLimit;
        public float sourceY;
    }

    [Header("Sprite sheet: 4 columns x 3 rows")]
    [SerializeField] private string resourcePath = "MouseEnemies/Enemy01";
    [Header("Enemy size and floating")]
    [SerializeField, Min(40f)] private float maxSize = 190f;
    [SerializeField, Range(0.16f, 0.34f)] private float screenTopFraction = 0.26f;
    [SerializeField, Range(0f, 24f)] private float floatAmplitude = 10f;
    [SerializeField, Range(0.15f, 2f)] private float floatCyclesPerSecond = 0.70f;
    [SerializeField, Range(0f, 12f)] private float swayAmplitude = 4f;
    [SerializeField, Min(1f)] private float idleFPS = 6f;
    [SerializeField] private bool idlePingPong = true;
    [SerializeField, Range(0.05f, 0.45f)] private float fadeSeconds = 0.20f;
    [Header("Entrance and departure")]
    [SerializeField, Range(.10f,.60f)] private float entranceSeconds = .34f;
    [SerializeField, Range(.10f,.60f)] private float departureSeconds = .32f;
    [SerializeField, Range(0f,.8f)] private float entranceDistance = .46f;
    [SerializeField, Range(0f,.8f)] private float departureDistance = .42f;
    [Header("Actual firing response")]
    [SerializeField, Range(.05f,.3f)] private float chargeSeconds = .13f;
    [SerializeField, Range(.06f,.3f)] private float recoilSeconds = .16f;
    [SerializeField, Range(0f,.18f)] private float recoilScale = .09f;

    private sealed class ScheduledEnemy
    {
        public Cue cue;
        public int slot;
        public float phase;
    }

    private sealed class EnemyView
    {
        public RectTransform transform;
        public MouseEnemyDepartureImage image;
        public bool wasVisible;
        public float previousX;
    }

    private readonly List<ScheduledEnemy> scheduled = new List<ScheduledEnemy>();
    private readonly List<ScheduledEnemy> visible = new List<ScheduledEnemy>();
    private readonly List<EnemyView> views = new List<EnemyView>();
    private readonly List<Sprite> frames = new List<Sprite>();

    private RectTransform stage;
    private bool missingSheetWarning;

    public void Setup(RectTransform bulletLayer)
    {
        stage = bulletLayer;
        LoadFrames();
    }

    public void SetCues(List<Cue> newCues)
    {
        scheduled.Clear();
        visible.Clear();

        foreach (EnemyView view in views)
        {
            view.image.enabled = false;
            view.wasVisible = false;
        }

        if (newCues == null || stage == null)
            return;

        // Interval allocation: overlapping attack windows never share a sprite.
        // Non-overlapping events reuse the same image to avoid allocating one
        // hierarchy object for each attack over the entire song.
        List<Cue> sorted = new List<Cue>(newCues);
        sorted.Sort((a, b) => a.appearAt.CompareTo(b.appearAt));
        List<double> availableAt = new List<double>();

        for (int i = 0; i < sorted.Count; i++)
        {
            Cue cue = sorted[i];
            if (cue.disappearAt <= cue.appearAt)
                continue;

            int slot = 0;
            while (slot < availableAt.Count &&
                availableAt[slot] > cue.appearAt)
                slot++;

            if (slot == availableAt.Count)
                availableAt.Add(cue.disappearAt);
            else
                availableAt[slot] = cue.disappearAt;

            scheduled.Add(new ScheduledEnemy
            {
                cue = cue,
                slot = slot,
                phase = slot * 1.7f + (i % 3) * .6f
            });
        }

        while (views.Count < availableAt.Count)
            CreateView(views.Count);
    }

    public void Tick(double songSeconds, Rect viewport)
    {
        if (stage == null || double.IsNaN(songSeconds) || !LoadFrames())
        {
            HideAll();
            return;
        }

        visible.Clear();
        foreach (ScheduledEnemy s in scheduled)
        {
            if (songSeconds >= s.cue.appearAt &&
                songSeconds < s.cue.disappearAt)
                visible.Add(s);
        }

        // The positions are distributed so simultaneous attackers never share
        // exactly the same location, even if their sourceX values are identical.
        visible.Sort((a, b) =>
        {
            int xOrder = a.cue.sourceX.CompareTo(b.cue.sourceX);
            return xOrder != 0 ? xOrder : a.cue.fireAt.CompareTo(b.cue.fireAt);
        });

        float width = Mathf.Max(1f, stage.rect.width);
        float height = Mathf.Max(1f, stage.rect.height);
        float size = Mathf.Min(maxSize, Mathf.Max(40f, height * .42f));
        float horizontalLimit = Mathf.Max(0f, width * .5f - size * .5f - 7f);
        float verticalLimit = Mathf.Max(0f, height * .5f - size * .5f -
            floatAmplitude - 4f);
        float baselineY = Mathf.Clamp(
            (.5f - screenTopFraction) * height,
            -verticalLimit, verticalLimit);

        var save = SaveManager.Instance;
        bool fullMotion = save == null || save.Data == null || save.Data.effectDisplay;
        int count = visible.Count;
        float gap = count <= 1 ? 0f :
            Mathf.Min(size * .98f, horizontalLimit * 2f / (count - 1));
        float sourceAverage = 0f;
        foreach (ScheduledEnemy active in visible)
            sourceAverage += active.cue.sourceX;
        if (count > 0)
            sourceAverage /= count;

        float totalSpread = gap * Mathf.Max(0, count - 1);
        float leftmost = Mathf.Clamp(
            (sourceAverage - .5f) * width - totalSpread * .5f,
            -horizontalLimit, horizontalLimit - totalSpread);

        // Views belonging to inactive attacks are hidden below.
        bool[] occupied = new bool[views.Count];

        for (int i = 0; i < count; i++)
        {
            ScheduledEnemy active = visible[i];
            EnemyView view = views[active.slot];
            occupied[active.slot] = true;

            float targetX = count == 1 ?
                Mathf.Clamp((active.cue.sourceX - .5f) * width,
                    -horizontalLimit, horizontalLimit) :
                leftmost + gap * i;

            if (active.cue.fixedSource)
                targetX = (active.cue.sourceX-.5f)*width;
            if (!view.wasVisible || active.cue.fixedSource)
                view.previousX = targetX;
            else
                view.previousX = Mathf.Lerp(
                    view.previousX, targetX,
                    Mathf.Clamp01(Time.unscaledDeltaTime * 8f));

            double alive = Math.Max(0d, songSeconds - active.cue.appearAt);
            float phase = (float)(alive * Math.PI * 2d *
                floatCyclesPerSecond) + active.phase;
            float bob = Mathf.Sin(phase) * floatAmplitude;
            float sway = Mathf.Sin(phase * .65f + active.phase) * swayAmplitude;
            float finalX = Mathf.Clamp(view.previousX + sway,
                -horizontalLimit, horizontalLimit);

            RectTransform rect = view.transform;
            Cue cue = active.cue;
            float displaySize = cue.sizeLimit > 0f ? Mathf.Min(size, cue.sizeLimit) : size;
            rect.sizeDelta = Vector2.one * displaySize;
            Vector2 anchor = active.cue.fixedSource
                ? new Vector2(targetX,(.5f-active.cue.sourceY)*height)
                : new Vector2(finalX, baselineY + bob);
            if (cue.showAtViewportEdge && !viewport.Contains(anchor))
            {
                float inset = Mathf.Min(displaySize * .5f, Mathf.Min(viewport.width, viewport.height) * .5f);
                anchor.x = Mathf.Clamp(anchor.x, viewport.xMin + inset, viewport.xMax - inset);
                anchor.y = Mathf.Clamp(anchor.y, viewport.yMin + inset, viewport.yMax - inset);
            }
            Vector2 lifecycle = LifecycleMotion(songSeconds,cue.appearAt,cue.fireAt,
                cue.lastShotAt,cue.disappearAt,
                fullMotion?entranceSeconds:fadeSeconds,
                fullMotion?departureSeconds:fadeSeconds,
                fullMotion?displaySize*entranceDistance:0f,
                fullMotion?displaySize*departureDistance:0f);
            rect.anchoredPosition = anchor + Vector2.up*lifecycle.y;

            // 6 FPS ping-pong playback, like Pino's idle animation.
            int length = frames.Count;
            int span = idlePingPong && length > 1 ? (length - 1) * 2 : length;
            int step = Mathf.FloorToInt((float)songSeconds * idleFPS);
            int frame = ((step % span) + span) % span;
            if (idlePingPong && frame >= length)
                frame = span - frame;
            view.image.sprite = frames[frame];

            float departure = fullMotion ? DepartureProgress(songSeconds,
                cue.lastShotAt,cue.disappearAt,departureSeconds) : 0f;
            view.image.SetDeparture(departure);
            // During departure, retain the upper part while the soft edge
            // travels from the bottom of the artwork toward its top.
            float alpha = departure > 0f ? 1f : lifecycle.x;
            // Release is driven exclusively by the actual scheduled volleys.
            // A new volley restarts the pulse; scale is never accumulated.
            Vector2 attack = AttackMotion(songSeconds,cue.volleyTimes,chargeSeconds,
                recoilSeconds,fullMotion?Mathf.Max(.20f,recoilScale):recoilScale,fullMotion);
            rect.localScale = new Vector3(attack.x,attack.y,1f);
            view.image.color = new Color(1f, 1f, 1f, alpha);
            view.image.enabled = alpha > .001f;
            view.wasVisible = true;
            // Place the enemy behind the projectiles and visible rhythm notes.
            rect.SetAsFirstSibling();
        }

        for (int i = 0; i < views.Count; i++)
        {
            if (occupied[i]) continue;
            views[i].image.enabled = false;
            views[i].wasVisible = false;
        }
    }

    // x = opacity, y = visual-only upward displacement from the emitter.
    // Entry is shortened for opening attacks rather than delaying a shot.
    // The sprite reaches its actual source by the first release and remains
    // there through the last release (through fireEnd for a sustained beam).
    public static Vector2 LifecycleMotion(double now,double appear,double fire,
        double last,double disappear,float enter,float leave,float above,float exitRise)
    {
        if(now<appear||now>=disappear)
            return new Vector2(0f,now<appear?above:exitRise);
        double enterEnd=Math.Min(fire,appear+Math.Max(.001f,enter));
        float a=enterEnd<=appear?1f:
            Mathf.Clamp01((float)((now-appear)/(enterEnd-appear)));
        float depart=DepartureProgress(now,last,disappear,leave);
        float arrival=1f-(1f-a)*(1f-a)*(1f-a);
        float opacity=Mathf.Min(Mathf.SmoothStep(0f,1f,a),1f-depart);
        return new Vector2(opacity,above*(1f-arrival)+exitRise*depart);
    }

    public static float DepartureProgress(double now,double last,double disappear,float leave)
    {
        double start=Math.Max(last,disappear-Math.Max(.001f,leave));
        float t=now<=start?0f:Mathf.Clamp01((float)((now-start)/
            Math.Max(.001d,disappear-start)));
        return Mathf.SmoothStep(0f,1f,t);
    }

    public static Vector2 AttackMotion(double now,double[] volleys,float chargeDuration,
        float recovery,float amplitude,bool fullMotion)
    {
        if(volleys==null||volleys.Length==0)return Vector2.one;
        float charge=0f;
        double since=double.PositiveInfinity;
        foreach(double fire in volleys)
        {
            double dt=now-fire;
            if(dt>=0d)since=Math.Min(since,dt);
            else
            {
                charge=Mathf.Clamp01(1f+(float)dt/Mathf.Max(.001f,chargeDuration));
                break;
            }
        }
        float t=Mathf.Clamp01((float)(since/Math.Max(.001f,recovery)));
        if(!fullMotion)
        {
            float recoil=1f-t;
            return new Vector2(1f-charge*.045f+recoil*amplitude,
                1f+charge*.035f-recoil*amplitude*.5f);
        }
        // Instant expansion, elastic squash, then a smooth return.
        // Actual volley takes precedence over anticipation for the next one.
        if(t<1f)
        {
            float squash=1f-amplitude*.35f;
            float scale=t<.55f?
                Mathf.Lerp(1f+amplitude,squash,Mathf.SmoothStep(0f,1f,t/.55f)):
                Mathf.Lerp(squash,1f,Mathf.SmoothStep(0f,1f,(t-.55f)/.45f));
            float stretch=t<.55f?
                Mathf.Lerp(1f+amplitude*.65f,1f-amplitude*.22f,Mathf.SmoothStep(0f,1f,t/.55f)):
                Mathf.Lerp(1f-amplitude*.22f,1f,Mathf.SmoothStep(0f,1f,(t-.55f)/.45f));
            return new Vector2(scale,stretch);
        }
        float prep=charge*charge;
        return new Vector2(1f-prep*.10f,1f-prep*.07f);
    }

    private void CreateView(int slot)
    {
        GameObject go = new GameObject(
            "Enemy01_AnimatedPreAttack_" + (slot + 1).ToString("00"),
            typeof(RectTransform), typeof(CanvasRenderer), typeof(MouseEnemyDepartureImage));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(stage, false);
        rect.anchorMin = new Vector2(.5f, .5f);
        rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.localRotation = Quaternion.identity;

        MouseEnemyDepartureImage image = go.GetComponent<MouseEnemyDepartureImage>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = false;
        rect.SetAsFirstSibling();

        views.Add(new EnemyView { transform = rect, image = image });
    }

    private void HideAll()
    {
        foreach (EnemyView view in views)
        {
            view.image.enabled = false;
            view.wasVisible = false;
        }
    }

    private bool LoadFrames()
    {
        if (frames.Count == 12)
            return true;

        Texture2D sheet = Resources.Load<Texture2D>(resourcePath);
        if (sheet == null || sheet.width % 4 != 0 ||
            sheet.height % 3 != 0)
        {
            if (!missingSheetWarning)
            {
                missingSheetWarning = true;
                Debug.LogWarning("[Enemy01] Missing/invalid 4x3 sheet: " +
                    "Assets/Resources/" + resourcePath + ".png", this);
            }
            return false;
        }

        float w = sheet.width / 4f;
        float h = sheet.height / 3f;
        for (int row = 0; row < 3; row++)
        {
            for (int col = 0; col < 4; col++)
            {
                Sprite sprite = Sprite.Create(sheet,
                    new Rect(col * w, (2 - row) * h, w, h),
                    new Vector2(.5f, .5f),
                    100f, 0, SpriteMeshType.FullRect);
                sprite.name = "Enemy01_" + (row * 4 + col).ToString("00");
                frames.Add(sprite);
            }
        }

        missingSheetWarning = false;
        return frames.Count == 12;
    }

    private void OnDestroy()
    {
        foreach (Sprite sprite in frames)
            if (sprite != null)
                Destroy(sprite);
        frames.Clear();
    }
}
