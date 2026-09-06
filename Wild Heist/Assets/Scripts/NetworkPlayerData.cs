using System;
using Unity.Collections;
using Unity.Netcode;

[Serializable]
public struct NetworkPlayerData : INetworkSerializable, IEquatable<NetworkPlayerData>
{
    public ulong ClientId;
    public FixedString64Bytes PlayerName;
    public int CharacterId;
    public bool IsReady;
    public bool HasEnteredHideout;

    public NetworkPlayerData(ulong clientId, FixedString64Bytes playerName, int characterId, bool isReady = false, bool hasEnteredHideout = false)
    {
        ClientId = clientId;
        PlayerName = playerName;
        CharacterId = characterId;
        IsReady = isReady;
        HasEnteredHideout = hasEnteredHideout;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref PlayerName);
        serializer.SerializeValue(ref CharacterId);
        serializer.SerializeValue(ref IsReady);
        serializer.SerializeValue(ref HasEnteredHideout);
    }

    public bool Equals(NetworkPlayerData other)
    {
        return ClientId == other.ClientId &&
               PlayerName.Equals(other.PlayerName) &&
               CharacterId == other.CharacterId &&
               IsReady == other.IsReady &&
               HasEnteredHideout == other.HasEnteredHideout;
    }

    public override bool Equals(object obj)
    {
        return obj is NetworkPlayerData other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(ClientId, PlayerName, CharacterId, IsReady, HasEnteredHideout);
    }
}