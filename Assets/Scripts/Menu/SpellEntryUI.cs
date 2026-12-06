using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Jeden wpis czaru: grafika czaru + kombinacja żywiołów jako rząd ikonek (w kolejności wpisywania).
// Napisy (nazwa, kombinacja tekstem) są opcjonalne – zostaw puste, jeśli mają być same obrazki.
// Używany w księdze czarów (jako prefab) i w okienku "Nowy czar odkryty!".
public class SpellEntryUI : MonoBehaviour
{
    [Header("Grafika czaru")]
    [Tooltip("Image na grafikę czaru (pole Icon w SpellData, a jeśli puste – Sprite)")]
    [SerializeField] private Image spellImage;

    [Header("Grafiki żywiołów (każda w swoim polu)")]
    [SerializeField] private Sprite waterIcon;
    [SerializeField] private Sprite fireIcon;
    [SerializeField] private Sprite earthIcon;
    [SerializeField] private Sprite lightningIcon;

    [Header("Kombinacja jako ikonki")]
    [Tooltip("Obiekt z Horizontal Layout Group – tu pojawią się ikonki żywiołów")]
    [SerializeField] private RectTransform comboIconsParent;
    [Tooltip("Rozmiar jednej ikonki żywiołu")]
    [SerializeField] private Vector2 elementIconSize = new Vector2(48f, 48f);
    [Tooltip("Opcjonalnie – grafika pomiędzy żywiołami (np. strzałka). Puste = bez łącznika.")]
    [SerializeField] private Sprite separatorSprite;
    [SerializeField] private Vector2 separatorSize = new Vector2(24f, 24f);

    [Header("Napisy (opcjonalnie)")]
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text comboText;

    [Header("Automatyczny układ")]
    [Tooltip("Gdy Spell Image / Combo Icons Parent nie są przypisane – utwórz je automatycznie (obrazek po lewej, ikonki obok)")]
    [SerializeField] private bool autoCreateMissing = true;
    [Tooltip("Rozmiar automatycznie tworzonego obrazka czaru")]
    [SerializeField] private Vector2 autoSpellImageSize = new Vector2(64f, 64f);

    private readonly List<GameObject> spawnedIcons = new List<GameObject>();

    // Ostatnio pokazany czar (do diagnostyki)
    public SpellData CurrentSpell { get; private set; }

    public void Show(SpellData spell)
    {
        if (spell == null) return;
        CurrentSpell = spell;

        EnsureDefaultLayout();

        if (spellImage == null && comboIconsParent == null && nameText == null && comboText == null)
            Debug.LogWarning("SpellEntryUI: wpis nie ma czego pokazać – przypisz w prefabie przynajmniej Spell Image " +
                             "albo Combo Icons Parent (albo Name Text).", this);
        else if (spellImage != null && spell.icon == null && spell.sprite == null)
            Debug.LogWarning($"SpellEntryUI: czar \"{spell.spellName}\" nie ma grafiki (pole Icon w assecie czaru).", spell);

        // Grafika czaru: Icon, a jeśli brak – grafika pocisku obrócona tak jak w grze (spriteRotate)
        if (spellImage != null)
        {
            bool usingIcon = spell.icon != null;
            Sprite s = usingIcon ? spell.icon : spell.sprite;

            spellImage.sprite = s;
            spellImage.enabled = s != null;
            spellImage.preserveAspect = true;
            spellImage.rectTransform.localRotation = usingIcon
                ? Quaternion.identity
                : Quaternion.Euler(0f, 0f, spell.spriteRotate);
        }

        // Ikonki kombinacji
        BuildComboIcons(spell.elements);

        // Napisy
        if (nameText != null)
            nameText.text = spell.spellName;

        if (comboText != null)
            comboText.text = FormatCombination(spell.elements);
    }

    public Sprite GetElementIcon(SpellElement element)
    {
        switch (element)
        {
            case SpellElement.Water:     return waterIcon;
            case SpellElement.Fire:      return fireIcon;
            case SpellElement.Earth:     return earthIcon;
            case SpellElement.Lightning: return lightningIcon;
            default:                     return null;
        }
    }

