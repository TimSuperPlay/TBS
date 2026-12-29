using System;
using UnityEngine;

[CreateAssetMenu(fileName = "TileConfig", menuName = "Scriptable Objects/TileConfig")]
public class TileConfig : ScriptableObject
{
    public string tileName, resourceName;
    public Sprite sprite;
    public Chances[] neighbourSpawnChances;
    public int defaultChance;
    [Header("Changes depending on figures weight")]
    public float normalSpeedOn, lightSpeedOn, heavySpeedOn; //наконец сделать зафисимость к тайлам у фигур
    public bool isCanBuild = true;
    public int minGroupSize = 4;
    [Range(0, 255)] public float Heat = 120, Height = 120;

}

[Serializable]
public class Chances
{
    public string neighbour;
    [Range(0, 100)] public int chance;
}
