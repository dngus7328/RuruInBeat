using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// Animate only the existing title artwork, label and selection burst.
// The scene owns button positions, hitboxes, hierarchy and sprite references.
[RequireComponent(typeof(Button), typeof(Image))]
public class TitleButtonAnimation : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler, IMeshModifier
{
    [Header("Button artwork")]
    [SerializeField] private Image face;
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite selectedSprite;
    [SerializeField] private Image selectionBurst;

    [Header("Menu presentation (reference canvas pixels)")]
    [Tooltip("Normal button width. Independent of height.")]
    [SerializeField, Min(1f)] private float artworkWidth = 420f;
    [Tooltip("Normal button height. Changing width does not change this value.")]
    [SerializeField, Min(1f)] private float artworkHeight = 90.34667f;
    [Tooltip("Selected button width. Independent of height.")]
    [SerializeField, Min(1f)] private float selectedArtworkWidth = 450f;
    [Tooltip("Selected button height. Changing width does not change this value.")]
    [SerializeField, Min(1f)] private float selectedArtworkHeight = 122.71331f;
    [SerializeField, Min(1f)] private float labelFontSize = 44f;
    [SerializeField] private Color labelInk = new Color32(36, 29, 52, 255);
    [SerializeField] private Color selectedLabelInk = new Color32(48, 26, 70, 255);
    [SerializeField, Min(1f)] private float burstWidth = 60f;
    [SerializeField] private float selectedDrop = 0f;

    [Header("Selection feedback")]
    [SerializeField, Min(0.01f)] private float burstDuration = 0.22f;
    [SerializeField, Min(0f)] private float selectionSlide = 9f;
    [SerializeField, Min(0.01f)] private float selectionDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float pressDuration = 0.065f;
    [SerializeField, Min(0.01f)] private float releaseDuration = 0.16f;

    private Button button;
    private CanvasGroup visibilityGroup;
    private bool selected;
    private bool introSelection;
    private bool actionSelection;
    private bool menuOwnsSelection;
    private bool menuSelected;
    private bool pressed;
    private float selectionMotion;
    private float pressMotion;
    private float releaseElapsed;
    private float submitRemaining;
    private float burstElapsed;
    private Vector3 burstBaseScale = Vector3.one;
    private Vector2 burstBasePosition;
    private TMP_Text label;
    private Vector3 labelBaseScale = Vector3.one;
    private bool canPlaceBurst;
    private bool hasPreviousGeometry;
    private Rect previousPlate;
    private Rect previousFit;

    private void Awake()
    {
        button = GetComponent<Button>();
        visibilityGroup = GetComponent<CanvasGroup>();
        if (face == null) face = GetComponent<Image>();
        if (normalSprite == null) normalSprite = face.sprite;
        if (selectedSprite == null) selectedSprite = normalSprite;
        button.transition = Selectable.Transition.None;
        // The mesh fits independent width and height; keep the Image setting as authored.

        // Reuse only the existing menu caption. Do not touch fonts or wording.
        label = GetComponentInChildren<TMP_Text>(true);
        if (label != null && label.rectTransform.parent == face.rectTransform)
        {
            labelBaseScale = label.rectTransform.localScale;
            label.color = labelInk;
            label.fontStyle = FontStyles.Bold | FontStyles.Italic;
            label.fontSize = labelFontSize;
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }
        else label = null;

        if (selectionBurst != null)
        {
            selectionBurst.raycastTarget = false;
            RectTransform burstRect = selectionBurst.rectTransform;
            burstBaseScale = burstRect.localScale;
            burstBasePosition = burstRect.anchoredPosition;
            canPlaceBurst = burstRect.parent == face.rectTransform;
            if (canPlaceBurst)
            {
                burstRect.anchorMin = burstRect.anchorMax = new Vector2(0.5f, 0.5f);
                burstRect.pivot = new Vector2(0.5f, 0.5f);
                selectionBurst.preserveAspect = true;
            }
        }
        releaseElapsed = releaseDuration;
        RefreshSelection();
        ApplyFace();
        if(!selected)HideBurst();
        UpdateDecorations(false);
    }

