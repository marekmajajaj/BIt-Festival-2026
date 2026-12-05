using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Sterowanie:
//   1-4        – dodaj zasób do czaru (można powtarzać ten sam, maks. 6 łącznie)
//   Backspace  – usuń ostatnio dodany zasób
//   C          – wyczyść wybór
//   LPM        – rzuć czar (wymaga min. 1 zasobu) w stronę kursora myszy
public class SpellCaster : MonoBehaviour
{
    public const int ResourceTypeCount = 4;

    [Header("Rules")]
    [SerializeField] private int minResourcesPerSpell = 1;
    [SerializeField] private int maxResourcesPerSpell = 6;
    [SerializeField] private float cooldown = 0.3f;

    [Header("Elements")]
    [Tooltip("Turn off for unlimited elements")]
    [SerializeField] private bool useStock = true;
    [SerializeField] private int[] stock = { 20, 20, 20, 20 };

    [Header("Projectile")]
    [SerializeField] private SpellProjectilePersonal projectilePrefab;
    //[SerializeField] private float spawnDistance = 0.7f;

    [Header("Mouse")]
    [Tooltip("Arrow indicating the aiming direction (ideally a child object of the player)")]
    [SerializeField] private Transform aimArrow;
    [Tooltip("How far the arrow is positioned from the character's center")]
    [SerializeField] private float arrowDistance = 0.8f;
    [Tooltip("Rotation offset if the arrow sprite does not point to the right by default (e.g. points upward = -90)")]
    [SerializeField] private float arrowAngleOffset = 0f;
    [SerializeField] private Camera cam;

    [Header("Spells")]
    [SerializeField] private SpellDatabase spellDatabase;
    [Header("Dźwięki wyboru zasobów (klawisze 1-4)")]
    [Tooltip("Element 0 = klawisz 1, element 1 = klawisz 2 itd.")]
    [SerializeField] private AudioClip[] resourceSelectSounds = new AudioClip[ResourceTypeCount];
    [Range(0f, 1f)]
    [SerializeField] private float selectVolume = 0.8f;    [Header("Debug")]

    [SerializeField] private bool showDebugGui = true;

    private readonly List<SpellElement> selected = new List<SpellElement>();
    private Collider2D ownCollider;
    private float nextCastTime;
    private AudioSource sfxSource;

    // Aktualny kierunek od postaci do kursora
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    // Do podpięcia UI
    public IReadOnlyList<SpellElement> Selected => selected;
    public event Action OnSelectionChanged;
    public event Action<int[]> OnSpellCast; // przekazuje ilość każdego zasobu w czarze

    private void Awake()
    {
        spellDatabase.GenerateTree();
        ownCollider = GetComponent<Collider2D>();
        if (cam == null) cam = Camera.main;

        // Osobny AudioSource na efekty (nie koliduje z dźwiękiem kroków)
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
    }

    private void Update()
    {
        // Gra zatrzymana (przegrana / wygrana) – brak sterowania
        if (Time.timeScale <= 0f) return;

        UpdateAim();

        for (int i = 0; i < ResourceTypeCount; i++)
        {
            if (ResourceKeyPressed(i))
                TryAddResource((SpellElement)i);
        }

        if (RemoveKeyPressed()) RemoveLastResource();
        if (ClearKeyPressed()) ClearSelection();
        if (CastKeyPressed()) TryCast();
    }

    // ---------- Celowanie ----------

    private void UpdateAim()
    {
        if (cam == null) return;

        Vector3 mouseScreen = GetMouseScreenPosition();
        // z = odległość od kamery do płaszczyzny gry (ważne przy kamerze perspektywicznej)
        mouseScreen.z = transform.position.z - cam.transform.position.z;
        Vector2 mouseWorld = cam.ScreenToWorldPoint(mouseScreen);

        Vector2 toMouse = mouseWorld - (Vector2)transform.position;
        if (toMouse.sqrMagnitude > 0.0001f)
            AimDirection = toMouse.normalized;

        if (aimArrow != null)
        {
            aimArrow.position = (Vector2)transform.position + AimDirection * arrowDistance;
            float angle = Mathf.Atan2(AimDirection.y, AimDirection.x) * Mathf.Rad2Deg;
            aimArrow.rotation = Quaternion.Euler(0, 0, angle + arrowAngleOffset);
        }
    }

    // ---------- Wybór zasobów ----------

    public bool TryAddResource(SpellElement type)
    {
        if (selected.Count >= maxResourcesPerSpell)
        {
            Debug.Log($"Maksymalnie {maxResourcesPerSpell} zasobów na czar.");
            return false;
        }

        // Nie można wybrać więcej niż gracz ma
        if (useStock && CountSelected(type) >= stock[(int)type])
        {
            Debug.Log($"Brak zasobu: {type}");
            return false;
        }

        selected.Add(type);
        PlaySelectSound((int)type);
        OnSelectionChanged?.Invoke();
        return true;
    }

    private void PlaySelectSound(int index)
    {
        if (sfxSource == null || resourceSelectSounds == null) return;
        if (index < 0 || index >= resourceSelectSounds.Length) return;

        AudioClip clip = resourceSelectSounds[index];
        if (clip != null)
            sfxSource.PlayOneShot(clip, selectVolume);
    }

