using UnityEngine;

public class SessionDebug : MonoBehaviour
{
    public void OnStarted(string message)
    {
        Debug.Log("Execução iniciada: " + message);
    }

    public void OnFailed(string message)
    {
        Debug.LogError("FALHOU: " + message);
    }
}