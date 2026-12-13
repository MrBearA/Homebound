using System.Collections;
using System.Collections.Generic;                    // ★ NEW: turn order list
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum BattleState { Idle, PlayerTurn, Acting, EnemyTurn, Won, Lost }
public enum Actor { Shebu, Milo, Brutus }            // ★ NEW: whose turn it is (Shebu = the player dog)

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
    public Transform miloSpot;              // ★ CHANGED: only picks Milo's side now (left/right of Shebu); the distance comes from below
    public float miloSideDistance = 2f;     // ★ NEW: Milo stands this far to Shebu's side, clear of his close-ups
    public float miloBackDistance = 0.5f;   // ★ NEW: and this much further back
    public float miloCourageBonus = 4f;     // ★ NEW: extra max Courage while Milo is in the battle
    public float snarlPower = 2f;           // ★ NEW: Milo 1 Snarl (Loud)
    public float snarlCost = 2f;            // ★ NEW
    public float streetSmartsCost = 1f;     // ★ NEW: Milo 2 Street Smarts (Firm guard: next hit halved)
    public float tailWagPower = 2f;         // ★ NEW: Milo 3 Tail Wag (Gentle)
    public float tailWagCost = 2f;          // ★ NEW
    // ★ CHANGED: miloMoveRow (the old key-6 row) removed; the move panel now switches to Milo's moves on his turn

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

    [Header("Brutus's target")]                                // ★ NEW
    [Range(0f, 1f)] public float shebuTargetChance = 0.6f;     // ★ NEW: chance Brutus goes for Shebu; the rest goes to Milo (when he's in the battle)
    public Color targetColor = new Color(1f, 0.2f, 0.15f);     // ★ NEW: the ring and "!" over the dog he's after
    public float targetRingRadius = 0.55f;                     // ★ NEW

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
    public TMP_Text moveText;               // ★ NEW: the move list in MovePanel; shows the acting member's name and moves
    public TurnOrderBar turnBar;            // ★ NEW: diamond portraits at the top centre
    public GameObject menuSpot;             // ★ NEW: the battle menu's command list; when set, the tutorial points here instead of movePanel

    [Header("Sounds")]              // ★ NEW
    public AudioClip barkSound;     // ★ NEW
    public AudioClip growlSound;    // ★ NEW
    public AudioClip hitSound;      // ★ NEW
    public AudioClip dodgeSound;    // ★ NEW
    public AudioClip parrySound;    // ★ NEW
    public AudioClip winSound;      // ★ NEW
    public AudioClip battleMusic;   // ★ NEW
    AudioClip sceneSong;            // ★ NEW: the song to go back to after the fight

    bool moodKnown; 
    bool usedOneMore;
    int tutorialStep;
    float timingBonus = 1f;
    float baseMaxCourage;                   // ★ NEW: maxCourage without Milo, so the bonus never stacks
    bool miloInBattle;                      // ★ NEW
    bool miloGuarding;                      // ★ NEW: Street Smarts is up, Milo takes half of the next hit
    Actor current = Actor.Shebu;            // ★ NEW: whose turn it is
    bool miloTutorialDone;                  // ★ NEW: the "Milo's turn!" tutorial step shows once
    bool targetIsMilo;                      // ★ NEW: who Brutus attacks this turn
    LineRenderer targetRing;                // ★ NEW: red ring on the floor under the target

    // ★ NEW: Shebu's move costs (same numbers as before, now in one place)
    public const float BarkCost = 2f;        // ★ NEW
    public const float HoldGroundCost = 1f;  // ★ NEW
    public const float PlayBowCost = 3f;     // ★ NEW

    // ★ NEW: read-only info for the battle menu
    public bool IsPlayerTurn => state == BattleState.PlayerTurn;          // ★ NEW: the menu only shows now
    public Actor CurrentActor => current;                                 // ★ NEW: Shebu or Milo
    public bool OffBalance => enemy != null && enemy.offBalance;          // ★ NEW: Pack Howl is open
    public bool MiloInBattle => miloInBattle;                             // ★ NEW
    public bool MoodKnown => moodKnown;                                   // ★ NEW: Sniff already used this turn
    public GameObject TutorialTarget { get; private set; }                // ★ NEW: what the tutorial spotlight is on (null = no tutorial)

    // ★ NEW: one method per move, for the battle menu. Each does exactly what its number key does.
    public void UseBark()         { if (CanAct(Actor.Shebu)) PlayerMove(MoveKind.Loud, 2f, BarkCost); }             // ★ NEW: key 1
    public void UseHoldGround()   { if (CanAct(Actor.Shebu)) PlayerMove(MoveKind.Firm, 2f, HoldGroundCost); }       // ★ NEW: key 2
    public void UsePlayBow()      { if (CanAct(Actor.Shebu)) PlayerMove(MoveKind.Gentle, 3f, PlayBowCost); }        // ★ NEW: key 3
    public void UseSniff()        { if (CanAct(Actor.Shebu)) Sniff(); }                                             // ★ NEW: key 4
    public void UseSnarl()        { if (CanAct(Actor.Milo)) PlayerMove(MoveKind.Loud, snarlPower, snarlCost); }     // ★ NEW: Milo key 1
    public void UseStreetSmarts() { if (CanAct(Actor.Milo)) StreetSmarts(); }                                       // ★ NEW: Milo key 2
    public void UseTailWag()      { if (CanAct(Actor.Milo)) PlayerMove(MoveKind.Gentle, tailWagPower, tailWagCost); } // ★ NEW: Milo key 3
    public void UsePass()         { if (CanAct(Actor.Milo)) StartCoroutine(Pass()); }                               // ★ NEW: Milo key 4
    public void UsePackHowl()     { if (state == BattleState.PlayerTurn && enemy.offBalance) PackHowl(); }          // ★ NEW: key 5

    bool CanAct(Actor who)                                                // ★ NEW: only on the player's turn, only for the dog whose turn it is
    {                                                                     // ★ NEW
        return state == BattleState.PlayerTurn && current == who;         // ★ NEW
    }                                                                     // ★ NEW

    void Start()
    {
        state = BattleState.Idle;
        battleUI.SetActive(false);
        baseMaxCourage = maxCourage;        // ★ NEW
    }

    void Update()
    {
        if (state != BattleState.PlayerTurn) return;

        if (Keyboard.current.digit5Key.wasPressedThisFrame && enemy.offBalance) PackHowl(); // ★ CHANGED: any party member can howl
        else if (current == Actor.Milo)                                                     // ★ NEW: Milo's own moves
        {                                                                                   // ★ NEW
            if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, snarlPower, snarlCost);         // ★ NEW: Snarl
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) StreetSmarts();                                      // ★ CHANGED: was key 6
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, tailWagPower, tailWagCost); // ★ NEW: Tail Wag
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) StartCoroutine(Pass());                              // ★ NEW
        }                                                                                   // ★ NEW
        else if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f, BarkCost);         // ★ CHANGED: cost from the constant (same value)
        else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f, HoldGroundCost);   // ★ CHANGED
        else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f, PlayBowCost);    // ★ CHANGED
        else if (Keyboard.current.digit4Key.wasPressedThisFrame) Sniff();
    }

    public void StartBattle()
    {
        enemy.ResetForBattle();
        miloInBattle = GameState.miloHelped && milo != null && milo.gameObject.activeInHierarchy; // ★ NEW
        maxCourage = baseMaxCourage + (miloInBattle ? miloCourageBonus : 0f);                     // ★ NEW
        if (miloInBattle) milo.JoinBattle(MiloSpot(), enemy.transform);                           // ★ NEW
        courage = maxCourage;
        energy = maxEnergy;
        moodKnown = false;
        usedOneMore = false;
        miloGuarding = false;               // ★ NEW
        sceneSong = SoundManager.CurrentMusic();   // ★ NEW
        SoundManager.PlayMusic(battleMusic);       // ★ NEW
        current = Actor.Shebu;              // ★ NEW: Shebu always opens the round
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
        while (miloInBattle && milo.RunningToBattle) yield return null; // ★ NEW: wait for Milo to reach his spot

        battleCamera.SetAlly(miloInBattle ? milo.transform : null); // ★ NEW: the cameras frame Milo too and stay on the other side of him
        battleCamera.Begin(dog.transform, enemy.transform);
        battleCamera.thinking = true;                      
        battleUI.SetActive(true);
        timingBar.gameObject.SetActive(false);
        RefreshUI();
        RefreshTurnBar(false);                             // ★ NEW
        Say("A standoff begins! Your turn.");
        state = BattleState.PlayerTurn;
        string sniffTip = menuSpot != null                                                                     // ★ NEW
            ? "Use SNIFF first: press R (or W/S + Enter). It's free and shows " + enemy.displayName + "'s mood." // ★ NEW: the battle menu
            : "Press 4 to Sniff first. It's free and shows " + enemy.displayName + "'s mood.";                  // ★ NEW: scenes without the menu
        yield return StartCoroutine(Tutorial(0, MovesTarget(), sniffTip));                                     // ★ CHANGED: points at the menu when there is one
        yield return StartCoroutine(Tutorial(1, energyBar.gameObject, "Moves cost Energy. +2 every turn, +1 for a parry."));
    }

    // ★ CHANGED: where Milo stands: about 2 m to the side of Shebu's spot (miloSpot picks the side), pulled in if a wall is closer.
    Vector3 MiloSpot()                                                         // ★ NEW
    {                                                                          // ★ NEW
        Vector3 fromEnemy = dog.transform.position - enemy.transform.position; // ★ NEW
        fromEnemy.y = 0f;                                                      // ★ NEW
        Vector3 spot = enemy.transform.position + fromEnemy.normalized * standoffDistance; // ★ NEW
        if (standoffPoint != null) spot = standoffPoint.position;              // ★ NEW
        Vector3 back = spot - enemy.transform.position;                        // ★ NEW
        back.y = 0f;                                                           // ★ NEW
        back.Normalize();                                                      // ★ NEW
        Vector3 side = Vector3.Cross(Vector3.up, back);                        // ★ NEW
        float sign = 1f;                                                       // ★ NEW
        if (miloSpot != null && Vector3.Dot(miloSpot.position - spot, side) < 0f) sign = -1f; // ★ NEW: the side the scene's MiloSpot is on
        float room = SideRoom(spot, side * sign);                              // ★ NEW
        float otherRoom = SideRoom(spot, -side * sign);                        // ★ NEW
        if (room < 1.2f && otherRoom > room) { sign = -sign; room = otherRoom; } // ★ NEW: a wall right there: use the other side
        float distance = Mathf.Min(miloSideDistance, room - 0.5f);             // ★ NEW: keep half a metre off the wall
        distance = Mathf.Max(distance, 0.8f);                                  // ★ NEW
        return spot + side * sign * distance + back * miloBackDistance;        // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: how much free floor there is from "spot" toward "dir" (walls only; the dogs don't count).
    float SideRoom(Vector3 spot, Vector3 dir)                                  // ★ NEW
    {                                                                          // ★ NEW
        Vector3 from = spot;                                                   // ★ NEW
        from.y = dog.transform.position.y;                                     // ★ NEW: about knee-high for a dog
        int walls = ~LayerMask.GetMask("Dogs");                                // ★ NEW
        if (Physics.SphereCast(from, 0.3f, dir, out RaycastHit hit, miloSideDistance + 1f, walls, QueryTriggerInteraction.Ignore)) // ★ NEW
            return hit.distance + 0.3f;                                        // ★ NEW
        return miloSideDistance + 1f;                                          // ★ NEW
    }                                                                          // ★ NEW

    string MoveAnim(MoveKind kind)
    {
        if (kind == MoveKind.Loud) return "Bark";
        if (kind == MoveKind.Firm) return "HoldGround";
        return "PlayBow";
    }
    
    // ★ NEW: the party member acting now, for animations, popups and the camera
    Transform ActorTransform()                                                 // ★ NEW
    {                                                                          // ★ NEW
        return current == Actor.Milo ? milo.transform : dog.transform;         // ★ NEW
    }                                                                          // ★ NEW

    void PlayActorAnim(string anim)                                            // ★ NEW
    {                                                                          // ★ NEW
        if (current == Actor.Milo) milo.PlayOnce(anim);                        // ★ NEW: Milo uses the same clips (Shebu.controller)
        else dogAnim.PlayOnce(anim);                                           // ★ NEW
    }                                                                          // ★ NEW

    void FocusActor()                                                          // ★ NEW
    {                                                                          // ★ NEW
        if (current == Actor.Milo) battleCamera.FocusAlly(milo.transform);     // ★ NEW
        else battleCamera.FocusDog();                                          // ★ NEW
    }                                                                          // ★ NEW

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
        string who = current == Actor.Milo ? "Milo: " : "";      // ★ NEW
        Say(who + kind + "!  Press E when the bar is almost full!"); // ★ CHANGED: says who is acting
        FocusActor();                                             // ★ CHANGED: camera on whoever is acting

        yield return StartCoroutine(TimedPress());

        PlayActorAnim(MoveAnim(kind));                            // ★ CHANGED: Milo plays the same Bark / PlayBow clips
        if (kind == MoveKind.Loud) SoundManager.PlaySfx(barkSound);   // ★ NEW: only Bark barks
        yield return new WaitForSeconds(0.3f);            

        float multiplier = BattleRules.Multiplier(kind, enemy.mood);
        float before = enemy.hostility;
        enemy.TakeHit(kind, power * timingBonus);
        SoundManager.PlaySfx(hitSound, 0.6f);   // ★ NEW: softer thud when our move lands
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
        PlayActorAnim("Idle");                            // ★ CHANGED
        battleCamera.Home();                        

        if (CheckWin()) yield break;

        if (staggered && !usedOneMore)                    // ★ CHANGED: a full stagger bar gives One More, not a weakness hit alone
        {
            usedOneMore = true;
            enemy.offBalance = true;
            enemy.ShowOffBalance();                       
            popups.Banner("1 MORE!", Color.yellow);
            battleCamera.thinking = true;
            state = BattleState.PlayerTurn;               // the same member acts again
            RefreshUI();                                  // ★ NEW: Pack Howl shows in the move list
            RefreshTurnBar(true);                         // ★ NEW: an extra icon for the extra turn
            Say(enemy.displayName + " is OFF BALANCE! ONE MORE!  (5 = Pack Howl)");
            yield break;
        }

        EndPartyTurn();                                   // ★ CHANGED: next party member, or Brutus
    }

    // ★ NEW: a party member is done. Shebu -> Milo (if he's in the battle) -> Brutus.
    void EndPartyTurn()                                                        // ★ NEW
    {                                                                          // ★ NEW
        if (current == Actor.Shebu && miloInBattle)                            // ★ NEW
        {                                                                      // ★ NEW
            current = Actor.Milo;                                              // ★ NEW
            if (enemy.offBalance) enemy.ShowOffBalance();                      // ★ NEW: still stumbling, Pack Howl still open
            else enemy.ShowMood();                                             // ★ NEW
            StartCoroutine(MiloTurn());                                        // ★ NEW
            return;                                                            // ★ NEW
        }                                                                      // ★ NEW
        enemy.ShowMood();                                                      // ★ NEW
        StartEnemyTurn();                                                      // ★ NEW
    }                                                                          // ★ NEW

    IEnumerator MiloTurn()                                                     // ★ NEW
    {                                                                          // ★ NEW
        battleCamera.thinking = true;                                          // ★ NEW
        state = BattleState.PlayerTurn;                                        // ★ NEW
        RefreshUI();                                                           // ★ NEW: move panel switches to Milo's moves
        RefreshTurnBar(false);                                                 // ★ NEW
        Say("Milo's turn!  1 Snarl   2 Street Smarts   3 Tail Wag   4 Pass" + (enemy.offBalance ? "   5 Pack Howl" : "")); // ★ NEW
        if (tutorial && !miloTutorialDone)                                     // ★ NEW: tutorial step, the first time only
        {                                                                      // ★ NEW
            miloTutorialDone = true;                                           // ★ NEW
            string miloTip = menuSpot != null                                                  // ★ NEW
                ? "Milo's turn! He has his own moves. E = Snarl, Q = Skills, R = Street Smarts." // ★ NEW
                : "Milo's turn! He has his own moves.";                                         // ★ NEW
            yield return StartCoroutine(ShowTutorial(MovesTarget(), miloTip));                  // ★ CHANGED: points at the menu when there is one
        }                                                                      // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: Milo's 4: he waits. Ends his turn, costs nothing.
    IEnumerator Pass()                                                         // ★ NEW
    {                                                                          // ★ NEW
        state = BattleState.Acting;                                            // ★ NEW
        battleCamera.thinking = false;                                         // ★ NEW
        Say("Milo waits and watches " + enemy.displayName + ".");              // ★ NEW
        yield return new WaitForSeconds(0.6f);                                 // ★ NEW
        EndPartyTurn();                                                        // ★ NEW
    }                                                                          // ★ NEW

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
                    PopAt("NICE!", Color.yellow, ActorTransform(), 1.2f); // ★ CHANGED: above whoever is acting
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
        PlayActorAnim("Howl");                            // ★ CHANGED: whoever's turn it is leads the howl
        FocusActor();                                     // ★ CHANGED
        popups.Banner("PACK HOWL!", new Color(1f, 0.55f, 0.1f));
        yield return new WaitForSeconds(0.5f);           

        float before = enemy.hostility;
        enemy.TakeHit(MoveKind.None, packHowlPower);
        enemy.PlayAnim("Hurt");
        battleCamera.FocusEnemy(); 
        battleCamera.Shake(1f);                           
        SoundManager.PlaySfx(barkSound);   // ★ NEW: stand-in until we get a howl
        PopAt("-" + (before - enemy.hostility), Color.white, enemy.transform, 1.4f);
        RefreshUI();
        Say("PACK HOWL! " + enemy.displayName + " is shaken!");
        yield return new WaitForSeconds(0.6f);
        PlayActorAnim("Idle");                            // ★ CHANGED
        battleCamera.Home();                         

        if (CheckWin()) yield break;
        EndPartyTurn();                                   // ★ CHANGED: next party member, or Brutus
    }

    // ★ NEW: Milo's move. He steps in front of Shebu and takes half of the next hit.
    void StreetSmarts()                                   // ★ NEW
    {                                                     // ★ NEW
        if (energy < streetSmartsCost)                    // ★ CHANGED
        {                                                 // ★ NEW
            Say("Not enough energy!");                    // ★ NEW
            return;                                       // ★ NEW
        }                                                 // ★ NEW
        energy -= streetSmartsCost;                       // ★ CHANGED
        miloGuarding = true;                              // ★ NEW
        RefreshUI();                                      // ★ NEW
        StartCoroutine(DoStreetSmarts());                 // ★ CHANGED: plays out on Milo's turn, then Brutus goes
    }                                                     // ★ NEW

    IEnumerator DoStreetSmarts()                                               // ★ NEW
    {                                                                          // ★ NEW
        state = BattleState.Acting;                                            // ★ NEW
        battleCamera.thinking = false;                                         // ★ NEW
        FocusActor();                                                          // ★ NEW
        PlayActorAnim("HoldGround");                                           // ★ NEW
        PopAt("GUARD", Color.cyan, milo.transform, 1.2f);                      // ★ NEW
        Say("Street Smarts! Milo draws " + enemy.displayName + "'s attention. His next hit is halved."); // ★ CHANGED: Brutus must go for Milo now
        yield return new WaitForSeconds(0.9f);                                 // ★ NEW
        PlayActorAnim("Idle");                                                 // ★ NEW
        battleCamera.Home();                                                   // ★ NEW
        EndPartyTurn();                                                        // ★ NEW
    }                                                                          // ★ NEW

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
        SoundManager.PlaySfx(winSound);   // ★ NEW
    }

    void StartEnemyTurn()
    {
        current = Actor.Brutus;                           // ★ NEW
        RefreshTurnBar(false);                            // ★ NEW
        state = BattleState.EnemyTurn;
        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        enemy.offBalance = false;
        yield return new WaitForSeconds(1f);

        // ★ NEW: Brutus picks Shebu or Milo. Street Smarts = he has to go for Milo.
        targetIsMilo = miloInBattle && (miloGuarding || Random.value >= shebuTargetChance); // ★ NEW
        Transform target = TargetBody();                                                    // ★ NEW
        Vector3 enemyHome = enemy.transform.position;                                       // ★ CHANGED: moved up
        Vector3 toTarget = target.position - enemyHome;                                     // ★ NEW
        toTarget.y = 0f;                                                                    // ★ NEW
        enemy.transform.rotation = Quaternion.LookRotation(toTarget);                       // ★ NEW: Brutus turns to face his target
        ShowTargetMarker(target);                                                           // ★ NEW
        PopAt("!", targetColor, target, 2f);                                                // ★ NEW
        Say(enemy.displayName + " targets " + TargetName() + "!   " + dodgeKey + " = dodge   " + parryKey + " = parry"); // ★ CHANGED
        yield return StartCoroutine(Tutorial(3, messageText.gameObject, enemy.displayName + " will lunge at the dog he's facing! Space = dodge. F = parry: hits back, +1 Energy.")); // ★ CHANGED

        float windup = Random.Range(0.6f, 1.2f);
        battleCamera.FocusDefend(target, OtherBody());                                      // ★ CHANGED: over the target's shoulder
        Vector3 fromTarget = enemyHome - target.position;                                   // ★ CHANGED: from the target, not always Shebu
        fromTarget.y = 0f;                                                                  // ★ CHANGED
        Vector3 attackSpot = target.position + fromTarget.normalized * attackRange;         // ★ CHANGED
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
                SoundManager.PlaySfx(growlSound);   // ★ NEW: Brutus snarls as he lunges
                lunged = true;
            }
            if (Keyboard.current[dodgeKey].wasPressedThisFrame || Keyboard.current[parryKey].wasPressedThisFrame) flinched = true;
            yield return null;
        }

        enemy.Flash();
        float damage = enemyDamage;
        string result = enemy.displayName + " lunges at " + TargetName() + "! -" + enemyDamage + " Courage"; // ★ CHANGED

        if (flinched)
        {
            PopAt("FLINCH", Color.grey, target);                                            // ★ CHANGED
            result = TargetName() + " flinched too early! -" + enemyDamage + " Courage";    // ★ CHANGED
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
                        PlayTargetAnim("Parry");                                    // ★ CHANGED: whoever was targeted parries
                        PopAt("PARRY!", Color.cyan, target, 1.6f);                  // ★ CHANGED
                        PopAt("-" + parryCounter, Color.white, enemy.transform);
                        result = "PARRY! " + enemy.displayName + " stumbles back!";
                        battleCamera.FocusDefend(target, OtherBody());              // ★ CHANGED
                        battleCamera.Shake(1f);
                        SoundManager.PlaySfx(parrySound);                           // ★ NEW
                        StartCoroutine(battleCamera.SlowMo(0.3f, 0.4f)); 
                    }
                    else
                    {
                        PopAt("MISS", Color.grey, target);                          // ★ CHANGED
                        result = "Parry missed! -" + enemyDamage + " Courage";
                    }
                    break;
                }
                if (Keyboard.current[dodgeKey].wasPressedThisFrame)
                {
                    damage = 0f;
                    PlayTargetAnim("Dodge");                                        // ★ CHANGED
                    SoundManager.PlaySfx(dodgeSound);                               // ★ NEW
                    PopAt("DODGE", Color.white, target, 1.2f);                      // ★ CHANGED
                    result = TargetName() + " dodged!";                             // ★ CHANGED
                    break;
                }
                yield return null;
            }
        }

        enemy.RestoreColors();                            
        HideTargetMarker();                               // ★ NEW
        bool guarded = miloGuarding && targetIsMilo && damage > 0f; // ★ CHANGED: Street Smarts halves the hit Milo takes
        if (guarded)                                      // ★ CHANGED
        {                                                 // ★ NEW
            damage *= 0.5f;                               // ★ NEW
            result = "Milo holds firm! Only -" + damage + " Courage"; // ★ CHANGED
            PopAt("GUARD", Color.cyan, milo.transform);   // ★ NEW
        }                                                 // ★ NEW
        miloGuarding = false;                             // ★ NEW
        courage -= damage;                                // shared party Courage
        if (damage > 0f)
        {
            PlayTargetAnim("Hurt");                       // ★ CHANGED: the target takes it
            battleCamera.Shake(0.5f);                                                
            SoundManager.PlaySfx(hitSound);               // ★ NEW
            PopAt("-" + damage, Color.red, target, 1.3f); // ★ CHANGED
        }
        Say(result);
        RefreshUI();
        if (CheckWin()) yield break;
        yield return new WaitForSeconds(0.8f);

        dogAnim.PlayOnce("Idle"); 
        if (miloInBattle) milo.PlayOnce("Idle");          // ★ NEW
        battleCamera.EndDefend();                         // ★ CHANGED: cut back to the wide shot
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
        energy = Mathf.Min(energy + energyRegen, maxEnergy); // ★ CHANGED: refill each turn, never above maxEnergy
        current = Actor.Shebu;                                // ★ NEW: new round, Shebu first
        RefreshUI();                                          // ★ NEW: show the drained stagger bar
        RefreshTurnBar(false);                                // ★ NEW
        battleCamera.thinking = true;
        state = BattleState.PlayerTurn;
        Say("Your turn. " + enemy.displayName + "'s mood changed. (4 = Sniff)"); 
    }

    // ★ NEW: the dog Brutus attacks this turn, the other party member, and their name
    Transform TargetBody()                                                     // ★ NEW
    {                                                                          // ★ NEW
        return targetIsMilo ? milo.transform : dog.transform;                  // ★ NEW
    }                                                                          // ★ NEW

    Transform OtherBody()                                                      // ★ NEW
    {                                                                          // ★ NEW
        if (!miloInBattle) return null;                                        // ★ NEW
        return targetIsMilo ? dog.transform : milo.transform;                  // ★ NEW
    }                                                                          // ★ NEW

    string TargetName()                                                        // ★ NEW
    {                                                                          // ★ NEW
        return targetIsMilo ? "Milo" : GameState.dogName;                      // ★ NEW
    }                                                                          // ★ NEW

    void PlayTargetAnim(string anim)                                           // ★ NEW: Milo uses the same clips (Shebu.controller)
    {                                                                          // ★ NEW
        if (targetIsMilo) milo.PlayOnce(anim);                                 // ★ NEW
        else dogAnim.PlayOnce(anim);                                           // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: red ring on the floor under the target (built in code, no scene setup)
    void ShowTargetMarker(Transform target)                                    // ★ NEW
    {                                                                          // ★ NEW
        if (targetRing == null)                                                // ★ NEW
        {                                                                      // ★ NEW
            GameObject go = new GameObject("TargetRing");                      // ★ NEW
            targetRing = go.AddComponent<LineRenderer>();                      // ★ NEW
            targetRing.useWorldSpace = false;                                  // ★ NEW
            targetRing.loop = true;                                            // ★ NEW
            targetRing.positionCount = 40;                                     // ★ NEW
            for (int i = 0; i < 40; i++)                                       // ★ NEW
            {                                                                  // ★ NEW
                float a = i / 40f * Mathf.PI * 2f;                             // ★ NEW
                targetRing.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * targetRingRadius); // ★ NEW
            }                                                                  // ★ NEW
            targetRing.widthMultiplier = 0.07f;                                // ★ NEW
            targetRing.material = new Material(Shader.Find("Sprites/Default")); // ★ NEW
            targetRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // ★ NEW
            targetRing.receiveShadows = false;                                 // ★ NEW
        }                                                                      // ★ NEW
        targetRing.startColor = targetRing.endColor = targetColor;             // ★ NEW
        float floor = target.position.y;                                       // ★ NEW
        if (Physics.Raycast(target.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 3f, ~LayerMask.GetMask("Dogs"), QueryTriggerInteraction.Ignore)) // ★ NEW
            floor = hit.point.y;                                               // ★ NEW
        targetRing.transform.position = new Vector3(target.position.x, floor + 0.04f, target.position.z); // ★ NEW
        targetRing.gameObject.SetActive(true);                                 // ★ NEW
    }                                                                          // ★ NEW

    void HideTargetMarker()                                                    // ★ NEW
    {                                                                          // ★ NEW
        if (targetRing != null) targetRing.gameObject.SetActive(false);        // ★ NEW
    }                                                                          // ★ NEW

    IEnumerator EndBattle()
    {
        HideTargetMarker();                               // ★ NEW
        yield return new WaitForSeconds(2f);
        battleUI.SetActive(false);
        battleCamera.End();
        if (state != BattleState.Won) dog.enabled = true;
        dogAnim.inBattle = false;
        SoundManager.PlayMusic(sceneSong);                // ★ NEW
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
        ShowMoves();                                          // ★ NEW
    }

    // ★ NEW: the move panel shows the acting member's name and moves. Too expensive = grey.
    void ShowMoves()                                                           // ★ NEW
    {                                                                          // ★ NEW
        if (moveText == null) return;                                          // ★ NEW
        string text;                                                           // ★ NEW
        if (current == Actor.Milo)                                             // ★ NEW
        {                                                                      // ★ NEW
            text = "<color=#73D1DB><b>MILO</b></color>"                        // ★ NEW
                + MoveLine("1", "Snarl", "Loud", snarlCost)                    // ★ NEW
                + MoveLine("2", "Street Smarts", "Firm", streetSmartsCost)     // ★ NEW
                + MoveLine("3", "Tail Wag", "Gentle", tailWagCost)             // ★ NEW
                + MoveLine("4", "Pass", "—", 0f);                              // ★ NEW
        }                                                                      // ★ NEW
        else                                                                   // ★ NEW
        {                                                                      // ★ NEW
            text = "<color=#FFD54F><b>" + GameState.dogName.ToUpper() + "</b></color>" // ★ NEW
                + MoveLine("1", "Bark", "Loud", BarkCost)                      // ★ CHANGED: cost from the constant
                + MoveLine("2", "Hold Ground", "Firm", HoldGroundCost)         // ★ CHANGED
                + MoveLine("3", "Play Bow", "Gentle", PlayBowCost)             // ★ CHANGED
                + MoveLine("4", "Sniff", "—", 0f);                             // ★ NEW
        }                                                                      // ★ NEW
        if (enemy.offBalance) text += "\n<color=#FF8C1A>5<pos=34>Pack Howl<pos=210>—<pos=330>free</color>"; // ★ NEW
        moveText.text = text;                                                  // ★ NEW
    }                                                                          // ★ NEW

    string MoveLine(string key, string name, string kind, float cost)          // ★ NEW
    {                                                                          // ★ NEW
        string line = key + "<pos=34>" + name + "<pos=210>" + kind + "<pos=330>" + (cost > 0f ? cost + " EN" : "free"); // ★ NEW
        if (cost > energy) line = "<color=#808080>" + line + "</color>";       // ★ NEW
        return "\n" + line;                                                   // ★ NEW
    }                                                                          // ★ NEW

    // ★ NEW: who acts now and the next 5 turns. Round = Shebu, Milo (if in the battle), Brutus.
    void RefreshTurnBar(bool oneMore)                                          // ★ NEW
    {                                                                          // ★ NEW
        if (turnBar == null) return;                                           // ★ NEW
        List<Actor> round = new List<Actor> { Actor.Shebu };                   // ★ NEW
        if (miloInBattle) round.Add(Actor.Milo);                               // ★ NEW
        round.Add(Actor.Brutus);                                               // ★ NEW
        int start = round.IndexOf(current);                                    // ★ NEW
        List<Actor> order = new List<Actor>();                                 // ★ NEW
        if (oneMore) order.Add(current);                                       // ★ NEW: the extra turn is an extra icon in front
        for (int i = oneMore ? 1 : 0; order.Count < 6; i++) order.Add(round[(start + i) % round.Count]); // ★ NEW: then the normal order
        turnBar.Show(order, oneMore);                                          // ★ NEW
    }                                                                          // ★ NEW

    void Say(string message)
    {
        messageText.text = message;
        Debug.Log(message);
    }

    IEnumerator Tutorial(int step, GameObject target, string message)
    {
        if (!tutorial || tutorialStep != step) yield break;
        yield return StartCoroutine(ShowTutorial(target, message)); // ★ CHANGED: the showing part is shared with Milo's step
        tutorialStep++;
    }

    IEnumerator ShowTutorial(GameObject target, string message)  // ★ NEW: split out of Tutorial()
    {
        BattleState before = state;
        state = BattleState.Acting;
        TutorialTarget = target;                                  // ★ NEW: lets the battle menu stay up while it is spotlit
        Time.timeScale = 0f;
        target.SetActive(true);                                   // ★ NEW: the spotlight only sorts on top if its object is on when it's added
        Canvas spot = target.AddComponent<Canvas>();
        spot.overrideSorting = true;
        spot.sortingOrder = 20;
        tutorialText.text = message + "\n\n[Enter] to continue.";
        tutorialOverlay.SetActive(true);
        yield return null;
        while (!Keyboard.current.enterKey.wasPressedThisFrame) yield return null;
        tutorialOverlay.SetActive(false);
        Destroy(spot);
        TutorialTarget = null;                                    // ★ NEW
        Time.timeScale = 1f;
        state = before;
    }

    // ★ NEW: where the move tutorials point: the battle menu if the scene has one, else the old move panel
    GameObject MovesTarget()                                      // ★ NEW
    {                                                             // ★ NEW
        return menuSpot != null ? menuSpot : movePanel;           // ★ NEW
    }                                                             // ★ NEW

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
