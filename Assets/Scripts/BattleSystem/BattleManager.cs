using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum BattleState { Idle, PlayerTurn, Acting, EnemyTurn, Won, Lost }

public class BattleManager : MonoBehaviour
{
    public BattleOpponent enemy;
    public DogMovement dog;
    public DogAnimation dogAnim;                          // ★ NEW: Shebu's animations (on Dog Player)
    public BattleCamera battleCamera;
    public float maxCourage = 10f;
    public float courage;
    public BattleState state;
    public float packHowlPower = 5f;
    public float standoffDistance = 3.5f;                 // ★ NEW: how close Shebu stands to the enemy

    [Header("Timed Press")]
    public float timingDuration = 0.9f;
    public float sweetSpot = 0.8f;
    public float timingBonusPower = 1.5f;

    [Header("Dodge / Parry")]
    public float enemyDamage = 2f;
    public float dodgeWindow = 0.4f;
    public float parryWindow = 0.15f;
    public float parryCounter = 1f;
    public Key dodgeKey = Key.Space;
    public Key parryKey = Key.F;

    [Header("UI")]
    public GameObject battleUI;
    public TMP_Text enemyText;
    public TMP_Text courageText;
    public TMP_Text messageText;
    public Slider hostilityBar;
    public Slider courageBar;
    public Slider timingBar;
    public BattlePopups popups;

    bool usedOneMore;
    float timingBonus = 1f;

    void Start()
    {
        state = BattleState.Idle;
        battleUI.SetActive(false);
    }

