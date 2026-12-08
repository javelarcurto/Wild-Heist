using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[CreateAssetMenu(fileName = "NewLootData", menuName = "Scriptables/Loot/Loot Item")]
public class LootData : ScriptableObject
{
    [Header("Basic Info")]
    [SerializeField] private string itemName = "";
    [SerializeField] private LocalizedString localizedName = new LocalizedString();
    [SerializeField] private LootRarity rarity = LootRarity.Common;

    [Header("Value Range")]
    [SerializeField] private int minValue = 100;
    [SerializeField] private int maxValue = 200;

    [Header("Physics & Prefab")]
    [SerializeField] private float weight = 1f;
    [SerializeField] private GameObject itemPrefab;

    [Header("Cooperative Transport")]
    [SerializeField] private bool canBeCoopCarried = false;

    public string ItemName => itemName;
    public LocalizedString LocalizedName => localizedName;
    public LootRarity Rarity => rarity;
    public int MinValue => minValue;
    public int MaxValue => maxValue;
    public float Weight => weight;
    public GameObject ItemPrefab => itemPrefab;
    public bool CanBeCoopCarried => canBeCoopCarried;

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

    public string GetLocalizationKey()
    {
        if (localizedName != null && !localizedName.IsEmpty && !string.IsNullOrEmpty(localizedName.TableEntryReference.Key))
            return localizedName.TableEntryReference.Key;

        return itemName;
    }

    public int GenerateRandomValue()
    {
        int min = Mathf.Max(0, minValue);
        int max = Mathf.Max(min, maxValue);
        return Random.Range(min, max + 1);
    }

    private void OnValidate()
    {
        if (minValue < 0) minValue = 0;
        if (maxValue < minValue) maxValue = minValue;
        if (weight < 0.1f) weight = 0.1f;
    }
}