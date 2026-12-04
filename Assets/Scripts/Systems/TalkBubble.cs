// ★ NEW FILE: every line below is new.
using TMPro;
using UnityEngine;

// TalkBubble: the small "F" speech bubble that floats above an NPC's head.
// Talker makes one for its NPC and turns it on and off. Nothing to set up in the scene:
// the bubble picture is drawn in code, so it works on every NPC in every scene.
public class TalkBubble : MonoBehaviour
{
    public float bobHeight = 0.06f;          // how far it bobs up and down
    public float bobSpeed = 3f;
    public float size = 0.45f;               // world size of the bubble (before screen-size scaling)
    public float screenSize = 0.06f;         // ★ NEW: bubble height as a part of the screen height; same size near or far

    static Sprite bubbleSprite;              // drawn once, shared by every bubble
    Vector3 basePos;                         // local position above the head
    SpriteRenderer background;
    TextMeshPro letter;
    GameObject visual;                       // ★ NEW: picture + letter; the bubble object itself stays on so it can decide
    bool wanted;                             // ★ NEW: what Talker asked for
    MiloFollow follower;                     // ★ NEW: set when the NPC is Milo: he hides his bubble while following/moving

    // Makes a bubble above "npc" (just above the top of its model).
    public static TalkBubble Create(Transform npc, string key)
    {
        float top = npc.position.y + 1.2f;   // fallback when the NPC has no visible model
        bool found = false;
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!found || r.bounds.max.y > top) top = r.bounds.max.y;
            found = true;
        }

        GameObject go = new GameObject("TalkBubble");
        go.transform.SetParent(npc, false);
        TalkBubble bubble = go.AddComponent<TalkBubble>();
        bubble.basePos = npc.InverseTransformPoint(new Vector3(npc.position.x, top + 0.35f, npc.position.z));
        bubble.follower = npc.GetComponentInParent<MiloFollow>(); // ★ NEW
        bubble.Build(key);
        bubble.visual.SetActive(false);      // ★ CHANGED: hide the picture, keep the bubble object running
        return bubble;
    }

    void Build(string key)
    {
        transform.localPosition = basePos;
        visual = new GameObject("Visual");                                      // ★ NEW
        visual.transform.SetParent(transform, false);                          // ★ NEW

        GameObject bg = new GameObject("Background");
        bg.transform.SetParent(visual.transform, false);                       // ★ CHANGED
        background = bg.AddComponent<SpriteRenderer>();
        background.sprite = GetSprite();
        background.sortingOrder = 50;
        float s = size / background.sprite.bounds.size.x;
        bg.transform.localScale = new Vector3(s, s, s);

        GameObject txt = new GameObject("Key");
        txt.transform.SetParent(visual.transform, false);                      // ★ CHANGED
        txt.transform.localPosition = new Vector3(0f, 0f, -0.01f); // centre of the round part, a bit toward the camera
        letter = txt.AddComponent<TextMeshPro>();
        letter.text = key;
        letter.fontSize = size * 5f;
        letter.fontStyle = FontStyles.Bold;
        letter.alignment = TextAlignmentOptions.Center;
        letter.color = new Color(0.15f, 0.12f, 0.1f);
        letter.rectTransform.sizeDelta = new Vector2(size, size);
        letter.sortingOrder = 51;
    }

    public void Show(bool show)
    {
        wanted = show;                                                          // ★ CHANGED: LateUpdate decides (Milo may still say no)
    }

    void LateUpdate()
    {
        bool visible = wanted && (follower == null || follower.TalkBubbleAllowed()); // ★ NEW: Milo: only when he and Shebu stand still close together
        if (visual.activeSelf != visible) visual.SetActive(visible);           // ★ NEW
        if (!visible) return;                                                   // ★ NEW

        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;   // billboard: always faces the camera
        if (cam != null)                                                        // ★ NEW: keep the same size on screen
        {                                                                       // ★ NEW
            float dist = Vector3.Distance(cam.transform.position, transform.position); // ★ NEW
            float worldHeight = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * screenSize; // ★ NEW
            float parentScale = transform.parent != null ? transform.parent.lossyScale.y : 1f; // ★ NEW
            transform.localScale = Vector3.one * (worldHeight / size) / Mathf.Max(parentScale, 0.0001f); // ★ NEW
        }                                                                       // ★ NEW
        // keep the bubble upright above the NPC even if the NPC is scaled or rotated
        Vector3 worldBase = transform.parent.TransformPoint(basePos);
        transform.position = worldBase + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }

    // A white round bubble with a dark outline and a little tail pointing down.
    static Sprite GetSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int w = 128, h = 150;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color fill = new Color(1f, 0.98f, 0.92f, 1f);
        Color edge = new Color(0.15f, 0.12f, 0.1f, 1f);
        Vector2 c = new Vector2(64f, 86f);
        float r = 58f, border = 6f;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                // distance outside the shape (negative = inside): circle joined with a downward tail
                float dCircle = Vector2.Distance(p, c) - r;
                float tailHalf = Mathf.Lerp(0f, 18f, Mathf.InverseLerp(4f, 40f, p.y));
                float dTail = (p.y < 4f || p.y > 40f) ? 999f : Mathf.Abs(p.x - 64f) - tailHalf;
                float d = Mathf.Min(dCircle, dTail);
                float outer = Mathf.Clamp01(0.5f - d);           // anti-aliased outline edge
                float inner = Mathf.Clamp01(0.5f - (d + border)); // anti-aliased fill edge
                Color col = Color.Lerp(edge, fill, inner);
                col.a = outer;
                px[y * w + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        bubbleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 86f / h), 100f);
        return bubbleSprite;
    }
}
