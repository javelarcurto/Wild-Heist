using UnityEngine;

public class PlayerHeldVisual : MonoBehaviour
{
    [Header("Visual Mount Point")]
    [SerializeField] private Transform handHoldPoint;

    private PlayerInventory inventory;
    private GameObject currentVisualInstance;
    private int currentVisualItemId = 0;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
    }

    private void Start()
    {
        if (handHoldPoint == null)
        {
            PlayerCarry playerCarry = GetComponent<PlayerCarry>();
            if (playerCarry != null && playerCarry.CarryHoldPoint != null)
                handHoldPoint = playerCarry.CarryHoldPoint;
            else
            {
                Transform found = transform.Find("HoldPoint");
                if (found != null)
                    handHoldPoint = found;
                else
                    handHoldPoint = transform;
            }
        }

        if (inventory != null)
        {
            inventory.OnSelectedSlotChanged += HandleSelectedSlotChanged;
            inventory.OnSlotChanged += HandleSlotChanged;
            UpdateVisual();
        }
    }

    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.OnSelectedSlotChanged -= HandleSelectedSlotChanged;
            inventory.OnSlotChanged -= HandleSlotChanged;
        }

        ClearVisual();
    }

    private void HandleSelectedSlotChanged(int newSelectedSlot)
    {
        UpdateVisual();
    }

    private void HandleSlotChanged(int slotIndex, int newItemId)
    {
        if (inventory != null && inventory.SelectedSlotIndex == slotIndex)
            UpdateVisual();
    }

    public void UpdateVisual()
    {
        if (inventory == null) return;

        int equippedItemId = inventory.GetEquippedItemId();
        if (equippedItemId == currentVisualItemId && currentVisualInstance != null)
            return;

        ClearVisual();

        if (equippedItemId <= 0)
            return;

        ItemDefinition def = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem(equippedItemId) : null;
        if (def == null || def.HandVisualPrefab == null)
            return;

        Transform parentTransform = handHoldPoint != null ? handHoldPoint : transform;
        currentVisualInstance = Instantiate(def.HandVisualPrefab, parentTransform);
        currentVisualInstance.transform.localPosition = def.HandPositionOffset;
        currentVisualInstance.transform.localRotation = Quaternion.Euler(def.HandRotationOffset);

        Vector3 prefabScale = def.HandVisualPrefab.transform.localScale;
        if (def.HandLocalScale != Vector3.one && def.HandLocalScale != Vector3.zero)
            currentVisualInstance.transform.localScale = Vector3.Scale(prefabScale, def.HandLocalScale);
        else
            currentVisualInstance.transform.localScale = prefabScale;

        if (currentVisualInstance.TryGetComponent<Collider>(out var col))
            col.enabled = false;

        currentVisualItemId = equippedItemId;
    }

    private void ClearVisual()
    {
        if (currentVisualInstance != null)
        {
            Destroy(currentVisualInstance);
            currentVisualInstance = null;
        }
        currentVisualItemId = 0;
    }
}