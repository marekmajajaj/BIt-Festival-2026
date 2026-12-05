using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellLocal",
    menuName = "Spell/Local"
)]
public class SpellDataLocal : SpellData
{
    [Header("Stats")]
    public float rangeMin = 0;
    public float rangeMax = 10;
    public float slowness = 0;

    private void OnEnable()
    {
        spellType = SpellType.Local;
    }
}
