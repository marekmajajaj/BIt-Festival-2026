using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// System rund. Wszystko ustawiasz w Inspectorze.
// Wzory (r = numer rundy, od 1):
//   czas rundy      = First Round Duration + Duration Increase Per Round * (r - 1)
//   odstęp spawnu   = First Round Spawn Interval - Spawn Interval Decrease Per Round * (r - 1)   (nie mniej niż Min Spawn Interval)
//   szansa trudnego = First Round Hard Chance + Hard Chance Increase Per Round * (r - 1)        (nie więcej niż Max Hard Chance)
// Podgląd wszystkich rund: prawy klik na komponencie -> "Pokaż podgląd rund" (wypisuje w konsoli).
public class EnemySpawner : MonoBehaviour
{
    public enum State { Waiting, RoundActive, ClearingRound, Break, Victory, GameOver }

    [Header("Prefaby przeciwników (najlepiej po jednym na każdy żywioł)")]
    [SerializeField] private Enemy[] easyEnemyPrefabs;
    [SerializeField] private Enemy[] hardEnemyPrefabs;

    [Header("Życie przeciwników (nadpisuje wartość z prefaba)")]
    [SerializeField] private float easyEnemyHealth = 10f;
    [SerializeField] private float hardEnemyHealth = 30f;

    [Header("Rundy")]
    [Tooltip("Ile rund trzeba przetrwać, żeby wygrać. 0 = gra bez końca.")]
    [SerializeField] private int totalRounds = 10;
    [Tooltip("Czas przed pierwszą rundą (sekundy)")]
    [SerializeField] private float firstRoundDelay = 3f;
    [Tooltip("Czas trwania pierwszej rundy (sekundy)")]
    [SerializeField] private float firstRoundDuration = 30f;
    [Tooltip("O ile sekund każda kolejna runda jest dłuższa")]
    [SerializeField] private float durationIncreasePerRound = 10f;
    [Tooltip("Przerwa między rundami (sekundy)")]
    [SerializeField] private float breakBetweenRounds = 5f;
    [Tooltip("Po upływie czasu rundy czekaj, aż gracz zabije pozostałych przeciwników. Ostatnia runda zawsze czeka.")]
    [SerializeField] private bool waitForClearBeforeBreak = true;

    [Header("Tempo spawnu (sekundy między przeciwnikami)")]
    [SerializeField] private float firstRoundSpawnInterval = 2f;
    [Tooltip("O ile sekund skraca się odstęp w każdej kolejnej rundzie")]
    [SerializeField] private float spawnIntervalDecreasePerRound = 0.15f;
    [SerializeField] private float minSpawnInterval = 0.3f;

    [Header("Szansa na trudnego przeciwnika (0 = nigdy, 1 = zawsze)")]
    [Range(0f, 1f)]
    [SerializeField] private float firstRoundHardChance = 0.03f;
    [Tooltip("O ile rośnie szansa w każdej kolejnej rundzie (0.07 = +7 punktów procentowych)")]
    [SerializeField] private float hardChanceIncreasePerRound = 0.07f;
    [Range(0f, 1f)]
    [SerializeField] private float maxHardChance = 0.7f;

    [Header("Odwołania (jeśli puste – znajdą się same)")]
    [SerializeField] private Crystal crystal;
    [SerializeField] private SpellCaster player;

