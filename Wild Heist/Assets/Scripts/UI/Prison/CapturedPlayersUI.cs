using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD lateral esquerda que exibe os personagens capturados e presos na jaula.
/// Os slots são montados visualmente no prefab; este componente apenas atualiza estado e animações.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
[DisallowMultipleComponent]
public class CapturedPlayersUI : MonoBehaviour
{
    [Serializable]
    private sealed class CapturedSlotUI
    {
        public int characterId;
        public string characterName;
        public GameObject root;
        public CanvasGroup slotCanvasGroup;
        public RectTransform slotTransform;
        public Image portraitIcon;
        public Image prisonBarsOverlay;
        public Color themeColor = Color.white;

        [NonSerialized] public bool isCapturedShown;
        [NonSerialized] public bool initialized;
    }

    private const int CharacterCount = 4;

    [Header("Character Slots")]
    [SerializeField] private CapturedSlotUI[] characterSlots;

    [Header("Animation (LeanTween)")]
    [SerializeField, Min(0.05f)] private float showDuration = 0.34f;
    [SerializeField, Min(0.05f)] private float hideDuration = 0.14f;
    [SerializeField, Range(0.5f, 1f)] private float startScale = 0.55f;
    [SerializeField, Range(0f, 25f)] private float entranceTilt = 12f;

    [Header("Sync")]
    [SerializeField, Min(0.1f)] private float syncIntervalSeconds = 0.4f;

    private CanvasGroup rootCanvasGroup;
    private bool isHudVisible;
    private float nextSyncTime;
    private readonly bool[] imprisonedBuffer = new bool[CharacterCount];

    private void Awake()
    {
        rootCanvasGroup = GetComponent<CanvasGroup>();
        ApplyStaticSlotStyling();
        HideAllSlotsImmediate();
        SetHudVisibility(false, force: true);
    }

    private void OnEnable()
    {
        PlayerController.OnAnyImprisonedChanged += HandleAnyImprisonedChanged;
        RefreshCapturedStates(instant: true);
    }

    private void OnDisable()
    {
        PlayerController.OnAnyImprisonedChanged -= HandleAnyImprisonedChanged;
        CancelAllTweens();
    }

    private void OnDestroy()
    {
        PlayerController.OnAnyImprisonedChanged -= HandleAnyImprisonedChanged;
        CancelAllTweens();
    }

    private void Update()
    {
        bool shouldShowHud = !IsCharacterSetupActive() && !IsGameEnded();
        SetHudVisibility(shouldShowHud);

        if (Time.unscaledTime >= nextSyncTime)
        {
            nextSyncTime = Time.unscaledTime + syncIntervalSeconds;
            RefreshCapturedStates(instant: false);
        }
    }

    public void RefreshCapturedStates()
    {
        RefreshCapturedStates(instant: false);
    }

    private void HandleAnyImprisonedChanged(PlayerController player, bool imprisoned)
    {
        RefreshCapturedStates(instant: false);
    }

    private void RefreshCapturedStates(bool instant)
    {
        if (characterSlots == null)
            return;

        CollectImprisonedCharacters(imprisonedBuffer);

        for (int i = 0; i < characterSlots.Length; i++)
        {
            CapturedSlotUI slot = characterSlots[i];
            if (slot == null || slot.root == null)
                continue;

            bool isImprisoned = slot.characterId >= 0 &&
                                slot.characterId < CharacterCount &&
                                imprisonedBuffer[slot.characterId];

            ApplySlotState(slot, isImprisoned, instant);
        }
    }

