using UnityEngine;
using System;
using System.Collections.Generic;

public enum SpellElement
{
    Water = 0,
    Fire = 1,
    Earth = 2,
    Lightning = 3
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

public class SpellNode
{
    public Dictionary<SpellElement, SpellNode> children = new();

    public SpellData spell;
}


[CreateAssetMenu(
    fileName = "SpellDatabase",
    menuName = "Spell Database"
)]
public class SpellDatabase : ScriptableObject
{
    public SpellData[] spells;

    private SpellNode root;

    public void GenerateTree()
    {
        root = new SpellNode();

        foreach (SpellData spell in spells)
        {
            if (spell == null || spell.elements == null)
                continue;

            if (spell.elements.Count == 0 ||
                spell.elements.Count > 6)
            {
                Debug.LogWarning("Spell \"" + spell.spellName + "\" has wrong amount of elements (" + spell.elements.Count + "), skipped");
                continue;
            }

            SpellNode current = root;

            foreach (SpellElement element in spell.elements)
            {
                if (!current.children.TryGetValue(
                    element, out SpellNode next))
                {
                    next = new SpellNode();
                    current.children.Add(element, next);
                }

                current = next;
            }

            if (current.spell != null)
            {
                Debug.LogWarning("Duplicate composition: \"" + spell.spellName + "\"");
                continue;
            }

            current.spell = spell;
        }
    }

    public SpellData FindSpell(SpellElement[] input)
    {
        if (root == null || input == null ||
            input.Length == 0 || input.Length > 6)
            return null;

        SpellNode current = root;

        foreach (SpellElement element in input)
        {
            if (!current.children.TryGetValue(
                element, out SpellNode next))
                return null;

            current = next;
        }

        return current.spell;
    }
}
