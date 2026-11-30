using UnityEngine;

public class BattleCamera : MonoBehaviour
{
    public GameObject battleCam;
    public float swayAngle = 8f;
    public float swaySpeed = 0.4f;
    public bool thinking;

    Quaternion baseRotation;
    float swayTime;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        battleCam.SetActive(false);
    }

    public void Begin(Transform dog, Transform enemy)
    {
        Vector3 toEnemy = enemy.position - dog.position;
        toEnemy.y = 0f;

        transform.position = dog.position;
        baseRotation = Quaternion.LookRotation(toEnemy);
        transform.rotation = baseRotation;

        swayTime = 0f;
        battleCam.SetActive(true);
    }

    public void End()
    {
        thinking = false;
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
}
