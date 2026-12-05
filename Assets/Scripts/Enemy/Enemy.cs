using System;
using UnityEngine;

// Przeciwnik: idzie do kryształu i go atakuje. Gracza ignoruje.
// Po śmierci daje graczowi zasób swojego żywiołu.
// Prefab: SpriteRenderer + Rigidbody2D + Collider2D (NIE trigger) + ten skrypt.
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Enemy : MonoBehaviour, IDamageable
{
    [Header("Żywioł")]
    [SerializeField] private SpellElement element = SpellElement.Fire;
    [SerializeField] private int resourceReward = 1;
    [Tooltip("Pokoloruj sprite wg żywiołu (wyłącz, jeśli masz osobne grafiki)")]
    [SerializeField] private bool tintByElement = true;

    [Header("Statystyki")]
    [SerializeField] private float maxHealth = 20f;
    [SerializeField] private float moveSpeed = 1.5f;
    [SerializeField] private float attackDamage = 5f;
    [SerializeField] private float attackCooldown = 1f;
    [Tooltip("Odległość od krawędzi kryształu, z której przeciwnik atakuje")]
    [SerializeField] private float attackRange = 0.2f;

    private Rigidbody2D rb;
    private Collider2D myCollider;
    private Crystal target;
    private Collider2D targetCollider;
    private SpellCaster player;
    private float health;
    private float nextAttackTime;
    private bool dead;

    public SpellElement Element => element;
    public float Health => health;
    public float MaxHealth => maxHealth;
    public event Action<Enemy> OnDied;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        myCollider = GetComponent<Collider2D>();

        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        health = maxHealth;

        if (tintByElement)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = ElementColor(element);
        }
    }

    // Wywoływane przez spawner. Jeśli przeciwnik stoi na scenie od początku, znajdzie wszystko sam w Start().
    public void Init(Crystal crystal, SpellCaster caster)
    {
        target = crystal;
        player = caster;
        targetCollider = crystal != null ? crystal.GetComponent<Collider2D>() : null;
    }

    // Spawner ustawia tym HP (łatwy / trudny przeciwnik)
    public void SetMaxHealth(float value)
    {
        maxHealth = Mathf.Max(1f, value);
        health = maxHealth;
    }

    private void Start()
    {
        if (target == null) Init(FindAny<Crystal>(), player);
        if (player == null) player = FindAny<SpellCaster>();
    }

    private void FixedUpdate()
    {
        if (dead || target == null || target.IsDestroyed)
        {
            SetVelocity(Vector2.zero);
            return;
        }

        // Odległość krawędź-krawędź między przeciwnikiem a kryształem
        float distance = targetCollider != null
            ? myCollider.Distance(targetCollider).distance
            : Vector2.Distance(rb.position, target.transform.position);

        if (distance > attackRange)
        {
            Vector2 dir = ((Vector2)target.transform.position - rb.position).normalized;
            SetVelocity(dir * moveSpeed);
        }
        else
        {
            SetVelocity(Vector2.zero);

            if (Time.time >= nextAttackTime)
            {
                target.TakeDamage(attackDamage);
                nextAttackTime = Time.time + attackCooldown;
            }
        }
    }

    public void TakeDamage(float amount, int[] resourceCounts)
    {
        if (dead) return;

        health -= amount;
        if (health <= 0f)
            Die();
    }

    private void Die()
    {
        dead = true;

        if (player != null)
            player.AddStock(element, resourceReward);

        OnDied?.Invoke(this);
        Destroy(gameObject);
    }

    private void SetVelocity(Vector2 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    public static Color ElementColor(SpellElement type)
    {
        switch (type)
        {
            case SpellElement.Fire:      return new Color(1f, 0.35f, 0.1f);
            case SpellElement.Water:     return new Color(0.2f, 0.5f, 1f);
            case SpellElement.Earth:     return new Color(0.55f, 0.35f, 0.15f);
            case SpellElement.Lightning: return new Color(1f, 0.95f, 0.3f);
            default:                     return Color.white;
        }
    }

    private static T FindAny<T>() where T : UnityEngine.Object
    {
#if UNITY_2023_1_OR_NEWER
        return UnityEngine.Object.FindFirstObjectByType<T>();
#else
        return UnityEngine.Object.FindObjectOfType<T>();
#endif
    }
}
