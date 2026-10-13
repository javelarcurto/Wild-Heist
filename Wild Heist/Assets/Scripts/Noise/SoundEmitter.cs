using Unity.Netcode;
using UnityEngine;

public class SoundEmitter : MonoBehaviour
{
    [SerializeField, Min(0f)] private float defaultNoise = 20f;
    [SerializeField] private bool logEmissions;

    private NetworkObject sourceObject;

    public float DefaultNoise => defaultNoise;

    private void Awake()
    {
        sourceObject = GetComponentInParent<NetworkObject>();
    }

    public void EmitDefaultServer()
    {
        EmitServer(defaultNoise, transform.position);
    }

    public void EmitServer(float noise)
    {
        EmitServer(noise, transform.position);
    }

    public void EmitServer(float noise, Vector3 position)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
        {
            Debug.LogError($"[{nameof(SoundEmitter)}] '{name}' tried to emit noise outside the server. Noise is simulated only on the server.");
            return;
        }

        if (noise <= 0f)
            return;

        if (logEmissions)
            Debug.Log($"[{nameof(SoundEmitter)}] '{name}' emitted {noise:0.#} at {position}.");

        NoiseHearingRegistry.Broadcast(new NoiseEvent(position, noise, sourceObject));
    }
}
