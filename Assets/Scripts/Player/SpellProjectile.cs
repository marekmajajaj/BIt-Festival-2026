using UnityEngine;

// Opcjonalnie: dodaj ten interfejs do wrogów, żeby czary zadawały im obrażenia
public interface IDamageable
{
    void TakeDamage(float amount, int[] resourceCounts);
}

// Prefab: SpriteRenderer + Collider2D (Is Trigger = ON) + Rigidbody2D + ten skrypt
[RequireComponent(typeof(Rigidbody2D))]
public class SpellProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 8f;
    [SerializeField] private float lifetime = 3f;
    [SerializeField] private float damagePerResource = 5f;
    [SerializeField] private float extraSizePerResource = 0.15f;

    // Kolory w kolejności enum ResourceType: Fire, Water, Earth, Lightning
    [SerializeField] private Color[] resourceColors =
    {
        new Color(1f, 0.35f, 0.1f),   // ogień
        new Color(0.2f, 0.5f, 1f),    // woda
        new Color(0.55f, 0.35f, 0.15f), // ziemia
        new Color(1f, 0.95f, 0.3f)    // piorun
    };

    private int[] counts;
    private float damage;
    private Collider2D owner;

    public void Init(Vector2 direction, int[] resourceCounts, Collider2D ownerCollider)
    {
        counts = resourceCounts;
        owner = ownerCollider;

        int total = 0;
        int dominant = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            total += counts[i];
            if (counts[i] > counts[dominant]) dominant = i;
        }

        // Więcej zasobów = mocniejszy i większy czar
        damage = total * damagePerResource;
        transform.localScale = Vector3.one * (1f + (total - 1) * extraSizePerResource);

        // Kolor wg zasobu, którego jest najwięcej
        var sr = GetComponent<SpriteRenderer>();
        if (sr != null && dominant < resourceColors.Length)
            sr.color = resourceColors[dominant];

        // Obrót w stronę lotu
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = direction.normalized * speed;
#else
        rb.velocity = direction.normalized * speed;
#endif

        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == owner || other.isTrigger) return; // nie trafiaj w rzucającego

        var target = other.GetComponentInParent<IDamageable>();
        if (target != null)
            target.TakeDamage(damage, counts);

        Destroy(gameObject);
    }
}
