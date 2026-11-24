using UnityEngine;

[DefaultExecutionOrder(-500)]
public class DisguiseDatabaseProvider : MonoBehaviour
{
    [Header("Disguise Database Asset")]
    [SerializeField] private DisguiseRegistry disguiseDatabase;

    public DisguiseRegistry Database => disguiseDatabase;

    private void Awake()
    {
        RegisterDatabase();
    }

    private void OnEnable() => RegisterDatabase();

    private void RegisterDatabase()
    {
        if (disguiseDatabase != null)
            DisguiseRegistry.Instance = disguiseDatabase;
    }
}