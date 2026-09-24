using UnityEngine;

public class PlayerHide : MonoBehaviour
{
   public static bool hide;

   public void OnTriggerEnter(Collider other)
   {
    if(other.gameObject.CompareTag("Hide"))
    {
        hide = true;
    }
   }
}