    private void CollectImprisonedCharacters(bool[] results)
    {
        Array.Clear(results, 0, results.Length);

        AvailableCharacterManager charManager = AvailableCharacterManager.Instance;
        if (charManager != null)
        {
            for (int charId = 0; charId < CharacterCount; charId++)
            {
                if (charManager.IsCharacterImprisoned(charId))
                    results[charId] = true;
            }
        }

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            PlayerController pc = players[i];
            if (pc == null || !pc.IsSpawned || !pc.IsImprisoned)
                continue;

            int charId = ResolveCharacterId(pc);
            if (charId >= 0 && charId < CharacterCount)
                results[charId] = true;
        }
    }

    private static int ResolveCharacterId(PlayerController pc)
    {
        if (pc.CharacterId >= 0 && pc.CharacterId < CharacterCount)
            return pc.CharacterId;

        return pc.AnimalHideIndex switch
        {
            4 => 0, // Anteater
            1 => 1, // Jaguar
            3 => 2, // Opossum
            2 => 3, // Parrot
            _ => -1
        };
    }

    private void ApplyStaticSlotStyling()
    {
        if (characterSlots == null)
            return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            CapturedSlotUI slot = characterSlots[i];
            if (slot == null)
                continue;

            if (slot.portraitIcon != null)
                slot.portraitIcon.color = Color.white;

            if (slot.prisonBarsOverlay != null)
                slot.prisonBarsOverlay.color = slot.themeColor;
        }
    }

    private void HideAllSlotsImmediate()
    {
        if (characterSlots == null)
            return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            CapturedSlotUI slot = characterSlots[i];
            if (slot == null || slot.root == null)
                continue;

            slot.initialized = false;
            slot.isCapturedShown = false;
            slot.root.SetActive(false);

            if (slot.slotCanvasGroup != null)
                slot.slotCanvasGroup.alpha = 0f;

            if (slot.slotTransform != null)
                slot.slotTransform.localScale = Vector3.one;
        }
    }

    private void ApplySlotState(CapturedSlotUI slot, bool captured, bool instant)
    {
        if (slot.initialized && slot.isCapturedShown == captured)
            return;

        slot.initialized = true;
        slot.isCapturedShown = captured;

        CancelSlotTweens(slot);

        if (instant || !gameObject.activeInHierarchy)
        {
            if (slot.slotCanvasGroup != null)
                slot.slotCanvasGroup.alpha = captured ? 1f : 0f;

            if (slot.slotTransform != null)
                slot.slotTransform.localScale = Vector3.one;

            slot.root.SetActive(captured);
            return;
        }

        if (captured)
        {
            slot.root.SetActive(true);

            if (slot.slotTransform != null)
            {
                slot.slotTransform.localScale = Vector3.one * startScale;
                slot.slotTransform.localRotation = Quaternion.Euler(0f, 0f, entranceTilt);
                LeanTween.scale(slot.slotTransform.gameObject, Vector3.one, showDuration)
                    .setEaseOutElastic()
                    .setIgnoreTimeScale(true);
                LeanTween.rotateLocal(slot.slotTransform.gameObject, Vector3.zero, showDuration)
                    .setEaseOutBack()
                    .setIgnoreTimeScale(true);
            }

            if (slot.slotCanvasGroup != null)
            {
                slot.slotCanvasGroup.alpha = 0f;
                LeanTween.alphaCanvas(slot.slotCanvasGroup, 1f, showDuration * 0.75f)
                    .setEaseOutQuad()
                    .setIgnoreTimeScale(true);
            }
        }
        else
        {
            if (!slot.root.activeSelf)
                return;

            if (slot.slotTransform != null)
            {
                LeanTween.rotateLocal(slot.slotTransform.gameObject, new Vector3(0f, 0f, -entranceTilt * 0.5f), hideDuration)
                    .setEaseInQuad()
                    .setIgnoreTimeScale(true);
                LeanTween.scale(slot.slotTransform.gameObject, Vector3.one * startScale, hideDuration)
                    .setEaseInQuad()
                    .setIgnoreTimeScale(true);
            }

            if (slot.slotCanvasGroup != null)
            {
                LeanTween.alphaCanvas(slot.slotCanvasGroup, 0f, hideDuration)
                    .setEaseInQuad()
                    .setIgnoreTimeScale(true)
                    .setOnComplete(() =>
                    {
                        if (this != null && slot.root != null && !slot.isCapturedShown)
                            slot.root.SetActive(false);
                    });
            }
            else
            {
                slot.root.SetActive(false);
            }
        }
    }

    private void CancelAllTweens()
    {
        if (characterSlots == null)
            return;

        for (int i = 0; i < characterSlots.Length; i++)
        {
            if (characterSlots[i] != null)
                CancelSlotTweens(characterSlots[i]);
        }
    }

    private static void CancelSlotTweens(CapturedSlotUI slot)
    {
        if (slot.root != null)
            LeanTween.cancel(slot.root);

        if (slot.slotTransform != null)
            LeanTween.cancel(slot.slotTransform.gameObject);

        if (slot.slotCanvasGroup != null)
            LeanTween.cancel(slot.slotCanvasGroup.gameObject);
    }

    private void SetHudVisibility(bool visible, bool force = false)
    {
        if (!force && isHudVisible == visible)
            return;

        isHudVisible = visible;

        if (rootCanvasGroup == null)
            return;

        rootCanvasGroup.alpha = visible ? 1f : 0f;
        rootCanvasGroup.interactable = false;
        rootCanvasGroup.blocksRaycasts = false;
    }

    private static bool IsCharacterSetupActive()
    {
        if (SessionSetupController.Instance != null && SessionSetupController.Instance.IsSetupActive)
            return true;

        return CharacterSelectionUI.Instance != null && CharacterSelectionUI.Instance.IsOpen;
    }

    private static bool IsGameEnded()
    {
        return PhaseObjectiveManager.Instance != null && PhaseObjectiveManager.Instance.IsGameEnded;
    }
}