    public void RemoveLastResource()
    {
        if (selected.Count == 0) return;
        selected.RemoveAt(selected.Count - 1);
        OnSelectionChanged?.Invoke();
    }

    public void ClearSelection()
    {
        if (selected.Count == 0) return;
        selected.Clear();
        OnSelectionChanged?.Invoke();
    }

    private int CountSelected(SpellElement type)
    {
        int count = 0;
        foreach (var r in selected)
            if (r == type) count++;
        return count;
    }

    // ---------- Rzucanie ----------

    public bool TryCast()
    {
        if (selected.Count < minResourcesPerSpell)
        {
            Debug.Log("Wybierz przynajmniej 1 zasób (klawisze 1-4).");
            return false;
        }

        if (Time.time < nextCastTime)
            return false;

        // Policz ile jest każdego zasobu, np. {2, 0, 1, 0} = 2x Fire + 1x Earth
        int[] counts = new int[ResourceTypeCount];
        foreach (var r in selected)
            counts[(int)r]++;

        if (useStock)
            for (int i = 0; i < ResourceTypeCount; i++)
                stock[i] -= counts[i];

        Cast();

        selected.Clear();
        nextCastTime = Time.time + cooldown;
        OnSelectionChanged?.Invoke();
        OnSpellCast?.Invoke(counts);
        return true;
    }

    private void Cast()
    {
        Vector2 dir = AimDirection;
        float distance = dir.magnitude;
        Vector2 spawnPos;
        SpellData spellData;
        SpellType spellType;

        spellData = spellDatabase.FindSpell(selected.ToArray());

        if (spellData == null)
        {
            Debug.Log($"Zły czar");
            return;
        }

        if (projectilePrefab == null)
        {
            Debug.Log("Czar rzucony:" + spellData.spellName + " (brak prefaba pocisku)");
            return;
        }

        spellType = spellData.GetSpellType();

        switch (spellType)
        {
            case SpellType.Personal:
                spawnPos = (Vector2)transform.position + dir.normalized * ((SpellDataPersonal)spellData).offset;
                break;
            case SpellType.Local:
                SpellDataLocal spellDataLocal = ((SpellDataLocal)spellData);

                if (distance > 0.001f)
                {
                    float clampedDistance = Mathf.Clamp(distance, spellDataLocal.rangeMin, spellDataLocal.rangeMax);
                    spawnPos = (Vector2)transform.position + dir.normalized * clampedDistance;
                }
                else
                {
                    spawnPos = (Vector2)transform.position * spellDataLocal.rangeMin;
                }
                break;
            case SpellType.Special:
                spawnPos = (Vector2)transform.position + dir.normalized;
                break;
            default:
                Debug.LogError("Nieznany typ zaklęcia " + spellData.spellName);
                spawnPos = (Vector2)transform.position + dir.normalized;
                break;
        }
        
        SpellProjectilePersonal proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        proj.Init(dir, (SpellDataPersonal)spellData, ownCollider);
    }

    public static string Describe(int[] counts)
    {
        var parts = new List<string>();
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) parts.Add($"{counts[i]}x {(SpellElement)i}");
        return string.Join(" + ", parts);
    }

    public int GetStock(SpellElement type) => stock[(int)type];

    public void AddStock(SpellElement type, int amount) => stock[(int)type] += amount;

    // ---------- Wejście (stary i nowy Input System) ----------

#if ENABLE_INPUT_SYSTEM
    private static readonly Key[] resourceKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

    private static bool Down(Key key)
    {
        var kb = Keyboard.current;
        return kb != null && kb[key].wasPressedThisFrame;
    }

    private bool ResourceKeyPressed(int i) => Down(resourceKeys[i]);
    private bool RemoveKeyPressed() => Down(Key.Backspace);
    private bool ClearKeyPressed() => Down(Key.C);
    private bool CastKeyPressed()
    {
        var mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    private static Vector3 GetMouseScreenPosition()
    {
        var mouse = Mouse.current;
        return mouse != null ? (Vector3)mouse.position.ReadValue() : Vector3.zero;
    }
#else
    private bool ResourceKeyPressed(int i) => Input.GetKeyDown(KeyCode.Alpha1 + i);
    private bool RemoveKeyPressed() => Input.GetKeyDown(KeyCode.Backspace);
    private bool ClearKeyPressed() => Input.GetKeyDown(KeyCode.C);
    private bool CastKeyPressed() => Input.GetMouseButtonDown(0); // 0 = lewy przycisk myszy

    private static Vector3 GetMouseScreenPosition() => Input.mousePosition;
#endif

    // ---------- Podgląd na ekranie do testów ----------

    private void OnGUI()
    {
        if (!showDebugGui) return;

        string sel = selected.Count == 0 ? "(nic)" : string.Join(", ", selected);
        GUI.Label(new Rect(10, 10, 600, 20), $"Wybrane ({selected.Count}/{maxResourcesPerSpell}): {sel}");

        if (useStock)
        {
            string s = "";
            for (int i = 0; i < ResourceTypeCount; i++)
                s += $"[{i + 1}] {(SpellElement)i}: {stock[i]}   ";
            GUI.Label(new Rect(10, 30, 600, 20), s);
        }
    }
}
