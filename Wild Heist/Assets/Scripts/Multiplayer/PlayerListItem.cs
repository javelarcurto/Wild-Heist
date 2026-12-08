using TMPro;
using UnityEngine;
using WildHeist.Localization;

public class PlayerListItem : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI playerIDText;

    public ulong ClientId { get; private set; }

    public void Setup(ulong clientId, int playerIndex, string playerId)
    {
        ClientId = clientId;

        if (playerNameText != null)
            playerNameText.text = LocalizationHelper.FormatUI("NET_PLAYER_INDEX", "Player {0}", playerIndex);

        if (playerIDText != null)
        {
            string displayId = string.IsNullOrEmpty(playerId) ? clientId.ToString() : playerId;
            playerIDText.text = $"ID: {displayId}";
        }
    }

    public void SetupMessage(string message)
    {
        if (playerNameText != null)
            playerNameText.text = message;

        if (playerIDText != null)
            playerIDText.gameObject.SetActive(false);
    }
}