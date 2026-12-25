using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

public class CreditsController : BaseMenuController, IPointerDownHandler, IPointerUpHandler
{
    [Header("Credits Settings")]
    [SerializeField] private RectTransform creditsContent;
    [Tooltip("How fast it scrolls normally")]
    [SerializeField] private float normalScrollSpeed = 50f;
    [Tooltip("How fast it scrolls when holding Space or left-clicking / touching the screen")]
    [SerializeField] private float fastScrollSpeed = 150f;
    [Tooltip("Optional: Automatically close credits when scrolling reaches endPositionY")]
    [SerializeField] private bool autoCloseAtEnd = false;

    [Header("Scroll Limits")]
    [Tooltip("The Y anchored position where the credits start (usually negative)")]
    [SerializeField] private float startingPositionY = -1000f;
    [Tooltip("The Y anchored position where the credits stop scrolling")]
    [SerializeField] private float endPositionY = 2500f;

    [Header("Skip Hold Instruction")]
    [Tooltip("Assign your InputInstructionUI (visual-only) or ButtonInputInstructionUI (also clickable) configured with IsHolding = true.")]
    [SerializeField] private InputInstructionUI skipInstructionUI;

    [Header("UI Buttons")]
    [SerializeField] private Button buttonBackToMenu;
    [SerializeField] private Button buttonDiscord;
    [SerializeField] private Button buttonInstagram;

    private InputSystemService input;
    private GameConfigData configData;
    private bool isPointerDown = false;
    private bool isSpaceHeldFromService = false;
    private bool isInputSubscribed = false;
    private bool isClosing = false;

    [Inject]
    public void Construct(InputSystemService input, GameConfigData configData)
    {
        this.input = input;
        this.configData = configData;

        if (IsActive)
        {
            TrySubscribeInputService();
        }
    }

    protected override void Awake()
    {
        base.Awake();

        if (buttonBackToMenu != null) buttonBackToMenu.onClick.AddListener(CloseCredits);
        if (buttonDiscord != null) buttonDiscord.onClick.AddListener(OpenDiscord);
        if (buttonInstagram != null) buttonInstagram.onClick.AddListener(OpenInstagram);

        if (skipInstructionUI != null)
        {
            skipInstructionUI.OnTriggered += HandleSkipHoldCompleted;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (buttonBackToMenu != null) buttonBackToMenu.onClick.RemoveListener(CloseCredits);
        if (buttonDiscord != null) buttonDiscord.onClick.RemoveListener(OpenDiscord);
        if (buttonInstagram != null) buttonInstagram.onClick.RemoveListener(OpenInstagram);

        if (skipInstructionUI != null)
        {
            skipInstructionUI.OnTriggered -= HandleSkipHoldCompleted;
        }

        UnsubscribeInputService();
    }

    private void TrySubscribeInputService()
    {
        if (isInputSubscribed || input == null) return;

        input.OnUIKeycodeSpaceStarted += HandleSpaceStarted;
        input.OnUIKeycodeSpaceCanceled += HandleSpaceCanceled;
        isInputSubscribed = true;
    }

    private void UnsubscribeInputService()
    {
        if (!isInputSubscribed || input == null) return;

        input.OnUIKeycodeSpaceStarted -= HandleSpaceStarted;
        input.OnUIKeycodeSpaceCanceled -= HandleSpaceCanceled;
        isInputSubscribed = false;
    }

    public override void SetActive(bool isActive)
    {
        base.SetActive(isActive);

        if (isActive)
        {
            isClosing = false;
            isPointerDown = false;
            isSpaceHeldFromService = false;

            EventSystem.current?.SetSelectedGameObject(null);
            TrySubscribeInputService();

            if (creditsContent != null)
            {
                creditsContent.anchoredPosition = new Vector2(creditsContent.anchoredPosition.x, startingPositionY);
            }

            if (skipInstructionUI != null)
            {
                skipInstructionUI.gameObject.SetActive(true);
                skipInstructionUI.ResetHoldState();
            }
        }
        else
        {
            isPointerDown = false;
            isSpaceHeldFromService = false;

            UnsubscribeInputService();

            if (skipInstructionUI != null)
            {
                skipInstructionUI.ResetHoldState();
            }
        }
    }

    private void HandleSpaceStarted()
    {
        if (!IsActive || isClosing) return;

        isSpaceHeldFromService = true;
        if (skipInstructionUI != null) skipInstructionUI.SetExternalHold(true);
    }

    private void HandleSpaceCanceled()
    {
        isSpaceHeldFromService = false;
        if (skipInstructionUI != null) skipInstructionUI.SetExternalHold(false);
    }

    private void HandleSkipHoldCompleted()
    {
        if (!IsActive || isClosing) return;
        CloseCredits();
    }

    private void Update()
    {
        if (!IsActive || isClosing || creditsContent == null) return;

        if (creditsContent.anchoredPosition.y >= endPositionY)
        {
            creditsContent.anchoredPosition = new Vector2(creditsContent.anchoredPosition.x, endPositionY);
            if (autoCloseAtEnd)
            {
                CloseCredits();
            }
            return;
        }

        bool isHoldingSkipAction = (skipInstructionUI != null && skipInstructionUI.IsCurrentlyHoldingInput) || isSpaceHeldFromService;
        bool isFastForwarding = isPointerDown || isHoldingSkipAction;

        float currentSpeed = isFastForwarding ? fastScrollSpeed : normalScrollSpeed;
        creditsContent.anchoredPosition += Vector2.up * (currentSpeed * Time.unscaledDeltaTime);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        isPointerDown = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        isPointerDown = false;
    }

    private void OpenDiscord()
    {
        if (configData == null || string.IsNullOrEmpty(configData.discordURL)) return;
        Application.OpenURL(configData.discordURL);
    }

    private void OpenInstagram()
    {
        if (configData == null || string.IsNullOrEmpty(configData.instagramURL)) return;
        Application.OpenURL(configData.instagramURL);
    }

    private void CloseCredits()
    {
        if (!IsActive || isClosing) return;

        isClosing = true;
        EventSystem.current?.SetSelectedGameObject(null);

        SetActive(false);
        MainMenuEvents.TriggerCloseCredits();
    }
}