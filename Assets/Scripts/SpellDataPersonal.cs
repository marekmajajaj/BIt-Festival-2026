using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpellPersonal",
    menuName = "Spell/Personal"
)]
public class SpellDataPersonal : SpellData
{

    [Header("Stats")]
    public float velocity = 1;
    public float drag = 0;
    public float range = 10;
    public float offset = 0; 

    private void OnEnable()
    {
        spellType = SpellType.Personal;
    }
}
