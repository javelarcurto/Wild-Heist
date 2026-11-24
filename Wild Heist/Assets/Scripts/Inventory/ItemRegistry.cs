using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Scriptables/Inventory/Item Database")]
public class ItemRegistry : ScriptableObject
{
    private static ItemRegistry instance;
    public static ItemRegistry Instance
    {
        get
        {
            if (instance == null)
            {
                var provider = Object.FindAnyObjectByType<ItemDatabaseProvider>();
                if (provider != null && provider.Database != null)
                {
                    instance = provider.Database;
                }
                else
                {
                    instance = Resources.Load<ItemRegistry>("ItemDatabase");
                    if (instance == null)
                    {
                        var allDatabases = Resources.FindObjectsOfTypeAll<ItemRegistry>();
                        if (allDatabases != null && allDatabases.Length > 0)
                            instance = allDatabases[0];
                    }
                }
            }
            return instance;
        }
        set => instance = value;
    }

    [Header("All Registered Items")]
    [SerializeField] private List<ItemData> items = new List<ItemData>();

    private readonly Dictionary<int, ItemData> itemLookup = new Dictionary<int, ItemData>();
    private bool isLookupInitialized = false;

    private void OnEnable()
    {
        InitializeLookup();
    }

    public void InitializeLookup()
    {
        itemLookup.Clear();
        if (items == null) return;

        for (int i = 0; i < items.Count; i++)
        {
            ItemData item = items[i];
            if (item == null)
                continue;

            if (item.ItemId == 0)
                continue;

            if (itemLookup.TryGetValue(item.ItemId, out var existing))
                continue;

            itemLookup.Add(item.ItemId, item);
        }

        isLookupInitialized = true;
    }

    public ItemData GetItem(int itemId)
    {
        if (itemId <= 0)
            return null;

        if (!isLookupInitialized)
            InitializeLookup();

        if (itemLookup.TryGetValue(itemId, out ItemData def))
            return def;

        return null;
    }

    public IReadOnlyList<ItemData> GetAllItems() => items;

#if UNITY_EDITOR
    private void OnValidate()
    {
        isLookupInitialized = false;
        InitializeLookup();
    }
#endif
}