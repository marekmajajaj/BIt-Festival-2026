using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Ruch gracza w 4 kierunkach (góra/dół/lewo/prawo) bez grawitacji.
// Gracz zatrzymuje się na innych obiektach z Colliderami.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float speed = 5f;

    [Header("Dźwięk chodzenia")]
    [SerializeField] private AudioClip walkingSound;
    [Range(0f, 1f)]
    [SerializeField] private float walkingVolume = 0.6f;
    [Tooltip("Jak szybko dźwięk cichnie po zatrzymaniu (sekundy). Krótkie wyciszenie zapobiega trzaskom.")]
    [SerializeField] private float fadeOutTime = 0.1f;
    [Tooltip("Włączone: każdy nowy ruch gra dźwięk od początku. Wyłączone: dźwięk wznawia się tam, gdzie się zatrzymał.")]
    [SerializeField] private bool restartSoundOnMove = false;

    [Header("Animacja")]
    [Tooltip("Jeśli puste – weźmie Animator z tego obiektu lub dziecka")]
    [SerializeField] private Animator animator;
    [Tooltip("Nazwa parametru Bool w Animatorze")]
    [SerializeField] private string movingParameter = "IsMoving";
    [Tooltip("Jeśli puste – weźmie SpriteRenderer z tego obiektu lub dziecka")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Odwracaj postać w lewo/prawo zgodnie z kierunkiem ruchu")]
    [SerializeField] private bool flipWithMovement = true;
    [Tooltip("Zaznacz, jeśli na obrazku postać patrzy w prawo. Odznacz, jeśli w lewo.")]
    [SerializeField] private bool spriteFacesRight = true;

    private Rigidbody2D rb;
    private Vector2 input;
    private AudioSource walkSource;
    private bool walkPaused;
    private int movingHash;
    private bool hasMovingParameter;

    // Ostatni kierunek ruchu – w tę stronę lecą czary
    public Vector2 FacingDirection { get; private set; } = Vector2.down;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // Ustawienia pod grę widzianą z góry
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;                 // brak grawitacji
        rb.freezeRotation = true;             // gracz się nie obraca po zderzeniu
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate; // płynny obraz

        // Osobny AudioSource na kroki, zapętlony
        walkSource = gameObject.AddComponent<AudioSource>();
        walkSource.clip = walkingSound;
        walkSource.loop = true;
        walkSource.playOnAwake = false;
        walkSource.spatialBlend = 0f; // dźwięk 2D
        walkSource.volume = walkingVolume;

        // Animacja
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        movingHash = Animator.StringToHash(movingParameter);
        if (animator != null)
        {
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == movingHash && p.type == AnimatorControllerParameterType.Bool)
                    hasMovingParameter = true;
            }

            if (!hasMovingParameter)
                Debug.LogWarning($"PlayerMovement: Animator nie ma parametru Bool \"{movingParameter}\".");
        }
    }

    private void UpdateAnimation()
    {
        bool moving = input != Vector2.zero;

        if (animator != null && hasMovingParameter)
            animator.SetBool(movingHash, moving);

        // Odwracanie tylko przy ruchu w bok – przy ruchu w górę/dół zostaje ostatni kierunek
        if (flipWithMovement && spriteRenderer != null && input.x != 0f)
        {
            bool goingLeft = input.x < 0f;
            spriteRenderer.flipX = spriteFacesRight ? goingLeft : !goingLeft;
        }
    }

    private void Update()
    {
        // Odczyt klawiszy w Update (co klatkę)
        float x = 0f, y = 0f;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    y += 1f;
        }
#else
        x = Input.GetAxisRaw("Horizontal");
        y = Input.GetAxisRaw("Vertical");
#endif

        // normalized – po skosie gracz nie jest szybszy
        input = new Vector2(x, y).normalized;

        if (input != Vector2.zero)
            FacingDirection = input;

        UpdateWalkingSound();
        UpdateAnimation();
    }

    private void UpdateWalkingSound()
    {
        if (walkSource == null || walkSource.clip == null) return;

        // Nie graj kroków, gdy gra jest zatrzymana (np. koniec gry)
        bool moving = input != Vector2.zero && Time.timeScale > 0f;

        if (moving)
        {
            walkSource.volume = walkingVolume;

            if (!walkSource.isPlaying)
            {
                if (walkPaused && !restartSoundOnMove)
                    walkSource.UnPause();   // wznów od miejsca zatrzymania
                else
                    walkSource.Play();      // graj od początku

                walkPaused = false;
            }
        }
        else if (walkSource.isPlaying)
        {
            // Szybkie wyciszenie, potem pauza – bez trzasku i bez grania 4 sekund po jednym kroku
            float step = walkingVolume / Mathf.Max(0.01f, fadeOutTime) * Time.unscaledDeltaTime;
            walkSource.volume = Mathf.MoveTowards(walkSource.volume, 0f, step);

            if (walkSource.volume <= 0f)
            {
                walkSource.Pause();
                walkPaused = true;
            }
        }
    }

    private void FixedUpdate()
    {
        // Ruch przez fizykę, dzięki temu kolizje działają poprawnie
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = input * speed;
#else
        rb.velocity = input * speed;
#endif
    }
}
