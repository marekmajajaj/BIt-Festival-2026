using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellSpecial",
    menuName = "Spell/Special"
)]
public class SpellDataSpecial : SpellData
{
    public SpellType type = SpellType.Special;

    [Header("Object")]
    public GameObject entity;
}
