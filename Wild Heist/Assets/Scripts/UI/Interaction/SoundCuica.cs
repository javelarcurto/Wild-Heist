using System;
using Unity.InferenceEngine;
using UnityEngine;

public class SoundCuica : HoldInteractable
{
    [SerializeField] private Collider trigger;
    [SerializeField] private GameObject area;

    public SoundCuica sound;


    public  void Awake()
    {
        IsInteractable = true;
        trigger = GetComponent<Collider>();
        promptMessage = "Desactive SoundBox";
    }


    public override void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        base.Interact(interactor);
        Control();
    }
    public void Control()
    {
        trigger.isTrigger =  true;
        Destroy(area);
        sound.enabled = false;
    }

}
