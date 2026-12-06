using UnityEngine;
using UnityEngine.UI;

// Pasek postępu rundy: rośnie z każdym zabitym orkiem,
// pełny po zabiciu ostatniego orka w rundzie. Na początku nowej rundy wraca do zera.
// Dodaj na obiekt paska w Canvasie.
public class RoundProgressBar : MonoBehaviour
{
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("Obraz wypełnienia paska (Image Type = Filled, musi mieć Source Image)")]
    [SerializeField] private Image fillImage;
    [Tooltip("Szybkość płynnego dopełniania paska (0 = skok od razu)")]
    [SerializeField] private float fillSpeed = 2f;

    private void Start()
    {
        if (spawner == null)
        {
#if UNITY_2023_1_OR_NEWER
            spawner = FindFirstObjectByType<EnemySpawner>();
#else
            spawner = FindObjectOfType<EnemySpawner>();
#endif
        }

        if (spawner == null)
            Debug.LogWarning("RoundProgressBar: nie znaleziono EnemySpawner na scenie.");

        if (fillImage == null)
        {
            Debug.LogWarning("RoundProgressBar: przypisz Fill Image.");
            return;
        }

        // Ustawienia wypełniania od lewej do prawej
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 0f;

        if (fillImage.sprite == null)
            Debug.LogWarning("RoundProgressBar: Fill Image nie ma Source Image – bez sprite'a pasek nie będzie się wypełniał.");
    }

    private void Update()
    {
        if (spawner == null || fillImage == null) return;

        float target = spawner.RoundProgress;
        float current = fillImage.fillAmount;

        // Nowa runda (spadek) – od razu do zera; wzrost – płynnie
        if (target < current || fillSpeed <= 0f)
            fillImage.fillAmount = target;
        else
            fillImage.fillAmount = Mathf.MoveTowards(current, target, fillSpeed * Time.unscaledDeltaTime);
    }
}
