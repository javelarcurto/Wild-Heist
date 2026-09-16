using UnityEngine;

public class CreateSessionButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MonoBehaviour sessionConnectorBehaviour;
    [SerializeField] private MultiplayerUIController uiController;

    public void CreateSession()
    {
        if (uiController != null)
        {
            uiController.OnCreateSessionButtonClicked();
            return;
        }

        if (sessionConnectorBehaviour == null)
            return;

        sessionConnectorBehaviour.SendMessage("Execute");
    }
}