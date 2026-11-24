using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "DisguiseRegistry", menuName = "Wild Heist/Disguise/Disguise Registry")]
public class DisguiseRegistry : ScriptableObject
{
    private static DisguiseRegistry instance;
    public static DisguiseRegistry Instance
    {
        get
        {
            if (instance == null)
            {
                var provider = Object.FindAnyObjectByType<DisguiseDatabaseProvider>();
                if (provider != null && provider.Database != null)
                    instance = provider.Database;
                
                else
                    Debug.LogWarning($"[{nameof(DisguiseRegistry)}] No DisguiseDatabaseProvider found in scene.");
            }
            return instance;
        }
        set => instance = value;
    }

    [Header("All Registered Disguises")]
    [SerializeField] private List<DisguiseData> disguises = new List<DisguiseData>();

    private readonly Dictionary<int, DisguiseData> lookup = new Dictionary<int, DisguiseData>();
    private bool isLookupInitialized = false;

    private void OnEnable()
    {
        InitializeLookup();
    }

    public void InitializeLookup()
    {
        lookup.Clear();
        if (disguises == null) return;

        for (int i = 0; i < disguises.Count; i++)
        {
            DisguiseData def = disguises[i];
            if (def == null || def.DisguiseId == 0)
                continue;

            if (lookup.ContainsKey(def.DisguiseId))
                continue;

            lookup.Add(def.DisguiseId, def);
        }

        isLookupInitialized = true;
    }

    public DisguiseData GetDisguise(int disguiseId)
    {
        if (disguiseId <= 0)
            return null;

        if (!isLookupInitialized)
            InitializeLookup();

        if (lookup.TryGetValue(disguiseId, out DisguiseData def))
            return def;

        return null;
    }

    public IReadOnlyList<DisguiseData> GetAllDisguises() => disguises;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        isLookupInitialized = false;
        InitializeLookup();
    }
#endif
}