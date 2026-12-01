using UnityEngine;

public class BattleTrigger : MonoBehaviour
{
    public BattleManager battleManager;
    public BattleOpponent enemy;

    void OnTriggerEnter(Collider other)
    {
        DogMovement dog = other.GetComponent<DogMovement>();
        if (dog == null)
        {
            return;
        }

        if (enemy.respected)
        {
            Debug.Log("Brutus nods. You may pass.");
            return;
        }

        if(battleManager.state != BattleState.Idle)
        {
            return;
        }

        battleManager.enemy = enemy;
        battleManager.StartBattle();
    }
}
