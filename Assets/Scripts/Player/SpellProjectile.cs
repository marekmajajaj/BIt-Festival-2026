using UnityEngine;
using System.Collections.Generic;

// Prefab: SpriteRenderer + Collider2D (Is Trigger = ON) + Rigidbody2D + ten skrypt
[RequireComponent(typeof(Rigidbody2D))]
public abstract class SpellProjectile : MonoBehaviour
{
    protected SpellData spellData;
    protected Collider2D owner;
   
    protected GameObject spriteObject;
    protected SpriteRenderer spriteRenderer;

    private HashSet<IDamageable> affectedTargets = new HashSet<IDamageable>();

    protected void Awake()
    {
        spriteObject = new GameObject("Sprite");
        spriteObject.transform.SetParent(transform, false);

        spriteRenderer = spriteObject.AddComponent<SpriteRenderer>();
    }

    protected void OnTriggerEnter2D(Collider2D other)
    {
        if (other == owner || other.isTrigger) return; // nie trafiaj w rzucającego

        float[] damageAmount = { spellData.damageWater, spellData.damageFire, spellData.damageEarth, spellData.damageLightning };

        var target = other.GetComponentInParent<IDamageable>();
        if (target != null)
        {
            affectedTargets.Add(target);

            target.TakeDamage(damageAmount);

            if (spellData.knockback > 0.0001f)
            {
                target.Knockback(spellData.knockback, transform.position);
            }
            if (spellData.attractEnemies == true && spellData.attractForce > 0.0001f)
            {
                target.Attract(spellData.attractForce, transform.position);
            }
            if (spellData.applySlowness == true && spellData.slownessMultiplier > 0.0001f)
            {
                target.Slowness(spellData.slownessMultiplier);
            }
        }

        if(spellData.damageType == SpellDamageType.SingleHit)
            Destroy(gameObject);
    }

    protected void OnTriggerExit2D(Collider2D other)
    {
        if (other == owner || other.isTrigger) return; // nie trafiaj w rzucającego

        var target = other.GetComponentInParent<IDamageable>();
        if (target != null)
        {
            if (spellData.attractEnemies == true)
            {
                target.AttractExit();
            }
            if (spellData.applySlowness == true)
            {
                target.SlownessExit();
            }
        }

        affectedTargets.Remove(target);
    }

    protected void OnDestroy()
    {
        foreach (var target in affectedTargets)
        {
            if (target == null) continue;

            if (spellData.attractEnemies)
                target.AttractExit();

            if (spellData.applySlowness)
                target.SlownessExit();
        }

        affectedTargets.Clear();
    }
}
