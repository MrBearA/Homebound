using UnityEngine;
using TMPro;
using System.Collections;

public class BattlePopups : MonoBehaviour
{   
    public TMP_Text template;
    public float riseSpeed = 120f;
    public float lifetime = 0.9f;

    public void Pop(string text, Color color, Vector3 worldPos, float size = 1f)
    {
        TMP_Text t = Make(text, color);
        t.transform.position = Camera.main.WorldToScreenPoint(worldPos);
        StartCoroutine(Animate(t, size * 0.6f));
    }

    public void Banner(string text,  Color color)
    {
        TMP_Text t = Make(text, color);
        StartCoroutine(Animate(t, 1.4f));
    }

    TMP_Text Make(string text, Color color)
    {
        TMP_Text t = Instantiate(template, template.transform.parent);
        t.gameObject.SetActive(true);
        t.text = text;
        t.color = color;
        t.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-10f, 4f));
        return t;
    }

    IEnumerator Animate(TMP_Text t, float size)
    {
        float time = 0f;
        Color start = t.color;

        while(time < lifetime)
        {
            time += Time.deltaTime;
            float k = time / lifetime;

            float scale = k < 0.15f ? Mathf.Lerp(size * 1.8f, size, k / 0.15f) : size;
            t.transform.localScale = Vector3.one * scale;

            t.transform.position += Vector3.up * riseSpeed * Time.deltaTime;

            Color c = start;
            c.a = 1f - k * k;
            t.color = c;
            
            yield return null;
        }

        Destroy(t.gameObject);
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
