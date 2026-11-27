using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;

public class ControlModeController : MonoBehaviour
{
    [Header("Mode Buttons / Objects")]
    public GameObject autoPilotText;
    public GameObject manualText;

    [Header("Colors - Active Mode")]
    public Color activeTextColor = Color.white;
    public Color autoActiveBgColor = new Color(0.08f, 0.52f, 0.32f, 0.95f);   // Яркий зеленый/неон
    public Color manualActiveBgColor = new Color(0.65f, 0.36f, 0.06f, 0.95f); // Яркий янтарный

    [Header("Colors - Inactive Mode")]
    public Color inactiveTextColor = new Color(0.52f, 0.65f, 0.78f, 0.65f);  // Приглушенный серо-голубой
    public Color inactiveBgColor = new Color(0.03f, 0.08f, 0.15f, 0.55f);     // Тёмный полупрозрачный

    public event Action<bool> OnModeChanged;

    private bool autoPilot = true;
    private Button _autoButton;
    private Button _manualButton;
    private Image _autoBgImage;
    private Image _manualBgImage;

    void Awake()
    {
        SetupButtons();
    }

    void Start()
    {
        SetupButtons();
        UpdateMode();
    }

    private void SetupButtons()
    {
        if (autoPilotText != null)
        {
            _autoBgImage = autoPilotText.GetComponent<Image>();
            if (_autoBgImage == null)
            {
                _autoBgImage = autoPilotText.AddComponent<Image>();
            }

            _autoButton = autoPilotText.GetComponent<Button>();
            if (_autoButton == null) _autoButton = autoPilotText.AddComponent<Button>();
            _autoButton.targetGraphic = _autoBgImage;
            _autoButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _autoButton.onClick.RemoveAllListeners();
            _autoButton.onClick.AddListener(() => SetAutopilotMode(true));

            TMP_Text txt = autoPilotText.GetComponent<TMP_Text>() ?? autoPilotText.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.alignment = TextAlignmentOptions.Center;
            }
        }

        if (manualText != null)
        {
            _manualBgImage = manualText.GetComponent<Image>();
            if (_manualBgImage == null)
            {
                _manualBgImage = manualText.AddComponent<Image>();
            }

            _manualButton = manualText.GetComponent<Button>();
            if (_manualButton == null) _manualButton = manualText.AddComponent<Button>();
            _manualButton.targetGraphic = _manualBgImage;
            _manualButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _manualButton.onClick.RemoveAllListeners();
            _manualButton.onClick.AddListener(() => SetAutopilotMode(false));

            TMP_Text txt = manualText.GetComponent<TMP_Text>() ?? manualText.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.alignment = TextAlignmentOptions.Center;
            }
        }
    }

    public bool IsAutopilot => autoPilot;

    public void SetAutopilotMode(bool isAuto)
    {
        if (autoPilot == isAuto) return;
        autoPilot = isAuto;
        UpdateMode();
        OnModeChanged?.Invoke(autoPilot);
    }

    void Update()
    {
        // Переключение режима по клавише TAB
        bool tabPressed = (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Tab);
        if (tabPressed)
        {
            SetAutopilotMode(!autoPilot);
        }
    }

    public void UpdateMode()
    {
        // Кнопка автопилота: строго фиксированный текст "АВТОПИЛОТ" без каких-либо "ON" или скобок
        if (autoPilotText != null)
        {
            TMP_Text text = autoPilotText.GetComponent<TMP_Text>() ?? autoPilotText.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = "АВТОПИЛОТ";
                text.color = autoPilot ? activeTextColor : inactiveTextColor;
                text.fontStyle = autoPilot ? FontStyles.Bold : FontStyles.Normal;
            }
            if (_autoBgImage != null)
            {
                _autoBgImage.color = autoPilot ? autoActiveBgColor : inactiveBgColor;
            }
        }

        // Кнопка ручного режима: строго фиксированный текст "РУЧНОЕ УПРАВЛЕНИЕ"
        if (manualText != null)
        {
            TMP_Text text = manualText.GetComponent<TMP_Text>() ?? manualText.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = "РУЧНОЕ УПРАВЛЕНИЕ";
                text.color = !autoPilot ? activeTextColor : inactiveTextColor;
                text.fontStyle = !autoPilot ? FontStyles.Bold : FontStyles.Normal;
            }
            if (_manualBgImage != null)
            {
                _manualBgImage.color = !autoPilot ? manualActiveBgColor : inactiveBgColor;
            }
        }
    }
}