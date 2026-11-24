using System;
using UnityEngine;

[CreateAssetMenu(fileName = "NewDisguiseData", menuName = "Wild Heist/Disguise/Disguise Data")]
public class DisguiseData : ItemData
{
    [Header("Disguise Identity")]
    [SerializeField] private int disguiseId = 0;
    [SerializeField] private string disguiseName = "Disguise";
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [Header("World Representation")]
    [SerializeField] private GameObject worldPickupPrefab;

    public int DisguiseId => disguiseId != 0 ? disguiseId : ItemId;
    public string DisguiseName => !string.IsNullOrEmpty(disguiseName) ? disguiseName : ItemName;
    public string Description => description;
    public GameObject WorldPickupPrefab => worldPickupPrefab != null ? worldPickupPrefab : WorldPrefab;
}