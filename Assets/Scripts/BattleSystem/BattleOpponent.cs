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
    
    private Vector3 baseScale;
    private Quaternion baseRotation;
    private Renderer body;
    private Color baseColor;
    private int patternIndex = 0;     

    void Start()
    {
        hostility = maxHostility;
        mood = moodPattern[0];     
        baseScale = transform.localScale;
        baseRotation = transform.rotation;
        body = GetComponent<Renderer>();
        baseColor = body.material.color;
        ShowMood();   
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
            body.material.color = Color.grey;
            Debug.Log(displayName + " respects you!");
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

    public void ShowMood()
    {
        Vector3 scale = baseScale;
        float lean = 0f;
        Color color = baseColor;

        if (mood == Mood.Proud)
        {
            scale.y *= 1.2f;
            lean = -10f;
        }
        else if (mood == Mood.Angry)
        {
            scale.y *= 0.9f;
            lean = 15f;
            color = Color.Lerp(baseColor, Color.red, 0.5f);
        }
        else
        {
            scale.y *= 0.6f;
            color = Color.Lerp(baseColor, Color.blue, 0.4f);
        }

        transform.localScale = scale;
        transform.rotation = baseRotation * Quaternion.Euler(lean, 0f, 0f);
        body.material.color = color;
    }

    public void ShowOffBalance()                                      
    {
        transform.rotation = baseRotation * Quaternion.Euler(0f, 0f, 20f);   
    }

    public void Flash()
    {
        body.material.color = Color.white;
    }
}