using System;
using Unity.Netcode;

[Serializable]
public struct EndGameResultData : INetworkSerializable
{
    public bool isVictory;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref isVictory);
    }
}
