using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// System rund + spawn przeciwników w grupach na obwodzie prostokąta (z FlowField)
// trochę większego od mapy. Wszystko ustawiasz w Inspectorze.
//
// Wzory (r = numer rundy, od 1):
//   czas rundy       = First Round Duration + Duration Increase Per Round * (r - 1)
//   odstęp grup      = First Round Group Interval - Group Interval Decrease Per Round * (r - 1)  (nie mniej niż Min Group Interval)
//   wielkość grupy   = losowo od Group Size Min do Group Size Max, + Group Size Increase Per Round * (r - 1) (zaokrąglone w dół)
//   szansa trudnego  = First Round Hard Chance + Hard Chance Increase Per Round * (r - 1)        (nie więcej niż Max Hard Chance)
//                      (losowana osobno dla każdego przeciwnika w grupie)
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

    [Header("Grupy przeciwników")]
    [Tooltip("Co ile sekund pojawia się nowa grupa w 1. rundzie")]
    [SerializeField] private float firstRoundGroupInterval = 6f;
    [Tooltip("O ile sekund skraca się odstęp między grupami w każdej kolejnej rundzie")]
    [SerializeField] private float groupIntervalDecreasePerRound = 0.4f;
    [SerializeField] private float minGroupInterval = 2f;
    [SerializeField] private int groupSizeMin = 2;
    [SerializeField] private int groupSizeMax = 4;
    [Tooltip("O ile rośnie wielkość grupy co rundę (0.5 = +1 przeciwnik co 2 rundy)")]
    [SerializeField] private float groupSizeIncreasePerRound = 0.3f;
    [Tooltip("Jak bardzo rozrzuceni są przeciwnicy w jednej grupie (promień)")]
    [SerializeField] private float groupSpread = 1f;

    [Header("Miejsca spawnu")]
    [Tooltip("Puste obiekty w miejscach spawnu. Każda grupa losuje jedno z nich. " +
             "Jeśli lista jest pusta – losowe miejsce na obwodzie prostokąta z FlowField.")]
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("Nie spawnuj dwóch grup z rzędu w tym samym miejscu (gdy jest więcej niż 1 punkt)")]
    [SerializeField] private bool avoidSamePointTwice = true;
    [Tooltip("Odsunięcie miejsca spawnu od krawędzi prostokąta do środka (tylko gdy lista punktów jest pusta)")]
    [SerializeField] private float spawnInset = 0.5f;

    [Header("Szansa na trudnego przeciwnika (0 = nigdy, 1 = zawsze)")]
    [Range(0f, 1f)]
    [SerializeField] private float firstRoundHardChance = 0.03f;
    [Tooltip("O ile rośnie szansa w każdej kolejnej rundzie (0.07 = +7 punktów procentowych)")]
    [SerializeField] private float hardChanceIncreasePerRound = 0.07f;
    [Range(0f, 1f)]
    [SerializeField] private float maxHardChance = 0.7f;

    [Header("Strzałki przy spawnie grupy")]
    [Tooltip("Prefab strzałki ze skryptem EdgeIndicator. Puste = brak strzałek.")]
    [SerializeField] private EdgeIndicator spawnArrowPrefab;
    [Tooltip("Ile sekund strzałka jest widoczna")]
    [SerializeField] private float spawnArrowDuration = 2f;

    [Header("Odwołania (jeśli puste – znajdą się same)")]
    [SerializeField] private Crystal crystal;
    [SerializeField] private SpellCaster player;
    [SerializeField] private FlowField flowField;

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

    // Pasek postępu rundy
    public int RoundEnemiesTotal { get; private set; }
    public int RoundEnemiesKilled { get; private set; }
    // 0 = nikt nie zabity, 1 = zabity ostatni ork rundy
    public float RoundProgress => RoundEnemiesTotal > 0 ? Mathf.Clamp01((float)RoundEnemiesKilled / RoundEnemiesTotal) : 0f;
    public event Action<float> OnRoundProgressChanged;

    private readonly List<Enemy> alive = new List<Enemy>();
    private float stateEndTime;
    private int lastSpawnPointIndex = -1;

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

    public float GetGroupInterval(int round)
    {
        float interval = firstRoundGroupInterval - groupIntervalDecreasePerRound * (round - 1);
        return Mathf.Max(Mathf.Max(0.1f, minGroupInterval), interval);
    }

    public float GetHardChance(int round)
    {
        float chance = firstRoundHardChance + hardChanceIncreasePerRound * (round - 1);
        return Mathf.Clamp(chance, 0f, maxHardChance);
    }

    public void GetGroupSizeRange(int round, out int min, out int max)
    {
        int extra = Mathf.FloorToInt(Mathf.Max(0f, groupSizeIncreasePerRound) * (round - 1));
        min = Mathf.Max(1, groupSizeMin + extra);
        max = Mathf.Max(min, groupSizeMax + extra);
    }

    // ---------- Start ----------

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (crystal == null) crystal = FindFirstObjectByType<Crystal>();
        if (player == null) player = FindFirstObjectByType<SpellCaster>();
        if (flowField == null) flowField = FindFirstObjectByType<FlowField>();
