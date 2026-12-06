using UnityEngine;

// Prefab: SpriteRenderer + Collider2D (Is Trigger = ON) + Rigidbody2D + ten skrypt
[RequireComponent(typeof(Rigidbody2D))]
public class SpellProjectilePersonal : MonoBehaviour
{
    private SpellDataPersonal spellData;
    private Collider2D owner;

    private GameObject spriteObject;
    private SpriteRenderer spriteRenderer;

    private float damage;
    private int[] tmp = { 0, 0, 0, 0 };

    private void Awake()
    {
        spriteObject = new GameObject("Sprite");
        spriteObject.transform.SetParent(transform, false);

        spriteRenderer = spriteObject.AddComponent<SpriteRenderer>();
    }

    public void Init(Vector2 direction, SpellDataPersonal spellDataPersonal, Collider2D ownerCollider)
    {
        float angle;

        spellData = spellDataPersonal;
        owner = ownerCollider;

        // Więcej zasobów = mocniejszy i większy czar
        // TODO: Rozdzielić na typy
        damage = spellData.damageEarth + spellData.damageFire + spellData.damageLightning + spellData.damageWater;
        // transform.localScale = Vector3.one;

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

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = direction.normalized * spellData.velocity;
#else
        rb.velocity = direction.normalized * spellData.velocity;
#endif

        Destroy(gameObject, spellData.maxDuration);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == owner || other.isTrigger) return; // nie trafiaj w rzucającego

        var target = other.GetComponentInParent<IDamageable>();
        if (target != null)
            target.TakeDamage(damage, tmp);

        Destroy(gameObject);
    }
}
