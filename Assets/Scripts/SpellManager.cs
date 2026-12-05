using UnityEngine;

public enum SpellElement
{
    Water,
    Fire,
    Eatrh,
    Lightning
}

public enum SpellType
{
    Personal,       // Fire from mage position
    Local,          // Fire on cursor position
    Special         // Other
}

public enum SpellDamageType
{
    SingleHit,      // Spell disappears after hiting single enemy
    MultipleHit,    // Spell can hit multiple times
    DpsOnHitbox,    // Spell hits every second if enemy stays in its hitbox
    NoDamage
}

public class SpellManager : MonoBehaviour
{

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
