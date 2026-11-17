using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "DisguiseDatabase", menuName = "Wild Heist/Disguise/Disguise Database")]
public class DisguiseDatabase : ScriptableObject
{
    private static DisguiseDatabase instance;
    public static DisguiseDatabase Instance
    {
        get
        {
            if (instance == null)
            {
                var provider = Object.FindAnyObjectByType<DisguiseDatabaseProvider>();
                if (provider != null && provider.Database != null)
                {
                    instance = provider.Database;
                }
                else
                {
                    instance = Resources.Load<DisguiseDatabase>("DisguiseDatabase");
                    if (instance == null)
                    {
                        var allDatabases = Resources.FindObjectsOfTypeAll<DisguiseDatabase>();
                        if (allDatabases != null && allDatabases.Length > 0)
                            instance = allDatabases[0];
                    }
                }
            }
            return instance;
        }
        set => instance = value;
    }

    [Header("All Registered Disguises")]
    [SerializeField] private List<DisguiseDefinition> disguises = new List<DisguiseDefinition>();

    private readonly Dictionary<int, DisguiseDefinition> lookup = new Dictionary<int, DisguiseDefinition>();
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
            DisguiseDefinition def = disguises[i];
            if (def == null || def.DisguiseId == 0)
                continue;

            if (lookup.ContainsKey(def.DisguiseId))
                continue;

            lookup.Add(def.DisguiseId, def);
        }

        isLookupInitialized = true;
    }

    public DisguiseDefinition GetDisguise(int disguiseId)
    {
        if (disguiseId <= 0)
            return null;

        if (!isLookupInitialized)
            InitializeLookup();

        if (lookup.TryGetValue(disguiseId, out DisguiseDefinition def))
            return def;

        return null;
    }

    public IReadOnlyList<DisguiseDefinition> GetAllDisguises() => disguises;

#if UNITY_EDITOR
    private void OnValidate()
    {
        isLookupInitialized = false;
        InitializeLookup();
    }
#endif
}
