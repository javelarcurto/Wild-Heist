using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class VanDeliveryZone : NetworkBehaviour
{
    #region Settings & Lifecycle

    [Header("Events")]
    [SerializeField] private UnityEvent<int> onDeliverySuccess;

    private Collider zoneCollider;

    private void Awake()
    {
        zoneCollider = GetComponent<Collider>();
        if (zoneCollider != null)
            zoneCollider.isTrigger = true;
    }

    #endregion
    #region Delivery Detection

    private void OnTriggerEnter(Collider other)
    {
        if (!IsServer)
            return;

        ProcessDelivery(other.gameObject);
    }

    private void ProcessDelivery(GameObject incomingObject)
    {
        if (incomingObject == null)
            return;

        TreasureItem treasureItem = incomingObject.GetComponentInParent<TreasureItem>() ?? incomingObject.GetComponent<TreasureItem>();
        if (treasureItem == null)
            return;

        if (treasureItem.IsDelivered)
            return;

        if (!treasureItem.TryDeliverServer(out int deliveredValue))
            return;

        if (treasureItem.TryGetComponent<Carryable>(out var carryable) && carryable.IsCarried)
        {
            if (NetworkManager.Singleton != null &&
                NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(carryable.CarrierNetworkObjectId, out var carrierObj))
            {
                if (carrierObj.TryGetComponent<PlayerCarry>(out var playerCarry))
                    playerCarry.ClearCarriedObjectServer();
            }

            carryable.Drop(treasureItem.transform.position, treasureItem.transform.rotation);
        }

        string itemName = (treasureItem.ItemData != null) ? treasureItem.ItemData.ItemName : "Item";
        if (LootValueManager.Instance != null)
            LootValueManager.Instance.AddLootValueServer(deliveredValue, itemName);

        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.OnTreasureDeliveredServer(treasureItem);

        onDeliverySuccess?.Invoke(deliveredValue);
    }

    #endregion
}