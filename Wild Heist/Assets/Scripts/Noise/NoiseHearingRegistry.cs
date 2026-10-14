using System.Collections.Generic;
using UnityEngine;

public static class NoiseHearingRegistry
{
    private static readonly List<NoiseHearing> listeners = new List<NoiseHearing>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        listeners.Clear();
    }

    public static void Register(NoiseHearing listener)
    {
        if (listener != null && !listeners.Contains(listener))
            listeners.Add(listener);
    }

    public static void Unregister(NoiseHearing listener)
    {
        listeners.Remove(listener);
    }

    public static void Broadcast(in NoiseEvent noiseEvent)
    {
        for (int i = listeners.Count - 1; i >= 0; i--)
        {
            NoiseHearing listener = listeners[i];
            if (listener == null)
            {
                listeners.RemoveAt(i);
                continue;
            }

            listener.Receive(in noiseEvent);
        }
    }
}
