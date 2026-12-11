using UnityEngine;

[CreateAssetMenu(fileName = "BaseStats", menuName = "Scriptable Objects/BaseStats")]
public class BaseStats : ScriptableObject
{

    //human needs
    public int hunger = 10;
    public int sleep = 10;
    public int love = 10;
    //worm needs
    public int happiness = 10;
    
}
