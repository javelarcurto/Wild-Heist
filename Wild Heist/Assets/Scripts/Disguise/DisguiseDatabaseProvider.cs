using UnityEngine;

[DefaultExecutionOrder(-500)]
public class DisguiseDatabaseProvider : MonoBehaviour
{
    [Header("Disguise Database Asset")]
    [SerializeField] private DisguiseDatabase disguiseDatabase;

    public DisguiseDatabase Database => disguiseDatabase;

    private void Awake()
    {
        RegisterDatabase();
    }

    private void OnEnable() => RegisterDatabase();

    private void RegisterDatabase()
    {
        if (disguiseDatabase != null)
            DisguiseDatabase.Instance = disguiseDatabase;
    }
}
