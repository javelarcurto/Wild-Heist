using UnityEngine;

[CreateAssetMenu(fileName = "NewPhaseObjectiveData", menuName = "Scriptables/Level/Phase Objective Data")]
public class PhaseObjectiveData : ScriptableObject
{
    [Header("Phase Info")]
    [SerializeField] private string phaseName = "England Museum";

    [Header("Financial Goal")]
    [SerializeField, Min(0)] private int targetMoney = 10000;
    [SerializeField, Min(0)] private int penaltyPerCapturedPlayer = 1000;

    [Header("Mandatory Items")]
    [SerializeField] private TreasureItemData mandatoryItem1;
    [SerializeField] private TreasureItemData mandatoryItem2;

    [Header("Return Scene")]
    [SerializeField] private SceneData returnSceneData;

    public string PhaseName => phaseName;
    public int TargetMoney => targetMoney;
    public int PenaltyPerCapturedPlayer => penaltyPerCapturedPlayer;
    public TreasureItemData MandatoryItem1 => mandatoryItem1;
    public TreasureItemData MandatoryItem2 => mandatoryItem2;
    public SceneData ReturnSceneData => returnSceneData;

    public string MandatoryItem1Name => mandatoryItem1 != null ? mandatoryItem1.ItemName : "Ostro Stone";
    public string MandatoryItem2Name => mandatoryItem2 != null ? mandatoryItem2.ItemName : "The British Crown";
}