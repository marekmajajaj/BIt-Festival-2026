using System.Collections;
using UnityEngine;

// Muzyka w tle: gra w pętli podczas gry, po zniszczeniu kryształu się wycisza i pauzuje.
// Dodaj na obiekt z AudioSource (Play On Awake + Loop).
[RequireComponent(typeof(AudioSource))]
public class MusicPlayer : MonoBehaviour
{
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private Crystal crystal;
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("Czas wyciszania przed pauzą (sekundy). 0 = natychmiastowa pauza.")]
    [SerializeField] private float fadeOutTime = 1f;

    private AudioSource source;
    private float startVolume;

    public bool IsPaused { get; private set; }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.loop = true;
        startVolume = source.volume;

#if UNITY_2023_1_OR_NEWER
        if (crystal == null) crystal = FindFirstObjectByType<Crystal>();
        if (spawner == null) spawner = FindFirstObjectByType<EnemySpawner>();
#else
        if (crystal == null) crystal = FindObjectOfType<Crystal>();
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
#endif
    }

    private void OnEnable()
    {
        if (crystal != null) crystal.OnCrystalDestroyed += HandleGameOver;
        if (spawner != null) spawner.OnVictory += HandleGameOver;
    }

    private void OnDisable()
    {
        if (crystal != null) crystal.OnCrystalDestroyed -= HandleGameOver;
        if (spawner != null) spawner.OnVictory -= HandleGameOver;
    }

    private void HandleGameOver()
    {
        StopAllCoroutines();
        StartCoroutine(FadeOutAndPause());
    }

    private IEnumerator FadeOutAndPause()
    {
        float from = source.volume;
        float t = 0f;

        // unscaledDeltaTime – działa mimo Time.timeScale = 0
        while (t < fadeOutTime)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(from, 0f, t / fadeOutTime);
            yield return null;
        }

        source.volume = 0f;
        source.Pause();
        IsPaused = true;
    }

    // Do użycia np. przy restarcie gry / wyjściu z menu pauzy
    public void Resume()
    {
        StopAllCoroutines();
        source.volume = startVolume;
        source.UnPause();
        IsPaused = false;
    }
}
