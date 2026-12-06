
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace LuluInBeat.MouseMode.ChartSystem
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public class MouseModeChartPlayer : MonoBehaviour
    {
        [Header("Mouse 모드 채보")]
        [SerializeField] private MouseModeChartAsset chartAsset;
        [SerializeField] private RectTransform noteLayer;

        [Header("노트 표시")]
        [SerializeField, Range(64f, 160f)]
        private float noteSize = 104f;

        [SerializeField]
        private Color leftColor =
            new Color(0.67f, 0.47f, 0.84f);

        [SerializeField]
        private Color rightColor =
            new Color(0.34f, 0.76f, 0.78f);

        [SerializeField]
        private Color wheelColor =
            new Color(0.94f, 0.70f, 0.32f);

        [Header("노트 시각 구분")]
        [Tooltip("기존 Inspector에 저장된 색 대신 L/R/W 기본 구분색을 사용합니다.")]
        [SerializeField] private bool useDistinctNotePalette = true;

        [Header("노트 크기와 읽기 속도")]
        [Tooltip("좁은 화면에서도 다음 타이밍 원을 읽을 수 있도록 노트 크기를 조절합니다.")]
        [SerializeField, Range(0.85f, 1.45f)]
        private float noteVisualScale = 1.0f;

        [Tooltip("0이면 표시 크기를 사용. 기존 채보의 좌표 여백과 자유 커서 판정 범위를 유지할 기준 배율.")]
        [SerializeField, Range(0f, 1.45f)] private float noteSpatialReferenceScale = 0f;

        [Header("접근 원 이동 시간 (Inspector에서 조절)")]
        [Tooltip("모든 노트의 접근 원이 처음 나타나 판정 원까지 줄어드는 시간(초). 값이 클수록 천천히 줄어듭니다. 노트 판정 시각과 음악 속도는 바뀌지 않습니다.")]
        [SerializeField, Range(0.70f, 2.20f)]
        private float approachTravelSeconds = 1.40f;

        [Tooltip("휠 노트의 끝점에 END 표시")]
        [SerializeField]
        private bool showWheelEndMarker = true;

        [Header("접근 원 크기 (Inspector에서 조절)")]
        [Tooltip("설정한 시작 배율을 그대로 사용합니다. 코드는 원을 임의로 작게 제한하지 않습니다. 판정 시점에는 1배가 됩니다.")]
        [SerializeField, Range(1.0f, 4.0f)]
        private float approachStartScale = 1.8f;

        [SerializeField, Range(0.2f, 1f)]
        private float approachOpacity = 0.84f;

        [Header("휠 롱노트 - 연속 리본")]
        [SerializeField, Range(24f, 90f)]
        private float wheelRailGap = 50f;

        [SerializeField, Range(2f, 12f)]
        private float wheelRailThickness = 5f;

        [SerializeField, Range(0.2f, 1f)]
        private float wheelPathOpacity = 0.85f;

        [Header("시작 안내")]
        [SerializeField] private bool showCountdown = true;

        [SerializeField, Range(0f, 3f)]
        private float readySeconds = 0.6f;

        [SerializeField] private Font uiFont;

        [Header("노트 아래 판정")]
        [SerializeField, Range(0.1f, 2f)]
        private float feedbackDuration = 0.65f;

        [SerializeField, Range(14, 48)]
        private int feedbackFontSize = 25;

        [SerializeField, Range(0f, 100f)]
        private float feedbackBelowNoteGap = 18f;

        [Header("타격 확인: 노트 본체 확대")]
        [Tooltip("성공 판정 시 노트 본체가 잠깐 커져 입력 성공을 알려줍니다.")]
        [SerializeField] private bool showHitPop = true;

        [Tooltip("타격 순간 노트 본체 확대 배율. 1.16은 16% 확대입니다.")]
        [SerializeField, Range(1.05f, 1.30f)]
        private float hitPopScale = 1.16f;

        [Tooltip("노트 확대 효과 지속시간(초). 판정 시간에는 영향이 없습니다.")]
        [SerializeField, Range(0.08f, 0.30f)]
        private float hitPopDuration = 0.16f;

        [Tooltip("추가 시각 타격 강도입니다. 기존 확대 배율과 곱해 적용하며, 소리나 판정 시간은 변경하지 않습니다.")]
        [SerializeField, Range(1.00f, 1.15f)]
        private float hitVisualImpactMultiplier = 1.07f;

        [Header("휠 롱노트 종료")]
        [Tooltip("끝지점 직전 휠 입력을 유지 중이라고 인정할 시간")]
        [SerializeField, Range(0.02f, 0.30f)]
        private float wheelEndScrollBufferSeconds = 0.15f;

        [Header("휠 롱노트: 중간 입력 반응")]
        // Preserve existing scene serialization. Middle markers now indicate
        // input activity only, never contribute to the end grade.
        [SerializeField, HideInInspector] private bool requireWheelMiddleInput = true;

        [Tooltip("롱노트 중간 입력을 서로 다른 구간으로 구분할 간격(초).")]
        [SerializeField, Range(0.35f, 0.90f)]
        private float wheelMiddleSegmentSeconds = 0.45f;

        [SerializeField, HideInInspector] private float wheelMiddleRequiredRatio = 0.60f;
        [SerializeField, HideInInspector] private bool softenWheelEndWhenUnderplayed = true;

        [Header("판정별 이펙트 (사운드 미포함)")]
        [Tooltip("PERFECT/GREAT/GOOD/MISS에 서로 다른 무광 UI 연출을 표시합니다. 기존 노트 이미지와 채보에는 영향을 주지 않습니다.")]
        [SerializeField] private bool useDistinctJudgementEffects = true;
        [Tooltip("판정별 장식 확산 크기. 판정·노트 크기·충돌에는 영향 없음.")]
        [SerializeField, Range(0.6f, 1.2f)] private float judgementBurstScale = 1f;
        private const int MaxJudgementVfxParts = 96;
        private const int MaxJudgedEchoes = 16;

        [Header("판정 시간 (초)")]
        public const float DefaultPerfectWindow = 0.080f;
        public const float DefaultGreatWindow = 0.105f;
        public const float DefaultGoodWindow = 0.130f;
        [SerializeField] private float perfectWindow = DefaultPerfectWindow;
        [SerializeField] private float greatWindow = DefaultGreatWindow;
        [SerializeField] private float goodWindow = DefaultGoodWindow;
        [SerializeField] private float judgeOffsetSeconds = 0f;

        // Serialized chart timings never move for device/input latency.
        // Existing SaveData.judgeOffset is measured in milliseconds (-30..+30).
        public static double JudgeOffsetMillisecondsToSeconds(int milliseconds)
        {
            return Mathf.Clamp(milliseconds, -150, 150) / 1000d;
        }

        private double EffectiveJudgeOffsetSeconds()
        {
            SaveManager save = SaveManager.Instance;
            int savedMs = save != null && save.Data != null
                ? save.Data.judgeOffset : 0;
            return judgeOffsetSeconds + JudgeOffsetMillisecondsToSeconds(savedMs);
        }

        [Header("입력 정확도 / 렉 대응")]
        [Tooltip("노트 밖이나 판정 시간 밖에서 누르면 콤보가 끊기고 점수가 차감됩니다.")]
        [SerializeField] private bool penalizeEmptyClicks = true;

        [Tooltip("무작위 연타를 막기 위해 잘못 누른 클릭 1회당 PERFECT 노트 1개 분량을 차감합니다.")]
        [SerializeField, Range(0f, 1f)] private float emptyClickPenalty = 1f;

        // 너무 일찍 노트 위를 클릭하면 그 노트를 MISS로 확정합니다.
        // 정확히 맞춘 고속 연타에는 잠금이나 강제 딜레이를 적용하지 않습니다.
        private const double EarlyTapMissLeadSeconds = 0.26d;

#if !ENABLE_INPUT_SYSTEM
        [Tooltip("구형 입력 시스템 사용 시 클릭이 프레임 사이에 발생한 것으로 추정하여 지연을 보정합니다. 신형 Input System에서는 실제 입력 이벤트 시각을 사용합니다.")]
        [SerializeField] private bool compensateLegacyInputFrameDelay = true;
#endif

        [Tooltip("판정마다 Console 로그를 기록하면 저사양 기기에서 프레임 지연이 커질 수 있습니다.")]
        [SerializeField] private bool logEveryJudgement = false;

        public event Action<MouseModeChartAttack> AttackTriggered;
        public event Action<string, int, int> Judged;
        // Fired only when an authored chart note is actually judged.
        // Empty clicks use Judged for combo/score HUD but never this event.
        public event Action<string> ChartNoteJudged;
        public event Action<MouseModeNoteKind, int, bool, string> NotePhaseJudged;

        private class ActiveNote
        {
            public MouseModeChartNote data;

            public double hitTime;
            public double endTime;
            public double inputErrorMilliseconds = double.NaN;

            public RectTransform root;
            public ActiveNote chordMate;
            public RectTransform chordRailA, chordRailB;
            public Text orderLabel;
            public Image orderBadge;
            public CanvasGroup visualPriorityGroup;
            public CanvasGroup wheelGuideGroup;
            public RectTransform wheelEndTimingRing;
            public RectTransform approach;
            public Image approachImage;
            // Fixed landing reference: the shrinking ring meets this rim at hit time.
            public RectTransform hitTarget;
            public Image hitTargetImage;
            public RectTransform rollingMark;
            public Image wheelInputRing;
            public float wheelInputFlash;
            public RectTransform wheelPulseOutline, wheelPulseBody, wheelPulseInner;
            public float wheelBodyPulse, wheelBodyStrength;
            public int wheelMiddleMask;
            public int wheelMiddleCount;
            public double lastWheelFeedbackSeconds = double.NegativeInfinity;

            public readonly List<GameObject> pathParts =
                new List<GameObject>();

            public RuruWheelRibbonGraphic wheelRibbon;
            public readonly List<Image> wheelBeatMarks = new List<Image>();

            public List<Vector2> uiPath;

            public float rollAngle;
            public bool created;
            public bool started;
            public bool finished;

            // 종료 휠 입력은 시작 판정과 무관하게 기록.
            public double lastEndScrollTime =
                double.NegativeInfinity;
        }

        private class Feedback
        {
            public RectTransform rect;
            public Text text;
            public Text timingText;
            public Color baseColor;
            public float elapsed;
            public Vector2 startPosition;
            public string result;
        }

        // 결과별 연출 파츠를 재사용하여 빠른 연타 중 UI 생성/파괴 부담을 줄입니다.
        private class JudgementVfxPart
        {
            public RectTransform rect;
            public Image image;
            public Vector2 origin;
            public Vector2 startSize;
            public Vector2 endSize;
            public Vector2 movement;
            public Color color;
            public float elapsed;
            public float duration;
            public float delay, rotation, spin;
        }

        private sealed class JudgedEcho
        {
            public RectTransform root, outline, body, inner;
            public CanvasGroup group;
            public Graphic[] glyphs;
            public Color[] glyphColors;
            public Image outlineImage, bodyImage, innerImage;
            public Color outlineColor, bodyColor, innerColor;
            public Vector2 center;
            public Vector3 baseScale;
            public string grade;
            public float size, elapsed, duration, side;
            public bool optionalMotion, wheel;
        }
        private readonly List<JudgedEcho> judgedEchoes = new List<JudgedEcho>(MaxJudgedEchoes);

        private readonly List<JudgementVfxPart> judgementVfxs =
            new List<JudgementVfxPart>(48);
        private readonly Stack<RectTransform> judgementVfxPool =
            new Stack<RectTransform>(48);
        private RectTransform judgementVfxLayer;
        // Approach guides are behind every solid note; large user-selected
        // rings must never paint over another note's L/R/W or fixed hit rim.
        private RectTransform approachRingLayer;
        private RectTransform quickTapLink;
        // Rails and END markers are always behind solid hit targets.
        private RectTransform wheelGuideLayer;

        private class TapPulse
        {
            public RectTransform rect;
            public Image image;
            public Color color;
            public float elapsed;
            public float initialSize;
        }

        // 성공 판정 노트의 본체를 짧게 확대합니다. 일반 노트와 휠 종료는
        // 잔상 오브젝트를 별도로 만들고, 휠 시작은 이동 중인 본체를 키웠다 되돌립니다.
        private class HitPop
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector3 baseScale;
            public float elapsed;
            public bool destroyAtEnd;
            public string result;
        }

        private readonly List<HitPop> hitPops = new List<HitPop>();

        private struct QueuedInput
        {
            public MouseModeNoteKind kind;
            public double dspTime;
            public float scrollDirection;
            public Vector2 screenPosition;
        }

        private readonly List<QueuedInput> queuedInputs = new List<QueuedInput>(16);
        private float currentScrollDirection = 1f;
        private float emptyClickPenaltyTotal;
        private int emptyClickCount;
        private bool visualOrderDirty;

#if ENABLE_INPUT_SYSTEM
        // InputAction 이벤트 시각(context.time)을 사용하면 Update가 늦게 실행되어도
        // 마우스 입력 시간을 프레임 끝 시각으로 잘못 취급하지 않습니다.
        private InputAction leftClickAction;
        private InputAction rightClickAction;
        private InputAction wheelScrollAction;
#endif

        private readonly List<ActiveNote> notes =
            new List<ActiveNote>();

        private readonly List<MouseModeChartAttack> attacks =
            new List<MouseModeChartAttack>();

        private readonly List<Feedback> feedbacks =
            new List<Feedback>();

        private readonly List<TapPulse> tapPulses =
            new List<TapPulse>();

        private int nextSpawn;
        private int nextAttack;
        private int combo;
        private int totalJudgeCount;
        private int judgedCount;
        private double lastJudgementTime;
        private bool songCompleted;

        public event Action SongCompleted;
        public int PerfectCount { get; private set; }
        public int GreatCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int FastCount { get; private set; }
        public int LateCount { get; private set; }
        public int MaxCombo { get; private set; }
        public bool IsChartPlaying { get { return running; } }
        public float SongElapsedSeconds
        {
            get { return (float)Math.Max(0d, ChartClockSeconds); }
        }

        public double ChartClockSeconds
        {
            get { return (chartPaused ? pausedAtDsp : AudioSettings.dspTime) - startDsp; }
        }
        public bool IsChartPaused { get { return chartPaused; } }
        public double ChartDspOrigin { get { return startDsp; } }

        public const double SongStartDelayAfterGo = 0.8d;

        public bool HasReachedGo
        {
            get { return running && !chartPaused && ChartClockSeconds >= -SongStartDelayAfterGo; }
        }

        public bool HasReachedSongStart
        {
            get { return running && !chartPaused && ChartClockSeconds >= 0d; }
        }

        private float earnedScore;
        private double startDsp;

        private bool running;
        private bool chartPaused;
        private bool rescheduleAudioOnResume;

        private double pausedAtDsp;

        [Header("노트 타격음 연결")]
        [Tooltip("Systems의 NoteSoundManager를 연결합니다. 비워두면 씬에서 자동으로 찾습니다.")]
        [SerializeField] private NoteSoundManager noteSoundManager;

        private AudioSource songAudio;
        private bool tutorialTailFading;

        public static float TutorialTailGain(double seconds, double duration)
            => Mathf.Clamp01((float)((duration-seconds)/1.0d));

        private void ApplyTutorialTailFade(double seconds)
        {
            if(gameObject.scene.name!="Tutorial" || songAudio==null || chartAsset.song==null)return;
            float gain=TutorialTailGain(seconds,chartAsset.song.length);
            if(gain>=1f&&!tutorialTailFading)return;
            tutorialTailFading=true;
            songAudio.volume=RuruMusicMix.CurrentGain(songAudio.clip)*gain;
        }
        private Text countdownText;
        private string lastCountdownCue;
        private Font runtimeFont;

        private Texture2D circleTexture;
        private Texture2D ringTexture;
        private Texture2D squareTexture;

        private Sprite circleSprite;
        private Sprite ringSprite;
        private Texture2D approachTexture;
        private Sprite approachSprite;
        private Sprite squareSprite;
        private Texture2D judgementArcTexture;
        private Sprite judgementArcSprite;
        private Sprite impactRimSprite, impactShardSprite, impactStarSprite, impactBladeSprite;
        private Texture2D impactRimTexture, impactShardTexture, impactStarTexture, impactBladeTexture;

        public int Combo
        {
            get { return combo; }
        }

        public int TotalJudgementCount { get { return totalJudgeCount; } }
        public int EmptyClickCount { get { return emptyClickCount; } }
        public MouseModeChartAsset ActiveChartAsset { get { return chartAsset; } }

        public float AccuracyPercent
        {
            get
            {
                if (totalJudgeCount <= 0) return 0f;
                // Rhythm accuracy excludes the extra score deductions from
                // empty clicks and bullet hits; it reflects authored notes.
                return Mathf.Clamp01(earnedScore / totalJudgeCount) * 100f;
            }
        }

        public int Score
        {
            get
            {
                if (totalJudgeCount == 0)
                    return 0;

                return Mathf.Clamp(
                    Mathf.RoundToInt(
                        1000000f *
                        Mathf.Max(0f, earnedScore - emptyClickPenaltyTotal) /
                        totalJudgeCount
                    ),
                    0,
                    1000000
                );
            }
        }

        private void Awake()
        {
            // The selection comes from SongSelectScene. When the user starts
            // Mouse directly in the editor, keep its Inspector chart as-is.
            if (gameObject.scene.name == "Mouse" &&
                MouseModeSongSelection.CurrentChart != null)
                chartAsset = MouseModeSongSelection.CurrentChart;

            songAudio = GetComponent<AudioSource>();
            if (noteSoundManager == null)
                noteSoundManager = NoteSoundManager.EnsureForScene(gameObject.scene);
            songAudio.playOnAwake = false;
            songAudio.loop = false;
            songAudio.spatialBlend = 0f;

            runtimeFont = uiFont != null
                ? uiFont
                : Resources.GetBuiltinResource<Font>(
                    "Arial.ttf"
                );

            MakeSprites();
            PrewarmJudgementVfxPool();
        }

