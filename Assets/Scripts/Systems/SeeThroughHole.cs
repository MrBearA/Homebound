using UnityEngine;

// Put this on the Main Camera.
// When a wall is between the camera and Shebu, it opens a soft round hole
// in the wall (using the WallSeeThrough shader) so the player can still see him.
// Works while exploring and in battle, because the Main Camera renders every shot.
public class SeeThroughHole : MonoBehaviour
{
    public Transform target;                             // Shebu
    public float holeRadius = 0.25f;                    // hole size on screen (0.5 = half the screen height)
    public float openSpeed = 6f;                         // how fast the hole opens and closes
    public LayerMask blockers = 1;                       // which layers count as walls (1 = Default)
    public Vector3 targetOffset = new Vector3(0f, 0.5f, 0f); // aim at Shebu's body, not his feet
    public float checkRadius = 0.2f;                     // thickness of the wall check

    Camera cam;
    float size;                                          // current hole size (eases toward holeRadius or 0)

    void Start()
    {
        cam = GetComponent<Camera>();
    }

    void LateUpdate()
    {
        if (target == null)
        {
            Shader.SetGlobalFloat("_HoleSize", 0f);      // no target: walls stay solid
            return;
        }

        Vector3 camPos = transform.position;
        Vector3 aimPoint = target.position + targetOffset;
        Vector3 toTarget = aimPoint - camPos;
        float distance = toTarget.magnitude;

        // Is a wall in the way? (Dogs are on the "Dogs" layer, so they are ignored.)
        bool blocked = Physics.SphereCast(camPos, checkRadius, toTarget.normalized, out RaycastHit hit,
                                          distance - checkRadius, blockers, QueryTriggerInteraction.Ignore);

        // Smoothly open or close the hole.
        float goal = blocked ? holeRadius : 0f;
        size = Mathf.Lerp(size, goal, openSpeed * Time.deltaTime);
        if (size < 0.001f) size = 0f;

        // Tell the wall shader where the hole is.
        Vector3 viewport = cam.WorldToViewportPoint(aimPoint);
        Shader.SetGlobalVector("_HolePos", new Vector4(viewport.x, viewport.y, 0f, 0f));
        Shader.SetGlobalFloat("_HoleSize", size);
        Shader.SetGlobalFloat("_HoleDepth", distance);
    }

    void OnDisable()
    {
        // Close the hole when this is turned off.
        Shader.SetGlobalFloat("_HoleSize", 0f);
    }
}
