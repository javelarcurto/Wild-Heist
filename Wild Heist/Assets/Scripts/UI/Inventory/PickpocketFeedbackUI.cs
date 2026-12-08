using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WildHeist.Localization;

public class PickpocketFeedbackUI : MonoBehaviour
{
    public static PickpocketFeedbackUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Image itemIcon;
    [SerializeField] private TextMeshProUGUI messageText;

    [Header("Formatting & Timing")]
    [SerializeField] private string messageFormat = "{0} stolen!";
    [SerializeField, Min(0.5f)] private float displayDuration = 2.4f;

    private Coroutine hideCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterListener()
    {
        PlayerPickpocket.OnLocalPickpocketSucceeded -= HandleGlobalPickpocketSucceeded;
        PlayerPickpocket.OnLocalPickpocketSucceeded += HandleGlobalPickpocketSucceeded;
    }

    private static void HandleGlobalPickpocketSucceeded(ItemData item)
    {
        if (item == null)
            return;

        if (Instance == null)
            return;

        Instance.Show(item);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ValidateReferences();

        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        SetHiddenImmediate();
    }

    private void OnDestroy()
    {
        LeanTween.cancel(gameObject);

        if (Instance == this)
            Instance = null;
    }

    private bool HasValidReferences()
    {
        return canvasGroup != null && itemIcon != null && messageText != null;
    }

    private bool ValidateReferences()
    {
        if (HasValidReferences())
            return true;

        return false;
    }

    public void Show(ItemData item)
    {
        if (item == null || !ValidateReferences())
            return;

        itemIcon.sprite = item.Icon;
        itemIcon.enabled = item.Icon != null;
        messageText.text = LocalizationHelper.Format("Items", "PICKPOCKET_STOLEN", messageFormat, item.GetLocalizedName());

        if (hideCoroutine != null)
            StopCoroutine(hideCoroutine);

        hideCoroutine = StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        LeanTween.cancel(gameObject);
        canvasGroup.alpha = 0f;
        transform.localScale = Vector3.one * 0.9f;

        LeanTween.alphaCanvas(canvasGroup, 1f, 0.18f).setIgnoreTimeScale(true);
        LeanTween.scale(gameObject, Vector3.one, 0.22f).setEase(LeanTweenType.easeOutBack).setIgnoreTimeScale(true);

        yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, displayDuration - 0.35f));
        LeanTween.alphaCanvas(canvasGroup, 0f, 0.3f).setIgnoreTimeScale(true);
        yield return new WaitForSecondsRealtime(0.32f);

        SetHiddenImmediate();
        hideCoroutine = null;
    }

    private void SetHiddenImmediate()
    {
        if (canvasGroup != null)
            canvasGroup.alpha = 0f;
    }
}