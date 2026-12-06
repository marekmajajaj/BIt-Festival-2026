using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Zarządza końcem gry: po przegranej (zniszczony kryształ) lub wygranej (wszystkie rundy)
// pokazuje panel z przyciskami "Spróbuj ponownie" i "Wróć do menu".
// Dodaj na pusty obiekt "GameManager" na scenie gry.
public class GameManager : MonoBehaviour
{
    [Header("Panele (wyłączone na starcie)")]
    [Tooltip("Panel po przegranej")]
    [SerializeField] private GameObject gameOverPanel;
    [Tooltip("Panel po wygranej (opcjonalnie)")]
    [SerializeField] private GameObject victoryPanel;
    [Tooltip("Opóźnienie przed pokazaniem panelu (sekundy realnego czasu)")]
    [SerializeField] private float panelDelay = 1f;

    [Header("Przyciski (opcjonalnie – podepną się same)")]
    [Tooltip("Przyciski 'Spróbuj ponownie' – możesz dać po jednym z każdego panelu")]
    [SerializeField] private Button[] retryButtons;
    [Tooltip("Przyciski 'Wróć do menu' – możesz dać po jednym z każdego panelu")]
    [SerializeField] private Button[] menuButtons;

    [Header("Sceny")]
    [Tooltip("Nazwa sceny menu (musi być dodana w File -> Build Profiles / Build Settings)")]
    [SerializeField] private string menuSceneName = "Main_Menu";

    [Header("Odwołania (jeśli puste – znajdą się same)")]
    [SerializeField] private Crystal crystal;
    [SerializeField] private EnemySpawner spawner;

    public bool IsGameOver { get; private set; }

    private bool isLoading; // blokada przed podwójnym kliknięciem

    private void Awake()
    {
        // Na wypadek powrotu z zatrzymanej gry
        Time.timeScale = 1f;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (victoryPanel != null) victoryPanel.SetActive(false);

        if (retryButtons != null)
            foreach (var b in retryButtons)
                if (b != null) b.onClick.AddListener(Retry);

        if (menuButtons != null)
            foreach (var b in menuButtons)
                if (b != null) b.onClick.AddListener(GoToMenu);
    }

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (crystal == null) crystal = FindFirstObjectByType<Crystal>();
        if (spawner == null) spawner = FindFirstObjectByType<EnemySpawner>();
#else
        if (crystal == null) crystal = FindObjectOfType<Crystal>();
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
#endif
        if (crystal != null) crystal.OnCrystalDestroyed += HandleDefeat;
        else Debug.LogWarning("GameManager: nie znaleziono kryształu.");

        if (spawner != null) spawner.OnVictory += HandleVictory;
    }

    private void OnDestroy()
    {
        if (crystal != null) crystal.OnCrystalDestroyed -= HandleDefeat;
        if (spawner != null) spawner.OnVictory -= HandleVictory;
    }

    // ---------- Koniec gry ----------

    private void HandleDefeat()
    {
        if (IsGameOver) return;
        IsGameOver = true;
        StartCoroutine(ShowPanelAfterDelay(gameOverPanel));
    }

    private void HandleVictory()
    {
        if (IsGameOver) return;
        IsGameOver = true;

        // Brak panelu wygranej – pokaż chociaż panel przegranej z przyciskami
        StartCoroutine(ShowPanelAfterDelay(victoryPanel != null ? victoryPanel : gameOverPanel));
    }

    private IEnumerator ShowPanelAfterDelay(GameObject panel)
    {
        // Realtime – działa mimo Time.timeScale = 0
        if (panelDelay > 0f)
            yield return new WaitForSecondsRealtime(panelDelay);

        if (panel != null)
            panel.SetActive(true);
        else
            Debug.LogWarning("GameManager: nie przypisano panelu końca gry.");

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    // ---------- Przyciski ----------

    // Podepnij do przycisku "Spróbuj ponownie" (albo dodaj go do listy Retry Buttons)
    public void Retry()
    {
        if (isLoading) return;

        int index = SceneManager.GetActiveScene().buildIndex;
        if (index < 0)
        {
            Debug.LogError("GameManager: scena gry nie jest dodana do listy scen w Build Settings – nie da się jej przeładować.");
            return;
        }

        isLoading = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(index);
    }

    // Podepnij do przycisku "Wróć do menu" (albo dodaj go do listy Menu Buttons)
    public void GoToMenu()
    {
        if (isLoading) return;

        if (!Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            Debug.LogError($"GameManager: scena \"{menuSceneName}\" nie istnieje albo nie jest dodana do listy scen w Build Settings.");
            return;
        }

        isLoading = true;
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(menuSceneName);
    }
}
