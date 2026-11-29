using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum BattleState {Idle, PlayerTurn, EnemyTurn, Won, Lost}

public class BattleManager : MonoBehaviour
{
    public BattleOpponent enemy;
    public float maxCourage = 10f;
    public float courage;
    public BattleState state;
    public DogMovement dog;

    [Header("UI")]
    public GameObject battleUI;
    public TMP_Text enemyText;
    public TMP_Text courageText;
    public TMP_Text messageText;
    public Slider hostilityBar;
    public Slider courageBar;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        state = BattleState.Idle;
        battleUI.SetActive(false);          
    }

    public void StartBattle()
    {
        enemy.ResetForBattle();
        courage = maxCourage;
        state = BattleState.PlayerTurn;
        dog.enabled = false;
        battleUI.SetActive(true);
        RefreshUI();
        Say("A standoff begins! Your turn.");
    }

    IEnumerator EndBattle()                     
    {
        yield return new WaitForSeconds(2f);
        battleUI.SetActive(false);
        dog.enabled = true;
        state = BattleState.Idle;
    }

    // Update is called once per frame
    void Update()
    {
        if (state == BattleState.Idle && Keyboard.current.bKey.wasPressedThisFrame)
        {
            StartBattle();
        }

        if (state == BattleState.PlayerTurn)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f);
        }
    }

    void PlayerMove(MoveKind kind, float power)
    {
        float multiplier = BattleRules.Multiplier(kind, enemy.mood);   
        enemy.TakeHit(kind, power);
        RefreshUI();

        if (multiplier == 2f) Say("Weakness! " + enemy.displayName + " flinches!");
        else if(multiplier == 0.5f) Say("Resisted... " + enemy.displayName + " shrugs it off.");

        if (enemy.respected)
        {
            state = BattleState.Won;
            Say("You won the standoff!");
            StartCoroutine(EndBattle());
            return;
        }

        state = BattleState.EnemyTurn;
        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        yield return new WaitForSeconds(1f);                       
        Say(enemy.displayName + " is winding up...");
        yield return new WaitForSeconds(Random.Range(0.6f, 1.2f));

        courage -= 2f;
        Say(enemy.displayName + " lunges! -2 Courage");
        RefreshUI();
        yield return new WaitForSeconds(0.5f);

        enemy.AdvanceMood();
        RefreshUI();

        if (courage <= 0f)
        {
            courage = 0f;
            state = BattleState.Lost;
            Say("You back away... You lost the standoff.");
            StartCoroutine(EndBattle());
            yield break;
        }

        state = BattleState.PlayerTurn;
        Say("Your turn. " + enemy.displayName + "looks" + enemy.mood + ".");
    }

    void RefreshUI()
    {
        enemyText.text = enemy.displayName + "  " + enemy.mood.ToString().ToUpper();
        hostilityBar.value = enemy.hostility / enemy.maxHostility;    
        courageText.text = "Courage " + courage + " / " + maxCourage;
        courageBar.value = courage / maxCourage;
    }

    void Say(string message)
    {
        messageText.text = message;
        Debug.Log(message);
    }                     
}
