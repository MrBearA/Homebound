// ★ NEW FILE: every line below is new.
using System.Collections;                    // ★ NEW: for the walk-to-battle coroutine
using UnityEngine;

// MiloFollow: once Milo has been helped (GameState.miloHelped), he trots behind the player dog.
// Put it on Milo's root object. His model (with the Animator) is a child.
public class MiloFollow : MonoBehaviour
{
    public Transform target;                 // the player dog. Left empty = found by the "Player" tag
    public float followDistance = 1.5f;      // how far behind the dog Milo stops
    public float startBuffer = 0.4f;         // dog must get this much further away before Milo starts again (stops jitter)
    public float walkSpeed = 3f;             // copied from the dog's DogMovement.walkSpeed at Start
    public float runSpeed = 5f;              // used only to catch up when he falls far behind
    public float catchUpDistance = 5f;       // further than this = run
    public float teleportDistance = 20f;     // much further than this = just appear behind the dog
    public float turnSpeed = 10f;
    public float acceleration = 8f;          // how fast he speeds up and slows down

    [Header("Showing up")]
    public bool hideUntilHelped = false;     // true for the follower Milo in later scenes
    public bool hideForNewPack = false;      // true in Scene 4: if the New Pack ending is open, Milo waits there instead

    [Header("Animation (same numbers as DogAnimation)")]
    public float walkThreshold = 0.2f;
    public float runThreshold = 2.5f;
    public float walkAnimSpeed = 0.93f;
    public float runAnimSpeed = 4f;

    private Animator animator;
    private BattleManager battle;
    private string currentState = "";
    private bool moving = false;
    private float speed = 0f;
    private bool solidsOff = false;
    private Vector3 lastPosition;
    private RaycastHit[] hits = new RaycastHit[8];
    private bool battleWalking = false;      // ★ NEW: true while BattleManager walks him to his battle spot

    void Start()
    {
        if (hideUntilHelped && !GameState.miloHelped)
        {
            gameObject.SetActive(false);
            return;
        }
        if (hideForNewPack && GameState.miloHelped && GameState.pipHelped)
        {
            gameObject.SetActive(false);     // the New Pack corner already has a Milo waiting
            return;
        }

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
        if (target != null)
        {
            DogMovement dogMove = target.GetComponent<DogMovement>();
            if (dogMove != null) walkSpeed = dogMove.walkSpeed;
        }

        animator = GetComponentInChildren<Animator>();
        battle = FindAnyObjectByType<BattleManager>();
        lastPosition = transform.position;
    }

    void Update()
    {
        if (target == null) return;

        bool inBattle = battle != null && battle.state != BattleState.Idle;
        if (!GameState.miloHelped || inBattle)
        {
            if (battleWalking) return;       // ★ NEW: the battle walk drives him; following stays paused
            moving = false;
            speed = 0f;
            Animate(0f);
            lastPosition = transform.position;
            return;
        }

        if (!solidsOff) TurnOffSolidColliders();

        Vector3 toDog = target.position - transform.position;
        toDog.y = 0f;
        float distance = toDog.magnitude;

        if (distance > teleportDistance)
        {
            Vector3 behind = target.position - target.forward * followDistance;
            transform.position = new Vector3(behind.x, transform.position.y, behind.z);
            lastPosition = transform.position;
            toDog = target.position - transform.position;
            toDog.y = 0f;
            distance = toDog.magnitude;
        }

        // Start and stop at different distances so he doesn't twitch when the dog stops.
        if (moving && distance <= followDistance) moving = false;
        else if (!moving && distance > followDistance + startBuffer) moving = true;

        float wanted = 0f;
        if (moving) wanted = distance > catchUpDistance ? runSpeed : walkSpeed;
        speed = Mathf.MoveTowards(speed, wanted, acceleration * Time.deltaTime);

        if (speed > 0.01f && distance > 0.01f)
        {
            Vector3 dir = toDog / distance;
            float step = Mathf.Min(speed * Time.deltaTime, Mathf.Max(distance - followDistance, 0f));
            transform.position += dir * step;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        }

        SnapToGround();

        Vector3 moved = transform.position - lastPosition;
        moved.y = 0f;
        float actualSpeed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
        lastPosition = transform.position;
        Animate(actualSpeed);
    }

