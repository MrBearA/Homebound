using UnityEngine;
using UnityEngine.Playables;


public class DogAnimation : MonoBehaviour
{
    public float walkThreshold = 0.1f;
    public float runThreshold = 2.5f;
    public float walkAnimSpeed = 0.93f;
    public float runAnimSpeed = 4f;
     public bool inBattle; 

    private CharacterController controller;
    private Animator animator;
    private string currentState = "";

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
    }

    // Update is called once per frame
    void Update()
    {
        if (inBattle) return;   
        if(animator == null) return;
        Vector3  velocity = controller.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;

        if(speed > runThreshold)
        {
            PlayState("Run");
            animator.speed = speed / runAnimSpeed;
        }
        else if(speed > walkThreshold)
        {
            PlayState("Walk");
            animator.speed = speed / walkAnimSpeed;
        }
        else
        {
            PlayState("Idle");
            animator.speed = 1f;
        }
    }

    public void PlayState(string state)
    {
        if(state == currentState) return;
        currentState = state;
        animator.CrossFade(state, 0.15f);
    }

        public void PlayOnce(string state)
    {
        currentState = state;
        animator.speed = 1f;                     
        animator.CrossFade(state, 0.1f, 0, 0f);   
    }
}
