using UnityEngine;

public class LightSwitch : MonoBehaviour, IHackTarget
{
    [SerializeField] private GameObject[] lights;

    public bool CanReceiveHack => true;

    public void ApplyHack(GameObject hacker)
    {
        if (!CanReceiveHack)
            return;

        foreach (GameObject o in lights)
        {
            o.SetActive(!o.activeSelf); //TODO: Fazer de verdade
        }
    }
}
