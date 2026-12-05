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

    private Rigidbody2D rb;
    private Vector2 input;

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
