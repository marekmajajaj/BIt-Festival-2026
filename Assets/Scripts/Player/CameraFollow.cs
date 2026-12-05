using UnityEngine;

// Kamera płynnie podąża za graczem i nie pokazuje nic poza granicami mapy.
// Dodaj na Main Camera (Projection = Orthographic).
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [Header("Cel")]
    [Tooltip("Jeśli puste – znajdzie gracza (obiekt z PlayerMovement)")]
    [SerializeField] private Transform target;
    [Tooltip("Czas wygładzania. 0 = kamera sztywno przyklejona do gracza.")]
    [SerializeField] private float smoothTime = 0.15f;
    [SerializeField] private Vector2 offset = Vector2.zero;

    [Header("Granice mapy")]
    [Tooltip("Collider2D obejmujący całą mapę (np. BoxCollider2D na tle, Is Trigger = ON)")]
    [SerializeField] private Collider2D boundsCollider;
    [Tooltip("Zaznacz, jeśli wolisz wpisać granice ręcznie zamiast używać collidera")]
    [SerializeField] private bool useManualBounds = false;
    [SerializeField] private Vector2 minBounds = new Vector2(-20f, -20f);
    [SerializeField] private Vector2 maxBounds = new Vector2(20f, 20f);

    private Camera cam;
    private Vector3 velocity;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (!cam.orthographic)
            Debug.LogWarning("CameraFollow: ustaw kamerę na Orthographic, inaczej granice nie będą liczone poprawnie.");
    }

    private void Start()
    {
        if (target == null)
        {
#if UNITY_2023_1_OR_NEWER
            var player = FindFirstObjectByType<PlayerMovement>();
#else
            var player = FindObjectOfType<PlayerMovement>();
#endif
            if (player != null) target = player.transform;
        }

        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = ClampToBounds(GetTargetPosition());

        if (smoothTime > 0f)
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
        else
            transform.position = desired;

        // Dla pewności – nigdy poza granicami
        transform.position = ClampToBounds(transform.position);
    }

    // Natychmiastowe ustawienie kamery na graczu (np. po teleporcie / restarcie)
    public void SnapToTarget()
    {
        if (target == null) return;
        transform.position = ClampToBounds(GetTargetPosition());
        velocity = Vector3.zero;
    }

    private Vector3 GetTargetPosition()
    {
        Vector3 pos = target.position + (Vector3)offset;
        pos.z = transform.position.z; // kamera zostaje na swojej wysokości Z
        return pos;
    }

    private bool TryGetBounds(out Vector2 min, out Vector2 max)
    {
        if (!useManualBounds && boundsCollider != null)
        {
            Bounds b = boundsCollider.bounds;
            min = b.min;
            max = b.max;
            return true;
        }

        if (useManualBounds)
        {
            min = minBounds;
            max = maxBounds;
            return true;
        }

        min = max = Vector2.zero;
        return false;
    }

    private Vector3 ClampToBounds(Vector3 pos)
    {
        if (cam == null || !TryGetBounds(out Vector2 min, out Vector2 max))
            return pos;

        // Połowa tego, co widzi kamera
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        pos.x = ClampAxis(pos.x, min.x, max.x, halfWidth);
        pos.y = ClampAxis(pos.y, min.y, max.y, halfHeight);
        return pos;
    }

    private static float ClampAxis(float value, float min, float max, float halfView)
    {
        float low = min + halfView;
        float high = max - halfView;

        // Mapa węższa niż widok kamery – wyśrodkuj
        if (low > high)
            return (min + max) * 0.5f;

        return Mathf.Clamp(value, low, high);
    }

    // Podgląd granic w edytorze (żółty prostokąt)
    private void OnDrawGizmosSelected()
    {
        if (!TryGetBounds(out Vector2 min, out Vector2 max)) return;

        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f);
        Vector3 size = new Vector3(max.x - min.x, max.y - min.y, 0f);
        Gizmos.DrawWireCube(center, size);
    }
}
