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

    Quaternion baseRotation;
    float swayTime;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        battleCam.SetActive(false);
        normalFov = enemyCam.Lens.FieldOfView;
        Home();
    }

    public void Begin(Transform dog, Transform enemy)
    {
        Vector3 toEnemy = enemy.position - dog.position;
        toEnemy.y = 0f;

        transform.position = dog.position;
        baseRotation = Quaternion.LookRotation(toEnemy);
        transform.rotation = baseRotation;

        swayTime = 0f;
        dogCam.LookAt = dog;
        enemyCam.LookAt = enemy;
        defendCam.LookAt = enemy;
        Home();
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

    public void FocusDog()
    {
        Home();
        dogCam.gameObject.SetActive(true);
    }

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
        Home();
        defendCam.gameObject.SetActive(true);
    }

    public void WinShot(bool close) 
    { 
        float fov = close ? farPushFov : pushFov;
        Shake(0.5f); 
        StartCoroutine(SlowMo(0.4f, 0.8f)); 
        StartCoroutine(PushIn(1.5f, fov)); 
    } 
}


