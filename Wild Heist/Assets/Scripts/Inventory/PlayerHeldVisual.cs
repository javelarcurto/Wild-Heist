using Unity.Netcode;
using Unity.Netcode.Components;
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
        ResolveHoldPoint();

        if (inventory != null)
        {
            inventory.OnSelectedSlotChanged += HandleSelectedSlotChanged;
            inventory.OnSlotChanged += HandleSlotChanged;
            UpdateVisual();
        }
    }

    private void ResolveHoldPoint()
    {
        if (inventory != null && inventory.ItemHoldPoint != null)
        {
            handHoldPoint = inventory.ItemHoldPoint;
            return;
        }

        if (handHoldPoint != null)
            return;

        Transform found = transform.Find("ObjectsHandler");
        handHoldPoint = found != null ? found : transform;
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

        ItemData def = ItemRegistry.Instance != null ? ItemRegistry.Instance.GetItem(equippedItemId) : null;
        if (def == null)
            return;

        GameObject visualPrefab = def.HandVisualPrefab != null ? def.HandVisualPrefab : def.WorldPrefab;
        if (visualPrefab == null)
            return;

        ResolveHoldPoint();
        Transform parentTransform = handHoldPoint != null ? handHoldPoint : transform;
        currentVisualInstance = Instantiate(visualPrefab, parentTransform);
        currentVisualInstance.transform.localPosition = def.HandPositionOffset;
        currentVisualInstance.transform.localRotation = Quaternion.Euler(def.HandRotationOffset);

        Vector3 prefabScale = visualPrefab.transform.localScale;
        if (def.HandLocalScale != Vector3.one && def.HandLocalScale != Vector3.zero)
            currentVisualInstance.transform.localScale = Vector3.Scale(prefabScale, def.HandLocalScale);
        else
            currentVisualInstance.transform.localScale = prefabScale;

        SanitizeVisualInstance(currentVisualInstance);

        currentVisualItemId = equippedItemId;
    }

    private static void SanitizeVisualInstance(GameObject instance)
    {
        // Remove componentes de rede e física caso um WorldPrefab seja usado como visual na mão
        DestroyComponents<NetworkRigidbody>(instance);
        DestroyComponents<NetworkTransform>(instance);
        DestroyComponents<Carryable>(instance);
        DestroyComponents<StorableItem>(instance);
        DestroyComponents<Interactable>(instance);
        DestroyComponents<NetworkObject>(instance);
        DestroyComponents<Rigidbody>(instance);

        Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
                Destroy(colliders[i]);
        }

        MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null)
                behaviours[i].enabled = false;
        }
    }

    private static void DestroyComponents<T>(GameObject root) where T : Component
    {
        T[] components = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] != null)
                Destroy(components[i]);
        }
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