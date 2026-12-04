using UnityEngine;
using Unity.Cinemachine;
using System.Collections;

public class BattleCamera : MonoBehaviour
{
    public GameObject battleCam;
    public float swayAngle = 8f;
    public float swaySpeed = 0.4f;
    public bool thinking;

    [Header("Close-up")]
    public CinemachineCamera dogCam;
    public CinemachineCamera enemyCam;
    public CinemachineCamera defendCam;
    public CinemachineImpulseSource shaker;
    public float pushFov = 25f;
    public float farPushFov = 40f;
    float normalFov;
    Vector3 dogCamLocal;                     // ★ NEW: DogCam's normal spot on the rig
    Transform dogTarget;                     // ★ NEW: the player dog this battle

    [Header("Party framing and walls")]                                      // ★ NEW
    public LayerMask wallLayers = 1;         // ★ NEW: what counts as a wall (Default). The dogs are on the Dogs layer, so they never push a camera
    public float wallRadius = 0.25f;         // ★ NEW: size of the camera's "head" when checking walls
    public float partyPullBack = 0.8f;       // ★ NEW: the wide shot sits this much further back when Milo is in the battle
    public Vector2 partyFovRange = new Vector2(35f, 70f); // ★ NEW: zoom range used to fit Shebu, Milo and Brutus in the wide shot

    Transform ally;                          // ★ NEW: Milo, or null
    float allySide = 1f;                     // ★ NEW: +1 = Milo is on the rig's right, -1 = left
    bool focusingAlly;                       // ★ NEW: DogCam is on Milo right now
    Vector3 homeLocal;                       // ★ NEW: the wide shot's normal spot on the rig
    Vector3 enemyCamLocal;                   // ★ NEW
    Vector3 defendCamLocal;                  // ★ NEW
    CinemachineCamera homeCam;               // ★ NEW: the wide shot
    Transform homeLookAt;                    // ★ NEW: its targets from the scene, put back when Milo isn't in the battle
    Transform homeFollow;                    // ★ NEW
    CinemachineTargetGroup party;            // ★ NEW: Shebu + Milo + Brutus for the wide shot
    CinemachineGroupFraming framing;         // ★ NEW: zooms the wide shot so the whole group fits

    [Header("Defend shot (over the target's shoulder)")]                     // ★ NEW
    public float shoulderBack = 1.6f;        // ★ NEW: this far behind the dog Brutus attacks
    public float shoulderSide = 0.7f;        // ★ NEW: this far to the side away from the other party member
    public float shoulderHeight = 0.9f;      // ★ NEW
    [Range(0f, 1f)] public float defendLookBias = 0.6f; // ★ NEW: aim between the target (0) and Brutus (1)
    public float defendBlendTime = 0.35f;    // ★ NEW: short blend into the shot; back to the wide shot is a cut

    Transform enemyTarget;                   // ★ NEW: Brutus
    Transform defendTarget;                  // ★ NEW: the dog Brutus attacks, or null
    Transform defendOther;                   // ★ NEW: the other party member, kept out of the shot
    Vector3 defendDir = Vector3.forward;     // ★ NEW: flat direction target -> Brutus
    float defendSide = 1f;                   // ★ NEW: +1 = camera on the target's right
    Transform defendLook;                    // ★ NEW: the point DefendCam aims at
    CinemachineBrain brain;                  // ★ NEW
    CinemachineBlendDefinition normalBlend;  // ★ NEW: the brain's own default blend, put back after each change
    Coroutine blendRoutine;                  // ★ NEW

    Quaternion baseRotation;
    float swayTime;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        battleCam.SetActive(false);
        normalFov = enemyCam.Lens.FieldOfView;
        dogCamLocal = dogCam.transform.localPosition; // ★ NEW
        homeLocal = battleCam.transform.localPosition;        // ★ NEW
        enemyCamLocal = enemyCam.transform.localPosition;     // ★ NEW
        defendCamLocal = defendCam.transform.localPosition;   // ★ NEW
        homeCam = battleCam.GetComponent<CinemachineCamera>(); // ★ NEW
        homeLookAt = homeCam.LookAt;                          // ★ NEW
        homeFollow = homeCam.Follow;                          // ★ NEW

        GameObject group = new GameObject("PartyGroup");      // ★ NEW
        group.transform.SetParent(transform, false);          // ★ NEW
        party = group.AddComponent<CinemachineTargetGroup>(); // ★ NEW
        framing = battleCam.GetComponent<CinemachineGroupFraming>();              // ★ NEW
        if (framing == null) framing = battleCam.AddComponent<CinemachineGroupFraming>(); // ★ NEW
        framing.FramingMode = CinemachineGroupFraming.FramingModes.HorizontalAndVertical; // ★ NEW
        framing.SizeAdjustment = CinemachineGroupFraming.SizeAdjustmentModes.ZoomOnly;    // ★ NEW: never moves the camera (so never into a wall)
        framing.FramingSize = 0.75f;                          // ★ NEW
        framing.FovRange = partyFovRange;                     // ★ NEW
        framing.enabled = false;                              // ★ NEW

