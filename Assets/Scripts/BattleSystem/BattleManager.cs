using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum BattleState {Idle, PlayerTurn, Acting, EnemyTurn, Won, Lost}

public class BattleManager : MonoBehaviour
{
    public BattleOpponent enemy;
    public float maxCourage = 10f;
    public float courage;
    public BattleState state;
    public DogMovement dog;
    public float packHowlPower = 5f;

    [Header("Timed Press")]
    public float timingDuration = 0.9f;
    public float sweetSpot = 0.8f;
    public float timingBonusPower = 1.5f;

    [Header("UI")]
    public GameObject battleUI;
    public TMP_Text enemyText;
    public TMP_Text courageText;
    public TMP_Text messageText;
    public Slider hostilityBar;
    public Slider courageBar;
    public BattleCamera battleCamera; 
    public Slider timingBar;

    bool usedOneMore;
    float timingBonus = 1f;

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
        usedOneMore = false;
        state = BattleState.PlayerTurn;
        dog.enabled = false;
        battleCamera.Begin(dog.transform, enemy.transform);
        battleCamera.thinking = true;
        battleUI.SetActive(true);
        timingBar.gameObject.SetActive(false);
        RefreshUI();
        Say("A standoff begins! Your turn.");
    }
    
    IEnumerator EndBattle()                     
    {
        yield return new WaitForSeconds(2f);
        battleUI.SetActive(false);
        battleCamera.End();
        dog.enabled = true;
        state = BattleState.Idle;
    }

    // Update is called once per frame
    void Update()
    {


        if (state != BattleState.PlayerTurn) return;
        
        if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f);
        else if (Keyboard.current.digit5Key.wasPressedThisFrame && enemy.offBalance) PackHowl();
        
    }

    
    void PlayerMove(MoveKind kind, float power)
    {
        StartCoroutine(DoMove(kind, power));
    }

    IEnumerator DoMove(MoveKind kind, float power)
    {
        state = BattleState.Acting;                      
        battleCamera.thinking = false;
        Say(kind + "!  Press E when the bar is almost full!");

        yield return StartCoroutine(TimedPress());       

        float multiplier = BattleRules.Multiplier(kind, enemy.mood);
        enemy.TakeHit(kind, power * timingBonus);        
        RefreshUI();
        yield return new WaitForSeconds(0.5f);           

        if (multiplier == 2f) Say("Weakness! " + enemy.displayName + " flinches!");
        else if (multiplier == 0.5f) Say("Resisted... " + enemy.displayName + " shrugs it off.");

        if (CheckWin()) yield break;                    

        if (multiplier == 2f && !usedOneMore)
        {
            usedOneMore = true;
            enemy.offBalance = true;
            enemy.ShowOffBalance();
            battleCamera.thinking = true;
            state = BattleState.PlayerTurn;              
            Say(enemy.displayName + " is OFF BALANCE! ONE MORE!  (5 = Pack Howl)");
            yield break;                                 
        }
        StartEnemyTurn();
    }

    IEnumerator TimedPress()
    {
        timingBonus = 1f;                               
        timingBar.gameObject.SetActive(true);
        float t = 0f;

        while (t < timingDuration)                       
        {
            t += Time.deltaTime;
            float fill = t / timingDuration;             
            timingBar.value = fill;

            if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                if (fill >= sweetSpot)
                {
                    timingBonus = timingBonusPower;
                    Say("NICE TIMING! +50%");
                }
                else
                {
                    Say("Too early...");
                }
                break;                                   

            }
            yield return null;                           
        }
        timingBar.gameObject.SetActive(false);
    }

    void PackHowl()
    {
        state = BattleState.Acting;
        battleCamera.thinking = false;
        enemy.offBalance = false;
        enemy.TakeHit(MoveKind.None, packHowlPower);
        RefreshUI();
        Say("PACK HOWL! " + enemy.displayName + " is shaken!");

        if(CheckWin()) return;
        StartEnemyTurn();
    }

    bool CheckWin()
    {
        if (!enemy.respected)
        {
            return false;
        }

        state = BattleState.Won;
        Say(enemy.displayName + " respects you!");
        StartCoroutine(EndBattle());
        return true;
    }

    void StartEnemyTurn()
    {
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

        enemy.offBalance = false;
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

        usedOneMore = false;
        battleCamera.thinking = true;
        state = BattleState.PlayerTurn;
        Say("Your turn. " + enemy.displayName + " looks " + enemy.mood + ".");
    }

    void RefreshUI()
    {
        string status = enemy.offBalance ? " OFF BALANCE" : "";
        enemyText.text = enemy.displayName + " " + enemy.mood.ToString().ToUpper() + status;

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
