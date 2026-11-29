using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum BattleState {Idle, PlayerTurn, EnemyTurn, Won, Lost}

public class BattleManager : MonoBehaviour
{
    public BattleOpponent enemy;
    public float maxCourage = 10f;
    public float courage;
    public BattleState state;
    public DogMovement dog;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        state = BattleState.Idle;          // no battle until someone starts one
    }

    public void StartBattle()
    {
        enemy.ResetForBattle();
        courage = maxCourage;
        state = BattleState.PlayerTurn;
        dog.enabled = false;               // freeze the dog (you did this in HomeGoal!)
        Debug.Log("A standoff begins! Your turn. 1 Bark, 2 Hold Ground, 3 Play Bow");
    }

    void EndBattle()
    {
        state = BattleState.Idle;
        dog.enabled = true;                // the dog can walk again
        Debug.Log("The standoff is over.");
    }

    // Update is called once per frame
    void Update()
    {
        if (state == BattleState.Idle && Keyboard.current.bKey.wasPressedThisFrame)
        {
            StartBattle();
        }

        if (state == BattleState.PlayerTurn)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) PlayerMove(MoveKind.Loud, 2f);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) PlayerMove(MoveKind.Firm, 2f);
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) PlayerMove(MoveKind.Gentle, 3f);
        }
    }

    void PlayerMove(MoveKind kind, float power)
    {
        enemy.TakeHit(kind, power);

        if (enemy.respected)
        {
            state = BattleState.Won;
            Debug.Log("You won the standoff!");
            EndBattle();
            return;
        }

        state = BattleState.EnemyTurn;
        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        Debug.Log(enemy.displayName + " is winding up...");
        yield return new WaitForSeconds(Random.Range(0.6f, 1.2f));

        courage -= 2f;
        Debug.Log(enemy.displayName + " lunges! Courage: " + courage + "/" + maxCourage);
        yield return new WaitForSeconds(0.5f);

        enemy.AdvanceMood();

        if (courage <= 0f)
        {
            courage = 0f;
            state = BattleState.Lost;
            Debug.Log("You back away... You lost the standoff.");
            EndBattle();
            yield break;
        }

        state = BattleState.PlayerTurn;
        Debug.Log("You turn. Brutus looks " + enemy.mood + ".");
    }
}
