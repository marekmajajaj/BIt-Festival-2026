using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Księga czarów: B – otwiera (pauza + przyciemnione tło), Backspace albo B – zamyka.
// Pokazuje wszystkie odkryte czary z ich kombinacjami.
//
// WAŻNE: dodaj ten skrypt na Canvas (albo inny ZAWSZE aktywny obiekt),
// a NIE na sam panel księgi – wyłączony panel nie reaguje na klawisze.
[DefaultExecutionOrder(100)] // po SpellCaster – Backspace zamykający księgę nie usunie wybranego zasobu
public class SpellBookUI : MonoBehaviour
{
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellBook spellBook;
    [Tooltip("Cały panel księgi z przyciemnionym tłem – na starcie zostanie ukryty")]
    [SerializeField] private GameObject bookPanel;
    [Tooltip("Obiekt, do którego trafiają wpisy (np. Content w Scroll View, z Vertical Layout Group)")]
    [SerializeField] private Transform entriesParent;
    [Tooltip("Prefab jednego wpisu (ze skryptem SpellEntryUI)")]
    [SerializeField] private SpellEntryUI entryPrefab;
    [Tooltip("Opcjonalnie – tekst z licznikiem, np. 'Odkryte czary: 3/10'")]
    [SerializeField] private TMP_Text counterText;
    [Tooltip("Opcjonalnie – napis pokazywany, gdy nic nie odkryto")]
    [SerializeField] private GameObject emptyInfo;
    [Tooltip("Wysokość jednego wpisu na liście")]
    [SerializeField] private float entryHeight = 80f;
    [Tooltip("Przy każdym otwarciu wypisz w konsoli pełną diagnostykę podpięć (wyłącz, gdy wszystko działa)")]
    [SerializeField] private bool debugOnOpen = true;

    private readonly List<SpellEntryUI> entries = new List<SpellEntryUI>();
    private GameManager gameManager;
    private float previousTimeScale = 1f;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (bookPanel == gameObject)
            Debug.LogError("SpellBookUI: skrypt jest na samym panelu księgi – przenieś go na Canvas, inaczej klawisze nie zadziałają.");

        if (bookPanel != null)
            bookPanel.SetActive(false);
    }

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (spellBook == null) spellBook = FindFirstObjectByType<SpellBook>();
        gameManager = FindFirstObjectByType<GameManager>();
#else
        if (spellBook == null) spellBook = FindObjectOfType<SpellBook>();
        gameManager = FindObjectOfType<GameManager>();
