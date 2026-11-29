using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A menu entry that is only text: it grows and warms up while the pointer is over it or it is selected.
public sealed class MenuTextButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private Graphic label;
    [SerializeField] private float hoverScale = 1.18f;
    [SerializeField] private Color idle = new Color(0.90f, 0.87f, 0.80f);
    [SerializeField] private Color hot = new Color(1f, 0.86f, 0.58f);

    private bool pointer;
    private bool selected;
    private float amount;

    public static MenuTextButton Attach(GameObject target, Graphic label, float scale = 1.18f)
    {
        var button = target.AddComponent<MenuTextButton>();
        button.label = label;
        button.hoverScale = scale;
        label.color = button.idle;
        return button;
    }

    public void OnPointerEnter(PointerEventData eventData) => pointer = true;
    public void OnPointerExit(PointerEventData eventData) => pointer = false;
    public void OnSelect(BaseEventData eventData) => selected = true;
    public void OnDeselect(BaseEventData eventData) => selected = false;

    private void OnDisable()
    {
        pointer = selected = false;
        amount = 0f;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        var button = GetComponent<Button>();
        bool on = (pointer || selected) && (button == null || button.interactable);
        amount = Mathf.MoveTowards(amount, on ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        float eased = amount * amount * (3f - 2f * amount);
        transform.localScale = Vector3.one * Mathf.Lerp(1f, hoverScale, eased);
        if (label != null)
        {
            Color c = Color.Lerp(idle, hot, eased);
            if (button != null && !button.interactable) c.a = 0.4f;
            label.color = c;
        }
    }
}
