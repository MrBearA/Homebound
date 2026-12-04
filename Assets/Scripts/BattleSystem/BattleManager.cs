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
    public DogAnimation dogAnim;                          
    public BattleCamera battleCamera;
    public float maxCourage = 10f;
    public float courage;
    public BattleState state;
    public float packHowlPower = 5f;
    public float standoffDistance = 3.5f;  
    public Transform standoffPoint; 
    public GameObject blocker;     
    public float walkInSpeed = 1.5f;
    public float maxEnergy = 6f;
    public float energy;
    public float energyRegen = 2f;  
    public float parryEnergyGain = 1f;  
    public bool tutorial = true;

    [Header("Milo")]                        // ★ NEW
    public MiloFollow milo;                 // ★ NEW: joins the battle once he's been helped
    public Transform miloSpot;              // ★ NEW: beside and a bit behind Shebu's standoff point
    public float miloCourageBonus = 4f;     // ★ NEW: extra max Courage while Milo is in the battle
    public GameObject miloMoveRow;          // ★ NEW: the "6 Street Smarts" row, shown only with Milo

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
    public float attackRange = 2.2f;  
    public float approachTime = 0.6f;
    public float returnTime = 0.5f;

    [Header("Stagger")]                    // ★ NEW
    public float weakStagger = 40f;        // ★ NEW: weakness hit
    public float normalStagger = 15f;      // ★ NEW: normal hit
    public float resistStagger = 5f;       // ★ NEW: resisted hit
    public float niceStagger = 10f;        // ★ NEW: extra for NICE timing
    public float parryStagger = 30f;       // ★ NEW: successful parry
    public float staggerDecay = 10f;       // ★ NEW: drains after each enemy turn

    [Header("UI")]
    public GameObject battleUI;
    public TMP_Text enemyText;
    public TMP_Text courageText;
    public TMP_Text messageText;
    public Slider hostilityBar;
    public Slider courageBar;
    public Slider timingBar;
    public BattlePopups popups;
    public Slider energyBar;
    public Slider staggerBar;               // ★ NEW
    public TMP_Text energyText;
    public GameObject movePanel;
    public GameObject tutorialOverlay;
    public TMP_Text tutorialText;

    bool moodKnown; 
    bool usedOneMore;
    int tutorialStep;
    float timingBonus = 1f;
    float baseMaxCourage;                   // ★ NEW: maxCourage without Milo, so the bonus never stacks
    bool miloInBattle;                      // ★ NEW

    void Start()
    {
        state = BattleState.Idle;
        battleUI.SetActive(false);
        baseMaxCourage = maxCourage;        // ★ NEW
        if (miloMoveRow != null) miloMoveRow.SetActive(false); // ★ NEW
    }

    void Update()
    {
        if (state != BattleState.PlayerTurn) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f,2f);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f,1f);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f,3f);
        else if (Keyboard.current.digit4Key.wasPressedThisFrame) Sniff();
        else if (Keyboard.current.digit5Key.wasPressedThisFrame && enemy.offBalance) PackHowl();
    }

    public void StartBattle()
    {
        enemy.ResetForBattle();
        miloInBattle = GameState.miloHelped && milo != null && milo.gameObject.activeInHierarchy; // ★ NEW
        maxCourage = baseMaxCourage + (miloInBattle ? miloCourageBonus : 0f);                     // ★ NEW
        if (miloMoveRow != null) miloMoveRow.SetActive(miloInBattle);                             // ★ NEW
        if (miloInBattle) milo.JoinBattle(MiloSpot(), enemy.transform);                           // ★ NEW
        courage = maxCourage;
        energy = maxEnergy;
        moodKnown = false;
        usedOneMore = false;
        state = BattleState.Acting;
        dog.enabled = false;
        dogAnim.inBattle = true;
        battleCamera.thinking = false;                     
        StartCoroutine(WalkToStandoff());                  
    }

    IEnumerator WalkToStandoff()
    {
        Vector3 fromEnemy = dog.transform.position - enemy.transform.position;
        fromEnemy.y = 0f;
        Vector3 spot = enemy.transform.position + fromEnemy.normalized * standoffDistance;
        if (standoffPoint != null) spot = standoffPoint.position;
        spot.y = dog.transform.position.y;

        Vector3 back = spot - enemy.transform.position;
        back.y = 0f;                                       
        enemy.transform.rotation = Quaternion.LookRotation(back);

        CharacterController cc = dog.GetComponent<CharacterController>();
        dogAnim.PlayOnce("Walk");
        float t = 0f;
        while (t < 3f)                                     
        {
            Vector3 toSpot = spot - dog.transform.position;
            toSpot.y = 0f;
            if (toSpot.magnitude < 0.1f) break;            // close enough: arrived
            dog.transform.rotation = Quaternion.Slerp(dog.transform.rotation, Quaternion.LookRotation(toSpot), 10f * Time.deltaTime);
            cc.Move(toSpot.normalized * Mathf.Min(walkInSpeed * Time.deltaTime, toSpot.magnitude));
            t += Time.deltaTime;
            yield return null;
        }
        cc.Move(Vector3.zero); //★fix 

        Vector3 look = enemy.transform.position - dog.transform.position;   
        look.y = 0f;
        Quaternion faceEnemy = Quaternion.LookRotation(look);
        dogAnim.PlayOnce("Idle");
        for (float f = 0f; f < 0.3f; f += Time.deltaTime)
        {
            dog.transform.rotation = Quaternion.Slerp(dog.transform.rotation, faceEnemy, 12f * Time.deltaTime);
            yield return null;
        }
        dog.transform.rotation = faceEnemy;

        battleCamera.Begin(dog.transform, enemy.transform);
        battleCamera.thinking = true;                      
        battleUI.SetActive(true);
        timingBar.gameObject.SetActive(false);
        RefreshUI();
        Say("A standoff begins! Your turn.");
        state = BattleState.PlayerTurn;
        yield return StartCoroutine(Tutorial(0, movePanel, "Press 4 to Sniff first. It's free and shows " + enemy.displayName + "'s mood."));
        yield return StartCoroutine(Tutorial(1, energyBar.gameObject, "Moves cost Energy. +2 every turn, +1 for a parry."));
    }

    // ★ NEW: where Milo stands. Uses miloSpot; if it's empty, beside and behind Shebu's spot.
    Vector3 MiloSpot()                                                         // ★ NEW
    {                                                                          // ★ NEW
        if (miloSpot != null) return miloSpot.position;                        // ★ NEW
        Vector3 fromEnemy = dog.transform.position - enemy.transform.position; // ★ NEW
        fromEnemy.y = 0f;                                                      // ★ NEW
        Vector3 spot = enemy.transform.position + fromEnemy.normalized * standoffDistance; // ★ NEW
        if (standoffPoint != null) spot = standoffPoint.position;              // ★ NEW
        Vector3 back = spot - enemy.transform.position;                        // ★ NEW
        back.y = 0f;                                                           // ★ NEW
        back.Normalize();                                                      // ★ NEW
        Vector3 side = Vector3.Cross(Vector3.up, back);                        // ★ NEW
        return spot + side * 1.3f + back * 0.8f;                               // ★ NEW
    }                                                                          // ★ NEW

    string MoveAnim(MoveKind kind)
    {
        if (kind == MoveKind.Loud) return "Bark";
        if (kind == MoveKind.Firm) return "HoldGround";
        return "PlayBow";
    }
    
    string MoveKey(MoveKind kind)
    {
        if(kind == MoveKind.Loud) return "1";
        if(kind == MoveKind.Firm) return "2";
        return "3";
    }

    void PlayerMove(MoveKind kind, float power, float cost)
    {
        if (energy < cost)
        {
            Say("Not enough energy! Wait for it to recharge.");
            return;
        }
        energy -= cost;
        RefreshUI();
        StartCoroutine(DoMove(kind, power));
    }

    IEnumerator DoMove(MoveKind kind, float power)
    {
        state = BattleState.Acting;
        battleCamera.thinking = false;
        Say(kind + "!  Press E when the bar is almost full!");
        battleCamera.FocusDog();

        yield return StartCoroutine(TimedPress());

        dogAnim.PlayOnce(MoveAnim(kind));                
        yield return new WaitForSeconds(0.3f);            

        float multiplier = BattleRules.Multiplier(kind, enemy.mood);
        float before = enemy.hostility;
        enemy.TakeHit(kind, power * timingBonus);
        enemy.PlayAnim("Hurt");
        battleCamera.FocusEnemy();
        float dealt = before - enemy.hostility;
        PopAt("-" + dealt, Color.white, enemy.transform, dealt >= 4f ? 1.5f : 1f);

        float staggerAmount = normalStagger;                        // ★ NEW
        if (multiplier == 2f) staggerAmount = weakStagger;          // ★ NEW
        else if (multiplier == 0.5f) staggerAmount = resistStagger; // ★ NEW
        if (timingBonus > 1f) staggerAmount += niceStagger;         // ★ NEW
        bool staggered = enemy.AddStagger(staggerAmount);           // ★ NEW
        RefreshUI();

        if (multiplier == 2f)
        {
            PopAt("WEAK!", Color.yellow, enemy.transform, 1.6f);
            battleCamera.Shake(0.7f);
            Say("Weakness! " + enemy.displayName + " flinches!");
        }
        else if (multiplier == 0.5f)
        {
            PopAt("RESIST", Color.grey, enemy.transform, 1.2f);
            Say("Resisted... " + enemy.displayName + " shrugs it off.");
        }
        yield return new WaitForSeconds(0.6f);
        dogAnim.PlayOnce("Idle"); 
        battleCamera.Home();                        

        if (CheckWin()) yield break;

        if (staggered && !usedOneMore)                    // ★ CHANGED: a full stagger bar gives One More, not a weakness hit alone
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

        enemy.ShowMood();                                 
        StartEnemyTurn();
    }

    IEnumerator TimedPress()
    {
        timingBonus = 1f;
        timingBar.gameObject.SetActive(true);
        yield return StartCoroutine(Tutorial(2, timingBar.gameObject, "Press E near the end of the bar: +50% power."));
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
        StartCoroutine(DoPackHowl());                     
    }

    
    IEnumerator DoPackHowl()
    {
        state = BattleState.Acting;
        battleCamera.thinking = false;
        enemy.offBalance = false;
        dogAnim.PlayOnce("Howl"); 
        battleCamera.FocusDog();                        
        popups.Banner("PACK HOWL!", new Color(1f, 0.55f, 0.1f));
        yield return new WaitForSeconds(0.5f);           

        float before = enemy.hostility;
        enemy.TakeHit(MoveKind.None, packHowlPower);
        enemy.PlayAnim("Hurt");
        battleCamera.FocusEnemy(); 
        battleCamera.Shake(1f);                           
        PopAt("-" + (before - enemy.hostility), Color.white, enemy.transform, 1.4f);
        RefreshUI();
        Say("PACK HOWL! " + enemy.displayName + " is shaken!");
        yield return new WaitForSeconds(0.6f);
        dogAnim.PlayOnce("Idle");
        battleCamera.Home();                         

        if (CheckWin()) yield break;
        enemy.ShowMood();                                 
        StartEnemyTurn(); 
    }

    bool CheckWin()
    {
        if (!enemy.respected) return false;
        bool close = Vector3.Distance(dog.transform.position, enemy.transform.position) < standoffDistance - 0.5f;
        battleCamera.WinShot(close); 
        state = BattleState.Won;
        enemy.PlayAnim("Respect");                        
        StartCoroutine(RespectBanner());
        Say(enemy.displayName + " respects you!");
        StartCoroutine(EndBattle());
        StartCoroutine(AfterWin());
        return true;
    }

    IEnumerator AfterWin()                                        
    {
        yield return new WaitForSeconds(2.5f);
        dog.enabled = false;                              
        yield return SceneFader.FadeOut("", enemy.displayName + " steps aside and wanders off to find something to eat.");
        yield return new WaitForSeconds(2f);
        enemy.gameObject.SetActive(false);
        if (blocker != null) blocker.SetActive(false);
        yield return SceneFader.FadeIn();
        dog.enabled = true;                                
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
        Say(enemy.displayName + " is winding up!   " + dodgeKey + " = dodge   " + parryKey + " = parry");
        yield return StartCoroutine(Tutorial(3, messageText.gameObject, enemy.displayName + " will lunge! Space = dodge. F = parry: hits back, +1 Energy."));

        float windup = Random.Range(0.6f, 1.2f);
        battleCamera.FocusDefend();
        Vector3 enemyHome = enemy.transform.position;
        Vector3 fromDog = enemyHome - dog.transform.position;
        fromDog.y = 0f;
        Vector3 attackSpot = dog.transform.position + fromDog.normalized * attackRange;
        attackSpot.y = enemyHome.y;
        enemy.PlayAnim("Walking");
        yield return enemy.DashTo(attackSpot, approachTime);
        enemy.ShowMood();
        bool flinched = false;
        bool lunged = false;                              
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
           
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
                        if (enemy.AddStagger(parryStagger)) enemy.offBalance = true; // ★ CHANGED: a parry fills the stagger bar
                        energy = Mathf.Min(energy + parryEnergyGain, maxEnergy);
                        dogAnim.PlayOnce("Parry");            
                        PopAt("PARRY!", Color.cyan, dog.transform, 1.6f);
                        PopAt("-" + parryCounter, Color.white, enemy.transform);
                        result = "PARRY! " + enemy.displayName + " stumbles back!";
                        battleCamera.FocusDefend();
                        battleCamera.Shake(1f);
                        StartCoroutine(battleCamera.SlowMo(0.3f, 0.4f)); 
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
                    dogAnim.PlayOnce("Dodge");                                        
                    PopAt("DODGE", Color.white, dog.transform, 1.2f);
                    result = "Dodged!";
                    break;
                }
                yield return null;
            }
        }

        enemy.RestoreColors();                            
        courage -= damage;
        if (damage > 0f)
        {
            dogAnim.PlayOnce("Hurt");  
            battleCamera.Shake(0.5f);                                                
            PopAt("-" + damage, Color.red, dog.transform, 1.3f);
        }
        Say(result);
        RefreshUI();
        if (CheckWin()) yield break;
        yield return new WaitForSeconds(0.8f);

        dogAnim.PlayOnce("Idle"); 
        battleCamera.Home();
        enemy.PlayAnim("Walking");
        Vector3 toHome = enemyHome - enemy.transform.position;
        toHome.y = 0f;
        enemy.transform.rotation = Quaternion.LookRotation(toHome);  
        yield return enemy.DashTo(enemyHome, returnTime);                                                     
        enemy.AdvanceMood();
        moodKnown = false;                          
        if (enemy.offBalance) enemy.ShowOffBalance();    
        RefreshUI();
        Vector3 toDog = dog.transform.position - enemy.transform.position; 
        toDog.y = 0f;
        enemy.transform.rotation = Quaternion.LookRotation(toDog);  

        if (courage <= 0f)
        {
            courage = 0f;
            state = BattleState.Lost;
            Say("You back away... Try again, or find another way.");
            StartCoroutine(EndBattle());
            yield break;
        }

        usedOneMore = false;
        enemy.stagger = Mathf.Max(enemy.stagger - staggerDecay, 0f); // ★ NEW: stagger drains a bit each round
        energy = Mathf.Min(energy + energyRegen, maxEnergy); // ★ NEW: increase energy regen each turn, up to 4
        RefreshUI();                                          // ★ NEW: show the drained stagger bar
        battleCamera.thinking = true;
        state = BattleState.PlayerTurn;
        Say("Your turn. " + enemy.displayName + "'s mood changed. (4 = Sniff)"); 
    }

    IEnumerator EndBattle()
    {
        yield return new WaitForSeconds(2f);
        battleUI.SetActive(false);
        battleCamera.End();
        if (state != BattleState.Won) dog.enabled = true;
        dogAnim.inBattle = false;                         
        state = BattleState.Idle;
    }

    void PopAt(string text, Color color, Transform who, float size = 1f)
    {
        popups.Pop(text, color, who.position + Vector3.up * 1.5f, size);
    }

    void RefreshUI()
    {
        string status = enemy.offBalance ? "  OFF BALANCE" : "";
        string moodText = moodKnown ? enemy.mood.ToString().ToUpper() : "???";
        enemyText.text = enemy.displayName + "  " + moodText + status;
        hostilityBar.value = enemy.hostility / enemy.maxHostility;
        courageText.text = "Courage " + courage + " / " + maxCourage;
        courageBar.value = courage / maxCourage;
        energyText.text = "Energy " + energy + " / " + maxEnergy;
        energyBar.value = energy / maxEnergy;
        staggerBar.value = enemy.stagger / enemy.maxStagger;  // ★ NEW
    }

    void Say(string message)
    {
        messageText.text = message;
        Debug.Log(message);
    }

    IEnumerator Tutorial(int step, GameObject target, string message)
    {
        if (!tutorial || tutorialStep != step) yield break;
        BattleState before = state;
        state = BattleState.Acting;
        Time.timeScale = 0f;
        Canvas spot = target.AddComponent<Canvas>();
        spot.overrideSorting = true;
        spot.sortingOrder = 20;
        tutorialText.text = message + "\n\n[Enter] to continue.";
        tutorialOverlay.SetActive(true);
        yield return null;
        while (!Keyboard.current.enterKey.wasPressedThisFrame) yield return null;
        tutorialOverlay.SetActive(false);
        Destroy(spot);
        Time.timeScale = 1f;
        state = before;
        tutorialStep++;
    }

    void Sniff()
    {
        if (moodKnown)
        {
            Say("You already know the enemy's mood. Use the appropriate move to exploit it!");
            return;
        }
        moodKnown = true;
        MoveKind weak = BattleRules.WeakTo(enemy.mood);
        PopAt(enemy.mood.ToString().ToUpper(), Color.green, enemy.transform, 1.3f);
        Say("You sniff the air... " + enemy.displayName + " smells " + enemy.mood + ": Weak to " + weak + " (" + MoveKey(weak) + ")!");
        RefreshUI();
    }
}
