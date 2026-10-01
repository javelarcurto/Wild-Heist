using System.Collections.Generic;
using UnityEngine;

public class PasswordKeypad : MonoBehaviour, IInteractable
{
    [SerializeField] private string promptMessage = "Enter Password";
    [SerializeField] private DigitalPanel panel;
    [Tooltip("Scene instance or prefab asset. A prefab asset is instantiated once and shared by every keypad using it.")]
    [SerializeField] private PasswordKeypadUI keypadUI;

    private static readonly Dictionary<PasswordKeypadUI, PasswordKeypadUI> SharedInstances = new Dictionary<PasswordKeypadUI, PasswordKeypadUI>();

    private void Awake()
    {
        if (panel == null)
            Debug.LogError($"[{nameof(PasswordKeypad)}] '{name}' has no {nameof(DigitalPanel)} assigned.");

        if (keypadUI == null)
        {
            Debug.LogError($"[{nameof(PasswordKeypad)}] '{name}' has no {nameof(PasswordKeypadUI)} assigned.");
            return;
        }

        if (!keypadUI.gameObject.scene.IsValid())
            keypadUI = GetOrCreateSharedInstance(keypadUI);
    }

    private static PasswordKeypadUI GetOrCreateSharedInstance(PasswordKeypadUI prefab)
    {
        if (SharedInstances.TryGetValue(prefab, out PasswordKeypadUI instance) && instance != null)
            return instance;

        instance = Instantiate(prefab);
        instance.name = prefab.name;
        SharedInstances[prefab] = instance;
        return instance;
    }

    public string GetInteractionPrompt()
    {
        return promptMessage;
    }

    public bool CanInteract(GameObject interactor)
    {
        if (!enabled || !gameObject.activeInHierarchy)
            return false;

        return panel != null && keypadUI != null && panel.IsLocked && !keypadUI.IsOpen;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        keypadUI.Open(panel);
    }
}