    // Preview is visual only: it never enables the button or changes EventSystem.
    public void SetIntroSelection(bool value)
    {
        introSelection = value;
        RefreshSelection();
        if (value)
        {
            // Already selected on the first visible frame of the intro.
            selectionMotion = 1f;
            if (face != null) face.SetVerticesDirty();
            UpdateDecorations(false);
        }
    }

    // An accepted menu action retains its visual highlight while input is
    // locked or EventSystem focus moves to a modal. No input is enabled here.
    public void SetActionSelection(bool value)
    {
        if (actionSelection == value) return;
        actionSelection = value;
        RefreshSelection();
    }

    public void SetMenuSelection(bool value)
    {
        if(menuOwnsSelection&&menuSelected==value)return;
        menuOwnsSelection=true;
        menuSelected=value;
        RefreshSelection();
    }

    private void OnEnable()
    {
        if (button == null) return;
        RefreshSelection();
    }

    private void OnDisable()
    {
        hasPreviousGeometry = false;
        introSelection = false;
        actionSelection = false;
        selected = false;
        pressed = false;
        selectionMotion = pressMotion = submitRemaining = 0f;
        releaseElapsed = releaseDuration;
        ApplyFace();
        if (face != null) face.SetVerticesDirty();
        HideBurst();
        UpdateDecorations(false);
    }

    private void RefreshSelection()
    {
        if (button == null) return;
        bool focused = button.IsInteractable() && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == gameObject;
        SetSelected(menuOwnsSelection ? menuSelected : introSelection || actionSelection || focused);
    }

    private void Update()
    {
        if (button == null) return;
        RefreshSelection();
        if (!button.IsInteractable())
        {
            SetPressed(false);
            submitRemaining = 0f;
        }

        float dt = Time.unscaledDeltaTime;
        bool visible = visibilityGroup == null || visibilityGroup.alpha > 0.01f;
        float oldSelection = selectionMotion;
        float oldPress = pressMotion;
        float oldRelease = releaseElapsed;
        if (submitRemaining > 0f)
        {
            submitRemaining = Mathf.Max(0f, submitRemaining - dt);
            if (submitRemaining <= 0f) SetPressed(false);
        }
        selectionMotion = Mathf.MoveTowards(selectionMotion, selected ? 1f : 0f,
            dt / Mathf.Max(0.01f, selectionDuration * 1.65f * 1.30f));
        pressMotion = Mathf.MoveTowards(pressMotion, pressed ? 1f : 0f,
            dt / Mathf.Max(0.01f, pressed ? pressDuration * 1.2f : releaseDuration * 1.1f * 1.30f));
        if (!pressed) releaseElapsed = Mathf.Min(releaseDuration, releaseElapsed + dt / (1.65f * 1.30f));

        if (face != null && (oldSelection != selectionMotion ||
            oldPress != pressMotion || oldRelease != releaseElapsed))
            face.SetVerticesDirty();

        // Inspector edits during Play Mode must refresh a resting button too.
        if (TryGetPlate(out Rect currentPlate, out Rect currentFit))
        {
            if (!hasPreviousGeometry || currentPlate != previousPlate || currentFit != previousFit)
            {
                previousPlate = currentPlate;
                previousFit = currentFit;
                hasPreviousGeometry = true;
                face.SetVerticesDirty();
            }
        }
        else hasPreviousGeometry = false;

        if (selected && selectionBurst != null && visible)
            burstElapsed = Mathf.Min(burstElapsed + dt / (1.4f * 1.30f), burstDuration);

        UpdateDecorations(visible);
    }

    private void SetSelected(bool value)
    {
        if (selected == value) return;
        selected = value;
        SetPressed(false);
        ApplyFace();
        if (face != null) face.SetVerticesDirty();
        if (selected && selectionBurst != null)
        {
            burstElapsed = 0f;
            selectionBurst.gameObject.SetActive(true);
        }
        else HideBurst();
        UpdateDecorations(false);
    }

