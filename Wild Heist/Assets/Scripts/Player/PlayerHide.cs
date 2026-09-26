using UnityEngine;

public class PlayerHide : MonoBehaviour
{
    public static bool CanHide { get; private set; } = false;

    public static bool isHidden { get; set; } = false;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Hide"))
        {
            CanHide = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Hide"))
        {
            CanHide = false;
            isHidden = false; 
        }
    }
}