#if ENABLE_INPUT_SYSTEM
        private void OnEnable()
        {
            // Active Input Handling = Input System 또는 Both 일 때 사용됩니다.
            // 새 입력 시스템 패키지가 없는 프로젝트에서는 이 코드가 빌드에서 제외됩니다.
            leftClickAction = new InputAction("LuluLeftClick", InputActionType.Button,
                "<Mouse>/leftButton", "press(behavior=0)");
            rightClickAction = new InputAction("LuluRightClick", InputActionType.Button,
                "<Mouse>/rightButton", "press(behavior=0)");
            wheelScrollAction = new InputAction("LuluWheelScroll", InputActionType.PassThrough,
                "<Mouse>/scroll/y");

            leftClickAction.performed += OnLeftClickPerformed;
            rightClickAction.performed += OnRightClickPerformed;
            wheelScrollAction.performed += OnWheelScrollPerformed;

            leftClickAction.Enable();
            rightClickAction.Enable();
            wheelScrollAction.Enable();
        }

        private void OnDisable()
        {
            if (leftClickAction != null)
            {
                leftClickAction.performed -= OnLeftClickPerformed;
                leftClickAction.Disable();
                leftClickAction.Dispose();
                leftClickAction = null;
            }
            if (rightClickAction != null)
            {
                rightClickAction.performed -= OnRightClickPerformed;
                rightClickAction.Disable();
                rightClickAction.Dispose();
                rightClickAction = null;
            }
            if (wheelScrollAction != null)
            {
                wheelScrollAction.performed -= OnWheelScrollPerformed;
                wheelScrollAction.Disable();
                wheelScrollAction.Dispose();
                wheelScrollAction = null;
            }
            queuedInputs.Clear();
        }

        private void OnLeftClickPerformed(InputAction.CallbackContext context)
        {
            QueueInput(MouseModeNoteKind.Left, GetEventDspTime(context.time), 0f,
                Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
        }

        private void OnRightClickPerformed(InputAction.CallbackContext context)
        {
            QueueInput(MouseModeNoteKind.Right, GetEventDspTime(context.time), 0f,
                Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
        }

        private void OnWheelScrollPerformed(InputAction.CallbackContext context)
        {
            float scroll = context.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.01f)
                QueueInput(MouseModeNoteKind.Wheel, GetEventDspTime(context.time),
                    Mathf.Sign(scroll),
                    Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
        }

        private static double GetEventDspTime(double eventTime)
        {
            // 두 시간원은 서로 원점이 다를 수 있습니다.
            // 시간 차이(입력 이벤트가 현재 시각보다 얼마나 앞섰는지)만 DSP에 적용합니다.
            double age = InputState.currentTime - eventTime;
            if (double.IsNaN(age) || double.IsInfinity(age) || age < 0d)
                age = 0d;
            return AudioSettings.dspTime - Math.Min(2.0d, age);
        }
#endif

        private void QueueInput(MouseModeNoteKind kind, double dspTime, float scrollDirection,
            Vector2 screenPosition)
        {
            if (!running || chartPaused || !Application.isFocused ||
                Time.timeScale <= 0f || AudioListener.pause ||
                SceneLoadingTransition.IsLoading || dspTime < startDsp)
                return;

            QueuedInput input = new QueuedInput
            {
                kind = kind,
                dspTime = dspTime,
                scrollDirection = scrollDirection,
                screenPosition = screenPosition
            };
            // Input System callbacks normally arrive chronologically, but
            // multiple mouse actions can be reported in a different order
            // during one frame. Preserve the original device event times.
            // Equal timestamps keep their original arrival order.
            int insertAt = queuedInputs.Count;
            while (insertAt > 0 &&
                   queuedInputs[insertAt - 1].dspTime > input.dspTime)
                insertAt--;
            queuedInputs.Insert(insertAt, input);
        }

        private void ProcessInputQueue()
        {
            // 큐를 시간 순서로 소모합니다. 입력이 누락된 프레임이 있더라도
            // 다음 Update에서 원래 이벤트 시간을 기준으로 판정합니다.
            for (int i = 0; i < queuedInputs.Count; i++)
            {
                QueuedInput input = queuedInputs[i];
                HandleRhythmInput(input.kind, input.dspTime - startDsp,
                    input.scrollDirection, input.screenPosition);
            }
            queuedInputs.Clear();
        }

        private void ProcessLegacyMouseInputs()
        {
#if !ENABLE_INPUT_SYSTEM
            // Legacy Input은 GetMouseButtonDown의 정확한 하드웨어 시각을 제공하지 않습니다.
            // 프레임 중앙 시각을 추정하되 최대 40ms까지만 보정합니다.
            double frameCorrection = compensateLegacyInputFrameDelay
                ? Math.Min(0.040d, Math.Max(0d, Time.unscaledDeltaTime) * 0.5d)
                : 0d;
            double inputSongSeconds = AudioSettings.dspTime - frameCorrection - startDsp;
            Vector2 mouseScreenPosition = Input.mousePosition;

            if (Input.GetMouseButtonDown(0))
                HandleRhythmInput(MouseModeNoteKind.Left, inputSongSeconds, 0f,
                    mouseScreenPosition);
            if (Input.GetMouseButtonDown(1))
                HandleRhythmInput(MouseModeNoteKind.Right, inputSongSeconds, 0f,
                    mouseScreenPosition);
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
                HandleRhythmInput(MouseModeNoteKind.Wheel, inputSongSeconds,
                    Mathf.Sign(scroll), mouseScreenPosition);
#endif
        }

        private void HandleRhythmInput(MouseModeNoteKind kind,
            double rawSongSeconds, float scrollDirection, Vector2 screenPosition)
        {
            if (rawSongSeconds < 0d)
                return;

            double seconds = rawSongSeconds + EffectiveJudgeOffsetSeconds();
            if (kind == MouseModeNoteKind.Left || kind == MouseModeNoteKind.Right)
            {
                // 클릭한 원 안에 커서가 있고, 버튼 종류와 박자까지 맞아야 성공.
                if (!Judge(kind, seconds, screenPosition) &&
                    !TryConsumeWrongButton(kind, seconds, screenPosition) &&
                    !TryConsumeEarlyTap(kind, seconds, screenPosition))
                    RegisterEmptyClick();
                return;
            }

            currentScrollDirection = scrollDirection >= 0f ? 1f : -1f;
            if (!TryRegisterWheelEndInput(seconds, screenPosition) &&
                !Judge(MouseModeNoteKind.Wheel, seconds, screenPosition))
                TryRegisterWheelMiddleInput(seconds, screenPosition);
        }

        // A random L+R mash must not let the correct button salvage a
        // wrong-button press on the same rhythm note a frame later.
        // A matching simultaneous note is handled by Judge() above.
        private bool TryConsumeWrongButton(MouseModeNoteKind pressed,
            double seconds, Vector2 screenPosition)
        {
            if (pressed != MouseModeNoteKind.Left &&
                pressed != MouseModeNoteKind.Right)
                return false;

            MouseModeNoteKind other = pressed == MouseModeNoteKind.Left
                ? MouseModeNoteKind.Right : MouseModeNoteKind.Left;
            ActiveNote closestNote = null;
            double distance = Math.Max(0.001f, goodWindow);
            foreach (ActiveNote note in notes)
            {
                if (note.finished || note.started || !note.created ||
                    note.data.kind != other ||
                    !IsPointerOnNote(note, screenPosition))
                    continue;

                double difference = Math.Abs(note.hitTime - seconds);
                if (difference <= distance)
                {
                    distance = difference;
                    closestNote = note;
                }
            }

            if (closestNote == null)
                return false;

            FinishNote(closestNote, "MISS", 0f, true);
            return true;
        }

        private Camera GetNoteCanvasCamera()
        {
            Canvas canvas = noteLayer != null ? noteLayer.GetComponentInParent<Canvas>() : null;
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return null;
            return canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        }

        // 잠금 모드는 위치 독립. 자유 커서의 기존 공간 판정 기준은 별도로 보존한다.
        // 접근 가이드 링(큰 외곽 원)은 클릭 판정 영역에 포함하지 않는다.
        public static bool IsInsideCircularNoteTarget(Vector2 localPoint, Vector2 noteSize)
        {
            float radius = Mathf.Max(0f, Mathf.Min(noteSize.x, noteSize.y)) * 0.5f;
            return localPoint.sqrMagnitude <= radius * radius;
        }

        private bool IsPointerOnNote(ActiveNote note, Vector2 screenPosition)
        {
            if (note == null || note.root == null)
                return false;

            // Mouse mode captures the OS cursor at screen center and moves
            // Pino using mouse DELTA, independently of L/R rhythm inputs.
            // A locked OS cursor cannot aim at authored note positions.
            // Preserve the established global timing+button input in that mode.
            // Free-cursor modes may still opt into exact note hit-testing.
            if (Cursor.lockState == CursorLockMode.Locked)
                return true;

            Vector2 localPoint;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    note.root, screenPosition, GetNoteCanvasCamera(), out localPoint))
                return false;

            return IsInsideCircularNoteTarget(localPoint, Vector2.one * GetSpatialNoteSize());
        }

        public static bool IsTooEarlyForTap(double hitTime, double pressedTime,
            float goodWindow)
        {
            double lead = hitTime - pressedTime;
            return lead > Math.Max(0d, goodWindow) &&
                   lead <= EarlyTapMissLeadSeconds;
        }

        // 노트 위에서 과도하게 일찍 누른 경우에는 나중에 다른 연타로
        // 같은 노트를 다시 PERFECT 처리할 수 없도록 MISS로 소모한다.
        // 정상적인 고속 연타(정확한 클릭)는 이 처리의 영향을 받지 않는다.
        private bool TryConsumeEarlyTap(MouseModeNoteKind kind, double seconds,
            Vector2 screenPosition)
        {
            ActiveNote target = null;
            double earliest = double.PositiveInfinity;
            foreach (ActiveNote note in notes)
            {
                if (note.finished || note.started || !note.created ||
                    note.data.kind != kind ||
                    !IsTooEarlyForTap(note.hitTime, seconds, goodWindow) ||
                    !IsPointerOnNote(note, screenPosition))
                    continue;

                if (note.hitTime < earliest)
                {
                    earliest = note.hitTime;
                    target = note;
                }
            }

            if (target == null)
                return false;

            FinishNote(target, "MISS", 0f, true);
            return true;
        }

        private void RegisterEmptyClick()
        {
            if (!penalizeEmptyClicks) return;
            emptyClickCount++;
            emptyClickPenaltyTotal += Mathf.Max(0f, emptyClickPenalty);
            combo = 0;
            // 기존 점수 UI 갱신 이벤트 유지. 빈 입력은 노트 오브젝트를
            // 만들어 판정하거나 채보 진행을 변경하지 않습니다.
            Judged?.Invoke("MISS", combo, Score);
        }

#if UNITY_EDITOR
        private bool editorQAAuto;
        // Seek only in a freshly loaded test scene. Earlier chart phases
        // are removed from the preview workload, not turned into misses.
        // An already-started wheel is excluded; a seek is not a replay.
        public void EditorQASeek(float seconds,bool autoJudge)
        {
            if(!RuruEditorQARunner.Active) return;
            if(!running) StartChart();
            if(!running) throw new InvalidOperationException("QA: chart failed to start");
            float max=chartAsset.song!=null?Mathf.Max(0f,chartAsset.song.length-.25f):Mathf.Max(0f,(float)lastJudgementTime-.25f);
            float offset=Mathf.Clamp(seconds,0f,max);
            while(nextSpawn<notes.Count && notes[nextSpawn].hitTime<offset-.025d)
            {
                var note=notes[nextSpawn++];
                note.finished=true;
                int phases=note.data.kind==MouseModeNoteKind.Wheel?2:1;
                totalJudgeCount-=phases;
            }
            while(nextAttack<attacks.Count &&
                MouseModeChartTiming.BeatToSeconds(chartAsset.data,attacks[nextAttack].beat)<offset)
                nextAttack++;
            queuedInputs.Clear();
            songAudio.Stop();
            if(countdownText!=null){countdownText.gameObject.SetActive(false);Destroy(countdownText.gameObject);countdownText=null;}
            chartPaused=false;
            rescheduleAudioOnResume=false;
            editorQAAuto=autoJudge;
            if(songAudio.clip!=null)
            {
                songAudio.time=offset;
                songAudio.Play();
            }
            startDsp=AudioSettings.dspTime-offset;
        }

        private void EditorQAAutoJudge(double seconds)
        {
            foreach(var note in notes)
            {
                if(!note.created||note.finished)continue;
                if(!note.started && seconds>=note.hitTime)
                {
                    note.inputErrorMilliseconds=0d;
                    if(note.data.kind==MouseModeNoteKind.Wheel)StartWheel(note,"PERFECT",1f);
                    else FinishNote(note,"PERFECT",1f,true);
                }
                if(note.finished||!note.started||note.data.kind!=MouseModeNoteKind.Wheel)continue;
                if(seconds>=note.endTime)
                {
                    UpdateWheelMovement(note,1f);
                    note.inputErrorMilliseconds=double.NaN;
                    FinishNote(note,"PERFECT",1f,true);
                }
                else if(seconds-note.lastWheelFeedbackSeconds>=.09d)
                {
                    note.lastWheelFeedbackSeconds=seconds;
                    FlashWheelInput(note);
                    CreateWheelTickEffect(note,seconds);
                    if(showHitPop)PulseWheelBody(note,.10f);
                    if(noteSoundManager!=null)noteSoundManager.PlayLongHoldTick();
                }
            }
        }

        public void EditorQAHitEffect(MouseModeNoteKind kind,string grade)
        {
            if(!RuruEditorQARunner.Active||!running)return;
            var n=new ActiveNote{data=new MouseModeChartNote{id=-1000,kind=kind,position=new Vector2(.5f,.45f),beat=0f,endBeat=1f},hitTime=ChartClockSeconds,endTime=ChartClockSeconds+1d};
            CreateVisual(n);
            n.finished=true;
            n.inputErrorMilliseconds=double.NaN;
            ShowFeedback(n,grade);
            CreateEssentialJudgementEffect(n,grade);
            if(OptionalEffectsEnabled()&&useDistinctJudgementEffects)CreateDistinctJudgementEffect(n,grade);
            PlayNoteJudgementSound(n,grade);
            RetireJudgedBody(n,grade);
            DestroyVisual(n);
        }
