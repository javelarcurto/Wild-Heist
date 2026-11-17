using System;
using UnityEngine;

[CreateAssetMenu(fileName = "NewDisguiseDefinition", menuName = "Wild Heist/Disguise/Disguise Definition")]
public class DisguiseDefinition : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private int disguiseId = 0;
    [SerializeField] private string disguiseName = "Disguise";
    [SerializeField] private Sprite icon;
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [Header("World Representation")]
    [SerializeField] private GameObject worldPickupPrefab;

    public int DisguiseId => disguiseId;
    public string DisguiseName => disguiseName;
    public Sprite Icon => icon;
    public string Description => description;
    public GameObject WorldPickupPrefab => worldPickupPrefab;
}
