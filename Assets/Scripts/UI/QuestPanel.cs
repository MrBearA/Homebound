using System.Collections.Generic;
using TMPro;
using UnityEngine;

// ★ NEW file
// QuestPanel: the small quest list in the top-left corner.
// ★ = main quest of this scene, • = side quests, ✓ = just finished (shown for a moment).
// It hides itself during battles and on the end screens.
public class QuestPanel : MonoBehaviour                                    // ★ NEW
{                                                                          // ★ NEW
    public string mainQuest = "";                                          // ★ NEW: this scene's main quest
    public TMP_Text questText;                                             // ★ NEW
    public float doneTime = 2f;                                            // ★ NEW: how long "✓ Done!" stays up

    CanvasGroup group;                                                     // ★ NEW: fades the panel without turning this script off
    BattleManager[] battles;                                               // ★ NEW
    DogEat dogEat;                                                         // ★ NEW: endings switch DogEat off
    List<string> doneQuests = new List<string>();                          // ★ NEW
    List<float> doneUntil = new List<float>();                             // ★ NEW
    string star = "★";                                                     // ★ NEW
    string tick = "✓";                                                     // ★ NEW

    void Start()                                                           // ★ NEW
    {                                                                      // ★ NEW
        group = GetComponent<CanvasGroup>();                               // ★ NEW
        if (group == null) group = gameObject.AddComponent<CanvasGroup>(); // ★ NEW
        group.blocksRaycasts = false;                                      // ★ NEW
        battles = FindObjectsByType<BattleManager>(FindObjectsInactive.Include); // ★ NEW
        dogEat = FindAnyObjectByType<DogEat>();                            // ★ NEW
        // The default font has no ★ or ✓, so use look-alikes it does have instead of empty boxes.
        if (!questText.font.HasCharacter('★', true, true)) star = "<color=#FFD54A>♦</color>"; // ★ NEW
        if (!questText.font.HasCharacter('✓', true, true)) tick = "√";   // ★ NEW
        if (mainQuest != "") QuestLog.mainQuest = mainQuest;               // ★ NEW: replaces the last scene's main quest
        QuestLog.justCompleted.Clear();                                    // ★ NEW: don't replay a "Done!" from the last scene
    }                                                                      // ★ NEW

    void Update()                                                          // ★ NEW
    {                                                                      // ★ NEW
        // Pick up quests that were just finished and give each one a timer.
        foreach (string q in QuestLog.justCompleted)                       // ★ NEW
        {                                                                  // ★ NEW
            doneQuests.Add(q);                                             // ★ NEW
            doneUntil.Add(Time.time + doneTime);                           // ★ NEW
        }                                                                  // ★ NEW
        QuestLog.justCompleted.Clear();                                    // ★ NEW

        for (int i = doneQuests.Count - 1; i >= 0; i--)                    // ★ NEW: drop the ones whose time is up
        {                                                                  // ★ NEW
            if (Time.time >= doneUntil[i])                                 // ★ NEW
            {                                                              // ★ NEW
                doneQuests.RemoveAt(i);                                    // ★ NEW
                doneUntil.RemoveAt(i);                                     // ★ NEW
            }                                                              // ★ NEW
        }                                                                  // ★ NEW

        string text = "";                                                  // ★ NEW
        if (QuestLog.mainQuest != "") text += star + " " + QuestLog.mainQuest + "\n"; // ★ NEW
        foreach (string q in QuestLog.active) text += "• " + q + "\n";     // ★ NEW
        foreach (string q in doneQuests) text += "<color=#7CFC7C>" + tick + " " + q + " — Done!</color>\n"; // ★ NEW
        questText.text = text.TrimEnd('\n');                               // ★ NEW

        group.alpha = (text == "" || ShouldHide()) ? 0f : 1f;              // ★ NEW
    }                                                                      // ★ NEW

    bool ShouldHide()                                                      // ★ NEW
    {                                                                      // ★ NEW
        foreach (BattleManager b in battles)                               // ★ NEW: any battle going on
        {                                                                  // ★ NEW
            if (b != null && b.state != BattleState.Idle) return true;     // ★ NEW
        }                                                                  // ★ NEW
        if (UIManager.Instance != null && UIManager.Instance.endScreen != null && UIManager.Instance.endScreen.activeSelf) return true; // ★ NEW: HomeGoal end screen
        if (dogEat != null && !dogEat.enabled) return true;                // ★ NEW: an ending card is up
        return false;                                                      // ★ NEW
    }                                                                      // ★ NEW
}                                                                          // ★ NEW
