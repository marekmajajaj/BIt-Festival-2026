using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Pamięta, które czary gracz już odkrył. Po każdej rundzie odkrywa losowy, jeszcze nieodkryty czar.
// Dodaj na obiekt "GameManager" (albo dowolny inny stały obiekt na scenie gry).
public class SpellBook : MonoBehaviour
{
    public enum CostMode
    {
        ElementsInCombination, // ile żywiołów trzeba wybrać (długość kombinacji)
        CostFields             // suma pól Cost w SpellData (costWater + costFire + ...)
    }

    [Tooltip("Ta sama baza czarów co w SpellCaster")]
    [SerializeField] private SpellDatabase spellDatabase;
    [Tooltip("Czary znane od początku gry (opcjonalnie)")]
    [SerializeField] private SpellData[] startingSpells;

    [Header("Tanie czary odblokowane od startu")]
    [Tooltip("Odblokuj na starcie wszystkie czary, których koszt nie przekracza Max Starting Cost")]
    [SerializeField] private bool unlockCheapSpellsAtStart = true;
    [Tooltip("Maksymalny koszt czaru odblokowanego od startu (1 = czary za 1 zasób)")]
    [SerializeField] private int maxStartingCost = 1;
    [Tooltip("Jak liczyć koszt: długość kombinacji albo pola Cost w SpellData")]
    [SerializeField] private CostMode costMode = CostMode.ElementsInCombination;

    [Header("Odkrywanie po rundach")]
    [Tooltip("Ile nowych czarów odkrywa się po każdej rundzie")]
    [SerializeField] private int spellsPerRound = 1;
    [Tooltip("Nie odkrywaj czaru po ostatniej rundzie (wtedy od razu jest wygrana)")]
    [SerializeField] private bool skipAfterLastRound = true;
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private EnemySpawner spawner;

    private readonly List<SpellData> discovered = new List<SpellData>();

    // Odkryte czary w kolejności odkrywania
    public IReadOnlyList<SpellData> Discovered => discovered;
    public int TotalSpells => GetAllValidSpells().Count;

    // Wywoływane przy każdym nowym odkryciu (do okienka "Nowy czar!")
    public event Action<SpellData> OnSpellDiscovered;

    private void Awake()
    {
        if (spellDatabase == null)
            Debug.LogError("SpellBook: nie przypisano Spell Database!");

        // Czary startowe – bez okienka "nowy czar"
        if (startingSpells != null)
            foreach (var spell in startingSpells)
                if (spell != null && !discovered.Contains(spell))
                    discovered.Add(spell);

        // Tanie czary (np. za 1 zasób) – od razu odkryte
        if (unlockCheapSpellsAtStart)
        {
            int unlocked = 0;
            foreach (var spell in GetAllValidSpells())
            {
                if (GetCost(spell) <= maxStartingCost && !discovered.Contains(spell))
                {
                    discovered.Add(spell);
                    unlocked++;
                }
            }

            Debug.Log($"SpellBook: od startu odblokowano {unlocked} czarów o koszcie do {maxStartingCost}.");
        }
    }

    public int GetCost(SpellData spell)
    {
        if (spell == null) return 0;

        if (costMode == CostMode.CostFields)
        {
            return Mathf.RoundToInt(spell.costWater) + Mathf.RoundToInt(spell.costFire)
                 + Mathf.RoundToInt(spell.costEarth) + Mathf.RoundToInt(spell.costLightning);
        }

        return spell.elements != null ? spell.elements.Count : 0;
    }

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

        if (spawner != null)
            spawner.OnRoundEnded += HandleRoundEnded;
        else
            Debug.LogWarning("SpellBook: nie znaleziono EnemySpawner – czary nie będą odkrywane po rundach.");
    }

    private void OnDestroy()
    {
        if (spawner != null)
            spawner.OnRoundEnded -= HandleRoundEnded;
    }

    private void HandleRoundEnded(int round)
    {
        if (skipAfterLastRound && spawner.TotalRounds > 0 && round >= spawner.TotalRounds)
            return;

        for (int i = 0; i < spellsPerRound; i++)
            if (DiscoverRandom() == null)
                break; // wszystko już odkryte
    }

    // Odkrywa losowy nieodkryty czar. Zwraca null, jeśli wszystkie są już odkryte.
    public SpellData DiscoverRandom()
    {
        var pool = new List<SpellData>();
        foreach (var spell in GetAllValidSpells())
            if (!discovered.Contains(spell))
                pool.Add(spell);

        if (pool.Count == 0)
            return null;

        SpellData picked = pool[Random.Range(0, pool.Count)];
        Discover(picked);
        return picked;
    }

    public bool Discover(SpellData spell)
    {
        if (spell == null || discovered.Contains(spell))
            return false;

        discovered.Add(spell);
        Debug.Log($"Odkryto czar: {spell.spellName}");
        OnSpellDiscovered?.Invoke(spell);
        return true;
    }

    public bool IsDiscovered(SpellData spell) => spell != null && discovered.Contains(spell);

    // Czary z bazy, które da się rzucić (1-6 żywiołów), bez duplikatów
    private List<SpellData> GetAllValidSpells()
    {
        var result = new List<SpellData>();
        if (spellDatabase == null || spellDatabase.spells == null)
            return result;

        foreach (var spell in spellDatabase.spells)
        {
            if (spell == null || spell.elements == null) continue;
            if (spell.elements.Count == 0 || spell.elements.Count > 6) continue;
            if (!result.Contains(spell)) result.Add(spell);
        }

        return result;
    }
}
