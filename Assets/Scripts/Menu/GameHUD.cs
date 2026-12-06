using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Interfejs gry w Canvasie:
//  - pasek każdego żywiołu (ile zostało) + dokładna liczba pod spodem,
//  - numer rundy oraz odliczanie do następnej rundy (w przerwie i przed pierwszą),
//  - stała podpowiedź "[B] Księga czarów".
// Dodaj na Canvas (albo inny zawsze aktywny obiekt UI).
public class GameHUD : MonoBehaviour
{
    [Serializable]
    public class ElementBar
    {
        public SpellElement element;
        [Tooltip("Image wypełnienia paska (musi mieć Source Image)")]
        public Image fill;
        [Tooltip("Tekst z liczbą pod paskiem")]
        public TMP_Text amountText;
    }

    [Header("Zasoby")]
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellCaster player;
    [SerializeField] private ElementBar[] elementBars =
    {
        new ElementBar { element = SpellElement.Water },
        new ElementBar { element = SpellElement.Fire },
        new ElementBar { element = SpellElement.Earth },
        new ElementBar { element = SpellElement.Lightning },
    };
    [Tooltip("Ile zasobu oznacza pełny pasek. 0 = zapas startowy danego żywiołu.")]
    [SerializeField] private int fullBarAmount = 0;

    [Header("Runda")]
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("Tekst z numerem rundy / odliczaniem do następnej")]
    [SerializeField] private TMP_Text roundText;

    [Header("Podpowiedź księgi czarów")]
    [Tooltip("Obiekt z napisem np. \"[B] Księga czarów\" (opcjonalnie)")]
    [SerializeField] private GameObject spellBookHint;
    [Tooltip("Ukryj podpowiedź, gdy księga jest otwarta")]
    [SerializeField] private bool hideHintWhenBookOpen = true;
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellBookUI spellBookUI;

    private int[] fullAmounts;

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (player == null) player = FindFirstObjectByType<SpellCaster>();
        if (spawner == null) spawner = FindFirstObjectByType<EnemySpawner>();
        if (spellBookUI == null) spellBookUI = FindFirstObjectByType<SpellBookUI>();
#else
        if (player == null) player = FindObjectOfType<SpellCaster>();
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spellBookUI == null) spellBookUI = FindObjectOfType<SpellBookUI>();
#endif
        if (player == null) Debug.LogWarning("GameHUD: nie znaleziono SpellCaster (gracza).");
        if (spawner == null) Debug.LogWarning("GameHUD: nie znaleziono EnemySpawner.");

        // Ile to "pełny pasek" dla każdego żywiołu
        fullAmounts = new int[elementBars.Length];
        for (int i = 0; i < elementBars.Length; i++)
        {
            int start = player != null ? player.GetStock(elementBars[i].element) : 0;
            fullAmounts[i] = fullBarAmount > 0 ? fullBarAmount : Mathf.Max(1, start);

            Image fill = elementBars[i].fill;
            if (fill == null) continue;

            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;

            if (fill.sprite == null)
                Debug.LogWarning($"GameHUD: pasek {elementBars[i].element} nie ma Source Image – nie będzie się wypełniał.", fill);
        }
    }

    private void Update()
    {
        UpdateResources();
        UpdateRound();
        UpdateHint();
    }

    private void UpdateResources()
    {
        if (player == null || fullAmounts == null) return;

        for (int i = 0; i < elementBars.Length; i++)
        {
            ElementBar bar = elementBars[i];
            int amount = player.GetStock(bar.element);

            if (bar.fill != null)
                bar.fill.fillAmount = Mathf.Clamp01((float)amount / fullAmounts[i]);

            if (bar.amountText != null)
                bar.amountText.text = amount.ToString();
        }
    }

    private void UpdateRound()
    {
        if (roundText == null || spawner == null) return;

        string total = spawner.TotalRounds > 0 ? $"/{spawner.TotalRounds}" : "";
        string text;

        switch (spawner.CurrentState)
        {
            case EnemySpawner.State.Waiting:
                text = $"Pierwsza runda za {Mathf.CeilToInt(spawner.TimeLeft)} s";
                break;
            case EnemySpawner.State.RoundActive:
            case EnemySpawner.State.ClearingRound:
                text = $"Runda {spawner.CurrentRound}{total}";
                break;
            case EnemySpawner.State.Break:
                text = $"Następna runda za {Mathf.CeilToInt(spawner.TimeLeft)} s";
                break;
            case EnemySpawner.State.Victory:
                text = "Wygrana!";
                break;
            default:
                text = ""; // przegrana – pokazuje to panel końca gry
                break;
        }

        if (roundText.text != text)
            roundText.text = text;
    }

    private void UpdateHint()
    {
        if (spellBookHint == null) return;

        bool show = !(hideHintWhenBookOpen && spellBookUI != null && spellBookUI.IsOpen);
        if (spellBookHint.activeSelf != show)
            spellBookHint.SetActive(show);
    }
}
