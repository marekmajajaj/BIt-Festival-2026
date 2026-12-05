using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellPersonal",
    menuName = "Spell/Personal"
)]
public class SpellDataPersonal : SpellData
{
    public SpellType type = SpellType.Personal;

    [Header("Attack")]
    public float damageWater;
    public float damageFire;
    public float damageEarth;
    public float damageLightning;

    [Header("Stats")]
    public float range;
    public float size;
    public float duration;

    [Header("Hitbox")]
    public SpellHitboxType hitboxType;
    public float hitboxSizeX;
    public float hitboxSizeY;
}
