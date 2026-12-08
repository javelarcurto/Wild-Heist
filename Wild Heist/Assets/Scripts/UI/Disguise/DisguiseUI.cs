using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using WildHeist.Localization;

[RequireComponent(typeof(CanvasGroup))]
public class DisguiseUI : MonoBehaviour
{
    [Header("UI Slot")]
    [SerializeField] private Image slotBorder;
    [SerializeField] private Image slotIcon;
    [SerializeField] private TextMeshProUGUI slotLabel;
    [SerializeField] private TextMeshProUGUI keyHintLabel;

    [Header("Fallbacks & Texts")]
    [SerializeField] private Sprite emptyDisguiseIcon;
    [SerializeField] private string noDisguiseText = "Without Disguise";

    [Header("Colors")]
    [SerializeField] private Color emptyBorderColor = new Color(1f, 1f, 1f, 0.4f);
    [SerializeField] private Color activeBorderColor = new Color(0.35f, 0.85f, 0.4f, 1f);

    private CanvasGroup canvasGroup;
    private PlayerInfiltrator localInfiltrator;
    private bool isVisible;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        SetVisibility(false, force: true);

        if (keyHintLabel != null && (string.IsNullOrEmpty(keyHintLabel.text) || keyHintLabel.text.Contains("5")))
            keyHintLabel.text = "4 / \u2193";
    }

    private void Update()
    {
        UpdateLocalPlayerReference();

        bool shouldShow = localInfiltrator != null && !IsCharacterSetupActive();
        SetVisibility(shouldShow);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        RefreshVisual();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
    }

    private void OnDestroy()
    {
        UnbindInfiltrator();
    }

    private void HandleLocaleChanged(Locale _)
    {
        RefreshVisual();
    }

    private void SetVisibility(bool visible, bool force = false)
    {
        if (!force && isVisible == visible)
            return;

        isVisible = visible;
        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private static bool IsCharacterSetupActive()
    {
        if (SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive)
            return true;

        if (CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen)
            return true;

        return false;
    }

    private void UpdateLocalPlayerReference()
    {
        PlayerController local = PlayerController.LocalInstance;
        PlayerInfiltrator expected = local != null ? local.GetComponent<PlayerInfiltrator>() : null;

        if (expected == localInfiltrator)
            return;

        UnbindInfiltrator();

        if (expected != null)
            BindInfiltrator(expected);
    }

    private void BindInfiltrator(PlayerInfiltrator infiltrator)
    {
        localInfiltrator = infiltrator;
        localInfiltrator.OnActiveDisguiseChanged += HandleActiveDisguiseChanged;
        localInfiltrator.OnDisguisesChanged += HandleDisguisesChanged;
        RefreshVisual();
    }

    private void UnbindInfiltrator()
    {
        if (localInfiltrator == null)
            return;

        localInfiltrator.OnActiveDisguiseChanged -= HandleActiveDisguiseChanged;
        localInfiltrator.OnDisguisesChanged -= HandleDisguisesChanged;
        localInfiltrator = null;
    }

    private void HandleActiveDisguiseChanged(int newDisguiseId)
    {
        RefreshVisual();
    }

    private void HandleDisguisesChanged()
    {
        RefreshVisual();
    }

    public void RefreshVisual()
    {
        if (localInfiltrator == null)
            return;

        int activeId = localInfiltrator.ActiveDisguiseId;
        if (activeId > 0)
        {
            DisguiseData def = DisguiseRegistry.Instance != null ? DisguiseRegistry.Instance.GetDisguise(activeId) : null;

            if (slotIcon != null)
            {
                if (def != null && def.Icon != null)
                {
                    slotIcon.sprite = def.Icon;
                    slotIcon.enabled = true;
                }
                else
                    slotIcon.enabled = false;
            }

            if (slotLabel != null)
                slotLabel.text = def != null
                    ? def.GetLocalizedDisguiseName()
                    : LocalizationHelper.Format("Items", "DISGUISE_GENERIC", "Disguise {0}", activeId);

            if (slotBorder != null)
                slotBorder.color = activeBorderColor;
        }
        else
        {
            if (slotIcon != null)
            {
                if (emptyDisguiseIcon != null)
                {
                    slotIcon.sprite = emptyDisguiseIcon;
                    slotIcon.enabled = true;
                }
                else
                    slotIcon.enabled = false;
            }

            if (slotLabel != null)
                slotLabel.text = LocalizationHelper.Get("Items", "DISGUISE_NONE", noDisguiseText);

            if (slotBorder != null)
                slotBorder.color = emptyBorderColor;
        }
    }
}