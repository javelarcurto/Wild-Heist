using Unity.Netcode;
using UnityEngine;

public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Noise;
    public readonly NetworkObject Source;

    public NoiseEvent(Vector3 position, float noise, NetworkObject source)
    {
        Position = position;
        Noise = noise;
        Source = source;
    }
}
