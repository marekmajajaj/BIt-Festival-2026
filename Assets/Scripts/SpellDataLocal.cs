using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellLocal",
    menuName = "Spell/Local"
)]
public class SpellDataLocal : SpellData
{
    public SpellType type = SpellType.Local;

    [Header("Attack")]
    public float damageWater;
    public float damageFire;
    public float damageEarth;
    public float damageLightning;

    [Header("Cost")]
    public float costWater;
    public float costFire;
    public float costEarth;
    public float costLightning;

    [Header("Stats")]
    public float range;
    public float size;
    public float duration;

    [Header("Hitbox")]
    public SpellHitboxType hitboxType;
    public float hitboxSizeX;
    public float hitboxSizeY;
}
