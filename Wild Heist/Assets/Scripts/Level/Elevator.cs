using UnityEngine;

public class Elevator : MonoBehaviour
{
    private Vector3 targetFloor;


    public void ElevatorCall(Vector3 floorLevel, ElevatorControl control)
    {
        LeanTween.cancel(gameObject);
        targetFloor = floorLevel;
        LeanTween.move(gameObject, floorLevel, (transform.position - floorLevel).magnitude/2);
    }
}
