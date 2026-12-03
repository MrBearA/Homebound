using UnityEngine;

public class StrayDog : MonoBehaviour
{

    public string dogName = "Pip";
    public bool helped = false;
    public float backAwayDistance = 1.5f;
    public bool wantsCollar = false;

    private bool greeted = false;

    public bool ReceiveFood(FoodItem food)
    {
        if (helped)
        {
            UIManager.Instance.Say(dogName, "Busog na me, Thanks!!!");
            return false;
        }

        if (wantsCollar)
        {
            if (food.foodName == "Red Collar")
            {
                helped = true;
                GameState.miloHelped = true;
                UIManager.Instance.Say(dogName, "Woof! Woof! Thank you for the collar!");
                return true;
            }
            else
            {
                UIManager.Instance.Say(dogName, "Woof! I want a collar, not a " + food.foodName + "!");
                return false;
            }
        }

        if (food.IsSafe() && !food.notFood)
        {
            helped = true;
            GameState.pipHelped = true;
            UIManager.Instance.Say(dogName, "Happy eating the " + food.foodName + "! Thank you for helping me!");
            return true;
        }

        Vector3 awayDirection = transform.position - food.transform.position;
        awayDirection.y = 0f;
        awayDirection.Normalize();
        transform.position += awayDirection * backAwayDistance;


        UIManager.Instance.Say(dogName, " Sniffs the " + food.foodName + " Yuck so gross..");
        return false;
    }

    public void Greet()
    {
        if(!greeted)
        {
            UIManager.Instance.Say(dogName, "  Woof! Woof!");
            greeted = true;
        }
        else
        {
            if(helped)
            {
                UIManager.Instance.Say(dogName, "Woof! Thanks for helping me!");
            }
        }

    }
}