    // ★ NEW: BattleManager calls this at the start of a battle. Milo walks to his spot,
    // ★ NEW: turns to face the enemy and idles. Following resumes when the battle goes back to Idle.
    public void JoinBattle(Vector3 spot, Transform faceTarget)                 // ★ NEW
    {                                                                          // ★ NEW
        StopAllCoroutines();                                                   // ★ NEW
        StartCoroutine(WalkToBattleSpot(spot, faceTarget));                    // ★ NEW
    }                                                                          // ★ NEW

    IEnumerator WalkToBattleSpot(Vector3 spot, Transform faceTarget)           // ★ NEW
    {                                                                          // ★ NEW
        battleWalking = true;                                                  // ★ NEW
        moving = false;                                                        // ★ NEW
        speed = 0f;                                                            // ★ NEW
        if (animator != null)                                                  // ★ NEW
        {                                                                      // ★ NEW
            PlayState("Walk");                                                 // ★ NEW
            animator.speed = walkSpeed / walkAnimSpeed;                        // ★ NEW
        }                                                                      // ★ NEW
        float t = 0f;                                                          // ★ NEW
        while (t < 4f)                                                         // ★ NEW: safety limit, like the dog's walk-in
        {                                                                      // ★ NEW
            Vector3 toSpot = spot - transform.position;                        // ★ NEW
            toSpot.y = 0f;                                                     // ★ NEW
            if (toSpot.magnitude < 0.1f) break;                                // ★ NEW: arrived
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toSpot), turnSpeed * Time.deltaTime); // ★ NEW
            transform.position += toSpot.normalized * Mathf.Min(walkSpeed * Time.deltaTime, toSpot.magnitude); // ★ NEW
            SnapToGround();                                                    // ★ NEW
            t += Time.deltaTime;                                               // ★ NEW
            yield return null;                                                 // ★ NEW
        }                                                                      // ★ NEW

        if (animator != null)                                                  // ★ NEW
        {                                                                      // ★ NEW
            PlayState("Idle");                                                 // ★ NEW
            animator.speed = 1f;                                               // ★ NEW
        }                                                                      // ★ NEW
        if (faceTarget != null)                                                // ★ NEW
        {                                                                      // ★ NEW
            Vector3 look = faceTarget.position - transform.position;           // ★ NEW
            look.y = 0f;                                                       // ★ NEW
            if (look.sqrMagnitude > 0.001f)                                    // ★ NEW
            {                                                                  // ★ NEW
                Quaternion face = Quaternion.LookRotation(look);               // ★ NEW
                for (float f = 0f; f < 0.3f; f += Time.deltaTime)              // ★ NEW
                {                                                              // ★ NEW
                    transform.rotation = Quaternion.Slerp(transform.rotation, face, 12f * Time.deltaTime); // ★ NEW
                    yield return null;                                         // ★ NEW
                }                                                              // ★ NEW
                transform.rotation = face;                                     // ★ NEW
            }                                                                  // ★ NEW
        }                                                                      // ★ NEW
        lastPosition = transform.position;                                     // ★ NEW
        battleWalking = false;                                                 // ★ NEW
    }                                                                          // ★ NEW

    // Same Idle / Walk / Run rules as DogAnimation.
    void Animate(float actualSpeed)
    {
        if (animator == null) return;
        if (actualSpeed > runThreshold)
        {
            PlayState("Run");
            animator.speed = actualSpeed / runAnimSpeed;
        }
        else if (actualSpeed > walkThreshold)
        {
            PlayState("Walk");
            animator.speed = actualSpeed / walkAnimSpeed;
        }
        else
        {
            PlayState("Idle");
            animator.speed = 1f;
        }
    }

    void PlayState(string state)
    {
        if (state == currentState) return;
        currentState = state;
        animator.CrossFade(state, 0.15f);
    }

    // Keep his feet on the floor: find the highest ground below him that isn't him or the player dog.
    void SnapToGround()
    {
        int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * 1.5f, Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            Transform hitT = hits[i].collider.transform;
            if (hitT.IsChildOf(transform) || hitT.IsChildOf(target)) continue;
            if (hits[i].point.y > best) best = hits[i].point.y;
        }
        if (best > float.MinValue)
        {
            Vector3 p = transform.position;
            p.y = best;
            transform.position = p;
        }
    }

    // While following, Milo shouldn't block the player dog, so his solid colliders switch off.
    // Trigger colliders (talk zones) stay on.
    void TurnOffSolidColliders()
    {
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger) c.enabled = false;
        }
        solidsOff = true;
    }
}
