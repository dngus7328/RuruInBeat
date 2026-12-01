using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The existing Button owns input and layout. Only its face and the separate
// decorative burst change, so the intro animation never competes for position.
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

    private Button button;
    private bool selected;
    private bool pressed;
    private float burstElapsed;

    private void Awake()
    {
        button = GetComponent<Button>();
        if (face == null) face = GetComponent<Image>();
        if (normalSprite == null) normalSprite = face.sprite;
        if (selectedSprite == null) selectedSprite = normalSprite;
        button.transition = Selectable.Transition.None;
        face.type = Image.Type.Simple;
        face.preserveAspect = true;
        if (selectionBurst != null)
        {
            selectionBurst.raycastTarget = false;
            selectionBurst.preserveAspect = true;
        }
        ApplyFace();
        HideBurst();
    }

    private void OnEnable()
    {
        if (button == null) return;
        pressed = false;
        SetSelected(EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == gameObject &&
            button.IsInteractable());
    }

    private void OnDisable()
    {
        selected = false;
        pressed = false;
        ApplyFace();
        HideBurst();
    }

    private void Update()
    {
        if (button == null) return;
        bool available = button.IsInteractable();
        bool focused = available && EventSystem.current != null &&
            EventSystem.current.currentSelectedGameObject == gameObject;
        if (selected != focused) SetSelected(focused);
        if (!available && pressed) pressed = false;
        ApplyFace();

        if (!selected || selectionBurst == null) return;
        burstElapsed = Mathf.Min(burstElapsed + Time.unscaledDeltaTime, burstDuration);
        float t = Mathf.Clamp01(burstElapsed / Mathf.Max(0.01f, burstDuration));
        // A quick overshoot and settle, once per selection. No repeating flash.
        float scale = t < 0.55f
            ? Mathf.Lerp(0.55f, 1.12f, 1f - Mathf.Pow(1f - t / 0.55f, 3f))
            : Mathf.Lerp(1.12f, 1f, (t - 0.55f) / 0.45f);
        selectionBurst.rectTransform.localScale = Vector3.one * scale;
    }

    private void SetSelected(bool value)
    {
        if (selected == value) return;
        selected = value;
        pressed = false;
        ApplyFace();
        if (selected && selectionBurst != null)
        {
            burstElapsed = 0f;
            selectionBurst.rectTransform.localScale = Vector3.one * 0.55f;
            selectionBurst.gameObject.SetActive(true);
        }
        else HideBurst();
    }

    private void ApplyFace()
    {
        if (face == null) return;
        Sprite desired = selected ? selectedSprite : normalSprite;
        if (desired != null && face.sprite != desired) face.sprite = desired;
        face.color = pressed ? new Color(0.88f, 0.82f, 0.90f, 1f) : Color.white;
    }

    // Keep the authored RectTransform, hit area, text and burst untouched.
    // Preserve Aspect fits each sprite independently; a taller selected sprite
    // would otherwise become narrower. Match the normal face's rendered width,
    // retaining the selected artwork's proportions and aligning its right edge.
    public void ModifyMesh(VertexHelper vertices)
    {
        if (!isActiveAndEnabled || !selected || face == null ||
            face.gameObject != gameObject || !face.preserveAspect ||
            normalSprite == null || selectedSprite == null ||
            face.sprite != selectedSprite || vertices.currentVertCount == 0)
            return;

        Rect bounds = face.GetPixelAdjustedRect();
        if (bounds.width <= 0f || bounds.height <= 0f ||
            normalSprite.rect.width <= 0f || normalSprite.rect.height <= 0f ||
            selectedSprite.rect.width <= 0f || selectedSprite.rect.height <= 0f)
            return;

        Vector2 pivot = face.rectTransform.pivot;
        Rect normal = FitSprite(bounds, normalSprite.rect.size, pivot);
        Rect active = FitSprite(bounds, selectedSprite.rect.size, pivot);
        if (active.width <= 0f) return;

        float scale = normal.width / active.width;
        if (Mathf.Approximately(scale, 1f) &&
            Mathf.Approximately(normal.xMax, active.xMax) &&
            Mathf.Approximately(normal.center.y, active.center.y))
            return;

        UIVertex vertex = new UIVertex();
        for (int i = 0; i < vertices.currentVertCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            Vector3 position = vertex.position;
            position.x = normal.xMax + (position.x - active.xMax) * scale;
            position.y = normal.center.y + (position.y - active.center.y) * scale;
            vertex.position = position;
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

    // The current uGUI Image uses VertexHelper; retain the legacy interface
    // overload as well so both mesh generation paths behave identically.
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
        selectionBurst.rectTransform.localScale = Vector3.one;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (button != null && button.IsInteractable()) SetSelected(true);
    }

    public void OnDeselect(BaseEventData eventData) { SetSelected(false); }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left ||
            button == null || !button.IsInteractable()) return;
        pressed = true;
        ApplyFace();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        pressed = false;
        ApplyFace();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pressed = false;
        ApplyFace();
    }
}