#endif
        if (spellBook == null)
            Debug.LogWarning("SpellBookUI: nie znaleziono SpellBook na scenie.");
    }

    private void Update()
    {
        if (!IsOpen)
        {
            if (OpenPressed()) Open();
        }
        else if (ClosePressed() || OpenPressed())
        {
            Close();
        }
    }

    public void Open()
    {
        if (IsOpen || bookPanel == null) return;

        // Nie otwieraj, gdy gra już stoi (koniec gry / inna pauza)
        if (Time.timeScale <= 0f) return;
        if (gameManager != null && gameManager.IsGameOver) return;

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        // Najpierw włącz panel, potem buduj listę – Unity nie liczy układu wyłączonych obiektów
        bookPanel.SetActive(true);
        Refresh();
        IsOpen = true;
    }

    public void Close()
    {
        if (!IsOpen) return;

        if (bookPanel != null)
            bookPanel.SetActive(false);

        Time.timeScale = previousTimeScale;
        IsOpen = false;
    }

    private void Refresh()
    {
        foreach (var e in entries)
        {
            if (e == null) continue;
            // Wyłącz od razu – Destroy działa dopiero na końcu klatki, a wyłączony obiekt nie zajmuje miejsca w liście
            e.gameObject.SetActive(false);
            Destroy(e.gameObject);
        }
        entries.Clear();

        // Lista sama ustawia szerokość i wysokość wpisów
        if (entriesParent != null && entriesParent.TryGetComponent(out VerticalLayoutGroup group))
        {
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
        }

        int discoveredCount = 0;

        if (spellBook != null && entryPrefab != null && entriesParent != null)
        {
            foreach (SpellData spell in spellBook.Discovered)
            {
                if (spell == null) continue;
                SpellEntryUI entry = Instantiate(entryPrefab, entriesParent);
                FixEntryLayout(entry);
                entry.Show(spell);
                entries.Add(entry);
                discoveredCount++;
            }

            // Przelicz układ od razu (gra jest zapauzowana, a lista ma się pokazać w tej klatce)
            if (entriesParent is RectTransform parentRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);
        }
        else if (entryPrefab == null || entriesParent == null)
        {
            Debug.LogWarning("SpellBookUI: przypisz Entry Prefab i Entries Parent.");
        }

        if (debugOnOpen)
            RunDiagnostics();

        if (counterText != null && spellBook != null)
            counterText.text = $"Odkryte czary: {discoveredCount}/{spellBook.TotalSpells}";

        if (emptyInfo != null)
            emptyInfo.SetActive(discoveredCount == 0);
    }

    // ---------- Diagnostyka ----------

    // Pełny raport: SpellBook, panel, Canvas, lista, prefab i każdy utworzony wpis.
    // Uruchamia się przy otwarciu księgi (Debug On Open) albo ręcznie:
    // prawy klik na komponencie SpellBookUI -> "Diagnostyka księgi" (w trakcie Play, przy otwartej księdze).
    [ContextMenu("Diagnostyka księgi")]
    public void RunDiagnostics()
    {
        Canvas.ForceUpdateCanvases();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== DIAGNOSTYKA KSIĘGI CZARÓW ===");

        // --- SpellBook (dane) ---
        if (spellBook == null)
        {
            sb.AppendLine("SpellBook: [BŁĄD] nie znaleziono komponentu SpellBook na scenie");
        }
        else
        {
            sb.AppendLine($"SpellBook: [OK] odkryte {spellBook.Discovered.Count} z {spellBook.TotalSpells}");
            if (spellBook.TotalSpells == 0)
                sb.AppendLine("SpellBook: [BŁĄD] 0 czarów w bazie – przypisz Spell Database w SpellBook");
        }

        // --- Panel i Canvas ---
        RectTransform visibleArea = null;

        if (bookPanel == null)
        {
            sb.AppendLine("Book Panel: [BŁĄD] nieprzypisany");
        }
        else
        {
            sb.AppendLine($"Book Panel: \"{bookPanel.name}\", aktywny: {(bookPanel.activeInHierarchy ? "tak" : "NIE")}");

            if (bookPanel == gameObject)
                sb.AppendLine("Book Panel: [BŁĄD] skrypt SpellBookUI jest na samym panelu – przenieś go na Canvas");

            Canvas canvas = UIDiag.FindInParents<Canvas>(bookPanel.transform);
            if (canvas == null)
            {
                sb.AppendLine("Canvas: [BŁĄD] panel nie leży w żadnym Canvasie");
            }
            else
            {
                sb.AppendLine($"Canvas: \"{canvas.name}\", tryb {canvas.renderMode}, włączony: {(canvas.enabled ? "tak" : "NIE")}");
                if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == null)
                    sb.AppendLine("Canvas: [BŁĄD] tryb Screen Space - Camera bez przypisanej kamery");
            }

            if (UIDiag.GroupAlpha(bookPanel.transform) <= 0.01f)
                sb.AppendLine("Book Panel: [BŁĄD] CanvasGroup na panelu lub wyżej ma alpha 0");
        }

        // --- Lista (Content) ---
        if (entriesParent == null)
        {
            sb.AppendLine("Entries Parent: [BŁĄD] nieprzypisany");
        }
        else
        {
            var parentRect = entriesParent as RectTransform;
            sb.AppendLine($"Entries Parent: \"{entriesParent.name}\", " +
                          (parentRect != null ? $"rozmiar {parentRect.rect.width:0}x{parentRect.rect.height:0}" : "[BŁĄD] to nie jest obiekt UI"));

            if (bookPanel != null && !entriesParent.IsChildOf(bookPanel.transform))
                sb.AppendLine("Entries Parent: [BŁĄD] NIE leży w Book Panel – wpisy pojawiają się poza księgą");

            sb.AppendLine("Entries Parent: Vertical Layout Group " +
                          (entriesParent.GetComponent<VerticalLayoutGroup>() != null ? "[OK]" : "[UWAGA] brak – wpisy nałożą się na siebie"));
            sb.AppendLine("Entries Parent: Content Size Fitter " +
                          (entriesParent.GetComponent<ContentSizeFitter>() != null ? "[OK]" : "[UWAGA] brak – przewijanie może nie działać"));

            // Obszar maski (Viewport w Scroll View) – wszystko poza nim jest niewidoczne
            Mask mask = UIDiag.FindInParents<Mask>(entriesParent);
            RectMask2D rectMask = UIDiag.FindInParents<RectMask2D>(entriesParent);
            Component maskComp = mask != null ? mask : (Component)rectMask;

            if (maskComp != null)
            {
                visibleArea = (RectTransform)maskComp.transform;
                sb.AppendLine($"Maska: \"{maskComp.name}\" ({maskComp.GetType().Name}), rozmiar {visibleArea.rect.width:0}x{visibleArea.rect.height:0}" +
                              (visibleArea.rect.width < 1f || visibleArea.rect.height < 1f ? " [BŁĄD] zerowy rozmiar – maska ukrywa wszystko" : " [OK]"));
            }
            else
            {
                visibleArea = parentRect;
                sb.AppendLine("Maska: brak (lista bez Scroll View)");
            }
        }

        // --- Prefab wpisu ---
        if (entryPrefab == null)
            sb.AppendLine("Entry Prefab: [BŁĄD] nieprzypisany");
        else if (entryPrefab.gameObject.scene.IsValid())
            sb.AppendLine($"Entry Prefab: [UWAGA] \"{entryPrefab.name}\" to obiekt ze SCENY, nie prefab z okna Project");
        else
            sb.AppendLine($"Entry Prefab: [OK] \"{entryPrefab.name}\"");

        // --- Utworzone wpisy ---
        if (entries.Count == 0)
        {
            sb.AppendLine("Wpisy: brak – otwórz księgę klawiszem B i uruchom diagnostykę ponownie");
        }
        else
        {
            sb.AppendLine($"Wpisy: {entries.Count}");
            foreach (var entry in entries)
                if (entry != null)
                    entry.AppendDiagnostics(sb, visibleArea);
        }

        sb.AppendLine("=== KONIEC DIAGNOSTYKI (szukaj [BŁĄD] i [UWAGA]) ===");
        Debug.Log(sb.ToString(), this);
    }

    // Wymusza normalny rozmiar wpisu – nawet jeśli prefab był rozciągnięty (stretch) albo przeskalowany
    private void FixEntryLayout(SpellEntryUI entry)
    {
        var rect = (RectTransform)entry.transform;
        rect.localScale = Vector3.one;
        rect.localPosition = new Vector3(rect.localPosition.x, rect.localPosition.y, 0f);

        // Kotwice u góry (zamiast stretch), szerokość z rodzica, wysokość Entry Height
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(0f, entryHeight);

        if (!entry.TryGetComponent(out LayoutElement layout))
            layout = entry.gameObject.AddComponent<LayoutElement>();

        layout.minHeight = entryHeight;
        layout.preferredHeight = entryHeight;
        layout.flexibleHeight = 0f;
    }

    private void OnDestroy()
    {
        // Np. przeładowanie sceny przy otwartej księdze – nie zostawiaj gry zapauzowanej
        if (IsOpen)
            Time.timeScale = previousTimeScale;
    }

    // ---------- Klawisze ----------

#if ENABLE_INPUT_SYSTEM
    private static bool OpenPressed()
    {
        var kb = Keyboard.current;
        return kb != null && kb.bKey.wasPressedThisFrame;
    }

    private static bool ClosePressed()
    {
        var kb = Keyboard.current;
        return kb != null && kb.backspaceKey.wasPressedThisFrame;
    }
#else
    private static bool OpenPressed() => Input.GetKeyDown(KeyCode.B);
    private static bool ClosePressed() => Input.GetKeyDown(KeyCode.Backspace);
#endif
}