    void Update()
    {
        if (state != BattleState.PlayerTurn) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f);
        else if (Keyboard.current.digit5Key.wasPressedThisFrame && enemy.offBalance) PackHowl();
    }

    public void StartBattle()
    {
        enemy.ResetForBattle();
        courage = maxCourage;
        usedOneMore = false;
        state = BattleState.PlayerTurn;
        dog.enabled = false;
        dogAnim.inBattle = true;                          // ★ NEW: the battle controls Shebu's animations now
        dogAnim.PlayOnce("Idle");                         // ★ NEW
        MoveToStandoff();                                 // ★ NEW: stand close to the enemy (BEFORE the camera)
        battleCamera.Begin(dog.transform, enemy.transform);
        battleCamera.thinking = true;
        battleUI.SetActive(true);
        timingBar.gameObject.SetActive(false);
        RefreshUI();
        Say("A standoff begins! Your turn.");
    }

    // ★ NEW: put Shebu at a fixed distance in front of the enemy, facing it
    void MoveToStandoff()
    {
        Vector3 fromEnemy = dog.transform.position - enemy.transform.position;
        fromEnemy.y = 0f;
        Vector3 spot = enemy.transform.position + fromEnemy.normalized * standoffDistance;
        spot.y = dog.transform.position.y;

        CharacterController cc = dog.GetComponent<CharacterController>();
        cc.enabled = false;                               // a CharacterController blocks teleporting
        dog.transform.position = spot;
        cc.enabled = true;

        Vector3 look = enemy.transform.position - spot;
        look.y = 0f;
        dog.transform.rotation = Quaternion.LookRotation(look);
    }

    // ★ NEW: which animation each move uses
    string MoveAnim(MoveKind kind)
    {
        if (kind == MoveKind.Loud) return "Bark";
        if (kind == MoveKind.Firm) return "HoldGround";
        return "PlayBow";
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

        dogAnim.PlayOnce(MoveAnim(kind));                 // ★ NEW: Shebu does the move
        yield return new WaitForSeconds(0.3f);            // ★ NEW: wait for the moment it "lands"

        float multiplier = BattleRules.Multiplier(kind, enemy.mood);
        float before = enemy.hostility;
        enemy.TakeHit(kind, power * timingBonus);
        enemy.PlayAnim("Hurt");                           // ★ NEW: Brutus reacts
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
        yield return new WaitForSeconds(0.6f);
        dogAnim.PlayOnce("Idle");                         // ★ NEW: Shebu goes back to his stance

        if (CheckWin()) yield break;

        if (multiplier == 2f && !usedOneMore)
        {
            usedOneMore = true;
            enemy.offBalance = true;
            enemy.ShowOffBalance();                       // plays Stagger now
            popups.Banner("1 MORE!", Color.yellow);
            battleCamera.thinking = true;
            state = BattleState.PlayerTurn;
            Say(enemy.displayName + " is OFF BALANCE! ONE MORE!  (5 = Pack Howl)");
            yield break;
        }

        enemy.ShowMood();                                 // ★ NEW: back to his mood stance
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
        StartCoroutine(DoPackHowl());                     // ★ CHANGED: now a coroutine so the howl can play first
    }

    // ★ NEW coroutine (the old PackHowl code moved in here, plus animations)
    IEnumerator DoPackHowl()
    {
        state = BattleState.Acting;
        battleCamera.thinking = false;
        enemy.offBalance = false;
        dogAnim.PlayOnce("Howl");                         // ★ NEW
        popups.Banner("PACK HOWL!", new Color(1f, 0.55f, 0.1f));
        yield return new WaitForSeconds(0.5f);            // ★ NEW: let the howl build up

        float before = enemy.hostility;
        enemy.TakeHit(MoveKind.None, packHowlPower);
        enemy.PlayAnim("Hurt");                           // ★ NEW
        PopAt("-" + (before - enemy.hostility), Color.white, enemy.transform, 1.4f);
        RefreshUI();
        Say("PACK HOWL! " + enemy.displayName + " is shaken!");
        yield return new WaitForSeconds(0.6f);
        dogAnim.PlayOnce("Idle");                         // ★ NEW

        if (CheckWin()) yield break;
        enemy.ShowMood();                                 // ★ NEW
        StartEnemyTurn();
    }

    bool CheckWin()
    {
        if (!enemy.respected) return false;

        state = BattleState.Won;
        enemy.PlayAnim("Respect");                        // ★ NEW: Brutus lies down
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
        bool lunged = false;                              // ★ NEW
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            // ★ NEW: start the Lunge so its pounce lines up with the flash (the crouch takes ~0.55 s)
            if (!lunged && t >= windup - 0.55f)
            {
                enemy.PlayAnim("Lunge");
                lunged = true;
            }
            if (Keyboard.current[dodgeKey].wasPressedThisFrame || Keyboard.current[parryKey].wasPressedThisFrame) flinched = true;
            yield return null;
        }

        enemy.Flash();
        float damage = enemyDamage;
        string result = enemy.displayName + " lunges! -" + enemyDamage + " Courage";

        if (flinched)
        {
            PopAt("FLINCH", Color.grey, dog.transform);
            result = "You flinched too early! -" + enemyDamage + " Courage";
        }
        else
        {
            t = 0f;
            while (t < dodgeWindow)
            {
                t += Time.deltaTime;
                if (Keyboard.current[parryKey].wasPressedThisFrame)
                {
                    if (t <= parryWindow)
                    {
                        damage = 0f;
                        enemy.TakeHit(MoveKind.None, parryCounter);
                        enemy.offBalance = true;
                        dogAnim.PlayOnce("Parry");                                     // ★ NEW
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
                    dogAnim.PlayOnce("Dodge");                                         // ★ NEW
                    PopAt("DODGE", Color.white, dog.transform, 1.2f);
                    result = "Dodged!";
                    break;
                }
                yield return null;
            }
        }

        enemy.RestoreColors();                            // ★ NEW: the flash ends with the window
        courage -= damage;
        if (damage > 0f)
        {
            dogAnim.PlayOnce("Hurt");                                                  // ★ NEW
            PopAt("-" + damage, Color.red, dog.transform, 1.3f);
        }
        Say(result);
        RefreshUI();
        if (CheckWin()) yield break;
        yield return new WaitForSeconds(0.8f);

        dogAnim.PlayOnce("Idle");                                                      // ★ NEW
        enemy.AdvanceMood();                              // plays the new mood stance
        if (enemy.offBalance) enemy.ShowOffBalance();     // plays Stagger after a parry
        RefreshUI();

        if (courage <= 0f)
        {
            courage = 0f;
            state = BattleState.Lost;
            Say("You back away... Try again, or find another way.");
            StartCoroutine(EndBattle());
            yield break;
        }

        usedOneMore = false;
        battleCamera.thinking = true;
        state = BattleState.PlayerTurn;
        Say("Your turn. " + enemy.displayName + " looks " + enemy.mood + ".");
    }

    IEnumerator EndBattle()
    {
        yield return new WaitForSeconds(2f);
        battleUI.SetActive(false);
        battleCamera.End();
        dog.enabled = true;
        dogAnim.inBattle = false;                         // ★ NEW: walking animations take over again
        state = BattleState.Idle;
    }

    void PopAt(string text, Color color, Transform who, float size = 1f)
    {
        popups.Pop(text, color, who.position + Vector3.up * 1.5f, size);
    }

    void RefreshUI()
    {
        string status = enemy.offBalance ? "  OFF BALANCE" : "";
        enemyText.text = enemy.displayName + "  " + enemy.mood.ToString().ToUpper() + status;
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
