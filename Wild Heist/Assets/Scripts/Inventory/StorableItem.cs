using UnityEngine;

[RequireComponent(typeof(Carryable))]
public class StorableItem : MonoBehaviour
{
    [Header("Item Definition")]
    [SerializeField] private ItemData itemDefinition;

    [Header("Inventory Settings")]
    [SerializeField] private bool canStoreInInventory = true;

    public ItemData Definition => itemDefinition;
    public bool CanStoreInInventory => canStoreInInventory;

    public int ItemId
    {
        get
        {
            if (itemDefinition == null)
                return 0;
            
            return itemDefinition.ItemId;
        }
    }

    public void SetItemDefinition(ItemData def)
    {
        itemDefinition = def;
    }

    public bool HasValidDefinition()
    {
        return itemDefinition != null && itemDefinition.ItemId > 0;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (itemDefinition == null)
            Debug.LogWarning($"[{nameof(StorableItem)}] '{name}' has no {nameof(ItemData)} assigned", this);
    }
#endif
}