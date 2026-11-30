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
    public float lifetime = 0.9f;

    [Header("UI")]
    public GameObject battleUI;
    public TMP_Text enemyText;
    public TMP_Text courageText;
    public TMP_Text messageText;
    public Slider hostilityBar;
    public Slider courageBar;
    public BattleCamera battleCamera; 
    public Slider timingBar;
    public BattlePopups popups;

    [Header("Dodge / Parry")]
    public float enemyDamage = 2f;
    public float dodgeWindow = 0.4f;
    public float parryWindow = 0.15f;
    public float parryCounter = 1f;

    public Key dodgeKey = Key.Space;     
    public Key parryKey = Key.F;         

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
        float before = enemy.hostility;
        enemy.TakeHit(kind, power * timingBonus);
        float dealt = before - enemy.hostility;
        PopAt("-" + dealt, Color.white, enemy.transform, dealt >= 4f ? 1.5f : 1f);      
        RefreshUI();
        if (multiplier == 2f)
        {
            PopAt("WEAK!", Color.yellow, enemy.transform, 1.6f);         
            Say("Weakness! " + enemy.displayName + " flinches!");
        }
        else if (multiplier == 0.5f)
        {
            PopAt("RESIST", Color.grey, enemy.transform, 1.2f);          
            Say("Resisted... " + enemy.displayName + " shrugs it off.");
        }
        yield return new WaitForSeconds(0.5f);           

        if (multiplier == 2f) Say("Weakness! " + enemy.displayName + " flinches!");
        else if (multiplier == 0.5f) Say("Resisted... " + enemy.displayName + " shrugs it off.");

        if (CheckWin()) yield break;                    

        if (multiplier == 2f && !usedOneMore)
        {
            usedOneMore = true;
            enemy.offBalance = true;
            enemy.ShowOffBalance();
            popups.Banner("1 MORE!", Color.yellow);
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
                    PopAt("NICE!", Color.yellow, dog.transform, 1.2f);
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
        float before = enemy.hostility;
        enemy.TakeHit(MoveKind.None, packHowlPower);
        popups.Banner("PACK HOWL!", new Color(1f, 0.55f, 0.1f));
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
        StartCoroutine(RespectBanner());
        Say(enemy.displayName + " respects you!");
        StartCoroutine(EndBattle());
        return true;
    }

    IEnumerator RespectBanner()
    {
        yield return new WaitForSeconds(popups.lifetime);
        popups.Banner("RESPECT!", Color.yellow);
    }

    void StartEnemyTurn()
    {
        state = BattleState.EnemyTurn;
        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        enemy.offBalance = false; 
        yield return new WaitForSeconds(1f);                       
        Say(enemy.displayName + " is winding up...  (" + dodgeKey + " dodge / " + parryKey + " parry when he flashes!)");
        float windup = Random.Range(0.6f, 1.2f);
        bool flinched = false;
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            if (Keyboard.current[dodgeKey].wasPressedThisFrame || Keyboard.current[parryKey].wasPressedThisFrame) flinched = true;
            yield return null;
        }

        enemy.Flash();
        float damage = enemyDamage;
        string result = enemy.displayName + " lunges! -" + enemyDamage + " Courage ";

        if (flinched)
        {
            PopAt("FLINCH", Color.grey, dog.transform);
            result = "You flinched too early! -" + enemyDamage + " Courage ";
        }
        else
        {
            t = 0f;
            while(t < dodgeWindow)
            {
                t += Time.deltaTime;
                if (Keyboard.current[parryKey].wasPressedThisFrame)          
                {
                    if (t <= parryWindow)
                    {
                        damage = 0f;
                        enemy.TakeHit(MoveKind.None, parryCounter);
                        enemy.offBalance = true;
                        PopAt("PARRY!", Color.cyan, dog.transform, 1.6f);                  
                        PopAt("-" + parryCounter, Color.white, enemy.transform);
                        result = "PARRY! " + enemy.displayName + " stumbles back!";
                    }
                    else
                    {
                        PopAt("MISS", Color.grey, dog.transform);
                        result = "Parry missed! -" + enemyDamage + " Courage";   
                    }
                    break;
                }
                if (Keyboard.current[dodgeKey].wasPressedThisFrame)          
                {
                    damage = 0f;
                    PopAt("DODGE", Color.white, dog.transform, 1.2f);
                    result = "Dodged!";
                    break;
                }
                yield return null;
            }
        }

        courage -= damage;
        if (damage > 0f) PopAt("-" + damage, Color.red, dog.transform, 1.3f);
        enemy.ShowMood();
        Say(result);
        RefreshUI();
        if (CheckWin()) yield break;
        yield return new WaitForSeconds(0.8f);

        enemy.AdvanceMood();
        if (enemy.offBalance) enemy.ShowOffBalance();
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

    void PopAt(string text, Color color, Transform who, float size = 1f)
    {
        popups.Pop(text, color, who.position + Vector3.up * 1.5f, size);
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
