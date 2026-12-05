using UnityEngine;
using System.Collections.Generic;

public abstract class SpellData : ScriptableObject
{
    public enum SpellHitboxType
    {
        Box,
        Circle
    }

    [Header("Basic Info")]
    public string spellName;

    [TextArea]
    public string description;

    [Header("Composition")]
    public List<SpellElement> elements;

    [Header("Cost")]
    public float costWater;
    public float costFire;
    public float costEarth;
    public float costLightning;
}
