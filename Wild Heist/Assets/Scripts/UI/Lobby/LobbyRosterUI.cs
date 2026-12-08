using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

namespace WildHeist.UI
{
    /// <summary>
    /// Shows the four hideout slots (one per animal) with who picked it and who is ready.
    /// The rows are built in the scene; this component only updates colors and texts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LobbyRosterUI : MonoBehaviour
    {
        [Serializable]
        private sealed class RosterSlot
        {
            [SerializeField] private int characterId;
            [SerializeField] private Color themeColor = Color.white;
            [SerializeField] private Image portraitFill;
            [SerializeField] private Image portraitIcon;
            [SerializeField] private TextMeshProUGUI characterNameText;
            [SerializeField] private TextMeshProUGUI playerNameText;
            [SerializeField] private Image[] readySegments;
            [SerializeField] private GameObject voiceIcon;

            public int CharacterId => characterId;
            public Color ThemeColor => themeColor;
            public Image PortraitFill => portraitFill;
            public Image PortraitIcon => portraitIcon;
            public TextMeshProUGUI CharacterNameText => characterNameText;
            public TextMeshProUGUI PlayerNameText => playerNameText;
            public Image[] ReadySegments => readySegments;
            public GameObject VoiceIcon => voiceIcon;
        }

        [SerializeField] private RosterSlot[] slots;

        [Header("Empty Slot")]
        [SerializeField] private Color emptyPortraitColor = new Color(0.16f, 0.2f, 0.29f, 1f);
        [SerializeField, Range(0f, 1f)] private float emptyIconAlpha = 0.3f;
        [SerializeField, Range(0f, 1f)] private float emptyNameAlpha = 0.45f;
        [SerializeField] private string openSlotLabel = "OPEN SLOT";

        [Header("Ready Segments")]
        [SerializeField] private Color segmentOffColor = new Color(1f, 1f, 1f, 0.12f);
        [SerializeField, Range(0, 4)] private int segmentsWhilePicking = 2;
        [SerializeField] private string pickingSuffix = " - PICKING";

        private Coroutine bindRoutine;
        private bool isBound;

        private void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
            bindRoutine = StartCoroutine(BindWhenReady());
        }

        private void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;

            if (bindRoutine != null)
                StopCoroutine(bindRoutine);

            if (isBound && LobbyNetworkController.Instance != null)
                LobbyNetworkController.Instance.OnPlayerDataListChanged -= Refresh;

            isBound = false;
        }

        private IEnumerator BindWhenReady()
        {
            Refresh();

            while (LobbyNetworkController.Instance == null)
                yield return null;

            LobbyNetworkController.Instance.OnPlayerDataListChanged -= Refresh;
            LobbyNetworkController.Instance.OnPlayerDataListChanged += Refresh;
            isBound = true;

            Refresh();
        }

        private void HandleLocaleChanged(Locale _)
        {
            Refresh();
        }

        public void Refresh()
        {
            if (slots == null)
                return;

            string localizedOpenSlot = LocalizationHelper.GetUI("LOBBY_OPEN_SLOT", openSlotLabel);
            string localizedPickingSuffix = LocalizationHelper.GetUI("LOBBY_PICKING_SUFFIX", pickingSuffix);

            for (int i = 0; i < slots.Length; i++)
            {
                RosterSlot slot = slots[i];
                if (TryGetPlayerFor(slot.CharacterId, out NetworkPlayerData player))
                {
                    int litSegments = player.IsReady ? 4 : segmentsWhilePicking;
                    string playerName = player.PlayerName.ToString().ToUpperInvariant();
                    ApplySlot(slot, true, litSegments, player.IsReady ? playerName : playerName + localizedPickingSuffix);
                }
                else
                {
                    ApplySlot(slot, false, 0, localizedOpenSlot);
                }
            }
        }

        private void ApplySlot(RosterSlot slot, bool occupied, int litSegments, string playerLabel)
        {
            if (slot.PortraitFill != null)
                slot.PortraitFill.color = occupied ? slot.ThemeColor : emptyPortraitColor;

            if (slot.PortraitIcon != null)
                slot.PortraitIcon.color = WithAlpha(Color.white, occupied ? 1f : emptyIconAlpha);

            if (slot.CharacterNameText != null)
                slot.CharacterNameText.alpha = occupied ? 1f : emptyNameAlpha;

            if (slot.PlayerNameText != null)
                slot.PlayerNameText.text = playerLabel;

            if (slot.VoiceIcon != null)
                slot.VoiceIcon.SetActive(occupied);

            Image[] segments = slot.ReadySegments;
            if (segments == null)
                return;

            for (int s = 0; s < segments.Length; s++)
            {
                if (segments[s] != null)
                    segments[s].color = s < litSegments ? slot.ThemeColor : segmentOffColor;
            }
        }

        private static bool TryGetPlayerFor(int characterId, out NetworkPlayerData player)
        {
            player = default;

            LobbyNetworkController lobby = LobbyNetworkController.Instance;
            if (lobby == null)
                return false;

            foreach (NetworkPlayerData data in lobby.Players)
            {
                if (data.CharacterId == characterId)
                {
                    player = data;
                    return true;
                }
            }

            return false;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
