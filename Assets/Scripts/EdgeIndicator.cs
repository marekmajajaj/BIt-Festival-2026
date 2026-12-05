using UnityEngine;

// Wskaźnik (strzałka, wykrzyknik) pokazujący, gdzie coś jest.
// Gdy cel jest poza ekranem – wskaźnik stoi przy krawędzi ekranu od strony celu.
// Gdy cel jest widoczny – wskaźnik stoi przy celu (przesunięty o On Screen Offset).
// Prefab: obiekt ze SpriteRenderer (ustaw wysokie Order in Layer) + ten skrypt.
[DefaultExecutionOrder(1000)] // po kamerze, żeby nie drgał
public class EdgeIndicator : MonoBehaviour
{
    [Tooltip("Odstęp od krawędzi ekranu (jednostki świata)")]
    [SerializeField] private float screenMargin = 0.6f;
    [Tooltip("Obracaj wskaźnik w stronę celu (strzałka: tak, wykrzyknik: nie)")]
    [SerializeField] private bool rotateTowardsTarget = true;
    [Tooltip("Korekta obrotu, jeśli grafika nie wskazuje w prawo (wskazuje w górę = -90)")]
    [SerializeField] private float angleOffset = 0f;
    [Tooltip("Gdy cel jest na ekranie: przesunięcie wskaźnika względem celu")]
    [SerializeField] private Vector2 onScreenOffset = new Vector2(0f, 1f);
    [Tooltip("Ukryj wskaźnik, gdy cel jest widoczny na ekranie")]
    [SerializeField] private bool hideWhenTargetOnScreen = false;
    [Tooltip("Miganie (razy na sekundę). 0 = bez migania.")]
    [SerializeField] private float blinkFrequency = 0f;

    private Camera cam;
    private Transform targetTransform;
    private Vector3 targetPoint;
    private Renderer[] renderers;

    private void Awake()
    {
        cam = Camera.main;
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    // Wskaż stały punkt (np. miejsce spawnu)
    public void SetTarget(Vector3 worldPoint)
    {
        targetTransform = null;
        targetPoint = worldPoint;
        UpdateIndicator();
    }

    // Wskaż obiekt (np. kryształ)
    public void SetTarget(Transform target)
    {
        targetTransform = target;
        if (target != null) targetPoint = target.position;
        UpdateIndicator();
    }

    private void LateUpdate()
    {
        UpdateIndicator();
    }

    public void UpdateIndicator()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        if (targetTransform != null)
            targetPoint = targetTransform.position;

        Vector2 camPos = cam.transform.position;
        float halfHeight = Mathf.Max(0f, cam.orthographicSize - screenMargin);
        float halfWidth = Mathf.Max(0f, cam.orthographicSize * cam.aspect - screenMargin);

        Vector2 target = targetPoint;
        Vector2 delta = target - camPos;
        bool onScreen = Mathf.Abs(delta.x) <= halfWidth && Mathf.Abs(delta.y) <= halfHeight;

        Vector2 pos;
        if (onScreen)
        {
            pos = target + onScreenOffset;
        }
        else
        {
            // Punkt na krawędzi ekranu w linii od środka kamery do celu
            float scaleX = delta.x != 0f ? halfWidth / Mathf.Abs(delta.x) : float.MaxValue;
            float scaleY = delta.y != 0f ? halfHeight / Mathf.Abs(delta.y) : float.MaxValue;
            pos = camPos + delta * Mathf.Min(scaleX, scaleY);
        }

        transform.position = new Vector3(pos.x, pos.y, transform.position.z);

        if (rotateTowardsTarget)
        {
            Vector2 look = onScreen ? target - pos : delta;
            if (look.sqrMagnitude > 0.000001f)
            {
                float angle = Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle + angleOffset);
            }
        }

        bool visible = !(onScreen && hideWhenTargetOnScreen);
        if (visible && blinkFrequency > 0f)
            visible = Mathf.Repeat(Time.unscaledTime * blinkFrequency, 1f) < 0.5f;

        foreach (var r in renderers)
            if (r != null) r.enabled = visible;
    }
}
