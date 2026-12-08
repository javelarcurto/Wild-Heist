using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[CreateAssetMenu(fileName = "NewDisguiseData", menuName = "Wild Heist/Disguise/Disguise Data")]
public class DisguiseData : ItemData
{
    [Header("Disguise Identity")]
    [SerializeField] private int disguiseId = 0;
    [SerializeField] private string disguiseName = "Disguise";
    [SerializeField] private LocalizedString localizedDisguiseName = new LocalizedString();
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [Header("World Representation")]
    [SerializeField] private GameObject worldPickupPrefab;

    public int DisguiseId => disguiseId != 0 ? disguiseId : ItemId;
    public string DisguiseName => !string.IsNullOrEmpty(disguiseName) ? disguiseName : ItemName;
    public LocalizedString LocalizedDisguiseName => localizedDisguiseName;
    public string Description => description;
    public GameObject WorldPickupPrefab => worldPickupPrefab != null ? worldPickupPrefab : WorldPrefab;

    public string GetLocalizedDisguiseName()
    {
        if (localizedDisguiseName != null && !localizedDisguiseName.IsEmpty && LocalizationSettings.InitializationOperation.IsDone)
        {
            string result = localizedDisguiseName.GetLocalizedString();
            if (!string.IsNullOrEmpty(result) && !result.StartsWith("No translation found"))
                return result;
        }

        string itemLocalized = GetLocalizedName();
        return !string.IsNullOrEmpty(itemLocalized) ? itemLocalized : DisguiseName;
    }
}