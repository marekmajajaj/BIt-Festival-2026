using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Ramka w rogu ekranu z ikonkami aktualnie wybranych żywiołów (klawisze 1-4), w kolejności wybierania.
// Odświeża się sama: po dodaniu, cofnięciu (PPM/Backspace), wyczyszczeniu (C) i rzuceniu czaru.
//
// Dodaj na obiekt ramki w Canvasie (Image z Twoim sprite'em ramki).
public class SelectedElementsUI : MonoBehaviour
{
    [Tooltip("Jeśli puste – znajdzie się samo")]
    [SerializeField] private SpellCaster player;

    [Header("Miejsca na ikonki")]
    [Tooltip("Obiekt w ramce, w którym pojawią się ikonki (dostanie Horizontal Layout Group). Puste = ta ramka.")]
    [SerializeField] private RectTransform slotsParent;
    [Tooltip("Ile miejsc pokazać (tyle, ile maksymalnie zasobów na czar)")]
    [SerializeField] private int slotCount = 6;
    [Tooltip("Rozmiar jednej ikonki (dla grafik 8x8 najlepiej 16, 24 albo 32)")]
    [SerializeField] private Vector2 iconSize = new Vector2(24f, 24f);
    [SerializeField] private float spacing = 4f;
    [Tooltip("Opcjonalnie – grafika pustego miejsca. Puste = wolne miejsca są niewidoczne.")]
    [SerializeField] private Sprite emptySlotSprite;
    [SerializeField] private Color emptySlotColor = new Color(1f, 1f, 1f, 0.35f);

    [Header("Grafiki żywiołów")]
    [SerializeField] private Sprite waterIcon;
    [SerializeField] private Sprite fireIcon;
    [SerializeField] private Sprite earthIcon;
    [SerializeField] private Sprite lightningIcon;

    private readonly List<Image> slots = new List<Image>();
    private readonly List<SpellElement> lastShown = new List<SpellElement>();
    private bool overflowWarned;

    private void Start()
    {
        if (player == null)
        {
#if UNITY_2023_1_OR_NEWER
            player = FindFirstObjectByType<SpellCaster>();
#else
            player = FindObjectOfType<SpellCaster>();
#endif
        }

        if (player == null)
            Debug.LogWarning("SelectedElementsUI: nie znaleziono SpellCaster (gracza).");

        if (slotsParent == null)
            slotsParent = (RectTransform)transform;

        SetupLayout();
        CreateSlots();
        Refresh(new List<SpellElement>());
    }

    private void Update()
    {
        if (player == null) return;

        IReadOnlyList<SpellElement> selected = player.Selected;
        if (HasChanged(selected))
            Refresh(selected);
    }

    // ---------- Budowa ----------

    private void SetupLayout()
    {
        if (!slotsParent.TryGetComponent(out HorizontalLayoutGroup row))
            row = slotsParent.gameObject.AddComponent<HorizontalLayoutGroup>();

        // Ikonki mają stały rozmiar – układ ich nie rozciąga
        row.spacing = spacing;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = false;
        row.childControlHeight = false;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;
    }

    private void CreateSlots()
    {
        for (int i = 0; i < Mathf.Max(1, slotCount); i++)
        {
            var go = new GameObject($"Slot_{i + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(slotsParent, false);

            var rect = (RectTransform)go.transform;
            rect.localScale = Vector3.one;
            rect.sizeDelta = iconSize;

            var layout = go.GetComponent<LayoutElement>();
            layout.minWidth = iconSize.x;
            layout.minHeight = iconSize.y;
            layout.preferredWidth = iconSize.x;
            layout.preferredHeight = iconSize.y;
            layout.flexibleWidth = 0f;
            layout.flexibleHeight = 0f;

            var image = go.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;

            slots.Add(image);
        }
    }

    // ---------- Odświeżanie ----------

    private bool HasChanged(IReadOnlyList<SpellElement> selected)
    {
        if (selected.Count != lastShown.Count) return true;

        for (int i = 0; i < selected.Count; i++)
            if (selected[i] != lastShown[i]) return true;

        return false;
    }

    private void Refresh(IReadOnlyList<SpellElement> selected)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            Image slot = slots[i];

            if (i < selected.Count)
            {
                Sprite icon = GetIcon(selected[i]);
                slot.sprite = icon;
                slot.color = Color.white;
                slot.enabled = icon != null;

                if (icon == null)
                    Debug.LogWarning($"SelectedElementsUI: brak grafiki dla żywiołu {selected[i]} (pole {selected[i]} Icon).", this);
            }
            else if (emptySlotSprite != null)
            {
                slot.sprite = emptySlotSprite;
                slot.color = emptySlotColor;
                slot.enabled = true;
            }
            else
            {
                slot.enabled = false;
            }
        }

        if (selected.Count > slots.Count && !overflowWarned)
        {
            Debug.LogWarning($"SelectedElementsUI: wybrano {selected.Count} zasobów, a miejsc jest {slots.Count}. Zwiększ Slot Count.", this);
            overflowWarned = true;
        }

        lastShown.Clear();
        for (int i = 0; i < selected.Count; i++)
            lastShown.Add(selected[i]);
    }

    private Sprite GetIcon(SpellElement element)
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
}
