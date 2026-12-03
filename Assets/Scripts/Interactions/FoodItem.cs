using UnityEngine;

public enum FoodType { Clean, Dirty, Spoiled, Unsafe }

public class FoodItem : MonoBehaviour
{
    public string foodName = "Pandesal";
    public FoodType type = FoodType.Clean;
    public bool notFood = false;   // ★ NEW: carry-only items (like the Collar) that can't be eaten

    public bool IsSafe()
    {
        return type == FoodType.Clean;
    }
}