using UnityEngine;
using System.Collections;

public class BattleOpponent : MonoBehaviour
{
    public string displayName = "Brutus";
    public float maxHostility = 12f;

    // The order Brutus's moods go in. Edit it in the Inspector if you want.
    public Mood[] moodPattern = { Mood.Proud, Mood.Angry, Mood.Scared };
    public Mood mood;                 

    public float hostility;
    public bool respected = false;
    public bool offBalance;
    public float maxStagger = 100f;   // ★ NEW: fill this bar to knock Brutus off balance
    public float stagger;             // ★ NEW

    private Animator animator;        
    private Material[] mats;          
    private Color[] baseColors;       
    private int patternIndex = 0;
    private Color[] shadeColors; 

    void Start()
    {
        hostility = maxHostility;
        mood = moodPattern[0];

        animator = GetComponentInChildren<Animator>();                        
        mats = GetComponentInChildren<SkinnedMeshRenderer>().materials;      
        shadeColors = new Color[mats.Length];                                     
        for (int i = 0; i < mats.Length; i++)                                 
        {
            shadeColors[i] = mats[i].GetColor("_1st_ShadeColor");
        }

        ShowMood();
    }

    // ★ NEW: play one of Brutus's animations from the start
    public void PlayAnim(string clip)
    {
        animator.CrossFade(clip, 0.1f, 0, 0f);
    }

    public IEnumerator DashTo(Vector3 target, float time)
    {
        Vector3 start = transform.position;
        for (float  t = 0f; t < time; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(start, target, t / time);
            yield return null;
        }
        transform.position = target;
    }

    public void TakeHit(MoveKind kind, float power)
    {
        float amount = power * BattleRules.Multiplier(kind, mood);
        hostility -= amount;
        Debug.Log(displayName + " (" + mood + ") takes " + amount + ". Hostility: " + hostility + "/" + maxHostility);

        if (hostility <= 0f)
        {
            hostility = 0f;
            respected = true;                                                 
        }
    }

    public void AdvanceMood()
    {
        patternIndex = (patternIndex + 1) % moodPattern.Length;
        mood = moodPattern[patternIndex];
        Debug.Log(displayName + " now looks " + mood);
        ShowMood();
    }

    public void ResetForBattle()
    {
        hostility = maxHostility;
        respected = false;
        patternIndex = 0;
        mood = moodPattern[0];
        offBalance = false;
        stagger = 0f;                              // ★ NEW
        ShowMood();
    }

    // ★ NEW: fill the stagger bar. Returns true when it fills up (then it empties again).
    public bool AddStagger(float amount)                       // ★ NEW
    {                                                          // ★ NEW
        stagger = Mathf.Min(stagger + amount, maxStagger);     // ★ NEW
        if (stagger >= maxStagger)                             // ★ NEW
        {                                                      // ★ NEW
            stagger = 0f;                                      // ★ NEW
            return true;                                       // ★ NEW
        }                                                      // ★ NEW
        return false;                                          // ★ NEW
    }                                                          // ★ NEW

    // ★ CHANGED: the mood now shows as body language instead of stretching and tinting the cube
    public void ShowMood()
    {
        RestoreColors();
        if (respected) return;                     // after the win, keep the Respect pose
        PlayAnim("Idle_" + mood);                  // "Idle_" + Mood.Angry = "Idle_Angry"
    }

    public void ShowOffBalance()
    {
        PlayAnim("Stagger");                       // ★ CHANGED: a real stumble instead of a 20° tilt
    }

    public void Flash()
    {
        for (int i = 0; i < mats.Length; i++)      // ★ CHANGED: flash every part of the model white
        {
            mats[i].SetColor("_1st_ShadeColor", Color.white);
        }
    }

    // ★ NEW: put the normal colours back after the flash (public: BattleManager calls it)
    public void RestoreColors()
    {
        for (int i = 0; i < mats.Length; i++)
        {
           mats[i].SetColor("_1st_ShadeColor", shadeColors[i]);
        }
    }
}
