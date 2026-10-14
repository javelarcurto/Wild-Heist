using UnityEngine;

[RequireComponent(typeof(Carryable))]
public class StorableItem : MonoBehaviour
{
    [Header("Inventory Settings")]
    [SerializeField] private int itemId = 0;
    [SerializeField] private bool canStoreInInventory = true;

    public int ItemId => itemId;
    public bool CanStoreInInventory => canStoreInInventory;

    public void SetItemId(int id)
    {
        itemId = id;
    }
}