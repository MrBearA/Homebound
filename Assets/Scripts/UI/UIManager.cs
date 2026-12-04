using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;
    public TMPro.TMP_Text promptText;
    public GameObject dialoguePanel;
    public TMPro.TMP_Text speakerText;
    public TMPro.TMP_Text dialogueText;
    public float dialogueTime = 3f;
    public GameObject endScreen;



    private float dialogueTimer = 0f;
    private TMPro.TMP_Text continueHint;    // ★ NEW: the small "F ►" at the bottom-right of the dialogue box

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        HidePrompt();
        MakeContinueHint();                 // ★ NEW
        dialoguePanel.SetActive(false);
        endScreen.SetActive(false);
    }

    public void ShowPrompt(string message)
    {
        promptText.text = message;
        promptText.gameObject.SetActive(true);
    }

    public void HidePrompt()
    {
        promptText.gameObject.SetActive(false);
    }

    public void Say(string speaker, string message)
    {
        speakerText.text = speaker;
        dialogueText.text = message;
        dialoguePanel.SetActive(true);
        if (continueHint != null) continueHint.gameObject.SetActive(false); // ★ NEW: timed messages close by themselves

        dialogueTimer = dialogueTime;
    }

    // ★ NEW: a Talker line. It stays up (no timer) until the Talker closes it; shows "F ►".
    public void SayAndWait(string speaker, string message)                    // ★ NEW
    {                                                                          // ★ NEW
        speakerText.text = speaker;                                            // ★ NEW
        dialogueText.text = message;                                           // ★ NEW
        dialoguePanel.SetActive(true);                                         // ★ NEW
        if (continueHint != null) continueHint.gameObject.SetActive(true);     // ★ NEW
        dialogueTimer = 0f;                                                    // ★ NEW: no auto-close
    }                                                                          // ★ NEW

    public void CloseDialogue()                                                // ★ NEW
    {                                                                          // ★ NEW
        dialogueTimer = 0f;                                                    // ★ NEW
        dialoguePanel.SetActive(false);                                        // ★ NEW
        if (continueHint != null) continueHint.gameObject.SetActive(false);    // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: copy the dialogue text's style for the hint, so it needs no setup in the scene.
    void MakeContinueHint()                                                    // ★ NEW
    {                                                                          // ★ NEW
        continueHint = Instantiate(dialogueText, dialoguePanel.transform);     // ★ NEW
        continueHint.name = "ContinueHint";                                    // ★ NEW
        RectTransform r = continueHint.rectTransform;                          // ★ NEW
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);             // ★ NEW: bottom-right corner
        r.sizeDelta = new Vector2(120f, 36f);                                  // ★ NEW
        r.anchoredPosition = new Vector2(-18f, 10f);                           // ★ NEW
        continueHint.text = "F ►";                                        // ★ NEW: "F ►"
        continueHint.fontSize = 24f;                                           // ★ NEW
        continueHint.alignment = TMPro.TextAlignmentOptions.BottomRight;       // ★ NEW
        continueHint.color = new Color(1f, 0.84f, 0.31f);                      // ★ NEW
        continueHint.gameObject.SetActive(false);                              // ★ NEW
    }                                                                          // ★ NEW

    void Update()
    {
        if(dialogueTimer > 0)
        {
            dialogueTimer -= Time.deltaTime;

            if(dialogueTimer <= 0)
            {
                dialoguePanel.SetActive(false);
            }
        }

        if (endScreen.activeSelf && Keyboard.current.rKey.wasPressedThisFrame)
        {
            SceneManager.LoadScene("Main Menu");
        }
    }

    public void ShowEndScreen()
    {
        endScreen.SetActive(true);
    }
}
