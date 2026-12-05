using UnityEngine;

// Pokazuje wykrzyknik od strony kryształu, gdy kryształ jest atakowany.
// Znika, gdy przez Hide After Seconds kryształ nie dostał obrażeń.
// Dodaj na obiekt kryształu (obok skryptu Crystal).
[RequireComponent(typeof(Crystal))]
public class CrystalAlert : MonoBehaviour
{
    [Tooltip("Prefab wykrzyknika ze skryptem EdgeIndicator")]
    [SerializeField] private EdgeIndicator alertPrefab;
    [Tooltip("Po ilu sekundach bez obrażeń wykrzyknik znika")]
    [SerializeField] private float hideAfterSeconds = 2f;

    private Crystal crystal;
    private EdgeIndicator alert;
    private float lastHitTime = float.NegativeInfinity;

    private void Awake()
    {
        crystal = GetComponent<Crystal>();
    }

    private void OnEnable()
    {
        crystal.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        crystal.OnDamaged -= HandleDamaged;
    }

    private void HandleDamaged(float amount)
    {
        lastHitTime = Time.time;

        if (alertPrefab == null) return;

        if (alert == null)
        {
            alert = Instantiate(alertPrefab);
            alert.SetTarget(transform);
        }

        if (!alert.gameObject.activeSelf)
        {
            alert.gameObject.SetActive(true);
            alert.UpdateIndicator();
        }
    }

    private void Update()
    {
        if (alert == null || !alert.gameObject.activeSelf) return;

        if (Time.time - lastHitTime > hideAfterSeconds)
            alert.gameObject.SetActive(false);
    }
}
