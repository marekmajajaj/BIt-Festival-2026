using UnityEngine;

// Prefab: SpriteRenderer + Collider2D (Is Trigger = ON) + Rigidbody2D + ten skrypt
//[RequireComponent(typeof(Rigidbody2D))]
public class SpellProjectilePersonal : SpellProjectile
{
    private SpellDataPersonal personal;

    public void Init(Vector2 direction, SpellDataPersonal spellDataPersonal, Collider2D ownerCollider)
    {
        float angle;

        spellData = spellDataPersonal;
        personal = spellDataPersonal;
        owner = ownerCollider;

        // Obrót w stronę lotu
        angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        // Sprite from spell data
        spriteRenderer.sprite = spellData.sprite;
        spriteObject.transform.localScale = Vector3.one * spellData.spriteScale;
        if(spellData.spriteKeepHorizontal == true)
        {
            spriteObject.transform.rotation = Quaternion.Euler(0, 0, 0);
            spriteRenderer.flipX = Mathf.Abs(angle) > 90f;
        }
        else
        {
            spriteObject.transform.localRotation = Quaternion.Euler(0, 0, 0);
            spriteRenderer.flipY = Mathf.Abs(angle) > 90f;
        }

        CreateCollider(spellData.hitboxType, spellData.hitboxStartSizeX, spellData.hitboxStartSizeY);


#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = direction.normalized * personal.velocity;
#else
        rb.velocity = direction.normalized * spellData.velocity;
#endif

        Destroy(gameObject, spellData.maxDuration);
    }

}
