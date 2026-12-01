using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Animate the artwork mesh, not the Button's RectTransform or text.
// The scene owns all layout and existing image references.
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

    [Header("Selection feedback")]
    [SerializeField, Min(0.01f)] private float burstDuration = 0.22f;
    [SerializeField, Min(0f)] private float selectionSlide = 14f;
    [SerializeField, Min(0.01f)] private float selectionDuration = 0.16f;
    [SerializeField, Min(0.01f)] private float pressDuration = 0.065f;
    [SerializeField, Min(0.01f)] private float releaseDuration = 0.16f;

    private Button button;
    private CanvasGroup visibilityGroup;
    private bool selected;
    private bool introSelection;
    private bool pressed;
    private float selectionMotion;
    private float pressMotion;
    private float releaseElapsed;
    private float submitRemaining;
    private float burstElapsed;
    private Vector3 burstBaseScale = Vector3.one;
    private Vector2 burstBasePosition;

    private void Awake()
    {
        button = GetComponent<Button>();
        visibilityGroup = GetComponent<CanvasGroup>();
        if (face == null) face = GetComponent<Image>();
        if (normalSprite == null) normalSprite = face.sprite;
        if (selectedSprite == null) selectedSprite = normalSprite;
        button.transition = Selectable.Transition.None;
        if (selectionBurst != null)
        {
            selectionBurst.raycastTarget = false;
            burstBaseScale = selectionBurst.rectTransform.localScale;
            burstBasePosition = selectionBurst.rectTransform.anchoredPosition;
        }
        releaseElapsed = releaseDuration;
        ApplyFace();
        HideBurst();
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
        }
    }

    private void OnEnable()
    {
        if (button == null) return;
        RefreshSelection();
    }

    private void OnDisable()
    {
        introSelection = false;
        selected = false;
        pressed = false;
        selectionMotion = pressMotion = submitRemaining = 0f;
        releaseElapsed = releaseDuration;
        ApplyFace();
        if (face != null) face.SetVerticesDirty();
        HideBurst();
    }

    private void RefreshSelection()
    {
        if (button == null) return;
        bool focused = button.IsInteractable() && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == gameObject;
        SetSelected(introSelection || focused);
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
            dt / Mathf.Max(0.01f, selectionDuration));
        pressMotion = Mathf.MoveTowards(pressMotion, pressed ? 1f : 0f,
            dt / Mathf.Max(0.01f, pressed ? pressDuration : releaseDuration * 0.55f));
        if (!pressed) releaseElapsed = Mathf.Min(releaseDuration, releaseElapsed + dt);

        if (face != null && (oldSelection != selectionMotion ||
            oldPress != pressMotion || oldRelease != releaseElapsed))
            face.SetVerticesDirty();

        if (!selected || selectionBurst == null || !visible) return;
        burstElapsed = Mathf.Min(burstElapsed + dt, burstDuration);
        float t = Mathf.Clamp01(burstElapsed / Mathf.Max(0.01f, burstDuration));
        float pop = t < 0.45f
            ? Mathf.Lerp(0.72f, 1.10f, 1f - Mathf.Pow(1f - t / 0.45f, 3f))
            : Mathf.Lerp(1.10f, 1f, (t - 0.45f) / 0.55f);
        // A directional flick outward, followed by a settle outside the button.
        float flick = Mathf.Sin(Mathf.PI * t) * 7f;
        float pressKick = 0.10f * pressMotion;
        selectionBurst.rectTransform.localScale = burstBaseScale * (pop + pressKick);
        selectionBurst.rectTransform.anchoredPosition = burstBasePosition +
            new Vector2(flick + 3f * pressMotion, flick * 0.45f);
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
            selectionBurst.rectTransform.localScale = burstBaseScale * 0.72f;
            selectionBurst.rectTransform.anchoredPosition = burstBasePosition;
            selectionBurst.gameObject.SetActive(true);
        }
        else HideBurst();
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
        // Preserve the authored Image color; feedback comes from movement.
    }

    // The selected sprite is taller than the normal sprite. Match its displayed
    // width and preserve the original ratio; no SetNativeSize or layout edits.
    public void ModifyMesh(VertexHelper vertices)
    {
        if (!isActiveAndEnabled || face == null || face.gameObject != gameObject ||
            !face.preserveAspect || normalSprite == null || face.sprite == null ||
            vertices.currentVertCount == 0)
            return;

        Rect bounds = face.GetPixelAdjustedRect();
        if (bounds.width <= 0f || bounds.height <= 0f ||
            normalSprite.rect.width <= 0f || normalSprite.rect.height <= 0f ||
            face.sprite.rect.width <= 0f || face.sprite.rect.height <= 0f)
            return;

        Vector2 pivot = face.rectTransform.pivot;
        Rect normal = FitSprite(bounds, normalSprite.rect.size, pivot);
        Rect active = FitSprite(bounds, face.sprite.rect.size, pivot);
        if (active.width <= 0f) return;
        float fit = normal.width / active.width;

        // Ease out with a small positional kick, not a generic scale-up.
        float s = 1f - Mathf.Pow(1f - selectionMotion, 3f);
        float kick = selected ? Mathf.Sin(Mathf.PI * selectionMotion) * 5f : 0f;
        float slide = -selectionSlide * s - kick;
        float releaseT = Mathf.Clamp01(releaseElapsed / Mathf.Max(0.01f, releaseDuration));
        float rebound = Mathf.Sin(Mathf.PI * releaseT) * (1f - releaseT);
        float scaleX = 1f - 0.025f * pressMotion + 0.025f * rebound;
        float scaleY = 1f - 0.085f * pressMotion + 0.07f * rebound;
        float shiftX = slide + 9f * pressMotion - 4f * rebound;
        float shiftY = -5f * pressMotion + 3f * rebound;

        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector3 p = vertex.position;
            float x = normal.xMax + (p.x - active.xMax) * fit;
            float y = normal.center.y + (p.y - active.center.y) * fit;
            p.x = normal.center.x + (x - normal.center.x) * scaleX + shiftX;
            p.y = normal.center.y + (y - normal.center.y) * scaleY + shiftY;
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
        if (button != null && button.IsInteractable()) SetSelected(true);
    }

    public void OnDeselect(BaseEventData eventData)
    {
        SetSelected(introSelection);
    }

    public void PlaySubmitFeedback()
    {
        if (button == null || !button.IsInteractable()) return;
        submitRemaining = 0.09f;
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
