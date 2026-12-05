using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace WildHeist.UI
{
    public sealed class MainMenuUIController : MonoBehaviour
    {
        public static bool ShowConnectionLostPopupOnLoad { get; set; }

        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject matchPanel;
        [SerializeField] private GameObject joinMatchPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private GameObject connectionLostPanel;

        [Header("References")]
        [SerializeField] private MultiplayerUIController multiplayerUIController;
        [SerializeField] private Button connectionLostOkButton;

        private void Start()
        {
            ShowMainMenu();

            if (ShowConnectionLostPopupOnLoad)
            {
                ShowConnectionLostPopupOnLoad = false;
                ShowConnectionLostPanel();
            }
            else
                HideConnectionLostPanel();
        }

        public void ShowMainMenu()
        {
            if (settingsPanel != null)
                settingsPanel.SetActive(false);

            if (creditsPanel != null)
                creditsPanel.SetActive(false);

            if (multiplayerUIController != null)
                multiplayerUIController.ShowMainMenuPanel();
            else
            {
                SetActive(mainMenuPanel, true);
                SetActive(matchPanel, false);
                SetActive(joinMatchPanel, false);
            }
        }

        public void ShowSettings()
        {
            if (multiplayerUIController != null)
                multiplayerUIController.HideAllPanels();
            else
            {
                SetActive(mainMenuPanel, false);
                SetActive(matchPanel, false);
                SetActive(joinMatchPanel, false);
            }

            SetActive(creditsPanel, false);
            SetActive(settingsPanel, true);
        }

        public void ShowCredits()
        {
            if (multiplayerUIController != null)
                multiplayerUIController.HideAllPanels();
            else
            {
                SetActive(mainMenuPanel, false);
                SetActive(matchPanel, false);
                SetActive(joinMatchPanel, false);
            }

            SetActive(settingsPanel, false);
            SetActive(creditsPanel, true);
        }

        public void ShowConnectionLostPanel()
        {
            if (connectionLostPanel != null)
            {
                connectionLostPanel.SetActive(true);

                Button okBtn = connectionLostOkButton != null ? connectionLostOkButton : connectionLostPanel.GetComponentInChildren<Button>();
                if (okBtn != null)
                {
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(okBtn.gameObject);
                    okBtn.Select();
                }
            }
        }

        public void HideConnectionLostPanel()
        {
            if (connectionLostPanel != null)
                connectionLostPanel.SetActive(false);
        }

        public void OnConnectionLostOkClicked() => HideConnectionLostPanel();

        public void QuitApplication()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetActive(GameObject target, bool active)
        {
            if (target != null)
                target.SetActive(active);
        }
    }
}