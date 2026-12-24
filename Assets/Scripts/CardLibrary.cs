using System.Collections.Generic;
using UnityEngine;

/// All cards, loaded from any Resources/Cards folder. A card's id is its index in name order, which is the
/// same on every machine as long as everyone runs the same build.
public static class CardLibrary
{
    static CardDefinition[] all;

    public static IReadOnlyList<CardDefinition> All
    {
        get
        {
            if (all == null)
            {
                all = Resources.LoadAll<CardDefinition>("Cards");
                System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
            }
            return all;
        }
    }

    public static CardDefinition Get(int id) => id >= 0 && id < All.Count ? All[id] : null;
}
