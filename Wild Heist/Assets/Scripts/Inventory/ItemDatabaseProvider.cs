using UnityEngine;

[DefaultExecutionOrder(-500)]
public class ItemDatabaseProvider : MonoBehaviour
{
    [Header("Item Database Asset")]
    [SerializeField] private ItemRegistry itemDatabase;

    public ItemRegistry Database => itemDatabase;

    private void Awake()
    {
        RegisterDatabase();
    }

    private void OnEnable() => RegisterDatabase();

    private void RegisterDatabase()
    {
        if (itemDatabase != null)
            ItemRegistry.Instance = itemDatabase;
    }
}