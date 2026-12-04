// ★ NEW FILE: every line below is new.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// TurnOrderBar: the row of diamond portraits at the top of the battle screen.
// The one acting now is big on the left with "NOW" under it; the next turns follow to the right.
// BattleManager calls Show() whenever the turn changes. The icons are built in code.
public class TurnOrderBar : MonoBehaviour
{
    [Header("Portraits (Assets/Arts/UI/Portraits)")]
    public Sprite shebuPortrait;
    public Sprite miloPortrait;
    public Sprite brutusPortrait;

    [Header("Frame colours")]
    public Color shebuColor = new Color(1f, 0.84f, 0.31f);
    public Color miloColor = new Color(0.45f, 0.82f, 0.86f);
    public Color brutusColor = new Color(0.89f, 0.3f, 0.29f);

    [Header("Layout")]
    public float bigSize = 112f;             // the "NOW" icon
    public float smallSize = 72f;            // the turns after it
    public float gap = 12f;
    public float popTime = 0.2f;             // the new NOW icon grows in

    readonly List<GameObject> icons = new List<GameObject>();
    RectTransform strip;
    RectTransform popIcon;
    float popTimer;

    // order[0] = acting now. oneMore = this is an extra turn from ONE MORE (the icon was inserted).
    public void Show(List<Actor> order, bool oneMore)
    {
        foreach (GameObject g in icons) Destroy(g);
        icons.Clear();
        if (order == null || order.Count == 0) return;

        float width = bigSize + (order.Count - 1) * (smallSize + gap);
        float centreY = -(bigSize * 0.5f + 6f);
        if (strip == null) strip = MakeStrip();
        strip.sizeDelta = new Vector2(width + 40f, smallSize + 14f);
        strip.anchoredPosition = new Vector2(0f, centreY);

        float x = -width * 0.5f;
        for (int i = 0; i < order.Count; i++)
        {
            float size = i == 0 ? bigSize : smallSize;
            RectTransform icon = MakeIcon(order[i], size);
            icon.anchoredPosition = new Vector2(x + size * 0.5f, centreY);
            x += size + gap;
            icons.Add(icon.gameObject);

            if (i == 0)
            {
                MakeLabel(icon, oneMore ? "1 MORE!" : "NOW", oneMore ? new Color(1f, 0.85f, 0.1f) : Color.white, size);
                popIcon = icon;
                popTimer = 0f;
                icon.localScale = Vector3.one * 0.6f;
            }
        }
    }

    void Update()
    {
        if (popIcon == null || popTimer >= popTime) return;
        popTimer += Time.unscaledDeltaTime;   // still works during slow-mo
        float k = Mathf.Clamp01(popTimer / popTime);
        float overshoot = 1f + Mathf.Sin(k * Mathf.PI) * 0.12f;
        popIcon.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k) * overshoot;
    }

    Color ColorFor(Actor a)
    {
        if (a == Actor.Milo) return miloColor;
        if (a == Actor.Brutus) return brutusColor;
        return shebuColor;
    }

    Sprite PortraitFor(Actor a)
    {
        if (a == Actor.Milo) return miloPortrait;
        if (a == Actor.Brutus) return brutusPortrait;
        return shebuPortrait;
    }

    RectTransform MakeStrip()
    {
        Image img = NewImage("Strip", (RectTransform)transform, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        img.rectTransform.SetAsFirstSibling();
        return img.rectTransform;
    }

    // A diamond: dark outline, coloured frame, and the portrait clipped to the inside.
    RectTransform MakeIcon(Actor a, float size)
    {
        GameObject root = new GameObject(a.ToString(), typeof(RectTransform));
        RectTransform r = (RectTransform)root.transform;
        r.SetParent(transform, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.sizeDelta = new Vector2(size, size);

        float side = size / 1.4142f;          // the diamond's corners touch the icon's box
        float border = Mathf.Max(4f, size * 0.06f);

        Image outline = NewImage("Outline", r, new Vector2(side + 4f, side + 4f), new Color(0.08f, 0.06f, 0.05f, 1f));
        outline.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image frame = NewImage("Frame", r, new Vector2(side, side), ColorFor(a));
        frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        float inner = side - border * 2f;
        Image hole = NewImage("Mask", r, new Vector2(inner, inner), Color.white);
        hole.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        Sprite portrait = PortraitFor(a);
        Image pic = NewImage("Portrait", hole.rectTransform, new Vector2(inner * 1.42f, inner * 1.42f), Color.white);
        pic.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);   // stays upright inside the turned mask
        if (portrait != null)
        {
            pic.sprite = portrait;
            pic.preserveAspect = true;
        }
        else
        {
            pic.color = ColorFor(a) * 0.5f;   // no picture yet: the first letter instead
            MakeText(pic.rectTransform, a.ToString().Substring(0, 1), size * 0.4f, Color.white);
        }
        return r;
    }

    void MakeLabel(RectTransform icon, string text, Color color, float size)
    {
        TextMeshProUGUI t = MakeText(icon, text, 24f, color);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        t.rectTransform.sizeDelta = new Vector2(size * 1.6f, 30f);
        t.rectTransform.anchoredPosition = new Vector2(0f, -14f);
        t.fontStyle = FontStyles.Bold;
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0, 0, 0, 255);
    }

    TextMeshProUGUI MakeText(RectTransform parent, string text, float fontSize, Color color)
    {
        GameObject go = new GameObject("Label", typeof(RectTransform));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.sizeDelta = parent.sizeDelta;
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    Image NewImage(string name, RectTransform parent, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}
