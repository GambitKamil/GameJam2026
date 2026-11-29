using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The one look for the main menu and the pause menu: raised warm lettering on the dark corridor backdrop,
// buttons that are only text and grow when pointed at.
public static class MenuStyle
{
    public static readonly Color Lettering = new Color(0.90f, 0.87f, 0.80f);

    // Legacy UI Text: a stack of dark offsets gives depth, a thin outline keeps it crisp.
    public static void Emboss(Text label, int depth)
    {
        label.fontStyle = FontStyle.Bold;
        label.color = Lettering;
        for (int i = 1; i <= depth; i++)
        {
            var layer = label.gameObject.AddComponent<Shadow>();
            float k = i / (float)depth;
            layer.effectColor = new Color(0.05f * (1f - k), 0.045f * (1f - k), 0.04f * (1f - k), 0.95f);
            layer.effectDistance = new Vector2(i * 0.9f, -i * 1.2f);
        }
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);
        var drop = label.gameObject.AddComponent<Shadow>();
        drop.effectColor = new Color(0f, 0f, 0f, 0.45f);
        drop.effectDistance = new Vector2(0f, -(depth * 1.2f + 4f));
    }

    // TextMeshPro: the same raised look through the SDF underlay and outline.
    public static void Emboss(TMP_Text label, float size)
    {
        label.fontStyle |= FontStyles.Bold;
        label.fontSize = size;
        label.color = Lettering;
        Material m = label.fontMaterial;   // per-label instance
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0.02f, 0.018f, 0.015f, 0.95f));
        m.SetFloat("_UnderlayOffsetX", 0.55f);
        m.SetFloat("_UnderlayOffsetY", -0.75f);
        m.SetFloat("_UnderlayDilate", 0.25f);
        m.SetFloat("_UnderlaySoftness", 0.12f);
        m.SetFloat("_OutlineWidth", 0.1f);
        m.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0.6f));
        label.UpdateMeshPadding();
    }

    // Turns an existing button into a text-only entry: no plate, no colour tint, grows on hover/selection.
    public static void TextOnly(Button button, Graphic label)
    {
        // The button keeps an invisible hit area; its plates go clear.
        foreach (Image image in button.GetComponentsInChildren<Image>(true))
            image.color = Color.clear;
        button.transition = Selectable.Transition.None;
        MenuTextButton.Attach(button.gameObject, label);
    }
}
