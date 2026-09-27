using UnityEngine;
public class LockPick : MonoBehaviour
{
    public Camera cam;
    public Transform innerLock;
    public Transform pickPosition;
    private Vector2 unlockRange;


    public float maxAngle = 90f;
    public float lockSpeed = 10f;

    [Range(1, 25)]
    public float lockRange = 10f;

    private float eulerAngle;
    private float unlockAngle;
    private float keyPressTime = 0f;
    private bool movePick = true;

    void Start()
    {
        NewLock();
    }

    void Update()
    {
        transform.localPosition = pickPosition.position;

        if (movePick)
        {
            Vector3 dir = Input.mousePosition - cam.WorldToScreenPoint(transform.position);
            eulerAngle = Vector3.Angle(dir, Vector3.up);

            Vector3 cross = Vector3.Cross(Vector3.up, dir);

            if (cross.z < 0)
            {
                eulerAngle = -eulerAngle;
            }

            eulerAngle = Mathf.Clamp(eulerAngle, -maxAngle, maxAngle);

            Quaternion rotate2 = Quaternion.AngleAxis(eulerAngle, Vector3.forward);
            transform.rotation = rotate2;
        }

        if (Input.GetKeyDown(KeyCode.D))
        {
            movePick = false;
            keyPressTime = 1f;
        }

        if (Input.GetKeyUp(KeyCode.D))
        {
            movePick = true;
            keyPressTime = 0f;
        }

        float percentage = Mathf.Round(100 - Mathf.Abs((eulerAngle - unlockAngle) / 180) * 100);
        float lockRotation = (percentage / 100) * maxAngle * keyPressTime;
        float maxRotation = (percentage / 100) * maxAngle;

        float lockLerp = Mathf.LerpAngle(innerLock.eulerAngles.z, lockRotation, Time.deltaTime * lockSpeed);
        innerLock.eulerAngles = new Vector3(0, 0, lockLerp);

        if (lockLerp >= maxRotation - 1)
        {
            if (eulerAngle < unlockRange.y && eulerAngle > unlockRange.x)
            {
                Debug.Log("Unlocked!");
                NewLock();
                movePick = true;
                keyPressTime = 0f;
            }
            else
            {
                float randomRotation = Random.insideUnitCircle.x;
                transform.eulerAngles += new Vector3(0, 0, Random.Range(-randomRotation, randomRotation));
            }
        }
    }
        void NewLock()
    {
        unlockAngle = Random.Range(-maxAngle + lockRange, maxAngle - lockRange);
        unlockRange = new Vector2(unlockAngle - lockRange, unlockAngle + lockRange);
    }
}
