using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Talker: put this on a trigger zone around an NPC. While the dog is inside,
// the NPC says each line, one after another.
public class Talker : MonoBehaviour
{
    public string speakerName = "Someone";
    [TextArea] public string[] lines;
    public static bool talking = false;
    [TextArea] public string[] helpedLines;
    public StrayDog stray;
    bool dogNear;
    DogMovement dog;

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<DogMovement>() != null && lines != null && lines.Length > 0)
        {
            dogNear = true;
            dog = other.GetComponent<DogMovement>();
        }
    }

    void Update()
    {
        if (dogNear && dog.enabled && !talking && Keyboard.current.fKey.wasPressedThisFrame)
        {
            StartCoroutine(SayLines());
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponent<DogMovement>() != null)
        {
            StopAllCoroutines();
            dogNear = false;
            talking = false; 
        }
    }

    IEnumerator SayLines()
    {
        talking = true;
        string[] talkLines = lines;
        if(stray != null && stray.helped)
        {
            talkLines = helpedLines;
        }
        for (int i = 0; i < talkLines.Length; i++)
        {
            UIManager.Instance.Say(speakerName, GameState.Format(talkLines[i]));
            yield return new WaitForSeconds(UIManager.Instance.dialogueTime);
        }
        talking = false;
    }
}
