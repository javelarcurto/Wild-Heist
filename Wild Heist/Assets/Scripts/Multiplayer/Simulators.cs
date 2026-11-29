using System.Text;
using Unity.Multiplayer.Tools.NetworkSimulator.Runtime;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.InputSystem.HID.HID;

public class Simulators : MonoBehaviour
{
    [SerializeField] NetworkSimulator sim;
    private struct NetworkCondition
    {
        public readonly string Name;
        public readonly int DelayMs;
        public readonly int JitterMs;
        public readonly int LossPercent;

        public NetworkCondition(string name, int delayMs, int jitterMs, int lossPercent)
        {
            Name = name;
            DelayMs = delayMs;
            JitterMs = jitterMs;
            LossPercent = lossPercent;
        }
    }

    private static readonly NetworkCondition[] Conditions =
        {
            new NetworkCondition("Perfeita (sem simulação)", 0, 0, 0),
            new NetworkCondition("Wi-Fi de casa", 30, 10, 1),
            new NetworkCondition("4G instável", 100, 30, 5),
            new NetworkCondition("Rede caótica", 200, 80, 15)
        };

    private bool visible;
    private int conditionIndex;
    private bool appliedThisSession;
    private float listeningSince = -1f;
    private float refreshTimer;
    private string cachedText = "";
    private GUIStyle boxStyle;
    private readonly StringBuilder builder = new StringBuilder();

    public void Awake()
    {
        sim = GetComponent<NetworkSimulator>();
    }

    private void Start()
    {
        NetworkCondition condition = Conditions[0];
        sim.ConnectionPreset = NetworkSimulatorPreset.Create(
            condition.Name,
            "Condição normal",
            condition.DelayMs,
            condition.JitterMs,
            0,
            condition.LossPercent);
        Debug.Log(sim.ConnectionPreset.Description);
    }

    private void Update()
    {
        NetworkManager manager = NetworkManager.Singleton;
        bool listening = manager != null && manager.IsListening;
        if (!listening)
        {
            listeningSince = -1f;
            appliedThisSession = false;
        }
        else
        {
            if (listeningSince < 0f) listeningSince = Time.unscaledTime;
            if (!appliedThisSession && Time.unscaledTime - listeningSince > 0.5f)
            {
                appliedThisSession = true;
            }
        }

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 0.25f;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            NetworkCondition condition = Conditions[0];
            sim.ConnectionPreset = NetworkSimulatorPreset.Create(
                condition.Name,
                "Condição normal",
                condition.DelayMs,
                condition.JitterMs,
                0,
                condition.LossPercent);
            Debug.Log(sim.ConnectionPreset.Description);
        }

        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            NetworkCondition condition = Conditions[1];
            sim.ConnectionPreset = NetworkSimulatorPreset.Create(
                condition.Name,
                "Wifi",
                condition.DelayMs,
                condition.JitterMs,
                0,
                condition.LossPercent);
            Debug.Log(sim.ConnectionPreset.Description);
        }

        if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            NetworkCondition condition = Conditions[2];
            sim.ConnectionPreset = NetworkSimulatorPreset.Create(
                condition.Name,
                "4G",
                condition.DelayMs,
                condition.JitterMs,
                0,
                condition.LossPercent);
            Debug.Log(sim.ConnectionPreset.Description);
        }

        if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            NetworkCondition condition = Conditions[3];
            sim.ConnectionPreset = NetworkSimulatorPreset.Create(
                condition.Name,
                "Rede Caotica",
                condition.DelayMs,
                condition.JitterMs,
                0,
                condition.LossPercent);
            Debug.Log(sim.ConnectionPreset.Description);
        }
    }
}
