using UnityEngine;
using UnityEngine.InputSystem; 

public class Open_Issues : MonoBehaviour
{
    [Header("LeftShift + U para Abrir")]
    [SerializeField] private string url;

    public void Update()
    {
        // Pega o teclado atual conectado
        Keyboard keyboard = Keyboard.current;
        
        if (keyboard == null) return;

        if ((keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed) && 
            keyboard.uKey.wasPressedThisFrame)
        {
            Open();
        }
    }

    public void Open()
    {
        Application.OpenURL(url);
    }
}