    [Header("Miejsca spawnu")]
    [Tooltip("Puste obiekty w miejscach spawnu. Jeśli brak – losowy punkt na okręgu wokół kryształu.")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private float spawnRadius = 12f;

    [Header("Inne")]
    [Tooltip("Zatrzymaj grę (Time.timeScale = 0) po wygraniu ostatniej rundy")]
    [SerializeField] private bool pauseOnVictory = true;
    [SerializeField] private bool showDebugGui = true;

    // ---------- Stan (do UI) ----------

    public State CurrentState { get; private set; } = State.Waiting;
    public int CurrentRound { get; private set; }
    public int TotalRounds => totalRounds;
    public int SpawnedThisRound { get; private set; }
    public int HardSpawnedThisRound { get; private set; }

    // Sekundy do końca rundy / przerwy / startu
    public float TimeLeft => Mathf.Max(0f, stateEndTime - Time.time);

    public event Action<int> OnRoundStarted;  // numer rundy
    public event Action<int> OnRoundEnded;    // numer rundy
    public event Action OnVictory;

    private readonly List<Enemy> alive = new List<Enemy>();
    private float stateEndTime;

    public int AliveCount
    {
        get
        {
            alive.RemoveAll(e => e == null);
            return alive.Count;
        }
    }

    // ---------- Wzory trudności ----------

    public float GetRoundDuration(int round)
    {
        return Mathf.Max(1f, firstRoundDuration + durationIncreasePerRound * (round - 1));
    }

    public float GetSpawnInterval(int round)
    {
        float interval = firstRoundSpawnInterval - spawnIntervalDecreasePerRound * (round - 1);
        return Mathf.Max(Mathf.Max(0.05f, minSpawnInterval), interval);
    }

    public float GetHardChance(int round)
    {
        float chance = firstRoundHardChance + hardChanceIncreasePerRound * (round - 1);
        return Mathf.Clamp(chance, 0f, maxHardChance);
    }

    // ---------- Start ----------

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (crystal == null) crystal = FindFirstObjectByType<Crystal>();
        if (player == null) player = FindFirstObjectByType<SpellCaster>();
#else
        if (crystal == null) crystal = FindObjectOfType<Crystal>();
        if (player == null) player = FindObjectOfType<SpellCaster>();
#endif
        if (crystal != null)
            crystal.OnCrystalDestroyed += HandleCrystalDestroyed;
        else
            Debug.LogWarning("EnemySpawner: nie znaleziono kryształu na scenie!");

        StartCoroutine(RunRounds());
    }

    private void OnDestroy()
    {
        if (crystal != null)
            crystal.OnCrystalDestroyed -= HandleCrystalDestroyed;
    }

    // ---------- Pętla rund ----------

    private IEnumerator RunRounds()
    {
        CurrentState = State.Waiting;
        stateEndTime = Time.time + firstRoundDelay;
        yield return new WaitForSeconds(firstRoundDelay);

        while (true)
        {
            CurrentRound++;
            SpawnedThisRound = 0;
            HardSpawnedThisRound = 0;

            float duration = GetRoundDuration(CurrentRound);
            float interval = GetSpawnInterval(CurrentRound);
            float hardChance = GetHardChance(CurrentRound);

            CurrentState = State.RoundActive;
            stateEndTime = Time.time + duration;
            OnRoundStarted?.Invoke(CurrentRound);
            Debug.Log($"Runda {CurrentRound}: {duration:0}s, spawn co {interval:0.00}s, szansa na trudnego {hardChance * 100f:0}%");

            // Spawnowanie przez cały czas rundy
            while (Time.time < stateEndTime)
            {
                SpawnEnemy(hardChance);
                float wait = Mathf.Min(interval, stateEndTime - Time.time);
                yield return new WaitForSeconds(wait);
            }

            bool isLastRound = totalRounds > 0 && CurrentRound >= totalRounds;

            // Dobicie pozostałych przeciwników
            if (waitForClearBeforeBreak || isLastRound)
            {
                CurrentState = State.ClearingRound;
                yield return new WaitUntil(() => AliveCount == 0);
            }

            OnRoundEnded?.Invoke(CurrentRound);

            if (isLastRound)
            {
                Win();
                yield break;
            }

            // Przerwa
            CurrentState = State.Break;
            stateEndTime = Time.time + breakBetweenRounds;
            yield return new WaitForSeconds(breakBetweenRounds);
        }
    }

    private void HandleCrystalDestroyed()
    {
        if (CurrentState == State.Victory) return;
        CurrentState = State.GameOver;
        StopAllCoroutines();
    }