    // Tworzy brakujący obrazek czaru i rząd ikonek, jeśli nie zostały przypisane w prefabie
    private void EnsureDefaultLayout()
    {
        if (!autoCreateMissing) return;

        if (spellImage == null)
        {
            var go = new GameObject("SpellImage (auto)", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(8f, 0f);
            rt.sizeDelta = autoSpellImageSize;

            spellImage = go.GetComponent<Image>();
            spellImage.raycastTarget = false;
            spellImage.preserveAspect = true;
        }

        if (comboIconsParent == null)
        {
            var go = new GameObject("ComboIcons (auto)", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(transform, false);

            // Rozciągnięty na całą wysokość wpisu, od prawej strony obrazka czaru do końca wpisu
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(autoSpellImageSize.x + 16f, 0f);
            rt.offsetMax = new Vector2(-8f, 0f);

            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            comboIconsParent = rt;
        }
    }

    private void BuildComboIcons(IReadOnlyList<SpellElement> elements)
    {
        if (comboIconsParent == null) return;

        foreach (var go in spawnedIcons)
        {
            if (go == null) continue;
            go.SetActive(false); // od razu przestaje zajmować miejsce w układzie
            Destroy(go);
        }
        spawnedIcons.Clear();

        // Układ NIE może rozciągać ikonek – inaczej ignoruje Element Icon Size i powiększa je na cały obszar
        if (comboIconsParent.TryGetComponent(out HorizontalLayoutGroup row))
        {
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleLeft;
        }
        else if (comboIconsParent.GetComponent<LayoutGroup>() != null)
        {
            Debug.LogWarning("SpellEntryUI: Combo Icons Parent ma inny układ niż Horizontal Layout Group – ikonki mogą mieć zły rozmiar.", comboIconsParent);
        }

        if (elements == null) return;

        for (int i = 0; i < elements.Count; i++)
        {
            Sprite icon = GetElementIcon(elements[i]);

            if (icon == null)
                Debug.LogWarning($"SpellEntryUI: brak grafiki dla żywiołu {elements[i]} (pole {elements[i]} Icon w prefabie).", this);

            spawnedIcons.Add(CreateIcon($"Element_{elements[i]}", icon, elementIconSize));

            if (separatorSprite != null && i < elements.Count - 1)
                spawnedIcons.Add(CreateIcon("Separator", separatorSprite, separatorSize));
        }
    }

    private GameObject CreateIcon(string objectName, Sprite sprite, Vector2 size)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        go.transform.SetParent(comboIconsParent, false);

        // Stały rozmiar, zakotwiczony w punkcie (nie rozciągany)
        var rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;
        rect.sizeDelta = size;

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = sprite != null;

        // Rozmiar respektowany przez Horizontal Layout Group – bez rozciągania
        var layout = go.GetComponent<LayoutElement>();
        layout.minWidth = size.x;
        layout.minHeight = size.y;
        layout.preferredWidth = size.x;
        layout.preferredHeight = size.y;
        layout.flexibleWidth = 0f;
        layout.flexibleHeight = 0f;

        return go;
    }

    // ---------- Diagnostyka ----------

    // Dopisuje do raportu stan tego wpisu: podpięcia, widoczność obrazków, grafiki żywiołów
    public void AppendDiagnostics(StringBuilder sb, RectTransform visibleArea)
    {
        var self = (RectTransform)transform;
        SpellData spell = CurrentSpell;
        string spellName = spell != null ? spell.spellName : "(brak czaru)";

        sb.AppendLine($"  Wpis \"{spellName}\": rozmiar {self.rect.width:0}x{self.rect.height:0}, " +
                      $"aktywny: {(gameObject.activeInHierarchy ? "tak" : "NIE")}");

        UIDiag.CheckGraphic(sb, "    Tło wpisu", GetComponent<Graphic>(), visibleArea, requireSprite: false, optional: true);

        // --- Grafika czaru ---
        if (spellImage == null)
        {
            sb.AppendLine("    Spell Image: [UWAGA] nieprzypisany – grafika czaru nie będzie pokazana");
        }
        else
        {
            if (!spellImage.transform.IsChildOf(transform))
                sb.AppendLine("    Spell Image: [BŁĄD] to obiekt SPOZA wpisu – w prefabie przeciągnij SpellImage z wnętrza prefaba");
            UIDiag.CheckGraphic(sb, "    Spell Image", spellImage, visibleArea, requireSprite: true, optional: false);
        }

        if (spell != null)
        {
            if (spell.icon == null && spell.sprite == null)
                sb.AppendLine($"    Czar \"{spellName}\": [BŁĄD] nie ma ani Icon, ani Sprite – nie ma czego pokazać");
            else if (spell.icon == null)
                sb.AppendLine($"    Czar \"{spellName}\": [UWAGA] pole Icon puste – pokazuję Sprite pocisku (obrót {spell.spriteRotate:0}°)");

            Sprite shown = spell.icon != null ? spell.icon : spell.sprite;
            if (shown != null)
            {
                Vector2 px = shown.rect.size;
                float aspect = Mathf.Max(px.x, px.y) / Mathf.Max(1f, Mathf.Min(px.x, px.y));
                sb.AppendLine($"    Grafika czaru: \"{shown.name}\" {px.x:0}x{px.y:0} px" +
                              (aspect >= 3f
                                  ? $" [UWAGA] bardzo wydłużona ({aspect:0.0}:1) – w małym polu będzie cienką kreską; daj czarowi osobną ikonę (Icon) albo poszerz SpellImage"
                                  : ""));
            }

            int count = spell.elements != null ? spell.elements.Count : 0;
            sb.AppendLine($"    Kombinacja: {count} żywiołów ({(count > 0 ? string.Join(", ", spell.elements) : "brak")})");
        }

        // --- Grafiki żywiołów: która grafika jest przypisana do którego żywiołu ---
        foreach (SpellElement e in System.Enum.GetValues(typeof(SpellElement)))
        {
            Sprite icon = GetElementIcon(e);
            sb.AppendLine(icon == null
                ? $"    {e} Icon: [BŁĄD] brak grafiki"
                : $"    {e} Icon: \"{icon.name}\"");
        }

        // --- Rząd ikonek kombinacji ---
        if (comboIconsParent == null)
        {
            sb.AppendLine("    Combo Icons Parent: [UWAGA] nieprzypisany – ikonki żywiołów nie będą pokazane");
        }
        else
        {
            if (!comboIconsParent.IsChildOf(transform))
                sb.AppendLine("    Combo Icons Parent: [BŁĄD] to obiekt SPOZA wpisu – przeciągnij ComboIcons z wnętrza prefaba");

            if (!comboIconsParent.gameObject.activeInHierarchy)
                sb.AppendLine("    Combo Icons Parent: [BŁĄD] obiekt jest wyłączony");

            sb.AppendLine($"    Combo Icons Parent: rozmiar {comboIconsParent.rect.width:0}x{comboIconsParent.rect.height:0}, " +
                          $"ikonek: {spawnedIcons.Count}, Horizontal Layout Group: " +
                          $"{(comboIconsParent.GetComponent<HorizontalLayoutGroup>() != null ? "jest" : "BRAK (ikonki nałożą się na siebie)")}");

            if (spawnedIcons.Count > 0 && spawnedIcons[0] != null)
                UIDiag.CheckGraphic(sb, "    Pierwsza ikonka żywiołu", spawnedIcons[0].GetComponent<Image>(), visibleArea, requireSprite: true, optional: false);
        }

        // --- Napisy ---
        if (nameText != null) UIDiag.CheckGraphic(sb, "    Name Text", nameText, visibleArea, requireSprite: false, optional: false);
        if (comboText != null) UIDiag.CheckGraphic(sb, "    Combo Text", comboText, visibleArea, requireSprite: false, optional: false);

        if (spellImage == null && comboIconsParent == null && nameText == null && comboText == null)
            sb.AppendLine("    [BŁĄD] wpis nie ma NIC do pokazania – w prefabie przypisz Spell Image i/lub Combo Icons Parent");
    }

    // Wersja tekstowa (używana tylko, gdy przypiszesz Combo Text), np. "Woda [1] > Ogień [2]"
    public static string FormatCombination(IReadOnlyList<SpellElement> elements)
    {
        if (elements == null || elements.Count == 0)
            return "-";

        var parts = new List<string>();
        foreach (SpellElement e in elements)
        {
            string hex = ColorUtility.ToHtmlStringRGB(Enemy.ElementColor(e));
            parts.Add($"<color=#{hex}>{ElementName(e)} [{(int)e + 1}]</color>");
        }

        return string.Join("  >  ", parts);
    }

    public static string ElementName(SpellElement element)
    {
        switch (element)
        {
            case SpellElement.Water:     return "Woda";
            case SpellElement.Fire:      return "Ogień";
            case SpellElement.Earth:     return "Ziemia";
            case SpellElement.Lightning: return "Piorun";
            default:                     return element.ToString();
        }
    }
}

// Pomocnicze sprawdzanie elementów UI (używane przez diagnostykę księgi czarów)
public static class UIDiag
{
    // Sprawdza, czy element UI ma szansę być widoczny, i dopisuje wynik do raportu
    public static void CheckGraphic(StringBuilder sb, string label, Graphic g, RectTransform visibleArea,
                                    bool requireSprite, bool optional)
    {
        if (g == null)
        {
            if (!optional) sb.AppendLine($"{label}: [BŁĄD] brak komponentu Image/Text");
            return;
        }

        RectTransform rt = g.rectTransform;
        var issues = new List<string>();

        if (!g.gameObject.activeInHierarchy) issues.Add("obiekt wyłączony");
        if (!g.enabled) issues.Add("komponent wyłączony (zwykle: brak grafiki do pokazania)");
        if (g.color.a <= 0.01f) issues.Add($"przezroczysty kolor (alpha {g.color.a:0.00})");

        float groupAlpha = GroupAlpha(g.transform);
        if (groupAlpha <= 0.01f) issues.Add("CanvasGroup w rodzicach ma alpha 0");

        if (rt.rect.width < 1f || rt.rect.height < 1f) issues.Add($"rozmiar {rt.rect.width:0}x{rt.rect.height:0}");

        Vector3 s = rt.lossyScale;
        if (Mathf.Abs(s.x) < 0.0001f || Mathf.Abs(s.y) < 0.0001f) issues.Add("skala 0");

        if (requireSprite && g is Image img && img.sprite == null) issues.Add("brak sprite'a");

        if (g is TMP_Text t)
        {
            if (string.IsNullOrEmpty(t.text)) issues.Add("pusty tekst");
            if (t.font == null) issues.Add("brak fontu");
        }

        if (visibleArea != null && !Overlaps(rt, visibleArea))
            issues.Add("POZA widocznym obszarem (Viewport/Mask) – sprawdź położenie w prefabie");

        string info = g is Image im && im.sprite != null ? $" (sprite: {im.sprite.name})" : "";
        sb.AppendLine(issues.Count == 0
            ? $"{label}: [OK]{info}"
            : $"{label}: [BŁĄD] {string.Join(", ", issues)}{info}");
    }

    public static float GroupAlpha(Transform t)
    {
        float alpha = 1f;
        for (Transform p = t; p != null; p = p.parent)
            if (p.TryGetComponent(out CanvasGroup group))
                alpha *= group.alpha;
        return alpha;
    }

    public static bool Overlaps(RectTransform a, RectTransform b)
    {
        return WorldRect(a).Overlaps(WorldRect(b));
    }

    private static Rect WorldRect(RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    // Najbliższy komponent T w tym obiekcie lub rodzicach (działa też dla wyłączonych)
    public static T FindInParents<T>(Transform t) where T : Component
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p.TryGetComponent(out T found))
                return found;
        return null;
    }
}
