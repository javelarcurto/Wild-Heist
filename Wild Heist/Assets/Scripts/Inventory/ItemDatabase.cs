using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Scriptables/Inventory/Item Database")]
public class ItemDatabase : ScriptableObject
{
    private static ItemDatabase instance;
    public static ItemDatabase Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<ItemDatabase>("ItemDatabase");
                if (instance == null)
                {
                    var allDatabases = Resources.FindObjectsOfTypeAll<ItemDatabase>();
                    if (allDatabases != null && allDatabases.Length > 0)
                        instance = allDatabases[0];
                }
            }
            return instance;
        }
        set => instance = value;
    }

    [Header("All Registered Items")]
    [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();

    private readonly Dictionary<int, ItemDefinition> itemLookup = new Dictionary<int, ItemDefinition>();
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
            ItemDefinition item = items[i];
            if (item != null && item.ItemId != 0)
            {
                if (!itemLookup.ContainsKey(item.ItemId))
                    itemLookup.Add(item.ItemId, item);
            }
        }
        isLookupInitialized = true;
    }

    public ItemDefinition GetItem(int itemId)
    {
        if (itemId <= 0)
            return null;

        if (!isLookupInitialized || itemLookup.Count != items.Count)
            InitializeLookup();

        if (itemLookup.TryGetValue(itemId, out ItemDefinition def))
            return def;

        return null;
    }

    public IReadOnlyList<ItemDefinition> GetAllItems() => items;
}