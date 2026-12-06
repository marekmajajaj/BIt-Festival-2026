using System;
using UnityEngine;

// Przeciwnik: idzie do kryształu (omijając przeszkody i las dzięki FlowField) i go atakuje.
// Gracza ignoruje. Po śmierci daje graczowi zasób swojego żywiołu.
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

    [Header("Poruszanie w grupie")]
    [Tooltip("Promień, w którym przeciwnik odsuwa się od innych – dzięki temu po wyjściu ze ścieżki rozchodzą się w szereg")]
    [SerializeField] private float separationRadius = 0.8f;
    [Tooltip("Siła odsuwania się od innych. 0 = idą jeden za drugim.")]
    [SerializeField] private float separationWeight = 1.2f;
    [Tooltip("Co ile sekund sprawdzać, czy do kryształu jest prosta, wolna droga")]
    [SerializeField] private float lineOfSightCheckInterval = 0.25f;

    [Header("Animacja (opcjonalnie)")]
    [Tooltip("Jeśli puste – weźmie Animator z tego obiektu lub dziecka")]
    [SerializeField] private Animator animator;
    [Tooltip("Parametr Bool: true = chodzi, false = stoi (Idle)")]
    [SerializeField] private string movingParameter = "IsMoving";
    [Tooltip("Parametr Trigger wywoływany przy każdym ataku (zostaw, jeśli nie masz animacji ataku)")]
    [SerializeField] private string attackTrigger = "Attack";
    [Tooltip("Jeśli puste – weźmie SpriteRenderer z tego obiektu lub dziecka")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private bool flipWithMovement = true;
    [Tooltip("Zaznacz, jeśli na obrazku ork patrzy w prawo. Odznacz, jeśli w lewo.")]
    [SerializeField] private bool spriteFacesRight = true;

    private static readonly Collider2D[] neighbours = new Collider2D[16];

    private int movingHash;
    private int attackHash;
    private bool hasMovingParameter;
    private bool hasAttackTrigger;

    private Rigidbody2D rb;
    private Collider2D myCollider;
    private Crystal target;
    private Collider2D targetCollider;
    private SpellCaster player;
    private FlowField flowField;
    private ContactFilter2D neighbourFilter;
    private float health;
    private float nextAttackTime;
    private float nextLineOfSightCheck;
    private bool hasLineOfSight;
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

        neighbourFilter = new ContactFilter2D();
        neighbourFilter.useTriggers = false;

        // Różne momenty sprawdzania drogi, żeby nie wszyscy liczyli w tej samej klatce
        nextLineOfSightCheck = UnityEngine.Random.Range(0f, lineOfSightCheckInterval);

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        movingHash = Animator.StringToHash(movingParameter);
        attackHash = Animator.StringToHash(attackTrigger);
        if (animator != null)
        {
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == movingHash && p.type == AnimatorControllerParameterType.Bool) hasMovingParameter = true;
                if (p.nameHash == attackHash && p.type == AnimatorControllerParameterType.Trigger) hasAttackTrigger = true;
            }
        }

        if (tintByElement && spriteRenderer != null)
            spriteRenderer.color = ElementColor(element);
    }

    private void SetAnimMoving(bool moving)
    {
        if (animator != null && hasMovingParameter)
            animator.SetBool(movingHash, moving);
    }

    // Odwróć sprite w stronę kierunku (tylko gdy wyraźny ruch w bok)
    private void FaceDirection(float x)
    {
        if (!flipWithMovement || spriteRenderer == null || Mathf.Abs(x) < 0.05f) return;
        bool goingLeft = x < 0f;
        spriteRenderer.flipX = spriteFacesRight ? goingLeft : !goingLeft;
    }

    // Wywoływane przez spawner. Jeśli przeciwnik stoi na scenie od początku, znajdzie wszystko sam w Start().
    public void Init(Crystal crystal, SpellCaster caster, FlowField field)
    {
        target = crystal;
        player = caster;
        flowField = field;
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
        if (target == null) Init(FindAny<Crystal>(), player, flowField);
        if (player == null) player = FindAny<SpellCaster>();
        if (flowField == null) flowField = FindAny<FlowField>();
    }

    private void FixedUpdate()
    {
        if (dead || target == null || target.IsDestroyed)
        {
            SetVelocity(Vector2.zero);
            SetAnimMoving(false);
            return;
        }

        // Odległość krawędź-krawędź między przeciwnikiem a kryształem
        float distance = targetCollider != null
            ? myCollider.Distance(targetCollider).distance
            : Vector2.Distance(rb.position, target.transform.position);

        if (distance <= attackRange)
        {
            SetVelocity(Vector2.zero);
            SetAnimMoving(false);
            FaceDirection(target.transform.position.x - rb.position.x); // patrz na kryształ

            if (Time.time >= nextAttackTime)
            {
                target.TakeDamage(attackDamage);
                nextAttackTime = Time.time + attackCooldown;

                if (animator != null && hasAttackTrigger)
                    animator.SetTrigger(attackHash);
            }
            return;
        }

        Vector2 move = GetPathDirection() + GetSeparation() * separationWeight;
        if (move.sqrMagnitude < 0.0001f)
            move = GetPathDirection();

        Vector2 velocity = move.normalized * moveSpeed;
        SetVelocity(velocity);
        SetAnimMoving(true);
        FaceDirection(velocity.x);
    }

    // Kierunek do kryształu: prosto, jeśli droga wolna, w przeciwnym razie wg FlowField
    private Vector2 GetPathDirection()
    {
        Vector2 pos = rb.position;
        Vector2 crystalPos = target.transform.position;
        Vector2 straight = (crystalPos - pos).normalized;

        if (flowField == null || !flowField.IsBuilt)
            return straight;

        if (Time.time >= nextLineOfSightCheck)
        {
            hasLineOfSight = flowField.HasClearPath(pos, crystalPos);
            nextLineOfSightCheck = Time.time + lineOfSightCheckInterval;
        }

        if (hasLineOfSight)
            return straight;

        Vector2 dir = flowField.GetDirection(pos);
        return dir != Vector2.zero ? dir : straight;
    }

    // Odsuwanie się od innych przeciwników – rozchodzą się na boki zamiast iść gęsiego
    private Vector2 GetSeparation()
    {
        if (separationRadius <= 0f || separationWeight <= 0f)
            return Vector2.zero;

        int count = Physics2D.OverlapCircle(rb.position, separationRadius, neighbourFilter, neighbours);
        Vector2 push = Vector2.zero;

        for (int i = 0; i < count; i++)
        {
            Collider2D other = neighbours[i];
            if (other == null || other == myCollider) continue;
            if (!other.TryGetComponent(out Enemy _)) continue;

            Vector2 away = rb.position - (Vector2)other.transform.position;
            float d = away.magnitude;

            if (d < 0.0001f)
                away = UnityEngine.Random.insideUnitCircle; // stoją w tym samym miejscu – rozsuń losowo

            push += away.normalized * (1f - Mathf.Clamp01(d / separationRadius));
        }

        return push;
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
