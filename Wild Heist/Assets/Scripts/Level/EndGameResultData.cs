using System;
using Unity.Collections;
using Unity.Netcode;

[Serializable]
public struct EndGameResultData : INetworkSerializable
{
    public bool isVictory;
    public int totalLoot;
    public int capturedCount;
    public int penaltyAmount;
    public int finalMoney;
    public int targetMoney;
    public bool item1Collected;
    public bool item2Collected;
    public FixedString64Bytes item1Name;
    public FixedString64Bytes item2Name;
    public FixedString128Bytes reasonMessage;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref isVictory);
        serializer.SerializeValue(ref totalLoot);
        serializer.SerializeValue(ref capturedCount);
        serializer.SerializeValue(ref penaltyAmount);
        serializer.SerializeValue(ref finalMoney);
        serializer.SerializeValue(ref targetMoney);
        serializer.SerializeValue(ref item1Collected);
        serializer.SerializeValue(ref item2Collected);
        serializer.SerializeValue(ref item1Name);
        serializer.SerializeValue(ref item2Name);
        serializer.SerializeValue(ref reasonMessage);
    }
}