        defendLook = new GameObject("DefendLook").transform;  // ★ NEW
        defendLook.SetParent(transform, false);               // ★ NEW
        brain = FindAnyObjectByType<CinemachineBrain>();      // ★ NEW
        if (brain != null) normalBlend = brain.DefaultBlend;  // ★ NEW

        // ★ NEW: every battle camera keeps out of walls (environment only, not the dogs)
        foreach (CinemachineCamera cam in new[] { homeCam, dogCam, enemyCam, defendCam }) // ★ NEW
        {                                                     // ★ NEW
            CinemachineDeoccluder d = cam.GetComponent<CinemachineDeoccluder>();         // ★ NEW
            if (d == null) d = cam.gameObject.AddComponent<CinemachineDeoccluder>();     // ★ NEW
            d.CollideAgainst = wallLayers;                    // ★ NEW
            d.IgnoreTag = "Player";                           // ★ NEW
            var avoid = d.AvoidObstacles;                     // ★ NEW
            avoid.Enabled = true;                             // ★ NEW
            if (avoid.CameraRadius < 0.2f) avoid.CameraRadius = 0.2f; // ★ NEW
            d.AvoidObstacles = avoid;                         // ★ NEW
        }                                                     // ★ NEW
        Home();
    }

    // ★ NEW: BattleManager tells the camera who fights next to Shebu (Milo), or null. Call before Begin.
    public void SetAlly(Transform a)                          // ★ NEW
    {                                                         // ★ NEW
        ally = a;                                             // ★ NEW
    }                                                         // ★ NEW

    public void Begin(Transform dog, Transform enemy)
    {
        Vector3 toEnemy = enemy.position - dog.position;
        toEnemy.y = 0f;

        transform.position = dog.position;
        baseRotation = Quaternion.LookRotation(toEnemy);
        transform.rotation = baseRotation;

        swayTime = 0f;
        dogTarget = dog;                     // ★ NEW
        enemyTarget = enemy;                 // ★ NEW
        dogCam.LookAt = dog;
        enemyCam.LookAt = enemy;
        defendCam.LookAt = enemy;

        allySide = 1f;                                                          // ★ NEW
        if (ally != null) allySide = transform.InverseTransformPoint(ally.position).x >= 0f ? 1f : -1f; // ★ NEW: which side Milo is on
        party.Targets.Clear();                                                  // ★ NEW
        if (ally != null)                                                       // ★ NEW: wide shot frames all three
        {                                                                       // ★ NEW
            party.AddMember(dog, 1f, 0.6f);                                     // ★ NEW
            party.AddMember(ally, 1f, 0.6f);                                    // ★ NEW
            party.AddMember(enemy, 1f, 0.9f);                                   // ★ NEW
            homeCam.LookAt = party.transform;                                   // ★ NEW
            homeCam.Follow = party.transform;                                   // ★ NEW
            framing.enabled = true;                                             // ★ NEW
        }                                                                       // ★ NEW
        else                                                                    // ★ NEW: no Milo: the shot from the scene, unchanged
        {                                                                       // ★ NEW
            homeCam.LookAt = homeLookAt;                                        // ★ NEW
            homeCam.Follow = homeFollow;                                        // ★ NEW
            framing.enabled = false;                                            // ★ NEW
        }                                                                       // ★ NEW
        Home();
        PlaceCameras();                                                         // ★ NEW: in place (and out of walls) before the first frame shows
        battleCam.SetActive(true);
    }

    public void End()
    {
        thinking = false;
        Home();
        Time.timeScale = 1f;
        battleCam.SetActive(false);
    }

    // Update is called once per frame
    void Update()
    {
        if (!thinking)
        {
            return;
        }

        swayTime += Time.deltaTime;
        float angle = Mathf.Sin(swayTime * swaySpeed) * swayAngle;
        transform.rotation = baseRotation * Quaternion.Euler(0f, angle, 0f);
    }

    // ★ NEW: after the sway, put every battle camera on its spot, pulled in front of any wall.
    void LateUpdate()                                                           // ★ NEW
    {                                                                           // ★ NEW
        if (battleCam.activeSelf && dogTarget != null) PlaceCameras();          // ★ NEW
    }                                                                           // ★ NEW

    // ★ NEW: with Milo in the battle, a camera's side is flipped so it is always on the side away from him.
    Vector3 AwayFromAlly(Vector3 local)                                         // ★ NEW
    {                                                                           // ★ NEW
        if (ally == null) return local;                                         // ★ NEW: no Milo: the scene's spots, unchanged
        local.x = -allySide * Mathf.Abs(local.x);                               // ★ NEW
        return local;                                                           // ★ NEW
    }                                                                           // ★ NEW

    void PlaceCameras()                                                         // ★ NEW
    {                                                                           // ★ NEW
        Vector3 dogPivot = dogTarget.position + Vector3.up * 0.3f;              // ★ NEW: walls are checked from the dog out to the camera

        Vector3 home = AwayFromAlly(homeLocal);                                 // ★ NEW: wide shot: behind the party, raised, on the side away from Milo
        if (ally != null) home.z -= partyPullBack;                              // ★ NEW
        PlaceSafe(battleCam.transform, transform.TransformPoint(home), dogPivot); // ★ NEW
        PlaceSafe(enemyCam.transform, transform.TransformPoint(AwayFromAlly(enemyCamLocal)), dogPivot);   // ★ NEW
        if (defendTarget != null && enemyTarget != null)                        // ★ NEW: over the target's shoulder, Brutus beyond him
        {                                                                       // ★ NEW
            Vector3 right = Vector3.Cross(Vector3.up, defendDir);               // ★ NEW
            Vector3 spot = defendTarget.position - defendDir * shoulderBack + right * defendSide * shoulderSide + Vector3.up * shoulderHeight; // ★ NEW
            PlaceSafe(defendCam.transform, spot, defendTarget.position + Vector3.up * 0.4f); // ★ NEW: walls checked from the target
            defendLook.position = Vector3.Lerp(defendTarget.position, enemyTarget.position, defendLookBias) + Vector3.up * 0.4f; // ★ NEW
        }                                                                       // ★ NEW
        else                                                                    // ★ NEW
            PlaceSafe(defendCam.transform, transform.TransformPoint(AwayFromAlly(defendCamLocal)), dogPivot); // ★ NEW

        if (focusingAlly && ally != null)                                       // ★ NEW: Milo's close-up, from his outer side (away from Shebu)
        {                                                                       // ★ NEW
            Vector3 o = AwayFromAlly(dogCamLocal);                              // ★ NEW
            o.x = -o.x;                                                         // ★ NEW: Shebu is on the inner side, so the camera goes outside
            Vector3 spot = ally.position + transform.rotation * o;              // ★ NEW
            spot.y += dogTarget.position.y - ally.position.y;                   // ★ NEW: same height as Shebu's close-up
            PlaceSafe(dogCam.transform, spot, ally.position + Vector3.up * 0.4f); // ★ NEW
        }                                                                       // ★ NEW
        else                                                                    // ★ NEW: Shebu's close-up, from the side away from Milo
        {                                                                       // ★ NEW
            PlaceSafe(dogCam.transform, transform.TransformPoint(AwayFromAlly(dogCamLocal)), dogPivot); // ★ NEW
        }                                                                       // ★ NEW
    }                                                                           // ★ NEW

    // ★ NEW: if a wall is between the subject and the wanted spot, stop the camera just in front of the wall.
    void PlaceSafe(Transform cam, Vector3 wanted, Vector3 pivot)                // ★ NEW
    {                                                                           // ★ NEW
        Vector3 dir = wanted - pivot;                                           // ★ NEW
        float length = dir.magnitude;                                           // ★ NEW
        if (length > 0.01f && Physics.SphereCast(pivot, wallRadius, dir / length, out RaycastHit hit, length, wallLayers, QueryTriggerInteraction.Ignore)) // ★ NEW
            wanted = pivot + dir / length * Mathf.Max(hit.distance - 0.05f, 0.3f); // ★ NEW
        cam.position = wanted;                                                  // ★ NEW
    }                                                                           // ★ NEW

    public void FocusDog()
    {
        Home();
        dogCam.gameObject.SetActive(true);
    }

    // ★ NEW: close-up on a party member (Milo): DogCam moves so it sits the same way next to him as it does next to the dog.
    public void FocusAlly(Transform member)                                     // ★ CHANGED: the spot is worked out in PlaceCameras (outer side, out of walls)
    {                                                                           // ★ NEW
        Home();                                                                 // ★ NEW
        if (ally == null) ally = member;                                        // ★ NEW
        focusingAlly = true;                                                    // ★ NEW
        dogCam.LookAt = member;                                                 // ★ NEW
        if (dogTarget != null) PlaceCameras();                                  // ★ NEW: right spot before the first frame
        dogCam.gameObject.SetActive(true);                                      // ★ NEW
    }                                                                           // ★ NEW

    public void FocusEnemy()
    {
        Home();
        enemyCam.gameObject.SetActive(true);
    }

    public void Home()
    {
        dogCam.gameObject.SetActive(false);
        enemyCam.gameObject.SetActive(false);
        defendCam.gameObject.SetActive(false);
        enemyCam.Lens.FieldOfView = normalFov;
        focusingAlly = false;                              // ★ CHANGED: undo FocusAlly (PlaceCameras puts DogCam back next to Shebu)
        defendTarget = null;                               // ★ NEW: undo the over-the-shoulder shot
        defendCam.LookAt = enemyTarget != null ? enemyTarget : defendCam.LookAt; // ★ NEW
        if (dogTarget != null) dogCam.LookAt = dogTarget;  // ★ NEW
    }

    public IEnumerator PushIn(float time, float toFov)
    {
        FocusEnemy();
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            enemyCam.Lens.FieldOfView = Mathf.Lerp(normalFov, toFov, t / time);
            yield return null;
        }
    }

    public void Shake(float force)
    {
        shaker.GenerateImpulseWithForce(force);
    }

    public IEnumerator SlowMo(float scale, float time)
    {
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(time);
        Time.timeScale = 1f;
    }

    public void FocusDefend()
    {
        if (defendTarget != null) { FocusDefend(defendTarget, defendOther); return; } // ★ NEW: keep the current target
        Home();
        defendCam.gameObject.SetActive(true);
    }

    // ★ NEW: Brutus attacks "target": look over its shoulder at Brutus, from the side away from "other" (the other party member).
    public void FocusDefend(Transform target, Transform other)                  // ★ NEW
    {                                                                           // ★ NEW
        bool alreadyOn = defendCam.gameObject.activeSelf && defendTarget == target; // ★ NEW
        Home();                                                                 // ★ NEW
        defendTarget = target;                                                  // ★ NEW
        defendOther = other;                                                    // ★ NEW
        if (enemyTarget != null)                                                // ★ NEW
        {                                                                       // ★ NEW
            Vector3 d = enemyTarget.position - target.position;                 // ★ NEW
            d.y = 0f;                                                           // ★ NEW
            if (d.sqrMagnitude > 0.01f) defendDir = d.normalized;               // ★ NEW
        }                                                                       // ★ NEW
        Vector3 right = Vector3.Cross(Vector3.up, defendDir);                   // ★ NEW
        if (other != null) defendSide = Vector3.Dot(other.position - target.position, right) > 0f ? -1f : 1f; // ★ NEW: away from the other dog
        else defendSide = defendCamLocal.x >= 0f ? 1f : -1f;                    // ★ NEW: alone: the scene's side
        defendCam.LookAt = defendLook;                                          // ★ NEW
        if (dogTarget != null) PlaceCameras();                                  // ★ NEW: right spot before the first frame
        if (!alreadyOn) NextBlend(new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, defendBlendTime)); // ★ NEW
        defendCam.gameObject.SetActive(true);                                   // ★ NEW
    }                                                                           // ★ NEW

    // ★ NEW: Brutus's attack is over: cut straight back to the wide shot.
    public void EndDefend()                                                     // ★ NEW
    {                                                                           // ★ NEW
        bool wasOn = defendCam.gameObject.activeSelf;                           // ★ NEW
        Home();                                                                 // ★ NEW
        if (wasOn) NextBlend(new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)); // ★ NEW
    }                                                                           // ★ NEW

    // ★ NEW: use this blend for the next camera change only, then the brain's own default again.
    void NextBlend(CinemachineBlendDefinition blend)                            // ★ NEW
    {                                                                           // ★ NEW
        if (brain == null) return;                                              // ★ NEW
        if (blendRoutine != null) StopCoroutine(blendRoutine);                  // ★ NEW
        brain.DefaultBlend = blend;                                             // ★ NEW
        blendRoutine = StartCoroutine(RestoreBlend());                          // ★ NEW
    }                                                                           // ★ NEW

    IEnumerator RestoreBlend()                                                  // ★ NEW
    {                                                                           // ★ NEW
        yield return null;                                                      // ★ NEW: the brain picks up the change at the end of this frame
        yield return null;                                                      // ★ NEW
        brain.DefaultBlend = normalBlend;                                       // ★ NEW
        blendRoutine = null;                                                    // ★ NEW
    }                                                                           // ★ NEW

    public void WinShot(bool close) 
    { 
        float fov = close ? farPushFov : pushFov;
        Shake(0.5f); 
        StartCoroutine(SlowMo(0.4f, 0.8f)); 
        StartCoroutine(PushIn(1.5f, fov)); 
    } 
}


