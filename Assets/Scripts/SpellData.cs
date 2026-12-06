using UnityEngine;
using UnityEditor;
using System.Collections.Generic;




public interface IDamageable
{
    void TakeDamage(float[] amount);

    void Knockback(float force, Vector2 source);

    void Attract(float force, Vector2 source);
    void AttractExit();

    void Slowness(float loss);
    void SlownessExit();
}

public abstract class SpellData : ScriptableObject
{
    public enum SpellHitboxType
    {
        Box,
        Circle
    }

    protected SpellType spellType;

[Header("UI")]
[Tooltip("Grafika czaru w księdze i w okienku odkrycia")]
public Sprite icon;
    [Header("Basic Info")]
    public string spellName = "Spell Name";

    // [TextArea]
    // public string description;

    [Header("Composition")]
    public List<SpellElement> elements;

    [Header("Cost")]
    public int costWater = 0;
    public int costFire = 0;
    public int costEarth = 0;
    public int costLightning = 0;

    [Header("Damage")]
    public float damageWater = 0;
    public float damageFire = 0;
    public float damageEarth = 0;
    public float damageLightning = 0;

    [Header("Atributes")]
    public float maxDuration = 5;
    public SpellDamageType damageType = SpellDamageType.SingleHit;
    public float knockback = 0;
    public bool attractEnemies = false;
    public float attractForce = 1;
    public bool applySlowness = false;
    public float slownessMultiplier = 0.1f;

    [Header("Hitbox")]
    public SpellHitboxType hitboxType;
    public float hitboxStartSizeX = 1;
    public float hitboxStartSizeY = 1;

    public bool changeSizeOverTime = false;
    public float hitboxEndSizeX = 1;
    public float hitboxEndSizeY = 1;

    [Header("Image")]
    public Sprite sprite;
    public RuntimeAnimatorController animatedSprite;
    public float spriteScale = 1;
    public float spriteRotate = 0;
    public bool spriteKeepHorizontal = false;

    public SpellType GetSpellType() { return spellType; }
}
