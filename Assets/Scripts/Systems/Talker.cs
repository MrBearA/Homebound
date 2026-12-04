using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// ★ NEW: one conversation (a few lines). Talker plays a different set each time you talk after helping.
[System.Serializable]                                                  // ★ NEW
public class DialogueSet                                               // ★ NEW
{                                                                      // ★ NEW
    [TextArea] public string[] lines;                                  // ★ NEW
}                                                                      // ★ NEW

// Talker: put this on a trigger zone around an NPC.                 // ★ CHANGED
// Press F near the NPC to talk; press F again for each next line.   // ★ CHANGED
public class Talker : MonoBehaviour
{
    public string speakerName = "Someone";
    [TextArea] public string[] lines;
    public static bool talking = false;
    public DialogueSet[] helpedSets;        // ★ CHANGED: was helpedLines. After helping, each talk plays the next set: 1 -> 2 -> 3 -> 1
    public bool alwaysHelped = false;       // ★ NEW: true for follower copies (Scenes 3 and 4): he's already been helped
    public StrayDog stray;
    public string questToStart = "";       // ★ NEW: side quest that starts when you talk (empty = none)
    public static Talker nearby;            // ★ NEW: the Talker the dog is standing in, for the "F: talk" prompt
    bool dogNear;
    DogMovement dog;
    TalkBubble bubble;                      // ★ NEW: the "F" bubble above the NPC's head
    static BattleManager battle;            // ★ NEW: no bubble during a battle
    int nextSet = 0;                        // ★ NEW: which helped set plays next
    bool speaking;                          // ★ NEW: this Talker's dialogue is open
    bool frozeDog;                          // ★ NEW: we switched DogMovement off, so we switch it back on

    void Start()                                                                       // ★ NEW
    {                                                                                  // ★ NEW
        bubble = TalkBubble.Create(transform.parent != null ? transform.parent : transform, "F"); // ★ NEW: sits above the NPC this zone belongs to
        if (battle == null) battle = FindAnyObjectByType<BattleManager>();            // ★ NEW
    }                                                                                  // ★ NEW

    bool Helped()                                                                      // ★ NEW
    {                                                                                  // ★ NEW
        return alwaysHelped || (stray != null && stray.helped);                        // ★ NEW
    }                                                                                  // ★ NEW

    bool HasSomethingToSay()                                                           // ★ NEW
    {                                                                                  // ★ NEW
        if (Helped() && helpedSets != null && helpedSets.Length > 0) return true;      // ★ NEW
        return lines != null && lines.Length > 0;                                      // ★ NEW
    }                                                                                  // ★ NEW

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<DogMovement>() != null && HasSomethingToSay()) // ★ CHANGED: followers may only have helped sets
        {
            dogNear = true;
            dog = other.GetComponent<DogMovement>();
            nearby = this;                  // ★ NEW
        }
    }

    void Update()
    {
        if (dogNear && dog.enabled && !talking && Keyboard.current.fKey.wasPressedThisFrame)
        {
            StartCoroutine(SayLines());
        }

        bool inBattle = battle != null && battle.state != BattleState.Idle;            // ★ NEW
        if (bubble != null) bubble.Show(dogNear && dog != null && dog.enabled && !talking && !inBattle); // ★ NEW
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponent<DogMovement>() != null)
        {
            StopAllCoroutines();
            dogNear = false;
            if (speaking) EndTalk();        // ★ CHANGED: walking away closes this Talker's box (not someone else's)
            if (nearby == this) nearby = null; // ★ NEW
        }
    }

    void OnDisable()                        // ★ NEW: a hidden NPC must not keep the talk prompt up
    {                                       // ★ NEW
        if (nearby == this) nearby = null;  // ★ NEW
        if (bubble != null) bubble.Show(false); // ★ NEW: hide the F bubble too
        if (speaking) EndTalk();            // ★ NEW: never leave the dog frozen
    }                                       // ★ NEW

    IEnumerator SayLines()
    {
        talking = true;
        speaking = true;                    // ★ NEW
        if (questToStart != "") QuestLog.Add(questToStart); // ★ NEW: ignored if already active or done
        string[] talkLines = lines;
        if (Helped() && helpedSets != null && helpedSets.Length > 0) // ★ CHANGED
        {
            nextSet = nextSet % helpedSets.Length;                    // ★ NEW
            talkLines = helpedSets[nextSet].lines;                    // ★ CHANGED: this time's set
            nextSet = (nextSet + 1) % helpedSets.Length;              // ★ NEW: next time, the next set (loops)
        }

        if (dog != null && dog.enabled)                               // ★ NEW: the dog stands still while talking
        {                                                             // ★ NEW
            dog.enabled = false;                                      // ★ NEW
            frozeDog = true;                                          // ★ NEW
            CharacterController cc = dog.GetComponent<CharacterController>(); // ★ NEW
            if (cc != null && cc.enabled) cc.Move(Vector3.zero);      // ★ NEW: zero its velocity so the walk animation stops
        }                                                             // ★ NEW

        for (int i = 0; talkLines != null && i < talkLines.Length; i++) // ★ CHANGED
        {
            UIManager.Instance.SayAndWait(speakerName, GameState.Format(talkLines[i])); // ★ CHANGED: stays until F
            yield return null;                                        // ★ NEW: the F press that showed this line must not also skip it
            while (!Keyboard.current.fKey.wasPressedThisFrame) yield return null; // ★ NEW: F = next line (after the last: close)
        }
        EndTalk();                                                    // ★ CHANGED: closes the box
    }

    // ★ NEW: close the box and give the dog its legs back.
    void EndTalk()                                                    // ★ NEW
    {                                                                 // ★ NEW
        if (speaking && UIManager.Instance != null) UIManager.Instance.CloseDialogue(); // ★ NEW
        speaking = false;                                             // ★ NEW
        talking = false;                                              // ★ NEW
        if (frozeDog && dog != null) dog.enabled = true;              // ★ NEW
        frozeDog = false;                                             // ★ NEW
    }                                                                 // ★ NEW
}
