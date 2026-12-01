using UnityEngine;

public class BattleOpponent : MonoBehaviour
{
    public string displayName = "Brutus";
    public float maxHostility = 12f;

    // The order Brutus's moods go in. Edit it in the Inspector if you want.
    public Mood[] moodPattern = { Mood.Proud, Mood.Angry, Mood.Scared };
    public Mood mood;                 // the CURRENT mood

    public float hostility;
    public bool respected = false;
    public bool offBalance;

    private Animator animator;        // ★ NEW: the Animator on the child model (BrutusModel)
    private Material[] mats;          // ★ NEW: every colour slot of the model (coat, grey, nose, collar...)
    private Color[] baseColors;       // ★ NEW: their normal colours, so we can undo the white flash
    private int patternIndex = 0;

    void Start()
    {
        hostility = maxHostility;
        mood = moodPattern[0];

        animator = GetComponentInChildren<Animator>();                        // ★ NEW
        mats = GetComponentInChildren<SkinnedMeshRenderer>().materials;       // ★ NEW
        baseColors = new Color[mats.Length];                                  // ★ NEW
        for (int i = 0; i < mats.Length; i++)                                 // ★ NEW: remember each colour
        {
            baseColors[i] = mats[i].GetColor("_BaseColor");
        }

        ShowMood();
    }

    // ★ NEW: play one of Brutus's animations from the start
    public void PlayAnim(string clip)
    {
        animator.CrossFade(clip, 0.1f, 0, 0f);
    }

    public void TakeHit(MoveKind kind, float power)
    {
        float amount = power * BattleRules.Multiplier(kind, mood);
        hostility -= amount;
        Debug.Log(displayName + " (" + mood + ") takes " + amount + ". Hostility: " + hostility + "/" + maxHostility);

        if (hostility <= 0f)
        {
            hostility = 0f;
            respected = true;                                                 // ★ CHANGED: no more grey colour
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
        ShowMood();
    }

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
            mats[i].SetColor("_BaseColor", Color.white);
        }
    }

    // ★ NEW: put the normal colours back after the flash (public: BattleManager calls it)
    public void RestoreColors()
    {
        for (int i = 0; i < mats.Length; i++)
        {
            mats[i].SetColor("_BaseColor", baseColors[i]);
        }
    }
}
