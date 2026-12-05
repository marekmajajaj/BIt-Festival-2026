using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Spawnuje przeciwników falami. Każda kolejna fala jest większa i szybsza.
// Obiekt: pusty GameObject + ten skrypt.
public class EnemySpawner : MonoBehaviour
{
    [Header("Przeciwnicy (np. 4 prefaby – po jednym na żywioł)")]
    [SerializeField] private Enemy[] enemyPrefabs;

    [Header("Odwołania (jeśli puste – znajdą się same)")]
    [SerializeField] private Crystal crystal;
    [SerializeField] private SpellCaster player;

    [Header("Miejsca spawnu")]
    [Tooltip("Puste obiekty w miejscach spawnu. Jeśli brak – losowy punkt na okręgu wokół kryształu.")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private float spawnRadius = 12f;

    [Header("Fale")]
    [SerializeField] private float firstWaveDelay = 3f;
    [SerializeField] private float timeBetweenWaves = 5f;
    [SerializeField] private int baseEnemiesPerWave = 3;
    [SerializeField] private int extraEnemiesPerWave = 2;
    [SerializeField] private float spawnInterval = 1f;
    [SerializeField] private float spawnIntervalDecreasePerWave = 0.05f;
    [SerializeField] private float minSpawnInterval = 0.25f;
    [Tooltip("Następna fala dopiero po zabiciu wszystkich przeciwników z poprzedniej")]
    [SerializeField] private bool waitForWaveCleared = true;

    [SerializeField] private bool showDebugGui = true;

    private readonly List<Enemy> alive = new List<Enemy>();
    public int CurrentWave { get; private set; }

    public int AliveCount
    {
        get
        {
            alive.RemoveAll(e => e == null);
            return alive.Count;
        }
    }

    private void Start()
    {
#if UNITY_2023_1_OR_NEWER
        if (crystal == null) crystal = FindFirstObjectByType<Crystal>();
        if (player == null) player = FindFirstObjectByType<SpellCaster>();
#else
        if (crystal == null) crystal = FindObjectOfType<Crystal>();
        if (player == null) player = FindObjectOfType<SpellCaster>();
#endif
        StartCoroutine(RunWaves());
    }

    private IEnumerator RunWaves()
    {
        yield return new WaitForSeconds(firstWaveDelay);

        while (!GameOver())
        {
            CurrentWave++;
            int count = baseEnemiesPerWave + extraEnemiesPerWave * (CurrentWave - 1);
            float interval = Mathf.Max(minSpawnInterval,
                spawnInterval - spawnIntervalDecreasePerWave * (CurrentWave - 1));

            for (int i = 0; i < count; i++)
            {
                if (GameOver()) yield break;
                SpawnEnemy();
                yield return new WaitForSeconds(interval);
            }

            if (waitForWaveCleared)
                yield return new WaitUntil(() => AliveCount == 0 || GameOver());

            yield return new WaitForSeconds(timeBetweenWaves);
        }
    }

    private bool GameOver() => crystal != null && crystal.IsDestroyed;

    public void SpawnEnemy()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0)
        {
            Debug.LogWarning("EnemySpawner: brak prefabów przeciwników!");
            return;
        }

        Enemy prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
        Enemy enemy = Instantiate(prefab, GetSpawnPosition(), Quaternion.identity);
        enemy.Init(crystal, player);
        alive.Add(enemy);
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

    // Pokazuje okrąg spawnu w edytorze (zaznacz obiekt spawnera)
    private void OnDrawGizmosSelected()
    {
        Vector3 center = crystal != null ? crystal.transform.position : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(center, spawnRadius);
    }

    private void OnGUI()
    {
        if (!showDebugGui) return;
        GUI.Label(new Rect(10, 70, 400, 20), $"Fala: {CurrentWave}   Przeciwnicy: {AliveCount}");
    }
}
