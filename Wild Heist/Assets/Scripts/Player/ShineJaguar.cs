using UnityEngine;
using Unity.Cinemachine;
using Unity.Services.Lobbies.Models;

public class PanTiltFocusTarget : MonoBehaviour
{
    #region "References"
    [SerializeField] public CinemachineCamera virtualCamera;
    [SerializeField] public Transform targetObject;
    [SerializeField] public float panSpeed = 10f;

    [SerializeField] public GameObject player;
    public CinemachinePanTilt panTilt;
    public bool isFocusing = false;

    #endregion
    #region "Look"
     void Start()
    {
        if (virtualCamera != null)
        {
            panTilt = virtualCamera.GetComponent<CinemachinePanTilt>();
        }
    }

     void Update()
    {
        if (isFocusing && panTilt != null && targetObject != null)
        {
            Vector3 direction = targetObject.position - virtualCamera.transform.position;
            Quaternion targetRotation = Quaternion.LookRotation(direction);

            float targetPan = targetRotation.eulerAngles.y;
            float targetTilt = targetRotation.eulerAngles.x;

            panTilt.PanAxis.Value = Mathf.LerpAngle(panTilt.PanAxis.Value, targetPan, Time.deltaTime * panSpeed);
            panTilt.TiltAxis.Value = Mathf.LerpAngle(panTilt.TiltAxis.Value, targetTilt, Time.deltaTime * panSpeed);
        }
    }
    public void Look()
    {
            Vector3 look = transform.position - player.transform.position;

            if(look != Vector3.zero)
            {
                Quaternion target = Quaternion.LookRotation(look);
                transform.rotation = Quaternion.Lerp(player.transform.rotation, target, Time.deltaTime *5);
                player.transform.rotation = Quaternion.Lerp(player.transform.rotation, target, Time.deltaTime *5);
            }
        
    }

    #endregion
    #region "Trigger"
    public  void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isFocusing = true;
            player = other.gameObject;
        }
    }

    public void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isFocusing = false;
            player = null;
        }
    }

    #endregion

}