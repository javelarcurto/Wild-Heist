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

        LootObject treasureItem = incomingObject.GetComponentInParent<LootObject>() ?? incomingObject.GetComponent<LootObject>();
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

        string itemKey = (treasureItem.ItemData != null) ? treasureItem.ItemData.GetLocalizationKey() : "LOOT_GENERIC";
        if (LootValueManager.Instance != null)
            LootValueManager.Instance.AddLootValueServer(deliveredValue, itemKey);

        if (PhaseObjectiveManager.Instance != null)
            PhaseObjectiveManager.Instance.OnTreasureDeliveredServer(treasureItem);

        onDeliverySuccess?.Invoke(deliveredValue);
    }

    #endregion
}