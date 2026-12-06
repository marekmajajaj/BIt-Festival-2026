using UnityEngine;
using System.Collections.Generic;

// Prefab: SpriteRenderer + Collider2D (Is Trigger = ON) + Rigidbody2D + ten skrypt
//[RequireComponent(typeof(Rigidbody2D))]
public abstract class SpellProjectile : MonoBehaviour
{
    protected SpellData spellData;
    protected Collider2D owner;
   
    protected GameObject spriteObject;
    protected SpriteRenderer spriteRenderer;
    protected Animator spriteAnimator;

    protected Rigidbody2D rb;

    private HashSet<IDamageable> affectedTargets = new HashSet<IDamageable>();

    protected void CheckInitialOverlaps()
    {
        Collider2D projectileCollider = GetComponent<Collider2D>();

        if (projectileCollider == null) return;

        Collider2D[] results = new Collider2D[64];

        int count = projectileCollider.Overlap(ContactFilter2D.noFilter, results);

        for (int i = 0; i < count; i++)
        {
            if (results[i] != null)
            {
                OnTriggerEnter2D(results[i]);
            }
        }
    }

    protected void CreateCollider(SpellData.SpellHitboxType type, float sizeX, float sizeY)
    {
        // Create Rigidbody2D if it doesn't already exist
        rb = GetComponent<Rigidbody2D>();

        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody2D>();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        //rb.freezeRotation = true;

        // Create the appropriate collider
        switch (type)
        {
            case SpellData.SpellHitboxType.Circle:
                {
                    CircleCollider2D circle = gameObject.AddComponent<CircleCollider2D>();
                    circle.radius = sizeX;
                    circle.isTrigger = true;
                    break;
                }

            case SpellData.SpellHitboxType.Box:
                {
                    BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(sizeX, sizeY);
                    box.isTrigger = true;
                    break;
                }
        }
    }

    protected void CreateSprite(float angle)
    {
        if (spellData.animatedSprite != null)
        {
            Animator animator = spriteObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = spellData.animatedSprite;
        }
        else
        {
            spriteRenderer.sprite = spellData.sprite;
        }

        spriteObject.transform.localScale = Vector3.one * spellData.spriteScale;

        if (spellData.spriteKeepHorizontal == true)
        {
            spriteObject.transform.rotation = Quaternion.Euler(0, 0, spellData.spriteRotate);
            spriteRenderer.flipX = Mathf.Abs(angle) > 90f;
        }
        else
        {
            spriteObject.transform.localRotation = Quaternion.Euler(0, 0, spellData.spriteRotate);
            spriteRenderer.flipY = Mathf.Abs(angle) > 90f;
        }
    }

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
