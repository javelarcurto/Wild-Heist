using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "NewLootTable", menuName = "Scriptables/Loot/Loot Table")]
public class LootTableData : ScriptableObject
{
    [Serializable]
    public struct LootTableEntry
    {
        public TreasureItemData itemData;
        [Range(0f, 100f)] public float dropChance;
    }

    [SerializeField] private List<LootTableEntry> entries = new List<LootTableEntry>();

    public IReadOnlyList<LootTableEntry> Entries => entries;

    public TreasureItemData GetRandomItem()
    {
        if (entries == null || entries.Count == 0)
            return null;

        float totalWeight = 0f;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].itemData != null && entries[i].dropChance > 0f)
                totalWeight += entries[i].dropChance;
        }

        if (totalWeight <= 0f)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].itemData != null)
                    return entries[i].itemData;
            }
            return null;
        }

        float randomWeight = UnityEngine.Random.Range(0f, totalWeight);
        float cumulative = 0f;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].itemData == null || entries[i].dropChance <= 0f)
                continue;

            cumulative += entries[i].dropChance;
            if (randomWeight <= cumulative)
                return entries[i].itemData;
        }

        return entries[entries.Count - 1].itemData;
    }
}