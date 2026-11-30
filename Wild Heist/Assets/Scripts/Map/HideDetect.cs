using UnityEngine;
using Unity.Netcode;

public class HideDetect : MonoBehaviour, IInteractable
{
    public Sprite[] sprites = new Sprite[5]; // 0: Padrão, 1: Jaguar, 2: Parrot, 3: Opossum, 4: Anteater
    public SpriteRenderer render;
    [SerializeField] private string promptMessage = "Hide";

    public static Collider boxCollider { get; private set; }

    public void Awake()
    {
        if (render != null && sprites.Length > 0)
            render.sprite = sprites[0];
    }

    void Start()
    {
        boxCollider = GetComponent<Collider>();
    }

    public string PromptMessage
    {
        get => promptMessage;
        set => promptMessage = value;
    }

    public virtual string GetInteractionPrompt() => promptMessage;
    public virtual bool CanInteract(GameObject interactor) => true;
    public virtual void Interact(GameObject interactor) { }


    public void SetHideSpriteByIndex(int index)
    {
        if (render == null) return;

        int clampedIndex = Mathf.Clamp(index, 0, sprites.Length - 1);
        render.sprite = sprites[clampedIndex];
    }

public void OnTriggerStay(Collider other)
{
    NetworkObject netObj = other.GetComponentInParent<NetworkObject>();
    
    if (netObj == null || !netObj.IsOwner) return;

    if (netObj.gameObject.name.StartsWith("AnteaterPrefab"))
    {
        promptMessage = "Impossible to hide, small space";
    }
    else
    {
        promptMessage = "To hide";
    }
}

    public void OnTriggerExit(Collider other)
    {
        if (other.gameObject.name == "JaguarPrefab(Clone)" || 
            other.gameObject.name == "AnteaterPrefab(Clone)" || 
            other.gameObject.name == "OpossumPrefab(Clone)" || 
            other.gameObject.name == "ParrotPrefab(Clone)")
        {
            SetHideSpriteByIndex(0);
        }
    }
}