    private void SetPressed(bool value)
    {
        if (pressed == value) return;
        pressed = value;
        releaseElapsed = value ? releaseDuration : 0f;
        if (value && selected) burstElapsed = 0f;
        if (face != null) face.SetVerticesDirty();
    }

    private void ApplyFace()
    {
        if (face == null) return;
        Sprite desired = selected ? selectedSprite : normalSprite;
        if (desired != null && face.sprite != desired) face.sprite = desired;
        if (label != null) label.color = selected ? selectedLabelInk : labelInk;
        // Preserve the authored Image color; feedback comes from movement.
    }

    // Width and height are independent inspector values. The root rect remains
    // the fixed hit area; only the corresponding axis bounds each visual size.
    private bool TryGetPlate(out Rect plate, out Rect fittedSprite)
    {
        plate = fittedSprite = new Rect();
        if (face == null || normalSprite == null || face.sprite == null ||
            face.gameObject != gameObject)
            return false;

        Rect bounds = face.GetPixelAdjustedRect();
        if (bounds.width <= 0f || bounds.height <= 0f ||
            normalSprite.rect.width <= 0f || normalSprite.rect.height <= 0f ||
            face.sprite.rect.width <= 0f || face.sprite.rect.height <= 0f)
            return false;

        Vector2 pivot = face.rectTransform.pivot;
        fittedSprite = face.preserveAspect
            ? FitSprite(bounds, face.sprite.rect.size, pivot)
            : bounds;
        Vector2 size = ResolveArtworkSize(bounds.size, selected,
            artworkWidth, artworkHeight, selectedArtworkWidth, selectedArtworkHeight);
        if (fittedSprite.width <= 0f || fittedSprite.height <= 0f) return false;

        plate = new Rect(bounds.center - size * 0.5f, size);
        return true;
    }

    private static Vector2 ResolveArtworkSize(Vector2 bounds, bool active,
        float normalWidth, float normalHeight, float activeWidth, float activeHeight)
    {
        return new Vector2(
            Mathf.Min(bounds.x, Mathf.Max(1f, active ? activeWidth : normalWidth)),
            Mathf.Min(bounds.y, Mathf.Max(1f, active ? activeHeight : normalHeight)));
    }

    private void GetMotion(out Vector2 shift, out Vector2 scale)
    {
        float s = 1f - Mathf.Pow(1f - selectionMotion, 3f);
        float kick = selected ? Mathf.Sin(Mathf.PI * selectionMotion) * 4f : 0f;
        float releaseT = Mathf.Clamp01(releaseElapsed / Mathf.Max(0.01f, releaseDuration));
        float rebound = Mathf.Sin(Mathf.PI * releaseT) * (1f - releaseT);

        // Keep motion crisp and compact: do not make the chosen button jump
        // vertically into the logo or separate its label from the plate.
        scale = new Vector2(1f - 0.015f * pressMotion + 0.012f * rebound,
            1f - 0.045f * pressMotion + 0.035f * rebound);
        shift = new Vector2(-selectionSlide * s - kick + 7f * pressMotion - 3f * rebound,
            -selectedDrop * s - 4f * pressMotion + 2f * rebound);
    }

