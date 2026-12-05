using System.Reflection;
using LuluInBeat.MouseMode.ChartSystem;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attach this component to GameplayCanvas/PlayArea/Background.
/// It displays the Sprite stored in the chart asset currently selected by
/// MouseModeChartPlayer. The background Image's size and placement are not changed.
/// It does not alter the chart player, music timing, note logic, or bullets.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class MouseModeSongBackgroundUI : MonoBehaviour
{
    [Header("Song Source (auto-find if empty)")]
    [SerializeField] private MouseModeChartPlayer chartPlayer;

    [Header("PlayArea/Background Image (auto-find if empty)")]
    [SerializeField] private Image backgroundImage;

    private static readonly FieldInfo ChartAssetField =
        typeof(MouseModeChartPlayer).GetField("chartAsset",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    public const float ReadabilitySaturation = .45f;
    public const float ReadabilityDetail = .65f;
    public const float ReadabilityFloor = .018f;
    private Material readabilityMaterial;
    private Material originalMaterial;
    private Color originalTint;
    private bool readabilityApplied;

    private Sprite originalBackground;
    private MouseModeChartAsset lastSong;
    private Sprite lastSelectedSprite;
    private bool hasApplied;
    private double impactStart=double.NegativeInfinity;
    private bool bombImpact;
    private Vector2 appliedOffset;
    private Vector3 appliedScaleFactor=Vector3.one;

    private void Awake()
    {
        if (backgroundImage == null)
            backgroundImage = GetComponent<Image>();

        if (backgroundImage != null)
            originalBackground = backgroundImage.sprite;

        FindChartPlayerIfNeeded();
        RefreshBackground();
    }

    private void OnEnable()
    {
        ApplyReadability();
        RefreshBackground();
    }

    private void ApplyReadability()
    {
        if (backgroundImage == null || readabilityApplied) return;
        originalMaterial = backgroundImage.material;
        originalTint = backgroundImage.color;
        readabilityApplied = true;
        Shader shader = Resources.Load<Shader>("RuruPlayfieldReadability");
        if (shader == null || !shader.isSupported)
        {
            Color fallback = originalTint;
            fallback.r *= .75f; fallback.g *= .75f; fallback.b *= .75f;
            backgroundImage.color = fallback;
            Debug.LogWarning("Playfield readability shader unavailable; using dimmed background.", this);
            return;
        }
        readabilityMaterial = new Material(shader) { name = "Ruru Playfield Readability (Runtime)" };
        readabilityMaterial.SetFloat("_Saturation", ReadabilitySaturation);
        readabilityMaterial.SetFloat("_Detail", ReadabilityDetail);
        readabilityMaterial.SetFloat("_Floor", ReadabilityFloor);
        backgroundImage.material = readabilityMaterial;
    }

    private void RestoreReadability()
    {
        if (!readabilityApplied) return;
        if (backgroundImage != null)
        {
            if (readabilityMaterial != null && backgroundImage.material == readabilityMaterial)
                backgroundImage.material = originalMaterial;
            if (readabilityMaterial == null) backgroundImage.color = originalTint;
        }
        if (readabilityMaterial != null)
        {
            if (Application.isPlaying) Destroy(readabilityMaterial);
            else DestroyImmediate(readabilityMaterial);
        }
        readabilityMaterial = null;
        originalMaterial = null;
        readabilityApplied = false;
    }

    private void Update()
    {
        // The editor may switch the player's chart asset at runtime.
        // Only the Image.sprite is updated when the selected asset changes.
        RefreshBackground();
    }

    // Only the leaf background Image moves. No parent transform, camera,
    // cursor, note, HUD or collision geometry is modified.
    public static float AttackImpactDuration(bool bomb)=>bomb?.18f:.14f;
    public static Vector2 AttackImpactOffset(float elapsed,bool bomb)
    {
        float duration=AttackImpactDuration(bomb);
        if(elapsed<0f||elapsed>=duration)return Vector2.zero;
        float t=elapsed/duration;
        float envelope=(1f-t)*(1f-t);
        float phase=t*Mathf.PI*(bomb?4f:3f);
        float magnitude=bomb?4f:3.2f;
        return new Vector2(Mathf.Cos(phase)*.8f,Mathf.Sin(phase)*.6f)*magnitude*envelope;
    }

    public void PlayAttackImpact(bool bomb,double fireStart,double now)
    {
        if(backgroundImage==null||backgroundImage.rectTransform.childCount!=0)return;
        if(now<fireStart||now-fireStart>.09d)return;
        // Simultaneous events select the stronger remaining impulse,
        // rather than summing offsets or restarting on every pellet.
        if(AttackImpactOffset((float)(now-impactStart),bombImpact).magnitude>
            AttackImpactOffset((float)(now-fireStart),bomb).magnitude)return;
        impactStart=fireStart;bombImpact=bomb;
    }

    private void LateUpdate()
    {
        var save=SaveManager.Instance;
        if(backgroundImage==null||chartPlayer==null||!chartPlayer.IsChartPlaying||
            chartPlayer.IsChartPaused||!Application.isFocused||Time.timeScale<=0f||AudioListener.pause||
            (save!=null&&save.Data!=null&&!save.Data.effectDisplay))
        {ClearAttackImpact();return;}
        double elapsed=chartPlayer.ChartClockSeconds-impactStart;
        if(elapsed<0d||elapsed>=AttackImpactDuration(bombImpact))
        {ClearAttackImpact();return;}
        var rect=backgroundImage.rectTransform;
        if(rect.childCount!=0){ClearAttackImpact();return;}
        Vector2 next=AttackImpactOffset((float)elapsed,bombImpact);
        // Minimal overscan covers the shifted edge. The original anchor,
        // scale and placement are exactly restored, including on disable.
        Vector3 factor=new Vector3(1f+2f*Mathf.Abs(next.x)/Mathf.Max(1f,rect.rect.width),
            1f+2f*Mathf.Abs(next.y)/Mathf.Max(1f,rect.rect.height),1f);
        rect.anchoredPosition+=next-appliedOffset;
        Vector3 original=new Vector3(rect.localScale.x/appliedScaleFactor.x,
            rect.localScale.y/appliedScaleFactor.y,rect.localScale.z);
        rect.localScale=Vector3.Scale(original,factor);
        appliedOffset=next;appliedScaleFactor=factor;
    }

    public void ClearAttackImpact()
    {
        if(backgroundImage!=null)
        {
            var rect=backgroundImage.rectTransform;
            if(appliedOffset!=Vector2.zero)rect.anchoredPosition-=appliedOffset;
            if(appliedScaleFactor!=Vector3.one)rect.localScale=new Vector3(
                rect.localScale.x/appliedScaleFactor.x,rect.localScale.y/appliedScaleFactor.y,rect.localScale.z);
        }
        appliedOffset=Vector2.zero;appliedScaleFactor=Vector3.one;
        impactStart=double.NegativeInfinity;
    }

    private void OnDisable(){ClearAttackImpact();RestoreReadability();}

    public void RefreshBackground()
    {
        if (backgroundImage == null || ChartAssetField == null)
            return;

        FindChartPlayerIfNeeded();
        if (chartPlayer == null)
            return;

        MouseModeChartAsset selectedSong =
            ChartAssetField.GetValue(chartPlayer) as MouseModeChartAsset;

        // Do not erase the existing background while a chart is not selected.
        if (selectedSong == null)
            return;

        Sprite selectedSprite = selectedSong.backgroundImage;
        if (hasApplied && selectedSong == lastSong &&
            selectedSprite == lastSelectedSprite)
            return;

        // Songs without an assigned background use the scene's original image.
        backgroundImage.sprite = selectedSprite != null
            ? selectedSprite
            : originalBackground;

        lastSong = selectedSong;
        lastSelectedSprite = selectedSprite;
        hasApplied = true;
    }

    private void FindChartPlayerIfNeeded()
    {
        if (chartPlayer != null)
            return;

        MouseModeChartPlayer[] players =
            FindObjectsOfType<MouseModeChartPlayer>(true);

        foreach (MouseModeChartPlayer candidate in players)
        {
            if (candidate != null && candidate.gameObject.scene == gameObject.scene)
            {
                chartPlayer = candidate;
                return;
            }
        }
    }
}
