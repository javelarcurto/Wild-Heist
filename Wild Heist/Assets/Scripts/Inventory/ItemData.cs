using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[CreateAssetMenu(fileName = "NewItemData", menuName = "Scriptables/Inventory/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private int itemId = 0;
    [SerializeField] private string itemName = "Item";
    [SerializeField] private LocalizedString localizedName = new LocalizedString();
    [SerializeField] private Sprite icon;

    [Header("Physics & Gameplay")]
    [SerializeField, Min(0.1f)] private float weight = 1f;

    [Header("Cooperative Transport")]
    [SerializeField] private bool canBeCoopCarried = false;

    [Header("Prefabs")]
    [SerializeField] private GameObject worldPrefab;
    [SerializeField] private GameObject handVisualPrefab;

    [Header("Hand Visual Offsets")]
    [SerializeField] private Vector3 handPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 handRotationOffset = Vector3.zero;
    [SerializeField] private Vector3 handLocalScale = Vector3.one;

    public int ItemId => itemId;
    public string ItemName => itemName;
    public LocalizedString LocalizedName => localizedName;

    public string GetLocalizedName()
    {
        if (localizedName != null && !localizedName.IsEmpty && LocalizationSettings.InitializationOperation.IsDone)
        {
            string result = localizedName.GetLocalizedString();
            if (!string.IsNullOrEmpty(result) && !result.StartsWith("No translation found"))
                return result;
        }

        return itemName;
    }
    public Sprite Icon => icon;
    public float Weight => weight;
    public bool CanBeCoopCarried => canBeCoopCarried;
    public GameObject WorldPrefab => worldPrefab;
    public GameObject HandVisualPrefab => handVisualPrefab;
    public Vector3 HandPositionOffset => handPositionOffset;
    public Vector3 HandRotationOffset => handRotationOffset;
    public Vector3 HandLocalScale => handLocalScale;
}