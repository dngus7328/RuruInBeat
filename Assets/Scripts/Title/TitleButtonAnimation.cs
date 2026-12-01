using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The existing Button owns input and layout. Only its face and the separate
// decorative burst change, so the intro animation never competes for position.
[RequireComponent(typeof(Button), typeof(Image))]
public class TitleButtonAnimation : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler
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
