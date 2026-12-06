using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Okienko "Nowy czar odkryty!" pokazywane na kilka sekund po odkryciu czaru.
// Gdy odkrytych jest kilka naraz – pokazuje je po kolei.
//
// WAŻNE: dodaj ten skrypt na Canvas (albo inny ZAWSZE aktywny obiekt),
// a NIE na sam panel okienka.
public class SpellDiscoveryPopup : MonoBehaviour
{
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellBook spellBook;
    [Tooltip("Panel okienka – na starcie zostanie ukryty")]
    [SerializeField] private GameObject popupPanel;
    [Tooltip("Wpis wewnątrz okienka (skrypt SpellEntryUI) – pokazuje nazwę, kombinację i obrazek")]
    [SerializeField] private SpellEntryUI entry;
    [Tooltip("Ile sekund okienko jest widoczne")]
    [SerializeField] private float showDuration = 4f;

    [Header("Dźwięk (opcjonalnie)")]
    [SerializeField] private AudioClip discoverSound;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.8f;

    private readonly Queue<SpellData> queue = new Queue<SpellData>();
    private bool showing;
    private AudioSource audioSource;

    private void Awake()
    {
        if (popupPanel == gameObject)
            Debug.LogError("SpellDiscoveryPopup: skrypt jest na samym panelu okienka – przenieś go na Canvas.");

        if (popupPanel != null)
            popupPanel.SetActive(false);

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (spellBook == null)
        {
#if UNITY_2023_1_OR_NEWER
            spellBook = FindFirstObjectByType<SpellBook>();
#else
            spellBook = FindObjectOfType<SpellBook>();
#endif
        }

        if (spellBook != null)
            spellBook.OnSpellDiscovered += HandleDiscovered;
    }

    private void OnDestroy()
    {
        if (spellBook != null)
            spellBook.OnSpellDiscovered -= HandleDiscovered;
    }

    private void HandleDiscovered(SpellData spell)
    {
        queue.Enqueue(spell);
        if (!showing)
            StartCoroutine(ShowQueue());
    }

    private IEnumerator ShowQueue()
    {
        showing = true;

        while (queue.Count > 0)
        {
            SpellData spell = queue.Dequeue();

            if (entry != null) entry.Show(spell);
            if (popupPanel != null) popupPanel.SetActive(true);
            if (discoverSound != null) audioSource.PlayOneShot(discoverSound, volume);

            // Realtime – okienko znika normalnie nawet przy otwartej księdze (pauzie)
            yield return new WaitForSecondsRealtime(showDuration);

            if (popupPanel != null) popupPanel.SetActive(false);
            yield return new WaitForSecondsRealtime(0.2f);
        }

        showing = false;
    }
}