#else
        if (crystal == null) crystal = FindObjectOfType<Crystal>();
        if (player == null) player = FindObjectOfType<SpellCaster>();
        if (flowField == null) flowField = FindObjectOfType<FlowField>();
#endif
        if (crystal != null)
            crystal.OnCrystalDestroyed += HandleCrystalDestroyed;
        else
            Debug.LogWarning("EnemySpawner: nie znaleziono kryształu na scenie!");

        if (flowField == null)
            Debug.LogError("EnemySpawner: brak FlowField na scenie – przeciwnicy nie będą się pojawiać. Dodaj komponent FlowField.");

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
            float interval = GetGroupInterval(CurrentRound);
            float hardChance = GetHardChance(CurrentRound);
            GetGroupSizeRange(CurrentRound, out int sizeMin, out int sizeMax);

            CurrentState = State.RoundActive;
            stateEndTime = Time.time + duration;
            OnRoundStarted?.Invoke(CurrentRound);
            Debug.Log($"Runda {CurrentRound}: {duration:0}s, grupa co {interval:0.0}s po {sizeMin}-{sizeMax}, " +
                      $"szansa na trudnego {hardChance * 100f:0}%");

            // Plan rundy z góry – dzięki temu wiadomo, ilu orków jest w całej rundzie (pasek postępu)
            int groupCount = Mathf.Max(1, Mathf.CeilToInt(duration / interval));
            var groupSizes = new List<int>(groupCount);
            int plannedTotal = 0;
            for (int g = 0; g < groupCount; g++)
            {
                int size = Random.Range(sizeMin, sizeMax + 1);
                groupSizes.Add(size);
                plannedTotal += size;
            }

            RoundEnemiesTotal = plannedTotal;
            RoundEnemiesKilled = 0;
            OnRoundProgressChanged?.Invoke(RoundProgress);

            // Spawnowanie zaplanowanych grup w równych odstępach
            for (int g = 0; g < groupCount; g++)
            {
                int spawned = SpawnGroup(groupSizes[g], hardChance);

                // Coś się nie zespawnowało (brak miejsca/prefaba) – nie licz tego do paska
                if (spawned < groupSizes[g])
                {
                    RoundEnemiesTotal -= groupSizes[g] - spawned;
                    OnRoundProgressChanged?.Invoke(RoundProgress);
                }

                if (g < groupCount - 1)
                    yield return new WaitForSeconds(interval);
            }

            // Dokończ czas rundy (licznik na ekranie)
            float remaining = stateEndTime - Time.time;
            if (remaining > 0f)
                yield return new WaitForSeconds(remaining);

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

    // Zwraca, ilu przeciwników faktycznie się pojawiło
    private int SpawnGroup(int size, float hardChance)
    {
        if (!TryGetSpawnPoint(out Vector2 center))
            return 0;

        int spawned = 0;
        for (int i = 0; i < size; i++)
            if (SpawnEnemy(GetGroupMemberPosition(center), hardChance))
                spawned++;

        if (spawned > 0)
            ShowSpawnArrow(center);

        return spawned;
    }

    // Miejsce spawnu grupy: jeden z ustawionych punktów albo losowo na obwodzie prostokąta
    private bool TryGetSpawnPoint(out Vector2 point)
    {
        point = Vector2.zero;
        if (flowField == null || !flowField.IsBuilt) return false;

        if (TryPickSpawnPoint(out point))
            return true;

        for (int attempt = 0; attempt < 30; attempt++)
        {
            point = flowField.GetRandomPointOnEdge(spawnInset);
            if (flowField.IsReachable(point))
                return true;
        }

        Debug.LogWarning("EnemySpawner: nie znaleziono miejsca spawnu z drogą do kryształu. " +
                         "Sprawdź, czy las nie zamyka całej mapy i czy prostokąt (Outer Margin w FlowField) nie leży w lesie.");
        return false;
    }

    // Losuje jeden z ręcznie ustawionych punktów. Zwraca false, gdy lista jest pusta.
    private bool TryPickSpawnPoint(out Vector2 point)
    {
        point = Vector2.zero;
        if (spawnPoints == null) return false;

        var candidates = new List<int>();
        for (int i = 0; i < spawnPoints.Length; i++)
            if (spawnPoints[i] != null) candidates.Add(i);

        if (candidates.Count == 0) return false;

        if (avoidSamePointTwice && candidates.Count > 1)
            candidates.Remove(lastSpawnPointIndex);

        int index = candidates[Random.Range(0, candidates.Count)];
        lastSpawnPointIndex = index;
        point = spawnPoints[index].position;

        if (!flowField.IsReachable(point))
            Debug.LogWarning($"EnemySpawner: z punktu \"{spawnPoints[index].name}\" nie ma drogi do kryształu " +
                             "(stoi w lesie, na przeszkodzie albo poza prostokątem FlowField).", spawnPoints[index]);

        return true;
    }

    private Vector2 GetGroupMemberPosition(Vector2 center)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 p = center + Random.insideUnitCircle * groupSpread;
            if (flowField.IsReachable(p))
                return p;
        }
        return center;
    }

    private bool SpawnEnemy(Vector2 position, float hardChance)
    {
        bool hard = Random.value < hardChance;

        Enemy prefab = PickRandom(hard ? hardEnemyPrefabs : easyEnemyPrefabs);

        // Jeśli brakuje prefabów danego typu – użyj drugiego typu
        if (prefab == null)
            prefab = PickRandom(hard ? easyEnemyPrefabs : hardEnemyPrefabs);

        if (prefab == null)
        {
            Debug.LogWarning("EnemySpawner: brak prefabów przeciwników!");
            return false;
        }

        Enemy enemy = Instantiate(prefab, position, Quaternion.identity);
        enemy.SetMaxHealth(hard ? hardEnemyHealth : easyEnemyHealth);
        enemy.Init(crystal, player, flowField);
        alive.Add(enemy);

        // Zabójstwo liczy się do rundy, w której ork się pojawił
        int round = CurrentRound;
        enemy.OnDied += _ => HandleEnemyKilled(round);

        SpawnedThisRound++;
        if (hard) HardSpawnedThisRound++;
        return true;
    }

    private void HandleEnemyKilled(int round)
    {
        if (round != CurrentRound) return;

        RoundEnemiesKilled++;
        OnRoundProgressChanged?.Invoke(RoundProgress);
    }

    private void ShowSpawnArrow(Vector2 position)
    {
        if (spawnArrowPrefab == null || spawnArrowDuration <= 0f) return;

        EdgeIndicator arrow = Instantiate(spawnArrowPrefab);
        arrow.SetTarget(position);
        Destroy(arrow.gameObject, spawnArrowDuration);
    }

    private static Enemy PickRandom(Enemy[] pool)
    {
        if (pool == null || pool.Length == 0) return null;

        var valid = new List<Enemy>();
        foreach (var e in pool)
            if (e != null) valid.Add(e);

        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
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
            float i = GetGroupInterval(r);
            float h = GetHardChance(r);
            GetGroupSizeRange(r, out int sMin, out int sMax);

            int groups = Mathf.CeilToInt(d / i);
            int approxEnemies = Mathf.RoundToInt(groups * (sMin + sMax) * 0.5f);
            totalTime += d;

            Debug.Log($"Runda {r}: {d:0}s | grupa co {i:0.0}s po {sMin}-{sMax} | ok. {groups} grup, {approxEnemies} przeciwników | " +
                      $"trudni {h * 100f:0}% (ok. {Mathf.RoundToInt(approxEnemies * h)})");
        }

        Debug.Log($"Łączny czas rund (bez przerw): {totalTime:0}s");
    }

    // Podgląd punktów spawnu w edytorze (czerwone kółka = obszar, w którym pojawia się grupa)
    private void OnDrawGizmos()
    {
        if (spawnPoints == null) return;

        Gizmos.color = Color.red;
        foreach (Transform p in spawnPoints)
        {
            if (p == null) continue;
            Gizmos.DrawWireSphere(p.position, Mathf.Max(0.2f, groupSpread));
            Gizmos.DrawLine(p.position + Vector3.left * 0.3f, p.position + Vector3.right * 0.3f);
            Gizmos.DrawLine(p.position + Vector3.down * 0.3f, p.position + Vector3.up * 0.3f);
        }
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
                text = $"Runda {rounds} – zostało {TimeLeft:0}s | zabici: {RoundEnemiesKilled}/{RoundEnemiesTotal} | " +
                       $"żywi: {AliveCount} (trudni w tej rundzie: {HardSpawnedThisRound}/{SpawnedThisRound})";
                break;
            case State.ClearingRound:
                text = $"Runda {rounds} – zabij pozostałych: {AliveCount} | zabici: {RoundEnemiesKilled}/{RoundEnemiesTotal}";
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