    private void Win()
    {
        CurrentState = State.Victory;
        Debug.Log("Wszystkie rundy przetrwane – WYGRANA!");
        OnVictory?.Invoke();

        if (pauseOnVictory)
            Time.timeScale = 0f;
    }

    // ---------- Spawn ----------

    private void SpawnEnemy(float hardChance)
    {
        bool hard = Random.value < hardChance;

        Enemy prefab = PickRandom(hard ? hardEnemyPrefabs : easyEnemyPrefabs);

        // Jeśli brakuje prefabów danego typu – użyj drugiego typu
        if (prefab == null)
            prefab = PickRandom(hard ? easyEnemyPrefabs : hardEnemyPrefabs);

        if (prefab == null)
        {
            Debug.LogWarning("EnemySpawner: brak prefabów przeciwników!");
            return;
        }

        Enemy enemy = Instantiate(prefab, GetSpawnPosition(), Quaternion.identity);
        enemy.SetMaxHealth(hard ? hardEnemyHealth : easyEnemyHealth);
        enemy.Init(crystal, player);
        alive.Add(enemy);

        SpawnedThisRound++;
        if (hard) HardSpawnedThisRound++;
    }

    private static Enemy PickRandom(Enemy[] pool)
    {
        if (pool == null || pool.Length == 0) return null;

        var valid = new List<Enemy>();
        foreach (var e in pool)
            if (e != null) valid.Add(e);

        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }

    private Vector2 GetSpawnPosition()
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform p = spawnPoints[Random.Range(0, spawnPoints.Length)];
            if (p != null) return p.position;
        }

        Vector2 center = crystal != null ? (Vector2)crystal.transform.position : (Vector2)transform.position;
        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir == Vector2.zero) dir = Vector2.right;
        return center + dir * spawnRadius;
    }

    // ---------- Edytor ----------

    [ContextMenu("Pokaż podgląd rund")]
    private void PrintRoundPreview()
    {
        int count = totalRounds > 0 ? totalRounds : 10;
        float totalTime = 0f;

        for (int r = 1; r <= count; r++)
        {
            float d = GetRoundDuration(r);
            float i = GetSpawnInterval(r);
            float h = GetHardChance(r);
            int approxEnemies = Mathf.CeilToInt(d / i);
            totalTime += d;

            Debug.Log($"Runda {r}: {d:0}s | spawn co {i:0.00}s | ok. {approxEnemies} przeciwników | " +
                      $"trudni {h * 100f:0}% (ok. {Mathf.RoundToInt(approxEnemies * h)})");
        }

        Debug.Log($"Łączny czas rund (bez przerw): {totalTime:0}s");
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = crystal != null ? crystal.transform.position : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(center, spawnRadius);
    }

    private void OnGUI()
    {
        if (!showDebugGui) return;

        string rounds = totalRounds > 0 ? $"{CurrentRound}/{totalRounds}" : CurrentRound.ToString();
        string text;

        switch (CurrentState)
        {
            case State.Waiting:
                text = $"Pierwsza runda za {TimeLeft:0}s";
                break;
            case State.RoundActive:
                text = $"Runda {rounds} – zostało {TimeLeft:0}s | przeciwnicy: {AliveCount} " +
                       $"(trudni w tej rundzie: {HardSpawnedThisRound}/{SpawnedThisRound})";
                break;
            case State.ClearingRound:
                text = $"Runda {rounds} – zabij pozostałych: {AliveCount}";
                break;
            case State.Break:
                text = $"Przerwa – runda {CurrentRound + 1} za {TimeLeft:0}s";
                break;
            case State.Victory:
                text = "WYGRANA – wszystkie rundy przetrwane!";
                break;
            default:
                text = $"Przegrana w rundzie {CurrentRound}";
                break;
        }

        GUI.Label(new Rect(10, 70, 700, 20), text);
    }
}