    private void UpdateDecorations(bool visible)
    {
        if (!TryGetPlate(out Rect plate, out Rect ignored)) return;
        GetMotion(out Vector2 shift, out Vector2 scale);
        Vector2 rootCenter = face.rectTransform.rect.center;

        // The light area of both sprites is centered near 61% of the width.
        // Move with the same animation as the plate, not independently.
        if (label != null)
        {
            RectTransform rt = label.rectTransform;
            float width = plate.width * 0.55f;
            rt.sizeDelta = new Vector2(width, 64f);
            rt.anchoredPosition = plate.center - rootCenter + shift +
                new Vector2(plate.width * (selected ? 0.09f : 0.105f) * scale.x, 0f);
            rt.localScale = labelBaseScale * (1f - 0.015f * pressMotion);
        }

        if (!selected || selectionBurst == null || !canPlaceBurst) return;
        RectTransform burstRect = selectionBurst.rectTransform;
        float widthBurst = Mathf.Max(1f, burstWidth);
        Sprite sprite = selectionBurst.sprite;
        float heightBurst = sprite != null && sprite.rect.width > 0f
            ? widthBurst * sprite.rect.height / sprite.rect.width
            : widthBurst * 0.82f;
        burstRect.sizeDelta = new Vector2(widthBurst, heightBurst);

        float t = Mathf.Clamp01(burstElapsed / Mathf.Max(0.01f, burstDuration));
        float pop = t < 0.45f
            ? Mathf.Lerp(0.82f, 1.08f, 1f - Mathf.Pow(1f - t / 0.45f, 3f))
            : Mathf.Lerp(1.08f, 1f, (t - 0.45f) / 0.55f);
        float flick = Mathf.Sin(Mathf.PI * t) * 5f;
        if (!visible && burstElapsed <= 0f) flick = 0f;
        burstRect.localScale = burstBaseScale * pop;

        // Anchor to the rendered sprite, not the oversized button hitbox.
        // Tuck the marker into the upper-right diagonal corner rather than
        // leaving it floating above the bounding rectangle.
        burstRect.anchoredPosition = plate.center - rootCenter + shift +
            new Vector2(plate.width * 0.43f * scale.x + 5f + flick,
                plate.height * 0.5f * scale.y + heightBurst * 0.25f + flick * 0.3f);
    }

    public void ModifyMesh(VertexHelper vertices)
    {
        if (!Application.isPlaying || !isActiveAndEnabled ||
            button == null || vertices.currentVertCount == 0 ||
            !TryGetPlate(out Rect plate, out Rect fittedSprite))
            return;

        GetMotion(out Vector2 shift, out Vector2 scale);
        float fitX = plate.width / fittedSprite.width;
        float fitY = plate.height / fittedSprite.height;
        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector3 p = vertex.position;
            p.x = plate.center.x + (p.x - fittedSprite.center.x) * fitX * scale.x + shift.x;
            p.y = plate.center.y + (p.y - fittedSprite.center.y) * fitY * scale.y + shift.y;
            vertex.position = p;
            vertices.SetUIVertex(vertex, i);
        }
    }

    private static Rect FitSprite(Rect bounds, Vector2 spriteSize, Vector2 pivot)
    {
        float ratio = spriteSize.x / spriteSize.y;
        if (ratio > bounds.width / bounds.height)
        {
            float height = bounds.width / ratio;
            bounds.y += (bounds.height - height) * pivot.y;
            bounds.height = height;
        }
        else
        {
            float width = bounds.height * ratio;
            bounds.x += (bounds.width - width) * pivot.x;
            bounds.width = width;
        }
        return bounds;
    }

    public void ModifyMesh(Mesh mesh)
    {
        if (mesh == null) return;
        using (var vertices = new VertexHelper(mesh))
        {
            ModifyMesh(vertices);
            vertices.FillMesh(mesh);
        }
    }

    private void HideBurst()
    {
        if (selectionBurst == null) return;
        selectionBurst.gameObject.SetActive(false);
        selectionBurst.rectTransform.localScale = burstBaseScale;
        selectionBurst.rectTransform.anchoredPosition = burstBasePosition;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!menuOwnsSelection && button != null && button.IsInteractable()) SetSelected(true);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        SetSelected(menuOwnsSelection ? menuSelected : introSelection || actionSelection);
    }

    public void PlaySubmitFeedback()
    {
        if (button == null || !button.IsInteractable()) return;
        submitRemaining = 0.13f;
        SetPressed(true);
        // A keyboard submit can invoke the existing click action immediately.
        // Give it the same instant physical feedback as a pointer press.
        pressMotion = Mathf.Max(pressMotion, 0.55f);
        if (face != null) face.SetVerticesDirty();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left ||
            button == null || !button.IsInteractable()) return;
        submitRemaining = 0f;
        SetPressed(true);
        pressMotion = Mathf.Max(pressMotion, 0.55f);
        if (face != null) face.SetVerticesDirty();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) SetPressed(false);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetPressed(false);
    }
}
