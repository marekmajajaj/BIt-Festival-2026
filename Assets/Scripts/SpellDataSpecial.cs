using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellSpecial",
    menuName = "Spell/Special"
)]
public class SpellDataSpecial : SpellData
{
    // Zamiast MonoScript (działa tylko w edytorze, w buildzie gra się nie zbuduje):
    // prefab z podpiętym skryptem ruchu. Przy rzucie SpellCaster go tworzy.
    [Header("Movement Prefab")]
    [Tooltip("Prefab z komponentem ze skryptem ruchu tego czaru")]
    public GameObject entityPrefab;

    private void OnEnable()
    {
        spellType = SpellType.Special;
    }
}
