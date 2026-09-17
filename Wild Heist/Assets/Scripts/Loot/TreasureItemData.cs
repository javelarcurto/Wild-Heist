using UnityEngine;

[CreateAssetMenu(fileName = "NewTreasureItemData", menuName = "Scriptables/Loot/Treasure Item")]
public class TreasureItemData : ScriptableObject
{
    [Header("Basic Info")]
    [SerializeField] private string itemName = "";
    [SerializeField] private TreasureRarity rarity = TreasureRarity.Common;

    [Header("Value Range")]
    [SerializeField] private int minValue = 100;
    [SerializeField] private int maxValue = 200;

    [Header("Physics & Prefab")]
    [SerializeField] private float weight = 1f;
    [SerializeField] private GameObject itemPrefab;

    public string ItemName => itemName;
    public TreasureRarity Rarity => rarity;
    public int MinValue => minValue;
    public int MaxValue => maxValue;
    public float Weight => weight;
    public GameObject ItemPrefab => itemPrefab;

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