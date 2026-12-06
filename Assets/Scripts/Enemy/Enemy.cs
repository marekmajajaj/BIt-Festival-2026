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
    [SerializeField] private float strongElementModifier = 1.5f;

    [Header("Statystyki")]
    [SerializeField] private float maxHealth = 20f;
    [SerializeField] private float moveSpeed = 1.5f;
    [SerializeField] private float attackDamage = 5f;
    [SerializeField] private float attackCooldown = 1f;
    [Tooltip("Odległość od krawędzi kryształu, z której przeciwnik atakuje")]
    [SerializeField] private float attackRange = 0.2f;
    [SerializeField] private float knockbackDecay = 8f;

    [Header("Poruszanie w grupie")]
    [Tooltip("Promień, w którym przeciwnik reaguje na innych przeciwników")]
    [SerializeField] private float separationRadius = 1.2f;
    [Tooltip("Ogólna siła reakcji na innych (odsuwanie + wymijanie). 0 = idą jeden za drugim.")]
    [SerializeField] private float separationWeight = 1.5f;
    [Tooltip("Jak mocno wymija bokiem przeciwnika idącego przed nim (zamiast za nim hamować)")]
    [SerializeField] private float sidestepWeight = 1.5f;
    [Tooltip("Jak szeroko rozchodzą się w otwartym terenie (jednostki). 0 = wszyscy celują w środek kryształu.")]
    [SerializeField] private float laneSpread = 3f;
    [Tooltip("Od tej odległości od kryształu orkowie przestają trzymać swój tor i idą prosto na kryształ")]
    [SerializeField] private float laneFadeDistance = 1.5f;
    [Tooltip("Co ile sekund sprawdzać, czy do kryształu jest prosta, wolna droga")]
    [SerializeField] private float lineOfSightCheckInterval = 0.25f;
    [Tooltip("Po ilu sekundach bez postępu przeciwnik uznaje, że utknął, i przestaje iść na skróty")]
    [SerializeField] private float stuckTime = 0.4f;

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
    private static bool radiusWarningShown;

    private float bodyRadius;
    private float laneOffset; // losowo od -1 do 1 – każdy ork ma trochę inny tor
    private float stuckTimer;
    private float forceFlowFieldUntil;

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

    private Vector2 knockbackVelocity;
    private Vector2 attractDirection;
    private float attractForce;
    private float slowMultiplier = 1f;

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

        // Promień ciała przeciwnika (połowa większego wymiaru collidera)
        Vector3 extents = myCollider.bounds.extents;
        bodyRadius = Mathf.Max(extents.x, extents.y);

        // Różne momenty sprawdzania drogi, żeby nie wszyscy liczyli w tej samej klatce
        nextLineOfSightCheck = UnityEngine.Random.Range(0f, lineOfSightCheckInterval);
        laneOffset = UnityEngine.Random.Range(-1f, 1f);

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

        if (flowField == null)
        {
            if (!radiusWarningShown)
                Debug.LogWarning("Enemy: brak FlowField na scenie – przeciwnicy idą prosto i nie omijają przeszkód.");
            radiusWarningShown = true;
        }
        else if (bodyRadius > flowField.AgentRadius + 0.05f && !radiusWarningShown)
        {
            Debug.LogWarning($"Enemy: collider przeciwnika \"{name}\" ma promień ok. {bodyRadius:0.00}, " +
                             $"a Agent Radius w FlowField to {flowField.AgentRadius:0.00}. " +
                             $"Ustaw Agent Radius na co najmniej {bodyRadius:0.00}, inaczej przeciwnicy będą zahaczać o ściany.");
            radiusWarningShown = true;
        }
    }

    private void FixedUpdate()
    {
        if (dead || target == null || target.IsDestroyed)
        {
            SetVelocity(Vector2.zero);
            SetAnimMoving(false);
            return;
        }

        // Knockback – liczony zawsze, żeby działał też na orki atakujące kryształ
        Vector2 currentKnockback = knockbackVelocity;
        knockbackVelocity = Vector2.Lerp(
            knockbackVelocity,
            Vector2.zero,
            knockbackDecay * Time.fixedDeltaTime
        );

        // Odległość krawędź-krawędź między przeciwnikiem a kryształem
        float distance = targetCollider != null
            ? myCollider.Distance(targetCollider).distance
            : Vector2.Distance(rb.position, target.transform.position);

        if (distance <= attackRange)
        {
            SetVelocity(currentKnockback); // stoi, chyba że został odrzucony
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

        Vector2 pathDir = GetPathDirection();
        Vector2 move = pathDir + GetSeparation(pathDir) * separationWeight;

        // Apply attraction
        if (attractForce > 0f)
        {
            move += attractDirection * attractForce;
            attractForce = Mathf.MoveTowards(attractForce, 0f, Time.fixedDeltaTime * 2f);
        }

        if (move.sqrMagnitude < 0.0001f)
            move = pathDir;

        UpdateStuckCheck();

        // Ruch własny (ze spowolnieniem) + knockback
        Vector2 walkVelocity = move.normalized * moveSpeed * slowMultiplier;
        SetVelocity(walkVelocity + currentKnockback);
        SetAnimMoving(slowMultiplier > 0f);
        FaceDirection(walkVelocity.x); // patrz tam, gdzie idzie, a nie tam, gdzie odrzuca knockback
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
            // Sprawdzamy prostą drogę z prawdziwym rozmiarem przeciwnika (+ mały zapas)
            hasLineOfSight = flowField.HasClearPath(pos, crystalPos, bodyRadius + 0.05f);
            nextLineOfSightCheck = Time.time + lineOfSightCheckInterval;
        }

        // Utknął – przez chwilę tylko po wyliczonej ścieżce, bez skrótów
        if (hasLineOfSight && Time.time >= forceFlowFieldUntil)
            return GetLaneDirection(pos, crystalPos, straight);

        Vector2 dir = flowField.GetDirection(pos);
        return dir != Vector2.zero ? dir : straight;
    }

    // W otwartym terenie każdy ork celuje w swój punkt obok kryształu (własny "tor"),
    // dzięki czemu nadchodzą szerokim frontem. Blisko kryształu przesunięcie znika.
    private Vector2 GetLaneDirection(Vector2 pos, Vector2 crystalPos, Vector2 straight)
    {
        if (laneSpread <= 0f) return straight;

        Vector2 toCrystal = crystalPos - pos;
        float d = toCrystal.magnitude;
        if (d < 0.01f) return straight;

        Vector2 side = new Vector2(-toCrystal.y, toCrystal.x) / d;
        float fade = Mathf.Clamp01((d - laneFadeDistance) / 4f);
        Vector2 aim = crystalPos + side * (laneOffset * laneSpread * fade);

        Vector2 dir = aim - pos;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : straight;
    }

    // Odsuwanie się od innych przeciwników + wymijanie bokiem tych, którzy idą z przodu
    private Vector2 GetSeparation(Vector2 moveDir)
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

            float closeness = 1f - Mathf.Clamp01(d / separationRadius);
            push += away.normalized * closeness;

            // Ktoś jest przed nami – zamiast hamować, wyminij go bokiem
            if (sidestepWeight > 0f && moveDir != Vector2.zero)
            {
                Vector2 toOther = -away.normalized;
                float ahead = Vector2.Dot(toOther, moveDir);

                if (ahead > 0.3f)
                {
                    Vector2 side = new Vector2(-moveDir.y, moveDir.x);
                    float sideDot = Vector2.Dot(side, toOther);

                    // Idź na stronę przeciwną do sąsiada; gdy stoi dokładnie przed nami – na stronę swojego "toru"
                    float sign;
                    if (Mathf.Abs(sideDot) < 0.05f)
                        sign = laneOffset >= 0f ? 1f : -1f;
                    else
                        sign = sideDot > 0f ? -1f : 1f;

                    push += side * (sign * ahead * closeness * sidestepWeight);
                }
            }
        }

        return push;
    }

    // Jeśli przeciwnik chce iść, a prawie stoi (np. przyciśnięty do ściany) – uznaj, że utknął.
    // Uwzględnia spowolnienie, żeby spowolniony ork nie był brany za zablokowanego.
    private void UpdateStuckCheck()
    {
        float expectedSpeed = moveSpeed * slowMultiplier;

        if (expectedSpeed > 0.01f && GetVelocity().magnitude < expectedSpeed * 0.25f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckTime)
            {
                forceFlowFieldUntil = Time.time + 2f;
                stuckTimer = 0f;
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    public void TakeDamage(float[] amount)
    {
        if (dead || amount == null) return;

        float damageTaken = 0;
        int e = (int)element;

        // +3 zamiast -1: w C# (-1) % 4 daje -1, więc Water (0) nie miałby słabości
        int strongIndex = (e + 3) % 4;   // żywioł zadający zwiększone obrażenia
        int neutralIndex = (e + 2) % 4;   // żywioł, który zadaje bazowe obrazenia

        for (int i = 0; i < 4 && i < amount.Length; i++)
        {
            if (i == strongIndex)            // Strong element
            {
                damageTaken += amount[i] * strongElementModifier;
            }
            else if (i == neutralIndex)       // Neutral elements
            {
                damageTaken += amount[i];
            }
        }

        health -= damageTaken;
        if (health <= 0f)
            Die();
    }

    public void Knockback(float force, Vector2 source)
    {
        if (dead || player == null) return;

        Vector2 direction = rb.position - source;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        knockbackVelocity += direction.normalized * force;
    }

    public void Attract(float force, Vector2 source)
    {
        if (dead || player == null) return;

        Vector2 direction = source - rb.position;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        attractDirection = direction.normalized;
        attractForce = Mathf.Max(attractForce, force);
    }

    public void AttractExit()
    {
        attractForce = 0f;
        attractDirection = Vector2.zero;
    }

    public void Slowness(float speedLoss)
    {
        if (dead || player == null) return;

        slowMultiplier = speedLoss;
    }

    public void SlownessExit()
    {
        slowMultiplier = 1f;
    }

    private void Die()
    {
        dead = true;

        if (player != null)
            player.AddStock(element, resourceReward);

        OnDied?.Invoke(this);
        Destroy(gameObject);
    }

    private Vector2 GetVelocity()
    {
#if UNITY_6000_0_OR_NEWER
        return rb.linearVelocity;
#else
        return rb.velocity;
#endif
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
