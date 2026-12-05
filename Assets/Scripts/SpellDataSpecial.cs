using UnityEngine;
using UnityEditor;

[CreateAssetMenu(
    fileName = "NewSpellSpecial",
    menuName = "Spell/Special"
)]
public class SpellDataSpecial : SpellData
{
    [Header("Movement Script")]
    public MonoScript entity;

    private void OnEnable()
    {
        spellType = SpellType.Special;
    }
}
