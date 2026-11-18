using System;
using UnityEngine;

[CreateAssetMenu(fileName = "NewDisguiseDefinition", menuName = "Wild Heist/Disguise/Disguise Definition")]
public class DisguiseDefinition : ItemDefinition
{
    [Header("Disguise Identity (Compatibility)")]
    [SerializeField] private int disguiseId = 0;
    [SerializeField] private string disguiseName = "Disguise";
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [Header("World Representation (Compatibility)")]
    [SerializeField] private GameObject worldPickupPrefab;

    public int DisguiseId => disguiseId != 0 ? disguiseId : ItemId;
    public string DisguiseName => !string.IsNullOrEmpty(disguiseName) ? disguiseName : ItemName;
    public string Description => description;
    public GameObject WorldPickupPrefab => worldPickupPrefab != null ? worldPickupPrefab : WorldPrefab;
}
