using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Dev-only: code-made test VFX for the Body Set moves in the ability lab.
// Rings, beams, simple shapes and 3D words, all built at runtime from primitives and one shared unlit material.
// Nothing here is saved as an asset. F5 (AbilityLab.ResetLab) clears whatever is still alive.
public static class LabFx
{
    static Material mat;
    static MaterialPropertyBlock block;
    static readonly List<GameObject> live = new List<GameObject>();

    // Unlit, transparent, takes the colour from the renderer
    public static Material Mat
    {
        get
        {
            if (mat == null) mat = new Material(Shader.Find("Sprites/Default")) { name = "LabFx" };
            return mat;
        }
    }

    // Remembers an effect so a reset can clear it; 'life' > 0 destroys it after that many seconds
    public static GameObject Track(GameObject go, float life = -1f)
    {
        live.Add(go);
        if (life > 0f) Object.Destroy(go, life);
        return go;
    }

    public static void Clear()
    {
        foreach (GameObject go in live) if (go != null) Object.Destroy(go);
        live.Clear();
    }

    // Colours every renderer under go (lines too)
    public static void Tint(GameObject go, Color c)
    {
        if (go == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is LineRenderer lr) { AbilityLab.SetLineColor(lr, c); continue; }
            if (r is TrailRenderer) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }
    }

    public static GameObject Shape(PrimitiveType type, Vector3 pos, Vector3 scale, Color c, float life = -1f)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = "Fx_" + type;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.position = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = Mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        Tint(go, c);
        return Track(go, life);
    }

    // A circle of 'radius' around 'centre', in the plane facing 'normal' (Vector3.up = flat on the ground)
    public static LineRenderer Ring(Vector3 centre, float radius, Color c, Vector3 normal, float width = 0.05f, float life = -1f)
    {
        GameObject go = new GameObject("Fx_Ring");
        Quaternion rot = Mathf.Abs(Vector3.Dot(normal.normalized, Vector3.up)) > 0.99f ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.LookRotation(normal);
        go.transform.SetPositionAndRotation(centre, rot);
        go.transform.localScale = Vector3.one * radius;
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        const int points = 48;
        lr.positionCount = points;
        for (int i = 0; i < points; i++)
        {
            float a = i * Mathf.PI * 2f / points;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f));
        }
        SetupLine(lr, c, width);
        Track(go, life);
        return lr;
    }

    // A straight (or zigzag, with 'jag' > 0) line from a to b
    public static LineRenderer Beam(Vector3 a, Vector3 b, Color c, float width = 0.06f, float life = -1f, int segments = 1, float jag = 0f)
    {
        GameObject go = new GameObject("Fx_Beam");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        SetBeam(lr, a, b, segments, jag);
        SetupLine(lr, c, width);
        Track(go, life);
        return lr;
    }

    public static void SetBeam(LineRenderer lr, Vector3 a, Vector3 b, int segments = 1, float jag = 0f)
    {
        segments = Mathf.Max(1, segments);
        lr.positionCount = segments + 1;
        Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        for (int i = 0; i <= segments; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)segments);
            if (i > 0 && i < segments && jag > 0f) p += side * Random.Range(-jag, jag) + Vector3.up * Random.Range(-jag, jag) * 0.3f;
            lr.SetPosition(i, p);
        }
    }

    static void SetupLine(LineRenderer lr, Color c, float width)
    {
        lr.sharedMaterial = Mat;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        AbilityLab.SetLineColor(lr, c);
    }

    // A trail that follows go (comets, leaps)
    public static TrailRenderer Trail(GameObject go, Color from, Color to, float time = 0.4f, float width = 0.15f)
    {
        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = Mat;
        tr.time = time;
        tr.widthMultiplier = width;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.startColor = from;
        tr.endColor = to;
        return tr;
    }

    // A 3D word (KLANG!, HAHA, Zzz, +)
    public static TextMeshPro Word(string text, Vector3 pos, Color c, float size = 4f, float life = -1f)
    {
        GameObject go = new GameObject("Fx_Word");
        go.transform.position = pos;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = c;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new Vector2(6f, 2f);
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(20, 17, 15, 255);
        Track(go, life);
        return tmp;
    }

    // ---------------------------------------------------------------- tweens (run them with StartCoroutine)

    // A word that pops, rises and fades, facing the camera
    public static IEnumerator WordPop(string text, Vector3 pos, Color c, Transform view, float size = 4f, float time = 0.9f, float rise = 0.6f)
    {
        TextMeshPro w = Word(text, pos, c, size, time + 0.1f);
        for (float t = 0f; t < time && w != null; t += Time.deltaTime)
        {
            float u = t / time;
            Vector3 p = pos + Vector3.up * rise * u;
            w.transform.SetPositionAndRotation(p, Quaternion.LookRotation(p - view.position));
            w.transform.localScale = Vector3.one * Mathf.Min(1f, u * 8f) * (1f + 0.15f * Mathf.Sin(u * Mathf.PI));
            Color k = c;
            k.a = 1f - Mathf.Clamp01((u - 0.7f) / 0.3f);
            w.color = k;
            yield return null;
        }
        if (w != null) Object.Destroy(w.gameObject);
    }

    // A ring that flies from a to b while it grows from r0 to r1 and fades out
    public static IEnumerator RingFly(Vector3 a, Vector3 b, float r0, float r1, float time, Color c, Vector3 normal, float width = 0.05f)
    {
        LineRenderer lr = Ring(a, r0, c, normal, width, time + 0.1f);
        for (float t = 0f; t < time && lr != null; t += Time.deltaTime)
        {
            float u = t / time;
            lr.transform.position = Vector3.Lerp(a, b, u);
            lr.transform.localScale = Vector3.one * Mathf.Lerp(r0, r1, u);
            Color k = c;
            k.a = c.a * (1f - u * u);
            AbilityLab.SetLineColor(lr, k);
            yield return null;
        }
        if (lr != null) Object.Destroy(lr.gameObject);
    }

    // Small shapes burst out from 'at' and fade (sparks, fairy smoke, gravel)
    public static IEnumerator Burst(Vector3 at, Color c, int count = 10, float speed = 2f, float size = 0.1f, float time = 0.5f, PrimitiveType type = PrimitiveType.Sphere, float gravity = 0f)
    {
        GameObject[] bits = new GameObject[count];
        Vector3[] vel = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            bits[i] = Shape(type, at, Vector3.one * size * Random.Range(0.7f, 1.3f), c, time + 0.1f);
            vel[i] = Random.onUnitSphere * speed * Random.Range(0.5f, 1f);
            if (gravity > 0f) vel[i].y = Mathf.Abs(vel[i].y) + speed * 0.5f;
        }
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            Color k = c;
            k.a = c.a * (1f - u);
            for (int i = 0; i < count; i++)
            {
                if (bits[i] == null) continue;
                vel[i] += Vector3.down * gravity * Time.deltaTime;
                bits[i].transform.position += vel[i] * Time.deltaTime;
                Tint(bits[i], k);
            }
            yield return null;
        }
        foreach (GameObject b in bits) if (b != null) Object.Destroy(b);
    }

    // Fades a shape (or a whole effect) out, then destroys it
    public static IEnumerator FadeOut(GameObject go, Color c, float time)
    {
        for (float t = 0f; t < time && go != null; t += Time.deltaTime)
        {
            Color k = c;
            k.a = c.a * (1f - t / time);
            Tint(go, k);
            yield return null;
        }
        if (go != null) Object.Destroy(go);
    }

    // Jumps t to 'to' along an arc 'height' high
    public static IEnumerator Arc(Transform t, Vector3 to, float height, float time)
    {
        Vector3 from = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.position = Vector3.Lerp(from, to, u) + Vector3.up * (4f * height * u * (1f - u));
            yield return null;
        }
        t.position = to;
    }

    // Turns t from its rotation now to 'to' (any axis), easing in and out
    public static IEnumerator Rotate(Transform t, Quaternion to, float time)
    {
        Quaternion from = t.rotation;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.rotation = Quaternion.Slerp(from, to, u * u * (3f - 2f * u));
            yield return null;
        }
        t.rotation = to;
    }

    // Shivers t in place (Brutus twitching)
    public static IEnumerator Jitter(Transform t, float amount, float time)
    {
        Vector3 home = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.position = home + new Vector3(Random.Range(-amount, amount), 0f, Random.Range(-amount, amount));
            yield return null;
        }
        t.position = home;
    }

    // Swells (or shrinks) t's scale to rest * k and back
    public static IEnumerator ScaleTo(Transform t, Vector3 to, float time)
    {
        Vector3 from = t.localScale;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float u = e / time;
            t.localScale = Vector3.Lerp(from, to, u * u * (3f - 2f * u));
            yield return null;
        }
        t.localScale = to;
    }
}