#endif

        private void Start()
        {
            StartChart();
        }

        public void StartChart()
        {
            StopChart();

            if (chartAsset == null ||
                chartAsset.data == null ||
                noteLayer == null)
            {
                Debug.LogError(
                    "Chart Asset과 Note Layer를 연결해 주세요.",
                    this
                );
                return;
            }

            MouseModeChartData chart = chartAsset.data;
            chart.EnsureLists();

            if (chart.bpm <= 0f ||
                chart.approachSeconds <= 0f)
            {
                Debug.LogError(
                    "BPM과 접근 시간은 0보다 커야 합니다.",
                    this
                );
                return;
            }

            Transform playArea = noteLayer.parent;

            if (playArea != null)
            {
                Transform pinoArea =
                    playArea.Find("PinoMoveArea");

                // Pino is the actual dodge target. Keep its small sprite
                // visible even if a rhythm symbol passes through the lower field.
                if (pinoArea != null &&
                    pinoArea.GetSiblingIndex() < noteLayer.GetSiblingIndex())
                    pinoArea.SetSiblingIndex(noteLayer.GetSiblingIndex());
            }

            totalJudgeCount = 0;
            judgedCount = 0;
            lastJudgementTime = 0d;
            songCompleted = false;
            PerfectCount = 0;
            GreatCount = 0;
            GoodCount = 0;
            MissCount = 0;
            FastCount = 0;
            LateCount = 0;
            MaxCombo = 0;

            foreach (MouseModeChartNote item in chart.notes)
            {
                if (item == null)
                    continue;

                if (item.kind == MouseModeNoteKind.Wheel &&
                    item.endBeat <= item.beat)
                {
                    Debug.LogWarning(
                        "잘못된 휠 노트 종료 박자: " +
                        item.id,
                        this
                    );
                    continue;
                }

                ActiveNote note = new ActiveNote
                {
                    data = item,

                    hitTime =
                        MouseModeChartTiming.BeatToSeconds(
                            chart,
                            item.beat
                        ),

                    endTime =
                        MouseModeChartTiming.BeatToSeconds(
                            chart,
                            item.kind == MouseModeNoteKind.Wheel
                                ? item.endBeat
                                : item.beat
                        )
                };

                notes.Add(note);
                lastJudgementTime = Math.Max(lastJudgementTime, note.endTime);
                totalJudgeCount +=
                    item.kind == MouseModeNoteKind.Wheel
                        ? 2
                        : 1;
            }

            notes.Sort(
                (a, b) => a.hitTime.CompareTo(b.hitTime)
            );

            PairAuthoredChords();

            Debug.Log("[Mouse Chart] CURRENT SONG ID=" + chart.songId +
                " / notes=" + notes.Count +
                " / firstHit=" + (notes.Count > 0 ? notes[0].hitTime.ToString("F3") : "NONE") +
                " / audio=" + (chartAsset.song != null ? chartAsset.song.name : "NONE"), this);

            ValidateVisualReadability(EffectiveNoteLead(chart));

            foreach (MouseModeChartAttack attack in chart.attacks)
            {
                if (attack != null)
                    attacks.Add(attack);
            }

            attacks.Sort(
                (a, b) => a.beat.CompareTo(b.beat)
            );

            nextSpawn = 0;
            nextAttack = 0;
            combo = 0;
            earnedScore = 0f;
            emptyClickPenaltyTotal = 0f;
            emptyClickCount = 0;
            queuedInputs.Clear();
            visualOrderDirty = true;

            chartPaused = false;
            rescheduleAudioOnResume = false;

            // The song and all playable events share DSP zero. GO precedes
            // that boundary to give opening notes time to approach.
            startDsp = AudioSettings.dspTime + 3.0d + readySeconds + SongStartDelayAfterGo;

            songAudio.clip = chartAsset.song;
            songAudio.volume = RuruMusicMix.CurrentGain(songAudio.clip);

            if (chartAsset.song != null)
            {
                songAudio.PlayScheduled(startDsp);
            }
            else
            {
                Debug.LogWarning(
                    "음악 없이 채보를 테스트합니다.",
                    this
                );
            }

            if (showCountdown)
                CreateCountdownText();

            running = true;
        }

        public void StopChart()
        {
            if (quickTapLink != null) quickTapLink.gameObject.SetActive(false);
            running = false;
            chartPaused = false;
            rescheduleAudioOnResume = false;
            queuedInputs.Clear();
            visualOrderDirty = true;

            if (songAudio != null)
            {
                songAudio.Stop();
                if(tutorialTailFading)
                {
                    songAudio.volume=RuruMusicMix.CurrentGain(songAudio.clip);
                    tutorialTailFading=false;
                }
            }

            foreach (ActiveNote note in notes)
                DestroyVisual(note);

            notes.Clear();
            attacks.Clear();

            foreach (Feedback feedback in feedbacks)
            {
                if (feedback.rect != null)
                    Destroy(feedback.rect.gameObject);
            }

            feedbacks.Clear();

            foreach (TapPulse pulse in tapPulses)
                if (pulse.rect != null) Destroy(pulse.rect.gameObject);
            tapPulses.Clear();

            for (int i = 0; i < judgementVfxs.Count; i++)
                ReturnJudgementVfxRect(judgementVfxs[i].rect);
            judgementVfxs.Clear();
            ClearJudgedEchoes();

            // 리스타트 시 이전 타격 잔상이 남지 않게 정리합니다.
            foreach (HitPop pop in hitPops)
            {
                if (pop.rect == null) continue;
                if (pop.destroyAtEnd)
                    Destroy(pop.rect.gameObject);
                else
                    pop.rect.localScale = pop.baseScale;
            }
            hitPops.Clear();

            if (countdownText != null)
                Destroy(countdownText.gameObject);

            countdownText = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && running)
                EnterChartPause();
        }

        private void EnterChartPause()
        {
            if (!running || chartPaused)
                return;

            chartPaused = true;
            queuedInputs.Clear();
            pausedAtDsp = AudioSettings.dspTime;

            rescheduleAudioOnResume =
                pausedAtDsp < startDsp;

            if (songAudio != null &&
                songAudio.clip != null)
            {
                if (rescheduleAudioOnResume)
                    songAudio.Stop();
                else
                    songAudio.Pause();
            }
        }

        private void ExitChartPause()
        {
            if (!running || !chartPaused)
                return;

            double duration = Math.Max(
                0d,
                AudioSettings.dspTime - pausedAtDsp
            );

            startDsp += duration;

            if (songAudio != null &&
                songAudio.clip != null)
            {
                if (rescheduleAudioOnResume)
                    songAudio.PlayScheduled(startDsp);
                else
                    songAudio.UnPause();
            }

            chartPaused = false;
            rescheduleAudioOnResume = false;
            queuedInputs.Clear();
        }

        private void Update()
        {
            if (!running ||
                chartAsset == null ||
                chartAsset.data == null)
            {
                return;
            }

            bool pauseRequested =
                !Application.isFocused ||
                Time.timeScale <= 0f ||
                AudioListener.pause;

            if (pauseRequested)
            {
                EnterChartPause();
                return;
            }

            if (chartPaused)
                ExitChartPause();

            MouseModeChartData chart =
                chartAsset.data;

            double songSeconds =
                AudioSettings.dspTime - startDsp;

            ApplyTutorialTailFade(songSeconds);

            double inputSeconds =
                songSeconds + EffectiveJudgeOffsetSeconds();

            UpdateCountdown(songSeconds + SongStartDelayAfterGo);
            UpdateFeedbacks(Time.unscaledDeltaTime);
            UpdateTapPulses(Time.unscaledDeltaTime);
            UpdateDistinctJudgementEffects(Time.unscaledDeltaTime);
            UpdateJudgedEchoes(Time.unscaledDeltaTime);
            UpdateHitPops(Time.unscaledDeltaTime);

            // During the silent lead-in, notes approach without consuming input.
            if (songSeconds < -SongStartDelayAfterGo)
                return;

            // 노트 생성.
            while (
                nextSpawn < notes.Count &&
                CanSpawnNoteAfterGo(songSeconds,
                    notes[nextSpawn].hitTime, EffectiveNoteLead(chart))
            )
            {
                CreateVisual(notes[nextSpawn]);
                nextSpawn++;
            }

            if (songSeconds >= 0d)
                UpdatePlayableEvents(chart, songSeconds);

            // Cytus의 공통 타이밍 가이드 원리를 참고한 시각 우선순위.
            // 개별 노트마다 큰 원을 모두 표시하지 않고, 다음 판정 노트
            // (동시치기는 같은 시각의 노트들)만 원을 강조한다.
            // 실제 판정, 노트 생성 시각, 좌우 입력 규칙은 바꾸지 않는다.
            double nextVisibleHit = double.PositiveInfinity;
            bool wheelInProgress = false;
            foreach (ActiveNote candidate in notes)
            {
                if (!candidate.finished && candidate.created && candidate.started &&
                    candidate.data.kind == MouseModeNoteKind.Wheel && songSeconds < candidate.endTime)
                    wheelInProgress = true;
                if (!candidate.finished && candidate.created && !candidate.started &&
                    candidate.hitTime < nextVisibleHit)
                    nextVisibleHit = candidate.hitTime;
            }

            int queueNumber = 0;
            double lastQueueBeat = double.NegativeInfinity;
            foreach (ActiveNote note in notes)
            {
                if (note.finished || !note.created)
                    continue;

                if (!note.started)
                {
                    int index = NextRhythmSequenceNumber(
                        note.hitTime, lastQueueBeat, queueNumber);
                    if (index != queueNumber)
                        lastQueueBeat = note.hitTime;
                    queueNumber = index;
                }
                UpdateInputOrderLabel(note, queueNumber, songSeconds);

                if (
                    note.data.kind ==
                    MouseModeNoteKind.Wheel &&
                    note.started
                )
                {
                    // 시작을 놓쳤더라도 공은 계속 이동.
                    float progress = Mathf.Clamp01(
                        (float)(
                            (songSeconds - note.hitTime) /
                            Math.Max(
                                0.001d,
                                note.endTime - note.hitTime
                            )
                        )
                    );

                    UpdateWheelMovement(
                        note,
                        progress
                    );

                    // 끝 근처까지 휠을 돌렸으면
                    // 시작 판정과 무관하게 종료 PERFECT.
                    if (
                        inputSeconds >= note.endTime &&
                        note.lastEndScrollTime <= note.endTime &&
                        note.endTime - note.lastEndScrollTime
                            <= wheelEndScrollBufferSeconds
                    )
                    {
                        // A valid buffered scroll sustains the note through its end.
                        // End acceptance is independent of middle coverage and start grade.
                        string timingResult = BufferedWheelEndResult(
                            note.endTime - note.lastEndScrollTime,
                            perfectWindow, greatWindow, goodWindow,
                            wheelEndScrollBufferSeconds);
                        // Sustain acceptance is not a precisely timed tap.
                        note.inputErrorMilliseconds = double.NaN;
                        string wheelEndResult = GetWheelEndResult(
                            note, timingResult);
                        FinishNote(
                            note,
                            wheelEndResult,
                            GetJudgeScore(wheelEndResult),
                            true
                        );
                    }
                    else if (
                        inputSeconds >
                        note.endTime + goodWindow
                    )
                    {
                        FinishNote(
                            note,
                            "MISS",
                            0f,
                            true
                        );
                    }
                }
                else
                {
                    UpdateApproachRing(
                        note,
                        songSeconds,
                        EffectiveNoteLead(chart),
                        IsSameAuthoredHit(note.hitTime, nextVisibleHit),
                        queueNumber,
                        wheelInProgress
                    );

                    if (
                        songSeconds >= 0d &&
                        inputSeconds > note.hitTime + goodWindow
                    )
                    {
                        if (
                            note.data.kind ==
                            MouseModeNoteKind.Wheel
                        )
                        {
                            StartWheel(
                                note,
                                "MISS",
                                0f
                            );
                        }
                        else
                        {
                            FinishNote(
                                note,
                                "MISS",
                                0f,
                                true
                            );
                        }
                    }
                }
            }

            UpdateChordLinks(songSeconds);
            UpdateQuickTapLink(songSeconds, wheelInProgress);
            if (visualOrderDirty)
            {
                RefreshVisibleNoteOrder();
                visualOrderDirty = false;
            }

            if (
                countdownText != null &&
                countdownText.gameObject.activeSelf
            )
            {
                countdownText.transform.SetAsLastSibling();
            }

            // Finish only after every note / wheel-end judgement is settled
            // AND the authored audio tail has played. No mid-song result popups.
            double audioDuration = chartAsset.song != null
                ? chartAsset.song.length
                : 0d;
            double finishAt = Math.Max(audioDuration,
                lastJudgementTime + goodWindow);
            if (songSeconds >= 0d && !songCompleted && totalJudgeCount > 0 &&
                judgedCount >= totalJudgeCount &&
                songSeconds >= finishAt)
            {
                songCompleted = true;
                running = false;
                SongCompleted?.Invoke();
            }
        }

        private void UpdatePlayableEvents(MouseModeChartData chart, double songSeconds)
        {
            // 탄막 이벤트.
            while (
                nextAttack < attacks.Count &&
                MouseModeChartTiming.BeatToSeconds(
                    chart,
                    attacks[nextAttack].beat
                ) <= songSeconds
            )
            {
                AttackTriggered?.Invoke(
                    attacks[nextAttack]
                );

                nextAttack++;
            }

            // 입력 처리. 새 Input System: 이벤트 시각 / 구형 Input: 프레임 지연 추정.
            // 게임 시작 전 입력은 HandleRhythmInput에서 무시합니다.
#if UNITY_EDITOR
            if(RuruEditorQARunner.Active&&editorQAAuto)
            {
                queuedInputs.Clear();
                EditorQAAutoJudge(songSeconds);
            }
            else
#endif
            {
#if ENABLE_INPUT_SYSTEM
                ProcessInputQueue();
#else
                ProcessLegacyMouseInputs();
#endif
            }
        }

        /// <summary>
        /// Checks the actual on-screen note size and the Inspector's approach
        /// duration, not a small assumed chart-preview diameter. This is a
        /// diagnostic only; never silently move musically authored notes.
        /// </summary>
        private void ValidateVisualReadability(float lookAheadSeconds)
        {
            if (noteLayer == null || notes.Count <= 1)
                return;

            // Read the resolved NoteLayer geometry, not an assumed chart-editor size.
            // Never move an authored note or silently shrink Inspector-selected art.
            if (noteLayer.rect.width < 10f || noteLayer.rect.height < 10f)
            {
                Debug.LogWarning("[Mouse Chart/가독성] NoteLayer size is not " +
                    "resolved. Run Tools > Ruru In Beat > Audit All Mouse Charts " +
                    "and inspect the screen-size scenarios.", this);
                return;
            }

            float diameter = GetVisualNoteSize();
            int overlaps = 0;
            int near = 0;
            int rapidSameArea = 0;
            string examples = "";

            // Match the rounded wheel-head path actually used at runtime.
            var wheelPaths = new Dictionary<ActiveNote, List<Vector2>>();
            foreach (ActiveNote note in notes)
                if (note.data.kind == MouseModeNoteKind.Wheel)
                    wheelPaths[note] = BuildWheelUIPath(note.data);

            for (int i = 0; i < notes.Count; i++)
            {
                ActiveNote a = notes[i];
                double aEnd = a.endTime + goodWindow;
                double aSpawn = a.hitTime - lookAheadSeconds;
                for (int j = i + 1; j < notes.Count; j++)
                {
                    ActiveNote b = notes[j];
                    double bSpawn = b.hitTime - lookAheadSeconds;
                    if (bSpawn > aEnd) break;

                    double start = Math.Max(aSpawn, bSpawn);
                    double end = Math.Min(aEnd, b.endTime + goodWindow);
                    // Ignore numerical contact shorter than 1 ms at the
                    // visibility boundary; preserve genuine overlaps.
                    if (end - start < .001d) continue;

                    float distance = float.MaxValue;
                    double timeOfMinimum = start;
                    for (int sample = 0; sample <= 24; sample++)
                    {
                        double time = start + (end - start) * sample / 24d;
                        float candidate = Vector2.Distance(
                            ReadabilityNotePosition(a, time, wheelPaths),
                            ReadabilityNotePosition(b, time, wheelPaths));
                        if (candidate < distance)
                        {
                            distance = candidate;
                            timeOfMinimum = time;
                        }
                    }

                    if (distance < diameter)
                    {
                        overlaps++;
                        if (overlaps <= 8)
                            examples += " [" + a.data.id + "/" + b.data.id +
                                " at " + timeOfMinimum.ToString("0.00") +
                                "s, " + distance.ToString("0") + "px]";
                    }
                    else if (distance < diameter * 1.30f)
                        near++;
                }

                if (i + 1 < notes.Count)
                {
                    ActiveNote b = notes[i + 1];
                    if (b.hitTime - a.hitTime <= .75d &&
                        Vector2.Distance(
                            ReadabilityNotePosition(a, a.hitTime, wheelPaths),
                            ReadabilityNotePosition(b, b.hitTime, wheelPaths)) <
                        diameter * 1.15f)
                        rapidSameArea++;
                }
            }

            if (overlaps > 0 || rapidSameArea > 0)
                Debug.LogWarning(
                    "[Mouse Chart/가독성] " +
                    "Visible body overlap pairs=" + overlaps +
                    ", rapid same-area transitions=" + rapidSameArea +
                    ", close pairs=" + near +
                    ", rendered note diameter=" + diameter.ToString("0.#") +
                    "px, lead=" + lookAheadSeconds.ToString("0.##") +
                    "s. Examples:" + examples +
                    ". Review the chart, not the Inspector note size.", this);
        }

        private Vector2 ReadabilityNotePosition(ActiveNote note, double seconds,
            Dictionary<ActiveNote, List<Vector2>> wheelPaths)
        {
            if (note.data.kind != MouseModeNoteKind.Wheel)
                return ToUI(note.data.position);

            List<Vector2> path;
            if (!wheelPaths.TryGetValue(note, out path) || path == null ||
                path.Count == 0)
                return ToUI(note.data.position);
            if (seconds <= note.hitTime)
                return path[0];

            float progress = Mathf.Clamp01((float)(
                (seconds - note.hitTime) /
                Math.Max(.001d, note.endTime - note.hitTime)));
            return GetWheelPositionByDistance(path, progress);
        }

        /// <summary>
        /// 늦게 생성된 노트가 먼저 쳐야 하는 노트를 가리지 않도록 표시 순서를 정리한다.
        /// 이미 시작한 휠은 일반 노트 뒤에 두고, 다음 판정 노트가 가장 위에 온다.
        /// </summary>
        private void RefreshVisibleNoteOrder()
        {
            if (approachRingLayer != null)
                approachRingLayer.SetAsFirstSibling();
            if (wheelGuideLayer != null)
                wheelGuideLayer.SetSiblingIndex(
                    approachRingLayer != null ? 1 : 0);

            // Decorative fragments must remain behind live note bodies.
            if (judgementVfxLayer != null)
                judgementVfxLayer.SetSiblingIndex(
                    (approachRingLayer != null ? 1 : 0) +
                    (wheelGuideLayer != null ? 1 : 0));

            // 시작한 휠의 본체는 새로 판정할 노트보다 뒤.
            foreach (ActiveNote note in notes)
            {
                if (note.started && !note.finished && note.root != null)
                    note.root.SetAsLastSibling();
            }

            // notes는 hitTime 오름차순이므로 역순으로 올리면 앞선 노트가 맨 위.
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                ActiveNote note = notes[i];
                if (!note.started && !note.finished && note.root != null)
                    note.root.SetAsLastSibling();
            }

            // 피드백은 노트보다 위에서 읽혀야 한다.
            foreach (HitPop pop in hitPops)
            {
                if (pop.destroyAtEnd && pop.rect != null)
                    pop.rect.SetAsLastSibling();
            }

            foreach (Feedback feedback in feedbacks)
            {
                if (feedback.rect != null)
                    feedback.rect.SetAsLastSibling();
            }
        }

        // 롱노트 종료 입력은 시작과 독립 판정.
        private bool TryRegisterWheelEndInput(
            double seconds, Vector2 screenPosition
        )
        {
            ActiveNote best = null;
            double closest = double.MaxValue;

            foreach (ActiveNote note in notes)
            {
                if (
                    note.finished ||
                    !note.created ||
                    !note.started ||
                    note.data.kind != MouseModeNoteKind.Wheel ||
                    !IsPointerOnNote(note, screenPosition)
                )
                {
                    continue;
                }

                // 시작 휠 틱을 종료 휠 틱으로 중복 사용하지 않음.
                if (
                    seconds <=
                    note.hitTime + goodWindow
                )
                {
                    continue;
                }

                double untilEnd =
                    note.endTime - seconds;

                if (
                    untilEnd > wheelEndScrollBufferSeconds ||
                    untilEnd < -goodWindow
                )
                {
                    continue;
                }

                double distance =
                    Math.Abs(untilEnd);

                if (distance < closest)
                {
                    closest = distance;
                    best = note;
                }
            }

            if (best == null)
                return false;

            best.lastEndScrollTime = seconds;
            best.inputErrorMilliseconds =
                (seconds - best.endTime) * 1000d;
            FlashWheelInput(best);

            if (seconds >= best.endTime)
            {
                // 끝지점에서 입력한 경우 실제 오차로 판정.
                string result = GetJudgeResult(
                    Math.Abs(
                        seconds - best.endTime
                    )
                );

                result = GetWheelEndResult(best, result);
                UpdateWheelMovement(best, 1f);

                FinishNote(
                    best,
                    result,
                    GetJudgeScore(result),
                    true
                );
            }

            // 끝지점 이전 입력은 기억해 두었다가
            // 실제 끝지점에 도착했을 때 판정.
            return true;
        }

        // Discrete wheel ticks are tracked against distinct musical-time
        // windows, so a single scroll burst cannot fill the entire long note.
        // Start and end timing are unchanged; no extra combo/score events occur.
        private bool TryRegisterWheelMiddleInput(double seconds,
            Vector2 screenPosition)
        {
            ActiveNote target = null;
            double nearestEnd = double.PositiveInfinity;
            foreach (ActiveNote note in notes)
            {
                if (note.finished || !note.created || !note.started ||
                    note.data.kind != MouseModeNoteKind.Wheel ||
                    !IsPointerOnNote(note, screenPosition))
                    continue;

                if (seconds <= note.hitTime + goodWindow ||
                    seconds >= note.endTime - wheelEndScrollBufferSeconds)
                    continue;

                if (note.endTime < nearestEnd)
                {
                    nearestEnd = note.endTime;
                    target = note;
                }
            }

            if (target == null) return false;

            int count = GetWheelMiddleSegmentCount(target);
            double middleStart = target.hitTime + goodWindow;
            double middleEnd = target.endTime - wheelEndScrollBufferSeconds;
            int index = WheelCoverageSegment(
                (float)((seconds-middleStart)/Math.Max(.001d,middleEnd-middleStart)), count);
            int bit = 1 << index;
            if ((target.wheelMiddleMask & bit) == 0)
            {
                target.wheelMiddleMask |= bit;
                target.wheelMiddleCount++;
            }
            // Respond to actual scroll ticks, independently of coarse scoring
            // segments. A short audio throttle avoids touchpad/high-resolution
            // wheel bursts stacking dozens of identical samples.
            if (seconds - target.lastWheelFeedbackSeconds >= 0.09d)
            {
                if (noteSoundManager == null)
                    noteSoundManager = NoteSoundManager.EnsureForScene(gameObject.scene);
                if (noteSoundManager != null)
                    noteSoundManager.PlayLongHoldTick();
                target.lastWheelFeedbackSeconds = seconds;
                // Scroll activity only: no judgement label, score, combo or
                // stability event between the two real note judgements.
                CreateWheelTickEffect(target, seconds);
                if (showHitPop) PulseWheelBody(target, OptionalEffectsEnabled() ? .10f : .06f);
            }
            FlashWheelInput(target);
            return true;
        }

        private static int WheelCoverageSegment(float progress, int count)
        {
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(progress) * count),
                0, count - 1);
        }

        private int GetWheelMiddleSegmentCount(ActiveNote note)
        {
            double duration = Math.Max(0d, note.endTime-note.hitTime-goodWindow-wheelEndScrollBufferSeconds);
            return Mathf.Clamp(Mathf.CeilToInt((float)duration /
                Mathf.Max(.35f,wheelMiddleSegmentSeconds)),1,24);
        }

        // A tick within the existing sustain buffer keeps the wheel held
        // through the end, independent of the earlier scroll coverage.
        // Keep the signature for existing callers and regression tests.
        public static string BufferedWheelEndResult(
            double earlySeconds, float perfect, float great,
            float good, float buffer)
        {
            if (double.IsNaN(earlySeconds) || double.IsInfinity(earlySeconds) ||
                earlySeconds < 0d || earlySeconds > Math.Max(0f, buffer))
                return "MISS";
            return "PERFECT";
        }

        private string GetWheelEndResult(ActiveNote note, string timeResult)
        {
            return ApplyWheelCoverage(timeResult, requireWheelMiddleInput,
                softenWheelEndWhenUnderplayed, note.endTime-note.hitTime,
                GetWheelMiddleSegmentCount(note), wheelMiddleRequiredRatio,
                note.wheelMiddleCount);
        }

        public static string ApplyWheelCoverage(string timeResult, bool requireMiddle,
            bool softenUnderplayed, double duration, int segments, float ratio, int covered)
        {
            // Legacy signature kept for scene/editor compatibility. Coverage
            // is visual history only; a valid buffered end is always PERFECT.
            return timeResult;
        }

        private void FlashWheelInput(ActiveNote note)
        {
            if (note == null) return;
            note.rollAngle += currentScrollDirection * 36f;
            note.wheelInputFlash = 0.18f;
            if (note.wheelInputRing != null)
            {
                Color c = NoteColor(MouseModeNoteKind.Wheel);
                c.a = 0.84f;
                note.wheelInputRing.color = c;
            }
        }

        public static string GradeForTimingError(double signedSeconds,float perfect,float great,float good)
        {
            double distance=Math.Abs(signedSeconds);
            if (distance <= perfect) return "PERFECT";
            if (distance <= great) return "GREAT";
            if (distance <= good) return "GOOD";
            return "MISS";
        }

        private string GetJudgeResult(double distance)
        {
            return GradeForTimingError(distance,perfectWindow,greatWindow,goodWindow);
        }

        private static float GetJudgeScore(
            string result
        )
        {
            switch (result)
            {
                case "PERFECT":
                    return 1f;

                case "GREAT":
                    return 0.8f;

                case "GOOD":
                    return 0.5f;

                default:
                    return 0f;
            }
        }

        private bool Judge(MouseModeNoteKind kind, double seconds,
            Vector2 screenPosition)
        {
            ActiveNote best = null;
            double closest = Math.Max(0.001f, goodWindow);

            // 시간/종류만 검사하던 기존 코드는 허공 연타로도 타격되었다.
            // 이제 실제 화면 노트 원 안에 마우스가 위치할 때만 유효하다.
            foreach (ActiveNote note in notes)
            {
                if (note.finished || note.started || !note.created ||
                    note.data.kind != kind || !IsPointerOnNote(note, screenPosition))
                    continue;

                double distance = Math.Abs(note.hitTime - seconds);
                if (distance <= closest)
                {
                    closest = distance;
                    best = note;
                }
            }

            if (best == null)
                return false;

            best.inputErrorMilliseconds =
                (seconds - best.hitTime) * 1000d;
            string result = GetJudgeResult(closest);
            float score = GetJudgeScore(result);
            if (kind == MouseModeNoteKind.Wheel)
                StartWheel(best, result, score);
            else
                FinishNote(best, result, score, true);
            return true;
        }

        private void StartWheel(
            ActiveNote note,
            string result,
            float score
        )
        {
            if (note.started || note.finished)
                return;

            note.started = true;
            visualOrderDirty = true;
            if (note.visualPriorityGroup != null) note.visualPriorityGroup.alpha = 1f;
            if (note.wheelGuideGroup != null) note.wheelGuideGroup.alpha = 1f;
            note.wheelMiddleMask = 0;
            note.wheelMiddleCount = 0;
            note.lastWheelFeedbackSeconds = result == "MISS"
                ? double.NegativeInfinity
                : note.hitTime + note.inputErrorMilliseconds / 1000d;
            // A missed wheel start is advanced by the clock with no input;
            // it must not pretend that the player scrolled.
            if (result != "MISS")
                FlashWheelInput(note);

            if (note.approach != null)
                note.approach.gameObject.SetActive(false);
            if (note.hitTarget != null)
                note.hitTarget.gameObject.SetActive(false);

            RegisterJudgement(
                note,
                result,
                score,
                true
            );
        }

        private void FinishNote(
            ActiveNote note,
            string result,
            float score,
            bool showFeedback
        )
        {
            if (note.finished)
                return;

            note.finished = true;
            visualOrderDirty = true;

            RegisterJudgement(
                note,
                result,
                score,
                showFeedback
            );

            // Note disappearance is essential confirmation, not decoration.
            if (showFeedback) RetireJudgedBody(note, result);
            DestroyVisual(note);
        }

        private bool OptionalEffectsEnabled()
        {
            SaveManager save = SaveManager.Instance;
            return save == null || save.Data == null || save.Data.effectDisplay;
        }

        private void RegisterJudgement(
            ActiveNote note,
            string result,
            float score,
            bool showFeedback
        )
        {
            if (showFeedback)
                ShowFeedback(note, result);

            bool allowEffects = OptionalEffectsEnabled();
            bool distinct = allowEffects && showFeedback && useDistinctJudgementEffects;
            bool continuingWheel = note.data.kind == MouseModeNoteKind.Wheel &&
                note.started && !note.finished;
            if (showFeedback)
            {
                // A clear basic response stays visible even with effects OFF.
                CreateEssentialJudgementEffect(note, result);
                if (score > 0f && showHitPop && continuingWheel)
                    PulseWheelBody(note, allowEffects ?
                        (result=="PERFECT"?.23f:result=="GREAT"?.16f:.08f) : .06f);
                if (distinct) CreateDistinctJudgementEffect(note, result);
            }

            // 노트 판정이 확정된 시점에 실제 게임 사운드를 재생합니다.
            // 휠 노트는 시작(StartWheel)과 끝(FinishNote)을 구분합니다.
            PlayNoteJudgementSound(note, result);

            // Count the same finite >=15ms timing deviations shown in play.
            // Display preference only hides live feedback; it never changes statistics.
            int timingDirection=TimingDirection(result,note.inputErrorMilliseconds);
            if(timingDirection<0)FastCount++;
            else if(timingDirection>0)LateCount++;
            earnedScore += score;
            judgedCount++;
            switch (result)
            {
                case "PERFECT": PerfectCount++; break;
                case "GREAT": GreatCount++; break;
                case "GOOD": GoodCount++; break;
                default: MissCount++; break;
            }

            combo = score > 0f
                ? combo + 1
                : 0;
            MaxCombo = Mathf.Max(MaxCombo, combo);

            if (logEveryJudgement)
            {
                Debug.Log("[Mouse Chart] " + result + " / " + combo +
                    " combo / " + Score, this);
            }
            visualOrderDirty = true;

            Judged?.Invoke(
                result,
                combo,
                Score
            );
            ChartNoteJudged?.Invoke(result);
            NotePhaseJudged?.Invoke(note.data.kind, note.data.id,
                note.data.kind == MouseModeNoteKind.Wheel && note.finished, result);
        }

        private void PlayNoteJudgementSound(ActiveNote note, string result)
        {
            // Runtime sound manager is spawned after scene Awake().
            // Resolve it lazily at first judgement without touching UI.
            if (noteSoundManager == null)
                noteSoundManager = NoteSoundManager.EnsureForScene(gameObject.scene);
            if (noteSoundManager == null || note == null || note.data == null)
                return;

            NoteSoundManager.NoteJudgement judgement;
            switch (result)
            {
                case "PERFECT": judgement = NoteSoundManager.NoteJudgement.Perfect; break;
                case "GREAT": judgement = NoteSoundManager.NoteJudgement.Great; break;
                case "GOOD": judgement = NoteSoundManager.NoteJudgement.Good; break;
                default: judgement = NoteSoundManager.NoteJudgement.Miss; break;
            }

            NoteSoundManager.NoteSoundType soundType = note.data.kind == MouseModeNoteKind.Right
                ? NoteSoundManager.NoteSoundType.RightTap
                : NoteSoundManager.NoteSoundType.Normal;
            if (note.data.kind == MouseModeNoteKind.Wheel)
            {
                soundType = note.finished
                    ? NoteSoundManager.NoteSoundType.LongRelease
                    : NoteSoundManager.NoteSoundType.LongStart;
            }
            noteSoundManager.PlayJudgement(soundType, judgement);
        }

        private void EnsureApproachRingLayer()
        {
            if (approachRingLayer != null || noteLayer == null) return;
            GameObject layer = new GameObject("ApproachGuides",
                typeof(RectTransform));
            approachRingLayer = layer.GetComponent<RectTransform>();
            approachRingLayer.SetParent(noteLayer, false);
            approachRingLayer.anchorMin = Vector2.zero;
            approachRingLayer.anchorMax = Vector2.one;
            approachRingLayer.offsetMin = Vector2.zero;
            approachRingLayer.offsetMax = Vector2.zero;
            approachRingLayer.pivot = new Vector2(0.5f, 0.5f);
            approachRingLayer.SetAsFirstSibling();
        }

        private void EnsureWheelGuideLayer()
        {
            if (wheelGuideLayer != null || noteLayer == null) return;
            GameObject layer = new GameObject("WheelGuides",
                typeof(RectTransform));
            wheelGuideLayer = layer.GetComponent<RectTransform>();
            wheelGuideLayer.SetParent(noteLayer, false);
            wheelGuideLayer.anchorMin = Vector2.zero;
            wheelGuideLayer.anchorMax = Vector2.one;
            wheelGuideLayer.offsetMin = Vector2.zero;
            wheelGuideLayer.offsetMax = Vector2.zero;
            wheelGuideLayer.pivot = new Vector2(0.5f, 0.5f);
            wheelGuideLayer.SetSiblingIndex(approachRingLayer != null ? 1 : 0);
        }

        // Only an authored simultaneous hit shares an order number.
        // Close but distinct onsets (including 75 ms fills) are separate steps.
        public static bool IsSameAuthoredHit(double a, double b)
        {
            return !double.IsNaN(a) && !double.IsNaN(b) &&
                !double.IsInfinity(a) && !double.IsInfinity(b) &&
                Math.Abs(a-b) <= .001d;
        }

        public static bool IsAuthoredChord(int firstKind, double firstTime,
            int secondKind, double secondTime)
        {
            return ((firstKind == 0 && secondKind == 1) ||
                    (firstKind == 1 && secondKind == 0)) &&
                   IsSameAuthoredHit(firstTime, secondTime);
        }

        public static int NextRhythmSequenceNumber(
            double hitSeconds, double precedingBeat, int precedingIndex)
        {
            return precedingIndex <= 0 || !IsSameAuthoredHit(hitSeconds, precedingBeat)
                ? precedingIndex + 1 : precedingIndex;
        }

        private void PairAuthoredChords()
        {
            for (int i=0; i<notes.Count; i++)
            {
                ActiveNote a=notes[i];
                if (a.chordMate!=null || a.data.kind!=MouseModeNoteKind.Left) continue;
                // Sorted timeline: only search the exact same onset group.
                for (int j=i-1;j>=0 && IsSameAuthoredHit(notes[j].hitTime,a.hitTime);j--)
                {
                    ActiveNote b=notes[j];
                    if (b.chordMate==null && IsAuthoredChord((int)a.data.kind,a.hitTime,(int)b.data.kind,b.hitTime))
                    { a.chordMate=b; b.chordMate=a; break; }
                }
                if (a.chordMate!=null) continue;
                for (int j=i+1;j<notes.Count && IsSameAuthoredHit(notes[j].hitTime,a.hitTime);j++)
                {
                    ActiveNote b=notes[j];
                    if (b.chordMate==null && IsAuthoredChord((int)a.data.kind,a.hitTime,(int)b.data.kind,b.hitTime))
                    { a.chordMate=b; b.chordMate=a; break; }
                }
            }
        }

        private void UpdateChordLinks(double songSeconds)
        {
            foreach (ActiveNote left in notes)
            {
                if (left.data.kind!=MouseModeNoteKind.Left || left.chordMate==null) continue;
                ActiveNote right=left.chordMate;
                if (left.finished || right.finished || left.root==null || right.root==null)
                { ClearChordLink(left); continue; }
                EnsureApproachRingLayer();
                if (approachRingLayer==null || squareSprite==null) continue;
                if (left.chordRailA==null)
                {
                    left.chordRailA=AddImage(approachRingLayer,"ChordRailA",squareSprite,Color.white,1f);
                    left.chordRailB=AddImage(approachRingLayer,"ChordRailB",squareSprite,Color.white,1f);
                    left.chordRailA.SetAsFirstSibling();
                    left.chordRailB.SetAsFirstSibling();
                }
                Vector2 a=left.root.anchoredPosition,b=right.root.anchoredPosition;
                Vector2 delta=b-a;
                float length=delta.magnitude;
                if (length<.01f) { left.chordRailA.gameObject.SetActive(false);left.chordRailB.gameObject.SetActive(false);continue; }
                Vector2 side=new Vector2(-delta.y,delta.x)/length;
                float angle=Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg;
                float size=GetVisualNoteSize();
                float opacity=Mathf.Min(left.visualPriorityGroup!=null?left.visualPriorityGroup.alpha:1f,
                    right.visualPriorityGroup!=null?right.visualPriorityGroup.alpha:1f);
                float near=Mathf.Clamp01((.5f-(float)(left.hitTime-songSeconds))/.5f);
                Color ink=new Color(.95f,.91f,1f,opacity*Mathf.Lerp(.45f,.92f,near));
                for (int rail=0;rail<2;rail++)
                {
                    RectTransform rt=rail==0?left.chordRailA:left.chordRailB;
                    rt.gameObject.SetActive(true);
                    rt.anchoredPosition=(a+b)*.5f+side*(rail==0?-1f:1f)*size*.035f;
                    rt.sizeDelta=new Vector2(length,Mathf.Max(1.5f,size*.018f));
                    rt.localRotation=Quaternion.Euler(0f,0f,angle);
                    rt.GetComponent<Image>().color=ink;
                }
            }
        }

        private void ClearChordLink(ActiveNote note)
        {
            ActiveNote owner=note.data.kind==MouseModeNoteKind.Left?note:note.chordMate;
            if (owner==null) return;
            if (owner.chordRailA!=null) { owner.chordRailA.gameObject.SetActive(false);Destroy(owner.chordRailA.gameObject); }
            if (owner.chordRailB!=null) { owner.chordRailB.gameObject.SetActive(false);Destroy(owner.chordRailB.gameObject); }
            owner.chordRailA=null;
            owner.chordRailB=null;
        }

        // A short connector belongs to one already-visible tap pair. Chords
        // and wheel paths have separate visual grammars.
        public static bool IsQuickTapLink(double interval, float separation, float diameter)
        {
            return interval > .001d && interval <= .26d &&
                separation >= diameter * 1.16f && separation <= diameter * 2.65f;
        }

        private void UpdateQuickTapLink(double now, bool wheelInProgress)
        {
            bool visible = TryPositionQuickTapLink(now, wheelInProgress);
            if (quickTapLink != null && quickTapLink.gameObject.activeSelf != visible)
                quickTapLink.gameObject.SetActive(visible);
        }

        private bool TryPositionQuickTapLink(double now, bool wheelInProgress)
        {
            if (wheelInProgress || approachRingLayer == null || squareSprite == null) return false;

            ActiveNote first = null, next = null;
            foreach (ActiveNote note in notes)
            {
                if (note.finished || note.started || note.root == null) continue;
                if (first == null) first = note;
                else { next = note; break; }
            }
            if (next == null || first.hitTime - now > .42d ||
                first.chordMate != null || next.chordMate != null ||
                first.data.kind == MouseModeNoteKind.Wheel || next.data.kind == MouseModeNoteKind.Wheel)
                return false;

            Vector2 a = first.root.anchoredPosition, b = next.root.anchoredPosition;
            Vector2 difference = b - a;
            float length = difference.magnitude;
            float diameter = GetVisualNoteSize();
            if (!IsQuickTapLink(next.hitTime - first.hitTime, length, diameter)) return false;
            Vector2 direction = difference / length;
            foreach (ActiveNote note in notes)
            {
                if (note == first || note == next || note.finished || note.root == null) continue;
                Vector2 offset = note.root.anchoredPosition - a;
                float projection = Vector2.Dot(offset, direction);
                if (projection > 0f && projection < length &&
                    (offset - direction * projection).sqrMagnitude < diameter * diameter * .3f)
                    return false;
            }

            if (quickTapLink == null)
            {
                quickTapLink = AddImage(approachRingLayer, "QuickTapLink", squareSprite,
                    new Color(.89f, .85f, 1f, .38f), 1f);
                quickTapLink.SetAsFirstSibling();
            }
            quickTapLink.anchoredPosition = (a + b) * .5f;
            quickTapLink.sizeDelta = new Vector2(length - diameter * 1.12f, Mathf.Max(2f, diameter * .035f));
            quickTapLink.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(difference.y, difference.x) * Mathf.Rad2Deg);
            return true;
        }

        private void UpdateInputOrderLabel(
            ActiveNote note, int order, double songSeconds)
        {
            if (note.orderLabel == null) return;
            bool show = !note.started && order > 0 && order <= 3 &&
                note.hitTime - songSeconds <= 1.15d &&
                note.hitTime + goodWindow >= songSeconds;
            note.orderLabel.enabled = show;
            if (note.orderBadge != null) note.orderBadge.enabled = show;
            if (!show) return;
            string label = order.ToString();
            if (note.orderLabel.text != label)
                note.orderLabel.text = label;
            note.orderLabel.color = new Color(.99f, .96f, 1f, 1f);
            if (note.orderBadge != null)
                note.orderBadge.color = order == 1
                    ? new Color(.15f, .12f, .22f, 1f)
                    : new Color(.17f, .15f, .23f, .92f);
        }

        private void CreateVisual(
            ActiveNote note
        )
        {
            EnsureApproachRingLayer();
            float visualSize = GetVisualNoteSize();

            GameObject obj = new GameObject(
                "MouseNote_" + note.data.id,
                typeof(RectTransform)
            );

            RectTransform root =
                obj.GetComponent<RectTransform>();

            root.SetParent(noteLayer, false);

            root.anchorMin =
                root.anchorMax =
                root.pivot =
                    new Vector2(0.5f, 0.5f);

            root.sizeDelta =
                new Vector2(visualSize, visualSize);

            if (
                note.data.kind ==
                MouseModeNoteKind.Wheel
            )
            {
                EnsureWheelGuideLayer();
                GameObject guideObject = new GameObject("WheelGuide_" + note.data.id,
                    typeof(RectTransform), typeof(CanvasGroup));
                RectTransform guideRoot = guideObject.GetComponent<RectTransform>();
                guideRoot.SetParent(wheelGuideLayer, false);
                guideRoot.anchorMin = Vector2.zero;
                guideRoot.anchorMax = Vector2.one;
                guideRoot.offsetMin = Vector2.zero;
                guideRoot.offsetMax = Vector2.zero;
                guideRoot.pivot = new Vector2(.5f, .5f);
                note.wheelGuideGroup = guideObject.GetComponent<CanvasGroup>();
                note.wheelGuideGroup.blocksRaycasts = false;
                note.wheelGuideGroup.interactable = false;
                note.uiPath =
                    BuildWheelUIPath(note.data);

                root.anchoredPosition =
                    note.uiPath[0];

                DrawWheelRails(note);
            }
            else
            {
                root.anchoredPosition =
                    ToUI(note.data.position);
            }

            root.SetAsLastSibling();

            note.root = root;
            note.visualPriorityGroup = obj.AddComponent<CanvasGroup>();
            note.visualPriorityGroup.interactable = false;
            note.visualPriorityGroup.blocksRaycasts = false;
            note.created = true;
            visualOrderDirty = true;

            Color color =
                NoteColor(note.data.kind);

            Color approachColor = color;
            approachColor.a =
                Mathf.Min(approachOpacity, 0.50f) * 0.60f;

            note.approach = AddImage(
                approachRingLayer,
                "ApproachRing",
                approachSprite != null ? approachSprite : ringSprite,
                approachColor,
                visualSize * 1.04f
            );

            note.approach.anchoredPosition = root.anchoredPosition;

            note.approachImage =
                note.approach.GetComponent<Image>();

            note.approach.localScale =
                Vector3.one * GetReadableApproachScale();

            CreateNoteBody(root, note.data.kind, visualSize, color, circleSprite, ringSprite, squareSprite,
                out RectTransform darkOutline, out note.hitTarget, out RectTransform colorBody, out RectTransform innerCircle);
            note.hitTargetImage = note.hitTarget.GetComponent<Image>();

            if (runtimeFont != null)
            {
                string labelName =
                    note.data.kind == MouseModeNoteKind.Left
                        ? "LeftLabel"
                        : note.data.kind == MouseModeNoteKind.Right
                            ? "RightLabel"
                            : "WheelLabel";

                Text label = CreateText(
                    labelName,
                    Mathf.RoundToInt(
                        visualSize * 0.38f
                    ),
                    root
                );

                label.text =
                    note.data.kind == MouseModeNoteKind.Left
                        ? "L"
                        : note.data.kind == MouseModeNoteKind.Right
                            ? "R"
                            : "W";

                label.color =
                    new Color(0.98f, 0.98f, 1f, 1f);

                label.rectTransform.sizeDelta =
                    new Vector2(
                        visualSize,
                        visualSize
                    );

                label.rectTransform.anchoredPosition =
                    Vector2.zero;

                // Small sequence numbers explain which authored note is
                // next while Pino is dodging; they do not change hit timing
                // or add permanent rhythm lanes to the mouse playfield.
                float badgeSize = Mathf.Max(24f, visualSize * .24f);
                Vector2 badgePosition = new Vector2(visualSize * .32f, visualSize * .32f);
                RectTransform badge = AddImage(root, "InputOrderBadge", circleSprite,
                    new Color(.15f, .12f, .22f, 1f), badgeSize);
                badge.anchoredPosition = badgePosition;
                note.orderBadge = badge.GetComponent<Image>();
                note.orderBadge.enabled = false;
                Text orderLabel = CreateText("InputOrderTag", Mathf.RoundToInt(badgeSize * .60f), root);
                orderLabel.fontStyle = FontStyle.Bold;
                orderLabel.alignment = TextAnchor.MiddleCenter;
                orderLabel.rectTransform.anchorMin =
                    orderLabel.rectTransform.anchorMax =
                    orderLabel.rectTransform.pivot = new Vector2(.5f, .5f);
                orderLabel.rectTransform.sizeDelta = new Vector2(badgeSize, badgeSize);
                orderLabel.rectTransform.anchoredPosition = badgePosition;
                orderLabel.raycastTarget = false;
                orderLabel.enabled = false;
                note.orderLabel = orderLabel;
            }

            if (
                note.data.kind ==
                MouseModeNoteKind.Wheel
            )
            {
                note.wheelPulseOutline = darkOutline;
                note.wheelPulseBody = colorBody;
                note.wheelPulseInner = innerCircle;
                RectTransform inputRing = AddImage(
                    root, "WheelInputResponse", ringSprite,
                    new Color(0.94f, 0.70f, 0.32f, 0f),
                    visualSize * 1.05f
                );
                note.wheelInputRing = inputRing.GetComponent<Image>();
                inputRing.SetAsLastSibling();
                note.rollingMark = AddImage(
                    root,
                    "RollingSpot",
                    circleSprite,
                    new Color(1f, 1f, 1f, 0.95f),
                    visualSize * 0.115f
                );

                note.rollingMark.anchoredPosition =
                    new Vector2(0f, visualSize * 0.32f);
            }
        }

        // The settings practice uses exactly the same geometry and texture
        // factories as the gameplay note; no separate approximation.
        public static void CreateNoteBody(RectTransform root, MouseModeNoteKind kind, float visualSize,
            Color color, Sprite circleSprite, Sprite ringSprite, Sprite squareSprite,
            out RectTransform darkOutline, out RectTransform hitTarget,
            out RectTransform colorBody, out RectTransform innerCircle)
        {
            Color dark = new Color(0.10f, 0.10f, 0.16f, 1f);
            Color inner = new Color(0.17f, 0.17f, 0.23f, 1f);
            darkOutline = AddImage(
                root,
                "DarkOutline",
                circleSprite,
                dark,
                visualSize
            );

            // A fixed, thin landing rim makes the exact visual hit moment
            // obvious without changing the approach scale chosen in Inspector.
            hitTarget = AddImage(
                root,
                "HitTargetRing",
                ringSprite,
                new Color(0.97f, 0.96f, 1f, 0f),
                visualSize * 1.04f
            );

            colorBody = AddImage(
                root,
                "ColorBody",
                circleSprite,
                color,
                visualSize * 0.90f
            );

            innerCircle = AddImage(
                root,
                "InnerCircle",
                circleSprite,
                inner,
                visualSize * 0.66f
            );


            // Color is secondary: the marking remains readable in grayscale.
            CreateNoteTypeMarks(root, kind, visualSize, ringSprite, squareSprite);

        }

        // No extra fonts or art assets are required. These marks are part of the note itself.
        private static void CreateNoteTypeMarks(RectTransform root, MouseModeNoteKind kind, float size, Sprite ringSprite, Sprite squareSprite)
        {
            Color ink = new Color(0.98f, 0.98f, 0.99f, 0.96f);
            if (kind == MouseModeNoteKind.Left)
            {
                // L: two short bars on the LEFT edge, in addition to the L label.
                for (int i = 0; i < 2; i++)
                {
                    RectTransform bar = AddImage(root, "LeftDoubleMark_" + i,
                        squareSprite, ink, 1f);
                    bar.sizeDelta = new Vector2(size * 0.125f, size * 0.038f);
                    bar.anchoredPosition = new Vector2(-size * 0.32f,
                        (i == 0 ? -1f : 1f) * size * 0.075f);
                }
            }
            else if (kind == MouseModeNoteKind.Right)
            {
                // R: the exact same two white horizontal bars as L,
                // reflected across the note's vertical centerline.
                for (int i = 0; i < 2; i++)
                {
                    RectTransform bar = AddImage(root, "RightDoubleMark_" + i,
                        squareSprite, ink, 1f);
                    bar.sizeDelta = new Vector2(size * 0.125f, size * 0.038f);
                    bar.anchoredPosition = new Vector2(size * 0.32f,
                        (i == 0 ? -1f : 1f) * size * 0.075f);
                }
            }
            else
            {
                // W: a small circular dial with two ticks, distinct from tap notes.
                RectTransform dial = AddImage(root, "WheelDialMark", ringSprite, ink,
                    size * 0.18f);
                dial.anchoredPosition = new Vector2(0f, size * 0.32f);
                for (int i = 0; i < 2; i++)
                {
                    RectTransform tick = AddImage(root, "WheelDialTick_" + i,
                        squareSprite, ink, 1f);
                    tick.sizeDelta = new Vector2(size * 0.062f, size * 0.028f);
                    tick.anchoredPosition = new Vector2(
                        (i == 0 ? -1f : 1f) * size * 0.105f, size * 0.32f);
                }
            }
        }

        /// <summary>
        /// A timing guide, never a location requirement. Returns the initial
        /// radius scale at spawn and reaches 1 exactly at the authored hit time.
        /// </summary>
        public static float ApproachScaleAt(double hitTime, double now,
            float leadSeconds, float initialScale)
        {
            float remaining = Mathf.Clamp01(
                (float)((hitTime - now) / Math.Max(0.01f, leadSeconds)));
            return Mathf.Lerp(1f, Mathf.Max(1f, initialScale), remaining);
        }

        // The fixed target stays faint for upcoming notes; the next
        // judgement becomes clearly readable as its hit time approaches.
        // Pure helper so visual timing can be tested without pressing a key.
        public static float HitGuideOpacityAt(double hitTime, double now,
            float leadSeconds, bool isCurrentTarget)
        {
            if (!isCurrentTarget) return 0.12f;
            float remaining = Mathf.Clamp01(
                (float)((hitTime - now) / Math.Max(.01f, leadSeconds)));
            return Mathf.Lerp(.34f, .96f, 1f - remaining);
        }

        // Keep the next three inputs legible without drawing a lattice of
        // giant circles in dense charts. Nothing changes their travel speed.
        public static float ApproachVisibilityForOrder(int order, float remaining,
            bool current, bool wheelPriority)
        {
            float near = 1f - Mathf.Clamp01(remaining);
            float alpha = current ? Mathf.Lerp(.88f, 1f, near) :
                order <= 3 ? Mathf.Lerp(.27f, .46f, near) :
                Mathf.Lerp(.035f, .075f, near);
            if (wheelPriority) alpha *= current ? .52f : .36f;
            return alpha;
        }

        public static float WheelTailGuideScale(float secondsRemaining)
        {
            return Mathf.Lerp(1f, 1.65f,
                Mathf.Clamp01(secondsRemaining / .55f));
        }

        // De-emphasize distant previews in dense passages while leaving a
        // visible cue as they approach the active input group.
        public static float RhythmPreviewVisibility(int order, float secondsUntilHit)
        {
            if (order <= 7) return 1f;
            return Mathf.Lerp(.38f,1f,Mathf.InverseLerp(1.10f,.95f,secondsUntilHit));
        }

        public static float RhythmBodyPriority(int order,float secondsUntilHit,
            bool current,bool wheelPriority)
        {
            if(current) return wheelPriority?.80f:1f;
            if(order==2) return Mathf.Lerp(.54f,.82f,Mathf.InverseLerp(.75f,.18f,secondsUntilHit));
            float soon=Mathf.InverseLerp(.85f,.28f,secondsUntilHit);
            return Mathf.Lerp(.25f,order==3?.60f:.50f,soon);
        }

        private void UpdateApproachRing(
            ActiveNote note,
            double songSeconds,
            float approachSeconds,
            bool isCurrentTarget,
            int queueNumber,
            bool wheelInProgress
        )
        {
            if (note.approach == null)
                return;

            // 표시부터 판정까지 모든 노트에 같은 시간/선형 속도를 적용.
            // 다음 노트만 원을 보이게 하면, 이전 노트를 치는 순간 후속 원이
            // 축소된 상태로 갑자기 나타나 속도가 제각각인 것처럼 느껴진다.
            float remaining = Mathf.Clamp01(
                (float)((note.hitTime - songSeconds) /
                Math.Max(0.01f, approachSeconds))
            );

            // All notes use their own hit timestamp. A ring still reaches
            // exactly the note's diameter at its judgement moment.
            float scale = ApproachScaleAt(
                note.hitTime, songSeconds,
                approachSeconds, GetReadableApproachScale());

            note.approach.gameObject.SetActive(true);
            if (note.root != null)
                note.approach.anchoredPosition = note.root.anchoredPosition;
            note.approach.localScale = Vector3.one * scale;

            float pendingSeconds = (float)(note.hitTime - songSeconds);
            bool wheelPriority = wheelInProgress && pendingSeconds > .45f;
            float previewVisibility = RhythmPreviewVisibility(queueNumber, pendingSeconds);
            // 후속 노트의 원도 처음부터 움직이되 연하게 보여 과밀을 줄인다.
            // 현재 판정 대상이 될 때는 크기를 새로 계산하지 않고 밝기만 강조한다.
            if (note.visualPriorityGroup != null)
            {
                note.visualPriorityGroup.alpha = previewVisibility * RhythmBodyPriority(
                    queueNumber,pendingSeconds,isCurrentTarget,wheelPriority);
            }

            if (note.approachImage != null)
            {
                Color color = NoteColor(note.data.kind);
                // A future cue is visible from its first frame, and grows
                // brighter as the judgement nears instead of popping in.
                float visibility = ApproachVisibilityForOrder(
                    queueNumber, remaining, isCurrentTarget, wheelPriority);

                // On the final approach, add neutral contrast rather than a
                // baked glow or an artificial change to the judgement clock.
                float secondsUntilHit = (float)(note.hitTime - songSeconds);
                float finishing = isCurrentTarget
                    ? Mathf.Clamp01((0.20f - secondsUntilHit) / 0.20f)
                    : 0f;
                color = Color.Lerp(color,
                    new Color(0.97f, 0.96f, 1f, 1f), finishing * 0.48f);
                color.a = Mathf.Clamp01(approachOpacity) * visibility * previewVisibility;
                note.approachImage.color = color;
            }
            if (note.wheelGuideGroup != null)
                note.wheelGuideGroup.alpha = previewVisibility * (isCurrentTarget ? 1f :
                    queueNumber <= 3 ? .66f : .32f);
            if (note.hitTargetImage != null)
            {
                Color targetColor = new Color(0.97f, 0.96f, 1f, 1f);
                targetColor.a = HitGuideOpacityAt(
                    note.hitTime, songSeconds, approachSeconds, isCurrentTarget);
                note.hitTargetImage.color = targetColor;
            }
        }

        private List<Vector2> BuildWheelUIPath(
            MouseModeChartNote data
        )
        {
            List<Vector2> result =
                new List<Vector2>();

            if (
                data.path != null &&
                data.path.Count > 0
            )
            {
                foreach (Vector2 point in data.path)
                    result.Add(ToUI(point));
            }

            if (result.Count == 0)
                result.Add(ToUI(data.position));

            // Use the SAME gently rounded path for the head and the two rails.
            // No JSON data or note timing is modified.
            return SmoothWheelUIPath(result);
        }

        // Open Chaikin curve: preserves the exact start and end positions,
        // avoiding the long miter spikes and triangular corners of the old rail.
        private static List<Vector2> SmoothWheelUIPath(List<Vector2> source)
        {
            if (source == null || source.Count < 2)
                return source;

            List<Vector2> points = new List<Vector2>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                if (points.Count == 0 ||
                    Vector2.Distance(points[points.Count - 1], source[i]) > 0.5f)
                    points.Add(source[i]);
            }

            if (points.Count < 3)
                return points;

            for (int pass = 0; pass < 2; pass++)
            {
                List<Vector2> rounded = new List<Vector2>(points.Count * 2);
                rounded.Add(points[0]);
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[i + 1];
                    rounded.Add(Vector2.Lerp(a, b, 0.25f));
                    rounded.Add(Vector2.Lerp(a, b, 0.75f));
                }
                rounded.Add(points[points.Count - 1]);
                points = rounded;
            }
            return points;
        }

        private void DrawWheelRails(
            ActiveNote note
        )
        {
            List<Vector2> points =
                note.uiPath;

            if (
                points == null ||
                points.Count < 2
            )
            {
                Debug.LogWarning(
                    "휠 노트 경로점이 2개 미만입니다. ID=" +
                    note.data.id,
                    this
                );
                return;
            }

            // One continuous anti-aliased mesh, rather than overlapping
            // quads. Its cross-section and opacity remain continuous at bends.
            GameObject ribbonObject = new GameObject("WheelRibbon", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(RuruWheelRibbonGraphic));
            RectTransform ribbonRect = ribbonObject.GetComponent<RectTransform>();
            ribbonRect.SetParent(note.wheelGuideGroup.transform, false);
            ribbonRect.anchorMin = Vector2.zero;
            ribbonRect.anchorMax = Vector2.one;
            ribbonRect.offsetMin = ribbonRect.offsetMax = Vector2.zero;
            ribbonRect.pivot = new Vector2(.5f, .5f);
            ribbonRect.SetAsFirstSibling();
            note.wheelRibbon = ribbonObject.GetComponent<RuruWheelRibbonGraphic>();
            note.wheelRibbon.raycastTarget = false;
            note.wheelRibbon.SetPath(points, wheelRailGap, wheelRailThickness,
                WithAlpha(NoteColor(note.data.kind), Mathf.Clamp01(wheelPathOpacity)));

            // One flat marker per input window, on the same rounded path.
            // A marker illuminates only when its own scroll window was played.
            if (requireWheelMiddleInput && note.endTime-note.hitTime >= .95d)
            {
                int count=GetWheelMiddleSegmentCount(note);
                double duration=Math.Max(.001d,note.endTime-note.hitTime);
                double middle=Math.Max(0d,duration-goodWindow-wheelEndScrollBufferSeconds);
                for(int i=0;i<count;i++)
                {
                    float p=(float)((goodWindow+middle*(i+.5d)/count)/duration);
                    var mark=AddImage(note.wheelGuideGroup.transform,"WheelBeat_"+i,
                        circleSprite,new Color(.95f,.77f,.43f,.65f),9f);
                    mark.anchoredPosition=GetWheelPositionByDistance(points,p);
                    mark.SetAsLastSibling();
                    note.wheelBeatMarks.Add(mark.GetComponent<Image>());
                    note.pathParts.Add(mark.gameObject);
                }
            }

            // The moving wheel head and existing END circle cover the ribbon
            // endpoints. No independent closing strokes or leftover side rails.

            if (showWheelEndMarker)
            {
                float endSize = GetVisualNoteSize() * 0.64f;
                Vector2 endPosition = points[points.Count - 1];

                RectTransform endOutline = AddImage(
                    note.wheelGuideGroup.transform, "WheelEndOutline", circleSprite,
                    new Color(0.10f, 0.10f, 0.16f, 0.98f), endSize
                );
                endOutline.anchoredPosition = endPosition;
                endOutline.SetAsLastSibling();
                note.pathParts.Add(endOutline.gameObject);

                RectTransform endFill = AddImage(
                    note.wheelGuideGroup.transform, "WheelEndFill", circleSprite,
                    NoteColor(MouseModeNoteKind.Wheel), endSize * 0.85f
                );
                endFill.anchoredPosition = endPosition;
                endFill.SetAsLastSibling();
                note.pathParts.Add(endFill.gameObject);

                // The moving W head covers the smaller END marker near release.
                // A larger, independently timed ring gives a visible final beat.
                note.wheelEndTimingRing = AddImage(note.wheelGuideGroup.transform,
                    "WheelTailTimingRing", ringSprite,
                    new Color(.99f, .94f, .73f, .95f), GetVisualNoteSize() * 1.08f);
                note.wheelEndTimingRing.anchoredPosition = endPosition;
                note.wheelEndTimingRing.gameObject.SetActive(false);
                note.pathParts.Add(note.wheelEndTimingRing.gameObject);

                if (runtimeFont != null)
                {
                    Text endLabel = CreateText(
                        "WheelEndText", Mathf.Max(12, Mathf.RoundToInt(endSize * 0.28f)), note.wheelGuideGroup.transform
                    );
                    endLabel.text = "END";
                    endLabel.color = Color.white;
                    endLabel.rectTransform.sizeDelta = new Vector2(endSize, endSize * 0.7f);
                    endLabel.rectTransform.anchoredPosition = endPosition;
                    endLabel.rectTransform.SetAsLastSibling();
                    note.pathParts.Add(endLabel.gameObject);
                }
            }
        }

        private void UpdateWheelMovement(
            ActiveNote note,
            float progress
        )
        {
            if (note.root == null)
                return;

            Vector2 target =
                GetWheelPositionByDistance(
                    note.uiPath,
                    progress
                );

            note.root.anchoredPosition =
                target;

            if (note.wheelEndTimingRing != null)
            {
                float tailSeconds = (float)Math.Max(0d,
                    (note.endTime - note.hitTime) * (1d - progress));
                bool show = note.started && tailSeconds <= .55f;
                note.wheelEndTimingRing.gameObject.SetActive(show);
                if (show)
                {
                    note.wheelEndTimingRing.localScale = Vector3.one *
                        WheelTailGuideScale(tailSeconds);
                    Color cue = new Color(.99f, .94f, .73f,
                        Mathf.Lerp(.98f, .46f, Mathf.Clamp01(tailSeconds / .55f)));
                    note.wheelEndTimingRing.GetComponent<Image>().color = cue;
                }
            }

            // Travel follows the song; the white wheel dot rotates ONLY
            // when the player actually scrolls (FlashWheelInput).

            if (note.rollingMark != null)
            {
                float radians =
                    note.rollAngle * Mathf.Deg2Rad;

                float markerRadius =
                    GetVisualNoteSize() * 0.265f;

                note.rollingMark.anchoredPosition =
                    new Vector2(
                        -Mathf.Sin(radians),
                        Mathf.Cos(radians)
                    ) * markerRadius;
            }

            if (note.wheelInputRing != null)
            {
                note.wheelInputFlash = Mathf.Max(0f,
                    note.wheelInputFlash - Time.unscaledDeltaTime);
                float intensity = Mathf.Clamp01(note.wheelInputFlash / 0.18f);
                Color c = NoteColor(MouseModeNoteKind.Wheel);
                c.a = 0.65f * intensity;
                note.wheelInputRing.color = c;
                note.wheelInputRing.rectTransform.sizeDelta = Vector2.one *
                    GetVisualNoteSize() * Mathf.Lerp(1.08f, 1.24f, 1f - intensity);
            }

            UpdateWheelBodyPulse(note, Time.unscaledDeltaTime);

            int coverageSegments = GetWheelMiddleSegmentCount(note);
            double duration=Math.Max(.001d,note.endTime-note.hitTime);
            double middle=Math.Max(.001d,duration-goodWindow-wheelEndScrollBufferSeconds);
            for(int i=0;i<note.wheelBeatMarks.Count;i++)
            {
                var mark=note.wheelBeatMarks[i];
                if(mark==null)continue;
                bool played=(note.wheelMiddleMask & (1<<i))!=0;
                bool passed=progress >= (goodWindow+middle*(i+1d)/coverageSegments)/duration;
                Color markColor=played ? new Color(1f,.94f,.70f,.95f) :
                    passed ? new Color(.45f,.39f,.48f,.48f) :
                    new Color(.95f,.77f,.43f,.65f);
                // Keep input-window feedback at the head, then fade it out
                // with the consumed ribbon. Do not leave floating dots/rails.
                float markerProgress=(float)((goodWindow+middle*(i+.5d)/coverageSegments)/duration);
                float age=(progress-markerProgress)*(float)duration;
                markColor.a *= 1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((age-.025f)/.12f));
                mark.color=markColor;
            }
            if (note.wheelRibbon != null)
                note.wheelRibbon.SetProgress(progress, Mathf.Clamp01(note.wheelInputFlash / .18f));
        }

        private static Vector2 GetWheelPositionByDistance(
            List<Vector2> points,
            float progress
        )
        {
            if (
                points == null ||
                points.Count == 0
            )
            {
                return Vector2.zero;
            }

            if (points.Count == 1)
                return points[0];

            float total = 0f;

            for (int i = 1; i < points.Count; i++)
            {
                total += Vector2.Distance(
                    points[i - 1],
                    points[i]
                );
            }

            if (total < 0.001f)
                return points[0];

            float remaining =
                Mathf.Clamp01(progress) * total;

            for (int i = 1; i < points.Count; i++)
            {
                float length = Vector2.Distance(
                    points[i - 1],
                    points[i]
                );

                if (
                    remaining <= length ||
                    i == points.Count - 1
                )
                {
                    float t =
                        length > 0.001f
                            ? Mathf.Clamp01(
                                remaining / length
                            )
                            : 1f;

                    return Vector2.Lerp(
                        points[i - 1],
                        points[i],
                        t
                    );
                }

                remaining -= length;
            }

            return points[points.Count - 1];
        }

        private static RectTransform AddImage(
            Transform parent,
            string objectName,
            Sprite sprite,
            Color color,
            float size
        )
        {
            GameObject obj = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );

            RectTransform rt =
                obj.GetComponent<RectTransform>();

            rt.SetParent(parent, false);

            rt.anchorMin =
                rt.anchorMax =
                rt.pivot =
                    new Vector2(0.5f, 0.5f);

            rt.sizeDelta =
                new Vector2(size, size);

            Image img =
                obj.GetComponent<Image>();

            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;

            return rt;
        }

        private void CreateCountdownText()
        {
            lastCountdownCue=null;
            if (runtimeFont == null)
            {
                Debug.LogWarning(
                    "카운트다운 폰트를 찾지 못했습니다.",
                    this
                );
                return;
            }

            countdownText = CreateText(
                "StartCountdown",
                76
            );

            RectTransform rt =
                countdownText.rectTransform;

            rt.anchorMin =
                rt.anchorMax =
                    new Vector2(0.5f, 0.5f);

            rt.sizeDelta =
                new Vector2(500f, 160f);

            rt.anchoredPosition =
                Vector2.zero;

            countdownText.color =
                new Color(
                    0.93f,
                    0.88f,
                    1f,
                    1f
                );

            countdownText.text = "READY";

            // This legacy UI Text only carries countdown state.
            // MouseCountdownPresentationUI owns the visible TMP wording.
            countdownText.enabled = false;
        }

        // Keep the GO overlay clear of the first hit. The argument is
        // measured from GO, including the silent lead-in.
        public static double GoVisibleSeconds(double firstHitSeconds)
        {
            if (double.IsNaN(firstHitSeconds))
                return 0.5d;

            return Math.Min(0.5d, Math.Max(0d, firstHitSeconds - 0.60d));
        }

        private void UpdateCountdown(
            double secondsSinceGo
        )
        {
            if (countdownText == null)
                return;

            // Never reveal READY from the underlying legacy Text.
            countdownText.enabled = false;

            double remaining = -secondsSinceGo;
            string cue=remaining>3d?"READY":remaining>2d?"3":remaining>1d?"2":remaining>0d?"1":"GO!";
            bool phaseChanged=lastCountdownCue!=cue;
            lastCountdownCue=cue;

            // The first playable note may be less than half a second into
            // the WAV. Dismiss GO before that hit rather than covering it.
            double firstHit = notes.Count > 0
                ? notes[0].hitTime : double.PositiveInfinity;
            bool visible=secondsSinceGo<GoVisibleSeconds(firstHit + SongStartDelayAfterGo);
            countdownText.text=cue;
            countdownText.gameObject.SetActive(visible);

            // Count-in sounds follow GO rather than the later audio start.
            if(phaseChanged&&(remaining>0d&&visible||
                remaining<=0d&&secondsSinceGo<.12d))
                RuruSfx.Countdown(cue);
        }

        private Text CreateText(
            string objectName,
            int fontSize,
            Transform parent = null
        )
        {
            GameObject obj = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text)
            );

            RectTransform rt =
                obj.GetComponent<RectTransform>();

            rt.SetParent(
                parent != null
                    ? parent
                    : noteLayer,
                false
            );

            rt.anchorMin =
                rt.anchorMax =
                rt.pivot =
                    new Vector2(0.5f, 0.5f);

            Text text =
                obj.GetComponent<Text>();

            text.font = runtimeFont;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment =
                TextAnchor.MiddleCenter;

            text.horizontalOverflow =
                HorizontalWrapMode.Overflow;

            text.verticalOverflow =
                VerticalWrapMode.Overflow;

            text.raycastTarget = false;

            Outline outline =
                obj.AddComponent<Outline>();

            outline.effectColor =
                new Color(
                    0.10f,
                    0.09f,
                    0.16f,
                    0.75f
                );

            outline.effectDistance =
                new Vector2(1f, -1f);

            return text;
        }

        // Distinct from the audio timeline: this is each individual note's
        // actual signed timing error. Negative means an early input.
        public static int TimingDirection(string grade,double milliseconds)
        {
            if((grade!="PERFECT"&&grade!="GREAT"&&grade!="GOOD")||double.IsNaN(milliseconds)||
                double.IsInfinity(milliseconds)||Math.Abs(milliseconds)<15d)return 0;
            return milliseconds<0d?-1:1;
        }

        public static bool ShouldShowTimingDeviation(string grade, double milliseconds, bool enabled)
            => enabled && TimingDirection(grade,milliseconds)!=0;

        public static string TimingDeviationLabel(double milliseconds)
        {
            if (double.IsNaN(milliseconds) ||
                double.IsInfinity(milliseconds))
                return string.Empty;
            int absMs = Mathf.RoundToInt((float)Math.Abs(milliseconds));
            if (absMs == 0) return "0ms";
            return (milliseconds < 0d ? "FAST " : "LATE ") +
                absMs.ToString() + "ms";
        }

        private void ShowFeedback(
            ActiveNote note,
            string result
        )
        {
            if (
                noteLayer == null ||
                runtimeFont == null
            )
            {
                return;
            }

            // 롱노트 종료 시에는 현재 공의 위치,
            // 즉 레일 끝지점 위치를 사용.
            Vector2 center;

            if (note.root != null)
            {
                center =
                    note.root.anchoredPosition;
            }
            else
            {
                Vector2 point =
                    note.data.kind == MouseModeNoteKind.Wheel
                        ? MouseModeChartTiming.GetPathPosition(
                            note.data,
                            0f
                        )
                        : note.data.position;

                center = ToUI(point);
            }

            // 텍스트 중심을 노트 아래로 배치.
            // 21px은 텍스트 높이 42px의 절반.
            float belowY =
                center.y -
                GetVisualNoteSize() * 0.5f -
                feedbackBelowNoteGap -
                21f;

            // Reserve room for the label's largest animated scale, including
            // the optional timing line. Keep the center at the judged note
            // unless the label would extend past the play field.
            float edgeMargin = 105f * JudgementLabelImpact(result);
            float minX = Mathf.Min(0f, -noteLayer.rect.width * .5f + edgeMargin);
            float maxX = Mathf.Max(0f, noteLayer.rect.width * .5f - edgeMargin);

            Text text = CreateText(
                "Judge_" + result,
                feedbackFontSize
            );

            RectTransform rt =
                text.rectTransform;

            rt.sizeDelta =
                new Vector2(210f, 42f);

            Vector2 position = new Vector2(
                Mathf.Clamp(
                    center.x,
                    Mathf.Min(minX, maxX),
                    Mathf.Max(minX, maxX)
                ),
                belowY
            );

            // A judgement at the bottom of the board must stay visible,
            // including its small timing-deviation line.
            position.y = Mathf.Clamp(position.y,
                -noteLayer.rect.height * .5f + 64f,
                 noteLayer.rect.height * .5f - 56f);
            rt.anchoredPosition = position;
            rt.SetAsLastSibling();

            text.text = result;

            Color color = JudgementColor(result);
            // Preserve the existing Inspector font-size control as a baseline.
            text.fontSize = Mathf.Max(14, Mathf.RoundToInt(feedbackFontSize *
                (result == "PERFECT" ? 40f / 26f :
                 result == "GREAT" ? 36f / 26f :
                 result == "GOOD" ? 32f / 26f : 34f / 26f)));

            text.color = color;
            // Visible from the judgement frame, then briefly grows and
            // shrinks as it rises and fades. Each label owns its own scale.
            rt.localScale=Vector3.one*(RuruMenuMotion.Effects?JudgementLabelScale(result,0f):1f);

            // One restrained error readout makes GREAT/GOOD useful for
            // practice without burying high-density patterns under labels.
            // The 15ms threshold avoids clutter for nearly perfect clicks.
            Text timingText = null;
            if (ShouldShowTimingDeviation(result, note.inputErrorMilliseconds, SaveManager.FastLateDisplayEnabled))
            {
                timingText = CreateText("InputTimingError", 14, rt);
                RectTransform deviationRect = timingText.rectTransform;
                deviationRect.anchorMin = deviationRect.anchorMax =
                    deviationRect.pivot = new Vector2(.5f, .5f);
                deviationRect.sizeDelta = new Vector2(196f, 20f);
                deviationRect.anchoredPosition = new Vector2(0f, -29f);
                timingText.text = TimingDeviationLabel(
                    note.inputErrorMilliseconds);
                timingText.alignment = TextAnchor.MiddleCenter;
                timingText.color = new Color(.82f, .78f, .86f, .93f);
                timingText.raycastTarget = false;
            }

            feedbacks.Add(
                new Feedback
                {
                    rect = rt,
                    text = text,
                    timingText = timingText,
                    baseColor = color,
                    startPosition = position,
                    elapsed = 0f,
                    result = result
                }
            );
        }

        private void CreateHitPop(ActiveNote note, string result)
        {
            if (note.root == null || noteLayer == null)
                return;

            // 휠 시작 성공: 움직이는 원본을 잠깐 키웠다가 돌려놓습니다.
            // 일반 노트 및 휠 종료 성공: 원본은 정상적으로 제거하고,
            // 동일한 L/R/W 표시가 남은 복제 본체만 0.16초간 확대·페이드합니다.
            bool keepOriginal = note.data.kind == MouseModeNoteKind.Wheel &&
                                note.started && !note.finished;

            RectTransform visual = keepOriginal
                ? note.root
                : Instantiate(note.root, noteLayer, false);

            if (visual == null) return;

            if (!keepOriginal)
            {
                visual.name = "HitPop_" + note.data.id;
                visual.localScale = Vector3.one;
                Transform approachRing = visual.Find("ApproachRing");
                if (approachRing != null)
                    approachRing.gameObject.SetActive(false);
                Transform landingRing = visual.Find("HitTargetRing");
                if (landingRing != null)
                    landingRing.gameObject.SetActive(false);
                Transform orderTag = visual.Find("InputOrderTag");
                if (orderTag != null)
                    orderTag.gameObject.SetActive(false);
                Transform orderBadge = visual.Find("InputOrderBadge");
                if (orderBadge != null)
                    orderBadge.gameObject.SetActive(false);
            }

            CanvasGroup group = visual.GetComponent<CanvasGroup>();
            if (group == null)
                group = visual.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = false;
            group.blocksRaycasts = false;
            visual.SetAsLastSibling();

            // 같은 휠 원본이 재등록될 경우 이전 확대로 배율이 누적되지 않도록 합니다.
            for (int i = hitPops.Count - 1; i >= 0; i--)
            {
                if (hitPops[i].rect == visual && !hitPops[i].destroyAtEnd)
                    hitPops.RemoveAt(i);
            }

            Vector3 baseScale = keepOriginal ? visual.localScale : Vector3.one;
            hitPops.Add(new HitPop
            {
                rect = visual,
                group = group,
                baseScale = baseScale,
                elapsed = 0f,
                destroyAtEnd = !keepOriginal,
                result = result
            });

            // 정확한 판정일수록 공격적인 팝, GOOD은 짧고 작은 확인 반응.
            visual.localScale = baseScale * GetImpactPopScale(result);
        }

        private float GetImpactPopScale(string result)
        {
            float perfectScale = Mathf.Clamp(
                hitPopScale * hitVisualImpactMultiplier, 1.12f, 1.36f);
            if (result == "PERFECT") return perfectScale;
            if (result == "GREAT") return Mathf.Lerp(1f, perfectScale, 0.65f);
            return Mathf.Lerp(1f, perfectScale, 0.30f);
        }

        private void UpdateHitPops(float deltaTime)
        {
            for (int i = hitPops.Count - 1; i >= 0; i--)
            {
                HitPop pop = hitPops[i];
                if (pop.rect == null)
                {
                    hitPops.RemoveAt(i);
                    continue;
                }

                pop.elapsed += Mathf.Max(0f, deltaTime);
                float duration = Mathf.Max(0.01f, hitPopDuration) *
                    (pop.result == "PERFECT" ? 1.08f :
                     pop.result == "GREAT" ? 0.88f : 0.70f);
                float maxScale = GetImpactPopScale(pop.result);
                float t = Mathf.Clamp01(pop.elapsed / duration);

                float scale;
                if (pop.destroyAtEnd)
                {
                    // Immediate punch -> firm recoil, no delayed soft growth.
                    scale = Mathf.Lerp(maxScale, 0.92f,
                        1f - (1f - t) * (1f - t) * (1f - t));
                    if (pop.group != null)
                    {
                        float fade = Mathf.Clamp01((t - 0.30f) / 0.70f);
                        pop.group.alpha = 1f - Mathf.SmoothStep(0f, 1f, fade);
                    }
                }
                else
                {
                    // 휠 진행 중에는 본체를 없애면 안 되므로 다시 원래 크기로 복귀.
                    // Wheel start uses the same immediate punch, then settles.
                    scale = Mathf.Lerp(maxScale, 1f,
                        1f - (1f - t) * (1f - t) * (1f - t));
                }

                pop.rect.localScale = pop.baseScale * scale;

                if (t < 1f) continue;
                if (pop.destroyAtEnd)
                    Destroy(pop.rect.gameObject);
                else
                {
                    pop.rect.localScale = pop.baseScale;
                    if (pop.group != null) pop.group.alpha = 1f;
                }
                hitPops.RemoveAt(i);
            }
        }

        // Shared palette for the actual note judgement text and burst.
        public static Color JudgementColor(string result)
        {
            switch (result)
            {
                case "PERFECT": return new Color32(243, 209, 140, 255);
                case "GREAT": return new Color32(157, 222, 201, 255);
                case "GOOD": return new Color32(158, 188, 231, 255);
                default: return new Color32(239, 113, 133, 255);
            }
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        // Visual profiles are independent of scoring, collision and note timing.
        public static float JudgedEchoDuration(string grade)
        {
            return grade == "PERFECT" ? .14f : grade == "GREAT" ? .13f : grade == "GOOD" ? .11f : .16f;
        }

        public static Vector2 JudgedEchoScale(string grade, float progress)
        {
            float t = Mathf.Clamp01(progress);
            if (grade == "MISS")
                return Vector2.Lerp(Vector2.one, new Vector2(.40f,.20f), t*t);
            float peak=grade=="PERFECT"?1.28f:grade=="GREAT"?1.18f:1.08f;
            // Same-frame punch, brief purely visual dwell at maximum size,
            // then recoil while fading. Never pause chart/audio/inputs.
            float initial=1f+(peak-1f)*.72f;
            float scale=t<.18f
                ? Mathf.Lerp(initial,peak,1f-Mathf.Pow(1f-t/.18f,2f))
                : t<=.32f?peak:Mathf.Lerp(peak,1f,Mathf.SmoothStep(0f,1f,(t-.32f)/.68f));
            return Vector2.one*scale;
        }

        public static float JudgedEchoAlpha(string grade,float progress)
        {
            float hold=grade=="MISS"?.12f:.32f;
            return 1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((progress-hold)/(1f-hold)));
        }

        private static void HideEchoChild(RectTransform root, string name)
        {
            Transform child = root.Find(name);
            if (child != null) child.gameObject.SetActive(false);
        }

        private void RetireJudgedBody(ActiveNote note, string grade)
        {
            if (note == null || !note.finished || note.root == null) return;
            if (judgementVfxLayer == null) PrewarmJudgementVfxPool();
            if (judgementVfxLayer == null) return;
            RectTransform root = note.root;
            for (int i = hitPops.Count-1; i >= 0; i--)
            {
                if (hitPops[i].rect != root) continue;
                root.localScale = hitPops[i].baseScale;
                hitPops.RemoveAt(i);
            }
            if (note.wheelPulseOutline != null) note.wheelPulseOutline.localScale = Vector3.one;
            if (note.wheelPulseBody != null) note.wheelPulseBody.localScale = Vector3.one;
            if (note.wheelPulseInner != null) note.wheelPulseInner.localScale = Vector3.one;
            Vector2 center = root.anchoredPosition;
            Vector3 baseScale = root.localScale;
            // Transfer the actual finished body, without cloning gameplay.
            root.SetParent(judgementVfxLayer, false);
            root.anchoredPosition = center;
            root.name = "JudgedEcho_" + grade;
            root.SetAsFirstSibling();
            HideEchoChild(root,"HitTargetRing");
            HideEchoChild(root,"InputOrderBadge");
            HideEchoChild(root,"InputOrderTag");
            HideEchoChild(root,"WheelInputResponse");
            HideEchoChild(root,"RollingSpot");
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var outline = root.Find("DarkOutline") as RectTransform;
            var body = root.Find("ColorBody") as RectTransform;
            var inner = root.Find("InnerCircle") as RectTransform;
            var oi = outline != null ? outline.GetComponent<Image>() : null;
            var bi = body != null ? body.GetComponent<Image>() : null;
            var ii = inner != null ? inner.GetComponent<Image>() : null;
            var glyphs = new List<Graphic>();
            var colors = new List<Color>();
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(false))
            {
                g.raycastTarget = false;
                if (g == oi || g == bi || g == ii) continue;
                glyphs.Add(g);
                colors.Add(g.color);
            }
            if (judgedEchoes.Count >= MaxJudgedEchoes)
            {
                ReleaseJudgedEcho(judgedEchoes[0]);
                judgedEchoes.RemoveAt(0);
            }
            var echo = new JudgedEcho
            {
                root=root, group=group, center=center, baseScale=baseScale,
                outline=outline, body=body, inner=inner,
                outlineImage=oi, bodyImage=bi, innerImage=ii,
                outlineColor=oi!=null?oi.color:Color.clear,
                bodyColor=bi!=null?bi.color:Color.clear,
                innerColor=ii!=null?ii.color:Color.clear,
                glyphs=glyphs.ToArray(), glyphColors=colors.ToArray(),
                grade=grade, duration=OptionalEffectsEnabled()||grade=="MISS"?JudgedEchoDuration(grade):.085f,
                optionalMotion=OptionalEffectsEnabled(), wheel=note.data.kind==MouseModeNoteKind.Wheel,
                size=Mathf.Max(1f,root.rect.width),
                side=note.data.kind==MouseModeNoteKind.Left?-1f:
                    note.data.kind==MouseModeNoteKind.Right?1f:Mathf.Sign(currentScrollDirection)
            };
            // DestroyVisual still removes all actual timing/rail graphics.
            note.root = null;
            judgedEchoes.Add(echo);
            ApplyJudgedEcho(echo,0f);
        }

        private static void ApplyJudgedEcho(JudgedEcho e,float t)
        {
            bool perfect=e.grade=="PERFECT", great=e.grade=="GREAT", miss=e.grade=="MISS";
            Color ink=JudgementColor(e.grade);
            Vector2 scale=JudgedEchoScale(e.grade,t);
            if(!e.optionalMotion&&!miss)scale=Vector2.Lerp(Vector2.one,scale,.35f);
            e.root.localScale=Vector3.Scale(e.baseScale,new Vector3(scale.x,scale.y,1f));
            float eased=1f-(1f-t)*(1f-t);
            e.root.anchoredPosition=e.center+(miss?new Vector2(e.side*.045f,-.16f)*e.size*t*t:Vector2.zero);
            e.root.localRotation=Quaternion.Euler(0f,0f,miss?e.side*9f*t:
                e.optionalMotion&&e.wheel?e.side*12f*Mathf.Sin(Mathf.PI*t):0f);
            // Preserve the complete note silhouette during the punch.
            // The root alpha, not a shrinking core, clears successful notes.
            e.group.alpha=JudgedEchoAlpha(e.grade,t);
            if(e.outline!=null) e.outline.localScale=Vector3.one*(miss?Mathf.Lerp(1f,.82f,eased):1f);
            if(e.body!=null) e.body.localScale=Vector3.one*(miss?Mathf.Lerp(1f,.60f,eased):1f);
            if(e.inner!=null) e.inner.localScale=Vector3.one*(miss?Mathf.Lerp(1f,.32f,eased):1f);
            if(e.bodyImage!=null)
            {
                Color target=miss?Color.Lerp(new Color32(103,87,104,255),ink,t):
                    Color.Lerp(ink,Color.white,perfect?.42f:great?.18f:.06f);
                e.bodyImage.color=Color.Lerp(e.bodyColor,target,miss?Mathf.Clamp01(.34f+t*1.5f):perfect?.90f:great?.72f:.55f);
            }
            if(e.innerImage!=null)
                e.innerImage.color=Color.Lerp(e.innerColor,perfect?Color.Lerp(ink,Color.white,.65f):ink,
                    (perfect?.85f:great?.55f:.25f)*(1f-t));
            if(e.outlineImage!=null) e.outlineImage.color=Color.Lerp(e.outlineColor,ink,miss?.36f*t:.20f*eased);
            float fade=miss?1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t/.55f)):1f;
            for(int i=0;i<e.glyphs.Length;i++)
            {
                if(e.glyphs[i]==null)continue;
                Color c=Color.Lerp(e.glyphColors[i],ink,miss?.55f:.16f);
                c.a*=fade;
                e.glyphs[i].color=c;
            }
        }

        private void UpdateJudgedEchoes(float dt)
        {
            for(int i=judgedEchoes.Count-1;i>=0;i--)
            {
                var e=judgedEchoes[i];
                if(e.root==null){judgedEchoes.RemoveAt(i);continue;}
                e.elapsed+=Mathf.Max(0f,dt);
                float t=Mathf.Clamp01(e.elapsed/e.duration);
                ApplyJudgedEcho(e,t);
                if(t>=1f){ReleaseJudgedEcho(e);judgedEchoes.RemoveAt(i);}
            }
        }

        private static void ReleaseJudgedEcho(JudgedEcho e)
        {
            if(e.root==null)return;
            e.root.gameObject.SetActive(false);
            Destroy(e.root.gameObject);
        }

        private void ClearJudgedEchoes()
        {
            foreach(var e in judgedEchoes) ReleaseJudgedEcho(e);
            judgedEchoes.Clear();
        }

        private static void PulseWheelBody(ActiveNote note,float strength)
        {
            if(note==null||note.wheelPulseBody==null)return;
            float remaining=Mathf.Clamp01(note.wheelBodyPulse/.13f);
            strength=Mathf.Max(strength,note.wheelBodyStrength*remaining*remaining);
            note.wheelBodyPulse=.13f;
            note.wheelBodyStrength=strength;
            if(note.wheelPulseOutline!=null)note.wheelPulseOutline.localScale=Vector3.one*(1f+strength);
            note.wheelPulseBody.localScale=Vector3.one*(1f+strength);
            if(note.wheelPulseInner!=null)note.wheelPulseInner.localScale=Vector3.one*(1f+strength);
        }

        private static void UpdateWheelBodyPulse(ActiveNote note,float dt)
        {
            if(note.wheelBodyPulse<=0f)return;
            note.wheelBodyPulse=Mathf.Max(0f,note.wheelBodyPulse-Mathf.Max(0f,dt));
            float t=note.wheelBodyPulse/.13f, impact=note.wheelBodyStrength*t*t;
            if(note.wheelPulseOutline!=null)note.wheelPulseOutline.localScale=Vector3.one*(1f+impact);
            if(note.wheelPulseBody!=null)note.wheelPulseBody.localScale=Vector3.one*(1f+impact);
            if(note.wheelPulseInner!=null)note.wheelPulseInner.localScale=Vector3.one*(1f+impact);
        }

        // Anti-aliased, flat broken-rim texture; no glow or full-screen flash.
        private Sprite JudgementArcSprite()
        {
            if(judgementArcSprite!=null)return judgementArcSprite;
            const int n=512;
            judgementArcTexture=new Texture2D(n,n,TextureFormat.RGBA32,true);
            judgementArcTexture.name="RuruWheelArcAA";
            judgementArcTexture.filterMode=FilterMode.Trilinear;
            judgementArcTexture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n*.5f)*128f/n,dy=(y+.5f-n*.5f)*128f/n;
                float radius=Mathf.Sqrt(dx*dx+dy*dy),angle=Mathf.Abs(Mathf.Atan2(dy,dx)*Mathf.Rad2Deg);
                float aa=128f/n;
                float alpha=Mathf.Clamp01((radius-49f)/aa+.5f)*Mathf.Clamp01((60f-radius)/aa+.5f)*
                    Mathf.Clamp01((48f-angle)/(.5f+aa)+.5f);
                float light=Mathf.Clamp01(Mathf.Min(radius-50f,58f-radius));
                byte shade=(byte)Mathf.RoundToInt(Mathf.Lerp(45f,255f,light));
                pixels[y*n+x]=new Color32(shade,shade,shade,(byte)Mathf.RoundToInt(255f*alpha));
            }
            judgementArcTexture.SetPixels32(pixels);
            judgementArcTexture.Apply(true,true);
            judgementArcSprite=Sprite.Create(judgementArcTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100f);
            return judgementArcSprite;
        }

        // Dedicated two-tone graphic silhouettes. Unlike ringSprite, these
        // are never used by approach guides or the actual input target.
        private static Sprite MakeImpactShape(bool shard, out Texture2D texture)
        {
            int n=shard?256:1024;
            texture=new Texture2D(n,n,TextureFormat.RGBA32,true);
            texture.name=shard?"RhythmImpactChipAA":"RhythmImpactRimAA";
            texture.filterMode=FilterMode.Trilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n*.5f)*128f/n,dy=(y+.5f-n*.5f)*128f/n;
                float inside;
                if(shard)
                {
                    // Directional tapered quadrilateral: wider trailing edge,
                    // pointed leading edge, ink print border.
                    float halfHeight=Mathf.Lerp(42f,12f,Mathf.Clamp01((dx+54f)/108f));
                    inside=Mathf.Min(Mathf.Min(dx+54f,54f-dx),halfHeight-Mathf.Abs(dy));
                }
                else
                {
                    float r=Mathf.Sqrt(dx*dx+dy*dy);
                    inside=Mathf.Min(r-54f,60.5f-r);
                }
                float coverage=Mathf.Clamp01(inside*n/128f+.5f);
                float light=Mathf.Clamp01(inside-1f);
                byte shade=(byte)Mathf.RoundToInt(Mathf.Lerp(38f,255f,light));
                pixels[y*n+x]=new Color32(shade,shade,shade,(byte)Mathf.RoundToInt(coverage*255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return Sprite.Create(texture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
        }

        // Original localized, two-tone four-point impact and split blades.
        // Built at initialization, independent of the note target texture.
        private static Sprite MakeImpactMark(bool blade,out Texture2D texture)
        {
            const int n=512;
            texture=new Texture2D(n,n,TextureFormat.RGBA32,true);
            texture.name=blade?"RuruHitCutAA":"RuruHitStarAA";
            texture.filterMode=FilterMode.Trilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float dx=(x+.5f-n*.5f)/(n*.5f),dy=(y+.5f-n*.5f)/(n*.5f);
                float ax=Mathf.Abs(dx),ay=Mathf.Abs(dy);
                // Concave star (long tips, narrow shoulders) or a tapered
                // angular slash. No blurred bloom, circular halo or text.
                float d=blade?Mathf.Min(.95f-ax,.32f*(1f-ax)-ay):
                    Mathf.Min(.94f-Mathf.Max(ax,ay),.30f-ax*ay*2.2f-Mathf.Min(ax,ay)*.70f);
                float alpha=Mathf.Clamp01(d*n*.5f+.5f);
                float edge=Mathf.Clamp01(d*96f-1.4f);
                byte shade=(byte)Mathf.RoundToInt(Mathf.Lerp(68f,255f,edge));
                pixels[y*n+x]=new Color32(shade,shade,shade,(byte)Mathf.RoundToInt(alpha*255f));
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);
            return Sprite.Create(texture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
        }

        private void CreateEssentialJudgementEffect(ActiveNote note, string result)
        {
            if (noteLayer == null || note == null || note.data == null || ringSprite == null) return;
            if (judgementVfxLayer == null) PrewarmJudgementVfxPool();
            if (judgementVfxLayer == null) return;
            Vector2 center = note.root != null ? note.root.anchoredPosition :
                ToUI(note.data.kind == MouseModeNoteKind.Wheel
                    ? MouseModeChartTiming.GetPathPosition(note.data,note.finished?1f:0f) : note.data.position);
            float size = GetVisualNoteSize();
            Vector2 unit = Vector2.one * size;
            Color ink = JudgementColor(result);
            bool miss = result == "MISS";
            bool strong = OptionalEffectsEnabled() && useDistinctJudgementEffects;
            // Distinct essential confirmation, visible even with decoration
            // disabled. Hit and miss do not share a success silhouette.
            if(miss)
            {
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(ink,.90f),unit,unit*.45f,
                    Vector2.zero,Vector2.down*size*.13f,0f,.16f);
                for(int i=0;i<2;i++)
                    AddJudgementVfxPart(center,impactBladeSprite,WithAlpha(ink,1f),
                        new Vector2(size*.66f,size*.55f),new Vector2(size*.36f,size*.35f),
                        Vector2.zero,Vector2.down*size*.14f,i==0?45f:-45f,.16f);
            }
            else if(result=="PERFECT")
            {
                // Instant ivory strike at the exact judged center; then a
                // crisp, rapidly opening gold outer print.
                AddJudgementVfxPart(center,impactStarSprite,WithAlpha(Color.Lerp(ink,Color.white,.72f),1f),
                    unit*(strong?.88f:.82f),unit*(strong?1.40f:1.42f),
                    Vector2.zero,Vector2.zero,0f,strong?.106f:.084f);
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(ink,.98f),
                    unit*1.16f,unit*1.96f,Vector2.zero,Vector2.zero,0f,.155f);
            }
            else if(result=="GREAT")
            {
                AddJudgementVfxPart(center,impactStarSprite,WithAlpha(Color.Lerp(ink,Color.white,.45f),.95f),
                    unit*.72f,unit*1.22f,Vector2.zero,Vector2.zero,45f,.075f);
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(ink,.91f),
                    unit*1.08f,unit*1.68f,Vector2.zero,Vector2.zero,0f,.145f);
            }
            else
            {
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(ink,.92f),
                    unit*1.03f,unit*1.38f,Vector2.zero,Vector2.zero,0f,.12f);
                AddJudgementVfxPart(center,circleSprite,WithAlpha(ink,.46f),
                    unit*.72f,unit*.24f,Vector2.zero,Vector2.zero,0f,.12f);
            }
            visualOrderDirty=true;
        }

        public static float TapImpactAngle(float side,int index)
        {
            float angle=18f+(index==0?0f:24f);
            return side<0f?180f-angle:angle;
        }

        private void CreateDistinctJudgementEffect(ActiveNote note,string result)
        {
            if(noteLayer==null||note==null||note.data==null||impactStarSprite==null)return;
            if(judgementVfxLayer==null)PrewarmJudgementVfxPool();
            if(judgementVfxLayer==null)return;
            Vector2 center=note.root!=null?note.root.anchoredPosition:ToUI(note.data.kind==MouseModeNoteKind.Wheel
                ?MouseModeChartTiming.GetPathPosition(note.data,note.finished?1f:0f):note.data.position);
            bool wheel=note.data.kind==MouseModeNoteKind.Wheel;
            bool continuing=wheel&&note.started&&!note.finished;
            float size=GetVisualNoteSize()*Mathf.Clamp(judgementBurstScale,.6f,1.10f)*(continuing?.82f:1f);
            Vector2 unit=Vector2.one*size;
            Color ink=JudgementColor(result);
            float side=note.data.kind==MouseModeNoteKind.Left?-1f:note.data.kind==MouseModeNoteKind.Right?1f:Mathf.Sign(currentScrollDirection);
            if(result=="PERFECT")
            {
                // A translucent secondary ripple and two curved accents
                // follow the same expanding impulse. No second solid star.
                Color accent=Color.Lerp(ink,NoteColor(note.data.kind),.38f);
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(accent,.46f),
                    unit*1.22f,unit*2.14f,Vector2.zero,Vector2.zero,0f,.16f,.018f);
                for(int i=0;i<2;i++)
                    AddJudgementVfxPart(center,JudgementArcSprite(),WithAlpha(accent,.64f),
                        unit*1.18f,unit*1.86f,Vector2.zero,Vector2.zero,
                        45f+i*180f+side*15f,.17f,.010f,side*24f);
                // The two strongest pieces lean into the actual L/R input.
                // Wheel contacts stay rotational, not a copied tap burst.
                if(!wheel)
                {
                    for(int j=0;j<2;j++)
                    {
                        float a=TapImpactAngle(side,j);
                        float rad=a*Mathf.Deg2Rad;
                        Vector2 dir=new Vector2(Mathf.Cos(rad),Mathf.Sin(rad));
                        Vector2 stroke=new Vector2(size*.64f,size*.32f);
                        AddJudgementVfxPart(center,impactBladeSprite,WithAlpha(Color.Lerp(accent,Color.white,.65f),.98f),
                            stroke,new Vector2(stroke.x*.25f,stroke.y*.12f),dir*size*.38f,dir*size*.66f,a,.145f,0f,0f);
                    }
                }
                int pieces=wheel?8:6;
                for(int i=0;i<pieces;i++)
                {
                    float angle=22.5f+i*(360f/pieces),rad=angle*Mathf.Deg2Rad;
                    Vector2 dir=new Vector2(Mathf.Cos(rad),Mathf.Sin(rad));
                    bool major=i%2==0;
                    Vector2 piece=new Vector2(size*(major?.48f:.19f),size*(major?.32f:.16f));
                    AddJudgementVfxPart(center,major?impactBladeSprite:impactShardSprite,
                        WithAlpha(Color.Lerp(ink,Color.white,major?.30f:.08f),1f),
                        piece,new Vector2(piece.x*.24f,piece.y*.12f),dir*size*.53f,dir*size*(major?.83f:.69f),
                        angle,major?.13f:.15f,major?0f:.008f,side*(major?8f:25f));
                }
            }
            else if(result=="GREAT")
            {
                AddJudgementVfxPart(center,impactRimSprite,WithAlpha(Color.Lerp(ink,NoteColor(note.data.kind),.25f),.34f),
                    unit*1.04f,unit*1.78f,Vector2.zero,Vector2.zero,0f,.185f,.026f);
                for(int i=0;i<4;i++)
                {
                    float angle=45f+i*90f,rad=angle*Mathf.Deg2Rad;
                    Vector2 dir=new Vector2(Mathf.Cos(rad),Mathf.Sin(rad));
                    Vector2 piece=new Vector2(size*.38f,size*.25f);
                    AddJudgementVfxPart(center,impactBladeSprite,WithAlpha(ink,.96f),
                        piece,piece*.12f,dir*size*.40f,dir*size*.39f,angle,.145f,0f,side*12f);
                }
            }
            else if(result=="GOOD")
            {
                for(int i=0;i<2;i++)
                    AddJudgementVfxPart(center,JudgementArcSprite(),WithAlpha(ink,.80f),
                        unit,unit*1.32f,Vector2.zero,Vector2.zero,90f+i*180f,.15f,.012f);
            }
            // MISS intentionally has no bright successful burst.
            if(wheel&&note.finished)CreateWheelTailRelease(note,center,size,ink,result);
            visualOrderDirty=true;
        }

        private void CreateWheelTickEffect(ActiveNote note,double seconds)
        {
            if(note.root==null)return;
            if(judgementVfxLayer==null)PrewarmJudgementVfxPool();
            if(judgementVfxLayer==null)return;
            float p=Mathf.Clamp01((float)((seconds-note.hitTime)/Math.Max(.001d,note.endTime-note.hitTime)));
            Vector2 center=note.uiPath!=null&&note.uiPath.Count>0?GetWheelPositionByDistance(note.uiPath,p):note.root.anchoredPosition;
            float size=GetVisualNoteSize()*Mathf.Clamp(judgementBurstScale,.6f,1.2f);
            float direction=Mathf.Sign(currentScrollDirection);
            int arcCount = OptionalEffectsEnabled() && useDistinctJudgementEffects ? 2 : 1;
            for(int i=0;i<arcCount;i++)
                AddJudgementVfxPart(center,JudgementArcSprite(),WithAlpha(Color.Lerp(NoteColor(MouseModeNoteKind.Wheel),Color.white,.55f),i==0?.95f:.60f),
                    Vector2.one*size*.94f,Vector2.one*size*1.25f,Vector2.zero,Vector2.zero,
                    note.rollAngle+i*180f,.14f,i*.010f,direction*32f);
            visualOrderDirty=true;
        }

        private void CreateWheelTailRelease(ActiveNote note,Vector2 center,float size,Color ink,string result)
        {
            if(note.uiPath==null||note.uiPath.Count<2)return;
            Vector2 end=center;
            for(int i=note.uiPath.Count-2,count=0;i>=0&&count<3;i--)
            {
                Vector2 point=note.uiPath[i],delta=end-point;
                float length=delta.magnitude;
                if(length<.5f)continue;
                if(Vector2.Distance(center,end)>size*1.20f)break;
                float segment=Mathf.Min(length,size*.32f);
                Vector2 dir=delta/length,mid=end-dir*segment*.5f;
                float angle=Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg;
                AddJudgementVfxPart(mid,squareSprite,WithAlpha(ink,result=="MISS"?.36f:.56f),
                    new Vector2(segment,size*.045f),new Vector2(segment*.30f,size*.015f),
                    Vector2.zero,dir*size*.075f,angle,.09f,count*.018f);
                count++;end=point;
            }
        }

        private void PrewarmJudgementVfxPool()
        {
            if (judgementVfxLayer != null || noteLayer == null || ringSprite == null)
                return;

            GameObject rootObject = new GameObject(
                "JudgementFXLayer", typeof(RectTransform));
            judgementVfxLayer = rootObject.GetComponent<RectTransform>();
            judgementVfxLayer.SetParent(noteLayer, false);
            // Full-area container avoids zero-size UI clipping.
            judgementVfxLayer.anchorMin = Vector2.zero;
            judgementVfxLayer.anchorMax = Vector2.one;
            judgementVfxLayer.pivot = new Vector2(.5f,.5f);
            judgementVfxLayer.offsetMin = judgementVfxLayer.offsetMax = Vector2.zero;
            judgementVfxLayer.localScale = Vector3.one;

            // 첫 판정 순간의 GameObject 생성 스파이크 완화.
            for (int i = 0; i < MaxJudgementVfxParts; i++)
            {
                RectTransform rt = AddImage(judgementVfxLayer,
                    "JudgementFX", ringSprite, Color.clear, 1f);
                rt.gameObject.SetActive(false);
                judgementVfxPool.Push(rt);
            }
        }

        private void AddJudgementVfxPart(
            Vector2 center, Sprite sprite, Color color,
            Vector2 startSize, Vector2 endSize,
            Vector2 offset, Vector2 movement,
            float rotationDegrees, float duration, float delay = 0f, float spin = 0f)
        {
            // Bound decorative geometry during chords or high-density bursts.
            // Recycle the oldest visual part only; never drop a real judgement.
            if (judgementVfxs.Count >= MaxJudgementVfxParts)
            {
                ReturnJudgementVfxRect(judgementVfxs[0].rect);
                judgementVfxs.RemoveAt(0);
            }

            RectTransform rt;
            if (judgementVfxPool.Count > 0)
            {
                rt = judgementVfxPool.Pop();
                if (rt == null) return;
                rt.gameObject.SetActive(true);
            }
            else
            {
                rt = AddImage(judgementVfxLayer != null
                    ? judgementVfxLayer : noteLayer,
                    "JudgementFX", sprite, color, startSize.x);
            }

            rt.name = "JudgementFX";
            rt.anchorMin = rt.anchorMax = rt.pivot =
                new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = center + offset;
            rt.sizeDelta = startSize;
            rt.localRotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            rt.localScale = Vector3.one;
            rt.SetAsLastSibling();
            Image image = rt.GetComponent<Image>();
            image.sprite = sprite;
            image.color = delay > 0f ? WithAlpha(color, 0f) : color;
            image.raycastTarget = false;

            judgementVfxs.Add(new JudgementVfxPart
            {
                rect = rt,
                image = image,
                origin = center + offset,
                startSize = startSize,
                endSize = endSize,
                movement = movement,
                color = color,
                elapsed = 0f,
                duration = Mathf.Max(0.01f, duration),
                delay = Mathf.Max(0f, delay), rotation = rotationDegrees, spin = spin
            });
        }

        // Smooth endpoint derivatives: no abrupt cut and no prolonged
        // opaque ring. Delayed secondary parts also ease into visibility.
        public static float JudgementVfxFade(float progress)
        {
            float t=Mathf.Clamp01(progress);
            return 1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((t-.055f)/.945f));
        }

        // A strike should read at the first displayed frame even at 60 Hz.
        // Hold only the localized core for 20 ms, not the outer ring or trails.
        public static float StrikeCoreFade(float elapsed,float duration)
        {
            float hold=Mathf.Min(.020f,Mathf.Max(0f,duration)*.30f);
            float t=Mathf.Clamp01((elapsed-hold)/Mathf.Max(.001f,duration-hold));
            return 1f-Mathf.SmoothStep(0f,1f,t);
        }

        public static float JudgementImpactProgress(float progress)
        {
            float t=Mathf.Clamp01(progress);
            float rest=1f-t;
            return 1f-rest*rest*rest*rest*rest;
        }

        private void UpdateDistinctJudgementEffects(float dt)
        {
            dt = Mathf.Max(0f, dt);
            for (int i = judgementVfxs.Count - 1; i >= 0; i--)
            {
                JudgementVfxPart part = judgementVfxs[i];
                if (part.rect == null || part.image == null)
                {
                    judgementVfxs.RemoveAt(i);
                    continue;
                }

                part.elapsed += dt;
                if (part.elapsed < part.delay) continue;
                float t = Mathf.Clamp01((part.elapsed - part.delay) / part.duration);
                float eased = JudgementImpactProgress(t);
                part.rect.anchoredPosition = part.origin + part.movement * eased;
                part.rect.sizeDelta = Vector2.Lerp(part.startSize, part.endSize, eased);
                part.rect.localRotation = Quaternion.Euler(0f, 0f, part.rotation + part.spin * eased);
                Color c = part.color;
                // Brief ink-like impact dwell; never a long opaque trail.
                bool core=part.image.sprite==impactStarSprite &&
                    part.duration>=.100f && part.delay<=0f;
                c.a *= core?StrikeCoreFade(part.elapsed,part.duration):JudgementVfxFade(t);
                if(part.delay>0f)
                    c.a *= Mathf.SmoothStep(0f,1f,Mathf.Clamp01((part.elapsed-part.delay)/.018f));
                part.image.color = c;

                if (t >= 1f)
                {
                    ReturnJudgementVfxRect(part.rect);
                    judgementVfxs.RemoveAt(i);
                }
            }
        }

        private void ReturnJudgementVfxRect(RectTransform rt)
        {
            if (rt == null) return;
            rt.gameObject.SetActive(false);
            if (judgementVfxPool.Count < MaxJudgementVfxParts)
                judgementVfxPool.Push(rt);
            else
                Destroy(rt.gameObject);
        }

        private void CreateTapPulse(ActiveNote note, string result)
        {
            if (noteLayer == null || ringSprite == null) return;
            Vector2 center = note.root != null ? note.root.anchoredPosition : ToUI(note.data.position);
            float size = GetVisualNoteSize();
            Color color = NoteColor(note.data.kind);
            color.a = result == "PERFECT" ? 0.94f :
                result == "GREAT" ? 0.76f : 0.48f;
            RectTransform pulse = AddImage(noteLayer, "TapPulse", ringSprite, color, size * 1.08f);
            pulse.anchoredPosition = center;
            pulse.SetAsLastSibling();
            tapPulses.Add(new TapPulse
            {
                rect = pulse,
                image = pulse.GetComponent<Image>(),
                color = color,
                elapsed = 0f,
                initialSize = size
            });
        }

        private void UpdateTapPulses(float dt)
        {
            const float lifetime = 0.13f;
            for (int i = tapPulses.Count - 1; i >= 0; i--)
            {
                TapPulse pulse = tapPulses[i];
                pulse.elapsed += dt;
                float t = Mathf.Clamp01(pulse.elapsed / lifetime);
                if (pulse.rect != null)
                    pulse.rect.sizeDelta = Vector2.one * (pulse.initialSize * Mathf.Lerp(1.08f, 1.58f,
                        1f - (1f - t) * (1f - t)));
                if (pulse.image != null)
                {
                    Color c = pulse.color;
                    c.a *= (1f - t);
                    pulse.image.color = c;
                }
                if (t >= 1f)
                {
                    if (pulse.rect != null) Destroy(pulse.rect.gameObject);
                    tapPulses.RemoveAt(i);
                }
            }
        }

        public static float JudgementLabelImpact(string grade)
        {
            return grade=="PERFECT"?1.34f:grade=="GREAT"?1.25f:grade=="GOOD"?1.16f:1.10f;
        }

        public static float JudgementLabelScale(string grade,float progress)
        {
            float t=Mathf.Clamp01(progress);
            float peak=JudgementLabelImpact(grade);
            float initial=grade=="MISS"?.94f:1.02f;
            if(t<.14f)
            {
                float u=t/.14f;
                return Mathf.Lerp(initial,peak,1f-(1f-u)*(1f-u));
            }
            if(t<=.22f)return peak;
            // Brief recoil/settle before the existing rise and fade. No change
            // to the judgement instant or feedback lifetime.
            if(t<.48f)return Mathf.Lerp(peak,1.02f,Mathf.SmoothStep(0f,1f,(t-.22f)/.26f));
            return Mathf.Lerp(1.02f,.78f,Mathf.SmoothStep(0f,1f,(t-.48f)/.52f));
        }

        private void UpdateFeedbacks(
            float deltaTime
        )
        {
            for (int i = feedbacks.Count - 1;
                 i >= 0;
                 i--)
            {
                Feedback feedback =
                    feedbacks[i];

                feedback.elapsed += deltaTime;

                float lifetime = Mathf.Min(feedbackDuration, .32f);
                lifetime = Mathf.Max(0.05f, lifetime);
                float fraction = Mathf.Clamp01(feedback.elapsed / lifetime);
                float eased = 1f - (1f - fraction) * (1f - fraction);

                if (feedback.rect != null)
                {
                    // All labels rise; MISS is distinguished by the collapsing
                    // coral cross, smaller text and lack of a positive burst.
                    float rise = 24f;
                    feedback.rect.anchoredPosition =
                        feedback.startPosition + Vector2.up * rise * eased;
                    feedback.rect.localScale=Vector3.one*
                        (RuruMenuMotion.Effects?JudgementLabelScale(feedback.result,fraction):1f);
                }

                if (feedback.text != null)
                {
                    Color color =
                        feedback.baseColor;

                    color.a = 1f - Mathf.Clamp01(
                        (feedback.elapsed - Mathf.Max(0f, lifetime - .18f)) /
                        Mathf.Min(.18f, lifetime));

                    feedback.text.color = color;
                }
                if (feedback.timingText != null)
                {
                    Color timingColor = feedback.timingText.color;
                    timingColor.a = (1f - fraction) * .93f;
                    feedback.timingText.color = timingColor;
                }

                if (
                    feedback.elapsed >= lifetime
                )
                {
                    if (feedback.rect != null)
                    {
                        Destroy(
                            feedback.rect.gameObject
                        );
                    }

                    feedbacks.RemoveAt(i);
                }
            }
        }

        public static bool CanSpawnNoteAfterGo(
            double songSeconds, double noteHitTime, double approachSeconds)
        {
            return songSeconds >= -SongStartDelayAfterGo &&
                   songSeconds >= noteHitTime - approachSeconds;
        }

        private float EffectiveNoteLead(MouseModeChartData chart)
        {
            // 각 노트의 생성, 접근 원 축소, GO 리드인을 하나의 동일한 시간으로 계산.
            // 채보 JSON의 짧은 접근 시간이나 과거 Inspector 값으로 강제로 단축하지 않는다.
            // 실제 노트 판정 시각과 음악 동기화는 그대로 유지한다.
            SaveManager save = SaveManager.Instance;
            float speed = save != null && save.Data != null
                ? save.Data.noteSpeed : 5f;
            return ApproachTravelForSpeed(approachTravelSeconds, speed);
        }

        // Default 5 keeps the authored Inspector travel. Higher settings
        // accelerate the ring only, never change the musical hit timestamp.
        public static float ApproachTravelForSpeed(float authoredSeconds, float speed)
        {
            float baseline = Mathf.Clamp(authoredSeconds, .70f, 2.20f);
            float normalized = Mathf.Clamp(speed, 1f, 10f);
            return normalized <= 5f
                ? Mathf.Lerp(Mathf.Max(baseline, 2.80f), baseline, (normalized - 1f) / 4f)
                : Mathf.Lerp(baseline, .70f, (normalized - 5f) / 5f);
        }

        public static float NoteSizeFromInspector(float baseSize, float visualScale)
        {
            // The Inspector owns this scale; no 124px or stage-height cap.
            return Mathf.Max(1f, baseSize * visualScale);
        }

        private float GetVisualNoteSize()
        {
            return NoteSizeFromInspector(noteSize, noteVisualScale);
        }

        public static float SpatialNoteSize(float baseSize,float visualScale,float referenceScale)
        {
            return NoteSizeFromInspector(baseSize,referenceScale>0f?referenceScale:visualScale);
        }

        private float GetSpatialNoteSize()
        {
            return SpatialNoteSize(noteSize,noteVisualScale,noteSpatialReferenceScale);
        }

        private float GetReadableApproachScale()
        {
            // Never silently cap an Inspector ring scale to 2.2.
            // Only keep the minimum required for a ring shrinking to 1x.
            return Mathf.Max(1f, approachStartScale);
        }

        private Vector2 ToUI(
            Vector2 normalized
        )
        {
            if (noteLayer == null)
                return Vector2.zero;

            float width = noteLayer.rect.width;
            float height = noteLayer.rect.height;
            float padding = GetSpatialNoteSize() * 0.62f;
            float halfW = Mathf.Max(0f, width * 0.5f - padding);
            float halfH = Mathf.Max(0f, height * 0.5f - padding);

            return new Vector2(
                Mathf.Clamp((Mathf.Clamp01(normalized.x) - 0.5f) * width, -halfW, halfW),
                Mathf.Clamp((0.5f - Mathf.Clamp01(normalized.y)) * height, -halfH, halfH)
            );
        }

        public static Color ReadableNoteColor(MouseModeNoteKind kind)
        {
            if (kind == MouseModeNoteKind.Left) return new Color(.78f, .59f, .98f, 1f);
            if (kind == MouseModeNoteKind.Right) return new Color(.40f, .87f, .91f, 1f);
            return new Color(.99f, .79f, .38f, 1f);
        }

        private Color NoteColor(
            MouseModeNoteKind kind
        )
        {
            if (useDistinctNotePalette)
            {
                return ReadableNoteColor(kind);
            }
            if (kind == MouseModeNoteKind.Left) return leftColor;
            if (kind == MouseModeNoteKind.Right) return rightColor;
            return wheelColor;
        }

        private void DestroyVisual(
            ActiveNote note
        )
        {
            ClearChordLink(note);
            if (note.approach != null)
                Destroy(note.approach.gameObject);
            if (note.root != null)
                Destroy(note.root.gameObject);

            note.approach = null;
            note.approachImage = null;
            note.hitTarget = null;
            note.hitTargetImage = null;
            note.root = null;
            note.orderLabel = null;
            note.orderBadge = null;
            note.visualPriorityGroup = null;
            note.wheelPulseOutline = null;
            note.wheelPulseBody = null;
            note.wheelPulseInner = null;
            note.wheelBodyPulse = 0f;

            foreach (GameObject part in note.pathParts)
            {
                if (part != null)
                    Destroy(part);
            }

            note.pathParts.Clear();
            if (note.wheelGuideGroup != null) Destroy(note.wheelGuideGroup.gameObject);
            note.wheelGuideGroup = null;
            note.wheelEndTimingRing = null;
            note.wheelRibbon = null;
            note.wheelBeatMarks.Clear();
            note.uiPath = null;
        }

        private void MakeSprites()
        {
            circleTexture =
                MakeTexture(false, false);

            ringTexture =
                MakeTexture(true, false);

            squareTexture =
                MakeTexture(false, true);
            approachTexture=MakeApproachTexture();
            approachSprite=Sprite.Create(approachTexture,
                new Rect(0f,0f,approachTexture.width,approachTexture.height),
                new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            impactRimSprite=MakeImpactShape(false,out impactRimTexture);
            impactShardSprite=MakeImpactShape(true,out impactShardTexture);
            impactStarSprite=MakeImpactMark(false,out impactStarTexture);
            impactBladeSprite=MakeImpactMark(true,out impactBladeTexture);
            JudgementArcSprite(); // prewarm before the first judgement

             Vector2 spritePivot =
                new Vector2(0.5f, 0.5f);

            circleSprite = Sprite.Create(
                circleTexture,
                new Rect(0f,0f,circleTexture.width,circleTexture.height),
                spritePivot,
                100f
            );

            ringSprite = Sprite.Create(
                ringTexture,
                new Rect(0f,0f,ringTexture.width,ringTexture.height),
                spritePivot,
                100f
            );

            squareSprite = Sprite.Create(
                squareTexture,
                new Rect(0f,0f,squareTexture.width,squareTexture.height),
                spritePivot,
                100f
            );
        }

        // One timing ring: main rim is uninterrupted and its original
        // outer radius is unchanged. Four inset curved accents are part
        // of the same texture, never independent timing indicators.
        public static Texture2D MakeApproachTexture()
        {
            const int size=1024;
            const float texel=64f/size;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.name="RuruTimingBandAA";
            texture.filterMode=FilterMode.Trilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float dx=(x+.5f-size*.5f)*texel;
                    float dy=(y+.5f-size*.5f)*texel;
                    float r=Mathf.Sqrt(dx*dx+dy*dy);
                    float outer=Mathf.Clamp01((30.5f-r)/texel+.5f);
                    float main=outer*Mathf.Clamp01((r-28.85f)/texel+.5f);
                    float ink=outer*Mathf.Clamp01((r-28.2f)/texel+.5f);
                    float accent=0f;
                    if(r>=27.2f&&r<=29.25f)
                    {
                        float angle=Mathf.Atan2(dy,dx)*Mathf.Rad2Deg;
                        float fromAxis=Mathf.Abs(Mathf.Repeat(angle+45f,90f)-45f);
                        float sector=1f-Mathf.SmoothStep(0f,1f,
                            Mathf.Clamp01((fromAxis-13f)/8f));
                        accent=sector*Mathf.Clamp01((r-27.55f)/texel+.5f)*
                            Mathf.Clamp01((29.2f-r)/texel+.5f);
                    }
                    float alpha=Mathf.Max(ink*.92f,Mathf.Max(main,accent*.90f));
                    float highlight=Mathf.Max(main,accent*.88f);
                    byte shade=(byte)Mathf.RoundToInt(Mathf.Lerp(66f,255f,highlight));
                    pixels[y*size+x]=new Color32(shade,shade,shade,(byte)Mathf.RoundToInt(alpha*255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        public static Texture2D MakeTexture(
            bool ring,
            bool square
        )
        {
            int size = square ? 64 : ring ? 1024 : 512;
            Texture2D texture = new Texture2D(size,size,TextureFormat.RGBA32,!square);
            texture.name = square ? "RuruSolid" : ring ? "RuruTimingRingAA" : "RuruNoteDiscAA";
            texture.filterMode = square ? FilterMode.Bilinear : FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size*size];
            float scale = 64f / size;
            // Exact normalized radius from the original 64px artwork.
            // AA is evaluated at the actual texel scale, then mipfiltered.
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float dx=(x+.5f-size*.5f)*scale;
                    float dy=(y+.5f-size*.5f)*scale;
                    float radius=Mathf.Sqrt(dx*dx+dy*dy);
                    float alpha=square?1f:Mathf.Clamp01((30.5f-radius)/scale+.5f);
                    if(ring)alpha*=Mathf.Clamp01((radius-28f)/scale+.5f);
                    pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(!square,true);
            return texture;
        }

        private void OnDestroy()
        {
            if (circleSprite != null)
                Destroy(circleSprite);

            if (ringSprite != null)
                Destroy(ringSprite);
            if (approachSprite != null) Destroy(approachSprite);
            if (approachTexture != null) Destroy(approachTexture);

            if (squareSprite != null)
                Destroy(squareSprite);

            if (circleTexture != null)
                Destroy(circleTexture);

            if (ringTexture != null)
                Destroy(ringTexture);

            if (squareTexture != null)
                Destroy(squareTexture);
            if (judgementArcSprite != null) Destroy(judgementArcSprite);
            if (judgementArcTexture != null) Destroy(judgementArcTexture);
            if (impactRimSprite != null) Destroy(impactRimSprite);
            if (impactShardSprite != null) Destroy(impactShardSprite);
            if (impactRimTexture != null) Destroy(impactRimTexture);
            if (impactShardTexture != null) Destroy(impactShardTexture);
            if (impactStarSprite != null) Destroy(impactStarSprite);
            if (impactBladeSprite != null) Destroy(impactBladeSprite);
            if (impactStarTexture != null) Destroy(impactStarTexture);
            if (impactBladeTexture != null) Destroy(impactBladeTexture);
            ClearJudgedEchoes();
        }
    }
}
