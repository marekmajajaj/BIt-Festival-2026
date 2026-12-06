using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Sterowanie:
//   1-4        – dodaj zasób do czaru (można powtarzać ten sam, maks. 6 łącznie)
//   Backspace / PPM – usuń ostatnio dodany zasób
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
    [SerializeField] private SpellProjectilePersonal projectilePersonalPrefab;
    [SerializeField] private SpellProjectileLocal projectileLocalPrefab;
    //[SerializeField] private SpellProjectileSpecial projectileSpecialPrefab;
    //[SerializeField] private float spawnDistance = 0.7f;

    [Header("Mouse")]
    [Tooltip("Arrow indicating the aiming direction (ideally a child object of the player)")]
    [SerializeField] private Transform aimArrow;
    [Tooltip("How far the arrow is positioned from the character's center")]
    [SerializeField] private float arrowDistance = 0.8f;
    [Tooltip("Rotation offset if the arrow sprite does not point to the right by default (e.g. points upward = -90)")]
    [SerializeField] private float arrowAngleOffset = 0f;
    [SerializeField] private Camera cam;
    [Tooltip("Przesunięcie punktu celowania względem pozycji gracza – ustaw tak, żeby żółte kółko (widoczne w Scene) było na środku postaci. Od tego punktu krąży strzałka i wylatują czary.")]
    [SerializeField] private Vector2 aimOriginOffset = Vector2.zero;

    [Header("Spells")]
    [SerializeField] private SpellDatabase spellDatabase;
    [Tooltip("Zaznacz, jeśli nieodkrytych czarów (SpellBook) ma się nie dać rzucić, nawet znając kombinację")]
    [SerializeField] private bool onlyDiscoveredSpells = false;
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellBook spellBook;
    [Header("Dźwięki wyboru zasobów (klawisze 1-4)")]
    [Tooltip("Element 0 = klawisz 1, element 1 = klawisz 2 itd.")]
    [SerializeField] private AudioClip[] resourceSelectSounds = new AudioClip[ResourceTypeCount];
    [Range(0f, 1f)]
    [SerializeField] private float selectVolume = 0.8f;

    private readonly List<SpellElement> selected = new List<SpellElement>();
    private Collider2D ownCollider;
    private float nextCastTime;
    private AudioSource sfxSource;

    // Aktualny kierunek od postaci do kursora
    public Vector2 AimDirection { get; private set; } = Vector2.right;
    // Pozycja kursora w świecie gry (potrzebna dla czarów Local)
    public Vector2 AimPoint { get; private set; }
    // Środek postaci, z którego się celuje i rzuca czary
    public Vector2 AimOrigin => (Vector2)transform.position + aimOriginOffset;

    // Do podpięcia UI
    public IReadOnlyList<SpellElement> Selected => selected;
    //public event Action OnSelectionChanged;
    //public event Action<int[]> OnSpellCast; // przekazuje ilość każdego zasobu w czarze

    private void Awake()
    {
        if (spellDatabase != null)
            spellDatabase.GenerateTree();
        else
        {
            Debug.LogError("SpellCaster: nie przypisano Spell Database!");
            Debug.Break();
        }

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
        AimPoint = mouseWorld;

        Vector2 origin = AimOrigin;
        Vector2 toMouse = mouseWorld - origin;
        if (toMouse.sqrMagnitude > 0.0001f)
            AimDirection = toMouse.normalized;

        if (aimArrow != null)
        {
            aimArrow.position = origin + AimDirection * arrowDistance;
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
        //OnSelectionChanged?.Invoke();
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
        //OnSelectionChanged?.Invoke();
    }

    public void ClearSelection()
    {
        if (selected.Count == 0) return;
        selected.Clear();
        //OnSelectionChanged?.Invoke();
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

        // Najpierw sprawdź, czy taki czar istnieje – zła kombinacja nie zabiera zasobów
        SpellData spellData = (spellDatabase != null) ? spellDatabase.FindSpell(selected.ToArray()) : null;
        if (spellData == null)
        {
            Debug.Log($"Zły czar: {string.Join(", ", selected)}");
            return false;
        }

        // Czar jeszcze nieodkryty (tylko gdy włączona opcja Only Discovered Spells)
        if (onlyDiscoveredSpells)
        {
            if (spellBook == null)
            {
#if UNITY_2023_1_OR_NEWER
                spellBook = FindFirstObjectByType<SpellBook>();
#else
                spellBook = FindObjectOfType<SpellBook>();
#endif
            }

            if (spellBook != null && !spellBook.IsDiscovered(spellData))
            {
                Debug.Log($"Czar \"{spellData.spellName}\" nie został jeszcze odkryty.");
                return false;
            }
        }

        // Za mało zasobów na koszt czaru – nie rzucaj (inaczej zapas zszedłby poniżej zera)
        if (useStock && !HasEnoughStock(spellData))
        {
            Debug.Log($"Za mało zasobów na czar \"{spellData.spellName}\".");
            return false;
        }

        if (!Cast(spellData))
            return false;

        /*
        int[] counts = new int[ResourceTypeCount];
        foreach (var r in selected)
            counts[(int)r]++;
        */

        /*
        if (useStock)
            for (int i = 0; i < ResourceTypeCount; i++)
                stock[i] -= counts[i];
        */

        if (useStock)
        {
            stock[(int)SpellElement.Water] -= GetCost(spellData, SpellElement.Water);
            stock[(int)SpellElement.Fire] -= GetCost(spellData, SpellElement.Fire);
            stock[(int)SpellElement.Earth] -= GetCost(spellData, SpellElement.Earth);
            stock[(int)SpellElement.Lightning] -= GetCost(spellData, SpellElement.Lightning);
        }

        selected.Clear();
        nextCastTime = Time.time + cooldown;
        /*
        OnSelectionChanged?.Invoke();
        OnSpellCast?.Invoke(counts);
        */
        return true;
    }

    // Koszt czaru w danym żywiole jako liczba całkowita.
    // Mathf.RoundToInt działa niezależnie od tego, czy pola cost* w SpellData są float czy int.
    private static int GetCost(SpellData spell, SpellElement element)
    {
        switch (element)
        {
            case SpellElement.Water:     return Mathf.RoundToInt(spell.costWater);
            case SpellElement.Fire:      return Mathf.RoundToInt(spell.costFire);
            case SpellElement.Earth:     return Mathf.RoundToInt(spell.costEarth);
            case SpellElement.Lightning: return Mathf.RoundToInt(spell.costLightning);
            default:                     return 0;
        }
    }

    private bool HasEnoughStock(SpellData spell)
    {
        for (int i = 0; i < ResourceTypeCount; i++)
            if (stock[i] < GetCost(spell, (SpellElement)i))
                return false;
        return true;
    }

    // Zwraca true, jeśli czar został rzucony (wtedy zabieramy zasoby)
    private bool Cast(SpellData spellData)
    {
        Vector2 origin = AimOrigin;
        Vector2 dir = AimDirection; // zawsze znormalizowany

        switch (spellData.GetSpellType())
        {
            case SpellType.Personal:
            {
                if (projectilePersonalPrefab == null)
                {
                    Debug.Log("Czar rzucony: " + spellData.spellName + " (brak prefaba pocisku)");
                    return true;
                }

                var personal = (SpellDataPersonal)spellData;
                Vector3 spawnPos = origin + dir * personal.offset;
                spawnPos.z = 1f;

                SpellProjectilePersonal proj = Instantiate(projectilePersonalPrefab, spawnPos, Quaternion.identity);
                proj.Init(dir, personal, ownCollider);
                return true;
            }

            case SpellType.Local:
            {
                if (projectileLocalPrefab == null)
                {
                    Debug.Log("Czar rzucony: " + spellData.spellName + " (brak prefaba czaru Local)");
                    return true;
                }

                var local = (SpellDataLocal)spellData;

                // Odległość do KURSORA (nie długość kierunku, która zawsze wynosi 1)
                float distance = Vector2.Distance(origin, AimPoint);
                float clamped = Mathf.Clamp(distance, local.rangeMin, local.rangeMax);
                Vector3 spawnPos = origin + dir * clamped;
                spawnPos.z = 1f;

                SpellProjectileLocal proj = Instantiate(projectileLocalPrefab, spawnPos, Quaternion.identity);
                proj.Init(dir, local, ownCollider);
                return true;
            }

            case SpellType.Special:
            {
                var special = (SpellDataSpecial)spellData;
                if (special.entityPrefab == null)
                {
                    Debug.Log("Czar Special: " + special.spellName + " (brak prefaba)");
                    return true;
                }

                Vector3 spawnPos = origin + dir;
                Instantiate(special.entityPrefab, spawnPos, Quaternion.identity);
                return true;
            }

            default:
                Debug.LogError("Nieznany typ zaklęcia " + spellData.spellName);
                return false;
        }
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
    // Backspace albo prawy przycisk myszy
    private bool RemoveKeyPressed()
    {
        var mouse = Mouse.current;
        return Down(Key.Backspace) || (mouse != null && mouse.rightButton.wasPressedThisFrame);
    }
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
    private bool RemoveKeyPressed() => Input.GetKeyDown(KeyCode.Backspace) || Input.GetMouseButtonDown(1); // 1 = prawy przycisk myszy
    private bool ClearKeyPressed() => Input.GetKeyDown(KeyCode.C);
    private bool CastKeyPressed() => Input.GetMouseButtonDown(0); // 0 = lewy przycisk myszy

    private static Vector3 GetMouseScreenPosition() => Input.mousePosition;
#endif

    // Żółte kółko w Scene = punkt celowania (zaznacz gracza, żeby zobaczyć)
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = AimOrigin;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin, 0.1f);
        Gizmos.DrawWireSphere(origin, arrowDistance);
    }
}
