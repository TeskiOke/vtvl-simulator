using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DSTU.VTVL.UnityAdapters;
using DSTU.VTVL.PhysicsCore;

namespace DSTU.VTVL.HUD
{
    /// <summary>
    /// Продвинутый менеджер компоновки и эстетики HUD:
    /// 1. Разносит приборы по углам:
    ///    - Top-Left: Скорость, Высота, Вариометр (аккуратный стек)
    ///    - Top-Right: Перегрузка, Топливо, Режимы и кнопка СТАРТ
    ///    - Bottom-Left: Авиагоризонт (PFD) в левом нижнем углу
    ///    - Bottom-Right: Аккуратная карточка управления полетом
    /// 2. Устраняет серые фоновые плашки за приборами (glassmorphism).
    /// 3. Предотвращает срабатывание масштабирования по пробелу (navigation.mode = None).
    /// 4. Дает кнопку СТАРТ РАКЕТЫ для автопилота и ручного управления.
    /// 5. Исправляет дублирование % в топливе и перегрузку.
    /// </summary>
    public class HUDLayoutManager : MonoBehaviour
    {
        [Header("Масштабирование HUD")]
        [Range(0.4f, 1.3f)]
        public float hudScale = 0.70f;

        [Header("Панели по углам экрана")]
        public RectTransform leftPanel;     // Скорость, Высота, Вариометр (Top-Left)
        public RectTransform rightPanel;    // Перегрузка, Топливо, Автопилот, Кнопка СТАРТ (Top-Right)
        public RectTransform centerPanel;   // Авиагоризонт (Bottom-Left)
        public RectTransform bottomPanel;   // Карточка горячих клавиш (Bottom-Right)
        public RectTransform topBar;        // Верхняя плашка заголовка
        public GameObject backgroundObj;    // Черный полноэкранный фон (отключен)
        public GameObject missionUI;        // Всплывающее окно планирования

        [Header("Виджет регулировки размера")]
        public RectTransform scaleWidget;
        public TMP_Text scaleText;
        public Button btnScaleDown;
        public Button btnScaleUp;
        public Button btnToggleHorizon;

        [Header("Кнопка Старт / Пауза")]
        public Button btnLaunch;
        public TMP_Text launchBtnText;
        public Image launchBtnBg;

        [Header("Виджет ускорения времени (TimeWarp)")]
        public RectTransform timeWarpPanel;
        public TMP_Text timeWarpTitleText;
        public Button btnWarp1x;
        public Button btnWarp10x;
        public Button btnWarp25x;
        public Image btnWarp1xBg;
        public Image btnWarp10xBg;
        public Image btnWarp25xBg;
        public TMP_Text btnWarp1xText;
        public TMP_Text btnWarp10xText;
        public TMP_Text btnWarp25xText;

        // Мини-кнопки TimeWarp в верхнем правом виджете масштаба
        public Button btnTopWarp1x;
        public Button btnTopWarp10x;
        public Button btnTopWarp25x;
        public Image btnTopWarp1xBg;
        public Image btnTopWarp10xBg;
        public Image btnTopWarp25xBg;
        public TMP_Text btnTopWarp1xText;
        public TMP_Text btnTopWarp10xText;
        public TMP_Text btnTopWarp25xText;

        public bool showHorizon = true;
        private const string PrefsScaleKey = "VTVL_HUD_SCALE";
        private RocketPhysicsBridge _bridge;

        void Awake()
        {
            FindPanelReferences();
            _bridge = FindAnyObjectByType<RocketPhysicsBridge>();
        }

        void Start()
        {
            if (PlayerPrefs.HasKey(PrefsScaleKey))
            {
                hudScale = Mathf.Clamp(PlayerPrefs.GetFloat(PrefsScaleKey, 0.70f), 0.4f, 1.3f);
            }

            DisableOpaqueBackground();
            HideFloatingMarkers();
            ApplyAestheticStyling();
            ApplyCornerLayout();
            SetupScaleWidget();
            SetupLaunchButton();
            SetupTimeWarpWidget();
            DisableAllButtonNavigation();
            ApplyScale(hudScale);

            if (missionUI != null)
            {
                missionUI.SetActive(false);
            }
        }

        void Update()
        {
            if (timeWarpPanel == null)
            {
                SetupTimeWarpWidget();
            }
            if (scaleWidget != null && btnTopWarp1x == null)
            {
                SetupTopWarpMiniButtons(scaleWidget.transform);
            }

            // Сбрасываем фокус с кнопок UI при нажатии пробела, чтобы он не кликал кнопки масштаба
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }

            // Регулировка размера HUD с клавиатуры [-] / [+]
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
            {
                AdjustScale(-0.05f);
            }
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus))
            {
                AdjustScale(0.05f);
            }
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0))
            {
                SetScale(0.70f);
            }
            if (Input.GetKeyDown(KeyCode.H))
            {
                ToggleHorizon();
            }
            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleMissionUI();
            }

            // Ускорение полёта с клавиатуры [ и ] (1x -> 10x -> 25x)
            if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                CycleTimeWarp(false);
            }
            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                CycleTimeWarp(true);
            }

            UpdateLaunchButtonState();
            UpdateTimeWarpVisuals();
        }

        public void FindPanelReferences()
        {
            if (leftPanel == null)
            {
                Transform t = transform.Find("LeftPanel");
                if (t != null) leftPanel = t.GetComponent<RectTransform>();
            }

            if (rightPanel == null)
            {
                Transform t = transform.Find("RightPanel");
                if (t != null) rightPanel = t.GetComponent<RectTransform>();
            }

            if (centerPanel == null)
            {
                Transform t = transform.Find("CenterPanel");
                if (t != null) centerPanel = t.GetComponent<RectTransform>();
            }

            if (bottomPanel == null)
            {
                Transform t = transform.Find("BottomPanel");
                if (t != null) bottomPanel = t.GetComponent<RectTransform>();
            }

            if (topBar == null)
            {
                Transform t = transform.Find("TopBar");
                if (t != null) topBar = t.GetComponent<RectTransform>();
            }

            if (backgroundObj == null)
            {
                Transform t = transform.Find("Background");
                if (t != null) backgroundObj = t.gameObject;
            }

            if (missionUI == null)
            {
                Transform t = transform.Find("MissionUI");
                if (t != null) missionUI = t.gameObject;
            }

            Transform victoryBtn = transform.Find("TestVictoryButton");
            if (victoryBtn != null) victoryBtn.gameObject.SetActive(false);

            Transform crashBtn = transform.Find("TestCrashButton");
            if (crashBtn != null) crashBtn.gameObject.SetActive(false);
        }

        public void HideFloatingMarkers()
        {
            if (bottomPanel != null)
            {
                string[] markerNames = { "PointA", "PointB", "PointC" };
                foreach (var mName in markerNames)
                {
                    Transform pt = bottomPanel.Find(mName);
                    if (pt != null) pt.gameObject.SetActive(false);
                }
            }
        }

        public void DisableOpaqueBackground()
        {
            if (backgroundObj != null)
            {
                Image bgImg = backgroundObj.GetComponent<Image>();
                if (bgImg != null)
                {
                    bgImg.color = new Color(0f, 0f, 0f, 0f);
                    bgImg.raycastTarget = false;
                    bgImg.enabled = false;
                }
                backgroundObj.SetActive(false);
            }
        }

        /// <summary>
        /// Убирает серые фоны за панелями (LeftPanel, RightPanel, TopBar) и делает индивидуальные карточки стеклянными.
        /// </summary>
        public void ApplyAestheticStyling()
        {
            Color glassDark = new Color(0.02f, 0.06f, 0.12f, 0.72f);

            // 1. УБИРАЕМ СЕРЫЙ ФОН ЗА ЛЕВОЙ ПАНЕЛЬЮ
            if (leftPanel != null)
            {
                Image leftImg = leftPanel.GetComponent<Image>();
                if (leftImg != null)
                {
                    leftImg.enabled = false;
                }

                foreach (Image img in leftPanel.GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name.EndsWith("Panel"))
                    {
                        img.color = glassDark;
                    }
                }
            }

            // 2. УБИРАЕМ СЕРЫЙ ФОН ЗА ПРАВОЙ ПАНЕЛЬЮ
            if (rightPanel != null)
            {
                Image rightImg = rightPanel.GetComponent<Image>();
                if (rightImg != null)
                {
                    rightImg.enabled = false;
                }

                foreach (Image img in rightPanel.GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name.EndsWith("Panel"))
                    {
                        img.color = glassDark;
                    }
                }

                // Скрываем дублирующий FuelUnit '%' в панели топлива
                Transform fuelUnit = rightPanel.Find("FuelPanel/FuelUnit");
                if (fuelUnit != null)
                {
                    fuelUnit.gameObject.SetActive(false);
                }
            }

            // 3. УБИРАЕМ СЕРЫЙ ФОН ЗА ВЕРХНЕЙ ПЛАШКОЙ
            if (topBar != null)
            {
                Image topImg = topBar.GetComponent<Image>();
                if (topImg != null)
                {
                    topImg.enabled = false;
                }
            }
        }

        /// <summary>
        /// Разносит панели строго по углам без перекрытий.
        /// </summary>
        public void ApplyCornerLayout()
        {
            // 1. Левая панель -> ВЕРХНИЙ ЛЕВЫЙ УГОЛ (Top-Left)
            if (leftPanel != null)
            {
                leftPanel.anchorMin = new Vector2(0f, 1f);
                leftPanel.anchorMax = new Vector2(0f, 1f);
                leftPanel.pivot = new Vector2(0f, 1f);
                leftPanel.anchoredPosition = new Vector2(25f, -25f);
            }

            // 2. Правая панель -> ВЕРХНИЙ ПРАВЫЙ УГОЛ (Top-Right)
            if (rightPanel != null)
            {
                rightPanel.anchorMin = new Vector2(1f, 1f);
                rightPanel.anchorMax = new Vector2(1f, 1f);
                rightPanel.pivot = new Vector2(1f, 1f);
                rightPanel.anchoredPosition = new Vector2(-25f, -25f);
            }

            // 3. АВИАГОРИЗОНТ -> ЛЕВЫЙ НИЖНИЙ УГОЛ ЭКРАНА
            if (centerPanel != null)
            {
                centerPanel.anchorMin = new Vector2(0f, 0f);
                centerPanel.anchorMax = new Vector2(0f, 0f);
                centerPanel.pivot = new Vector2(0f, 0f);
                centerPanel.anchoredPosition = new Vector2(25f, 25f);
                centerPanel.gameObject.SetActive(showHorizon);
            }

            // 4. Верхняя плашка заголовка -> СТРОГО ПО ЦЕНТРУ СВЕРХУ
            if (topBar != null)
            {
                topBar.anchorMin = new Vector2(0.5f, 1f);
                topBar.anchorMax = new Vector2(0.5f, 1f);
                topBar.pivot = new Vector2(0.5f, 1f);
                topBar.anchoredPosition = new Vector2(0f, -8f);
                topBar.sizeDelta = new Vector2(760f, 66f);

                TMP_Text titleTxt = topBar.GetComponentInChildren<TMP_Text>();
                if (titleTxt != null)
                {
                    titleTxt.fontSize = 15.0f;
                    titleTxt.fontStyle = FontStyles.Bold;
                    titleTxt.alignment = TextAlignmentOptions.Center;
                    titleTxt.color = new Color(0.2f, 0.85f, 1f, 0.95f);
                }
            }

            // 5. НИЖНЯЯ ПАНЕЛЬ -> АККУРАТНАЯ КАРТОЧКА УПРАВЛЕНИЯ ПОЛЕТОМ (Bottom-Right)
            if (bottomPanel != null)
            {
                bottomPanel.anchorMin = new Vector2(1f, 0f);
                bottomPanel.anchorMax = new Vector2(1f, 0f);
                bottomPanel.pivot = new Vector2(1f, 0f);
                bottomPanel.anchoredPosition = new Vector2(-25f, 25f);
                bottomPanel.sizeDelta = new Vector2(340f, 205f);

                Image bpImg = bottomPanel.GetComponent<Image>();
                if (bpImg != null)
                {
                    bpImg.enabled = true;
                    bpImg.color = new Color(0.02f, 0.05f, 0.12f, 0.82f);
                }

                // Скрываем все лишние/непонятные вкладки старого HUD
                string[] toHide = { "PointText", "TrajectoryText", "LayersText", "MapArea", "RightPanel", "PointA", "PointB", "PointC" };
                foreach (string name in toHide)
                {
                    Transform t = bottomPanel.Find(name) ?? bottomPanel.Find("LeftPanel/" + name);
                    if (t != null) t.gameObject.SetActive(false);
                }

                // Форматируем понятный и аккуратный текст управления
                Transform hotkeysTextTf = bottomPanel.Find("LeftPanel/HotkeysPanel/HotkeysContent/HotkeysText")
                                      ?? bottomPanel.Find("LeftPanel/HotkeysPanel/HotkeysText")
                                      ?? bottomPanel.Find("HotkeysPanel/HotkeysText");
                if (hotkeysTextTf != null)
                {
                    TMP_Text hkTxt = hotkeysTextTf.GetComponent<TMP_Text>();
                    if (hkTxt != null)
                    {
                        hkTxt.text = "<b><color=#38E0FF>⌨️  УПРАВЛЕНИЕ  ПОЛЕТОМ</color></b>\n\n" +
                                     "<color=#00E5FF><b>ПРОБЕЛ</b></color>  —  Старт ракеты / Тяга 100%\n" +
                                     "<color=#00E5FF><b>TAB</b></color>        —  Автопилот / Ручной режим\n" +
                                     "<color=#00E5FF><b>[ / ]</b></color>      —  Ускорение (1x / 10x / 25x)\n" +
                                     "<color=#00E5FF><b>W / S</b></color>      —  Тяга двигателя (газ + / -)\n" +
                                     "<color=#00E5FF><b>A / D</b></color>      —  Тангаж (наклон влево / вправо)\n" +
                                     "<color=#00E5FF><b>R</b></color>            —  Сброс на стартовый стол\n" +
                                     "<color=#00E5FF><b>- / +</b></color>      —  Масштаб интерфейса HUD";
                        hkTxt.fontSize = 11.5f;
                        hkTxt.lineSpacing = 4.5f;
                        hkTxt.color = new Color(0.85f, 0.93f, 1f, 0.95f);
                    }

                    RectTransform hkRt = hotkeysTextTf.GetComponent<RectTransform>();
                    if (hkRt != null)
                    {
                        hkRt.anchorMin = Vector2.zero;
                        hkRt.anchorMax = Vector2.one;
                        hkRt.pivot = new Vector2(0.5f, 0.5f);
                        hkRt.offsetMin = new Vector2(16f, 12f);
                        hkRt.offsetMax = new Vector2(-16f, -12f);
                    }
                }

                Transform hp = bottomPanel.Find("LeftPanel/HotkeysPanel") ?? bottomPanel.Find("HotkeysPanel");
                if (hp != null)
                {
                    hp.gameObject.SetActive(true);
                    RectTransform hpRt = hp.GetComponent<RectTransform>();
                    if (hpRt != null)
                    {
                        hpRt.anchorMin = Vector2.zero;
                        hpRt.anchorMax = Vector2.one;
                        hpRt.sizeDelta = Vector2.zero;
                        hpRt.anchoredPosition = Vector2.zero;
                    }
                }

                Transform lp = bottomPanel.Find("LeftPanel");
                if (lp != null)
                {
                    lp.gameObject.SetActive(true);
                    RectTransform lpRt = lp.GetComponent<RectTransform>();
                    if (lpRt != null)
                    {
                        lpRt.anchorMin = Vector2.zero;
                        lpRt.anchorMax = Vector2.one;
                        lpRt.sizeDelta = Vector2.zero;
                        lpRt.anchoredPosition = Vector2.zero;
                    }
                    Image lpImg = lp.GetComponent<Image>();
                    if (lpImg != null) lpImg.enabled = false;
                }
            }
        }

        /// <summary>
        /// Создает виджет масштабирования в правом верхнем углу.
        /// </summary>
        /// <summary>
        /// Создает виджет масштабирования в правом верхнем углу и мини-кнопки ускорения времени.
        /// </summary>
        public void SetupScaleWidget()
        {
            if (scaleWidget == null)
            {
                GameObject widgetObj = new GameObject("HUD_ScaleWidget", typeof(RectTransform));
                widgetObj.transform.SetParent(transform, false);
                scaleWidget = widgetObj.GetComponent<RectTransform>();

                scaleWidget.anchorMin = new Vector2(1f, 1f);
                scaleWidget.anchorMax = new Vector2(1f, 1f);
                scaleWidget.pivot = new Vector2(1f, 1f);
                scaleWidget.anchoredPosition = new Vector2(-25f, -6f);
                scaleWidget.sizeDelta = new Vector2(360f, 30f);

                HorizontalLayoutGroup hlg = widgetObj.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 5f;
                hlg.childAlignment = TextAnchor.MiddleRight;
                hlg.childControlWidth = false;
                hlg.childControlHeight = true;

                btnScaleDown = CreateMiniButton(widgetObj.transform, "-", () => AdjustScale(-0.05f), 28f);

                GameObject textObj = new GameObject("ScaleText", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(widgetObj.transform, false);
                scaleText = textObj.GetComponent<TextMeshProUGUI>();
                scaleText.fontSize = 13f;
                scaleText.fontStyle = FontStyles.Bold;
                scaleText.alignment = TextAlignmentOptions.Center;
                scaleText.color = new Color(0.3f, 0.9f, 1f, 1f);
                RectTransform trt = textObj.GetComponent<RectTransform>();
                trt.sizeDelta = new Vector2(85f, 28f);

                btnScaleUp = CreateMiniButton(widgetObj.transform, "+", () => AdjustScale(0.05f), 28f);
                btnToggleHorizon = CreateMiniButton(widgetObj.transform, "H", ToggleHorizon, 28f);
            }

            if (scaleWidget != null)
            {
                scaleWidget.sizeDelta = new Vector2(360f, 30f);
                SetupTopWarpMiniButtons(scaleWidget.transform);
                UpdateScaleText();
            }
        }

        private void SetupTopWarpMiniButtons(Transform parent)
        {
            if (parent.Find("Btn_TopWarp_1x") != null) return;

            btnTopWarp1x = CreateMiniWarpButton(parent, "Btn_TopWarp_1x", "1x", () => SetTimeWarp(1), 34f, out btnTopWarp1xBg, out btnTopWarp1xText);
            btnTopWarp10x = CreateMiniWarpButton(parent, "Btn_TopWarp_10x", "10x", () => SetTimeWarp(10), 38f, out btnTopWarp10xBg, out btnTopWarp10xText);
            btnTopWarp25x = CreateMiniWarpButton(parent, "Btn_TopWarp_25x", "25x", () => SetTimeWarp(25), 38f, out btnTopWarp25xBg, out btnTopWarp25xText);
        }

        private Button CreateMiniWarpButton(Transform parent, string objName, string label, UnityEngine.Events.UnityAction action, float width, out Image bgImg, out TMP_Text textComp)
        {
            GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 28f);

            bgImg = btnObj.GetComponent<Image>();
            bgImg.color = new Color(0.05f, 0.15f, 0.28f, 0.85f);

            Button btn = btnObj.GetComponent<Button>();
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.targetGraphic = bgImg;
            btn.onClick.AddListener(action);

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            textComp = textObj.GetComponent<TextMeshProUGUI>();
            textComp.text = label;
            textComp.fontSize = 12f;
            textComp.fontStyle = FontStyles.Bold;
            textComp.alignment = TextAlignmentOptions.Center;
            textComp.color = Color.white;

            RectTransform trt = textObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;

            return btn;
        }

        /// <summary>
        /// Создает крупный, красивый блок ускорения времени (1x, 10x, 25x) в панели управления.
        /// </summary>
        public void SetupTimeWarpWidget()
        {
            if (rightPanel == null) return;

            Transform modePanel = rightPanel.Find("ControlModePanel");
            Transform parent = modePanel != null ? modePanel : rightPanel;

            // Если панель уже была создана ранее, удаляем для чистой переинициализации
            Transform existing = parent.Find("TimeWarpPanel");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            // Убеждаемся, что ControlModePanel достаточно высокий
            if (modePanel != null)
            {
                RectTransform modeRt = modePanel.GetComponent<RectTransform>();
                if (modeRt != null && modeRt.sizeDelta.y < 310f)
                {
                    modeRt.sizeDelta = new Vector2(modeRt.sizeDelta.x, 310f);
                }
            }

            GameObject warpPanelObj = new GameObject("TimeWarpPanel", typeof(RectTransform));
            warpPanelObj.transform.SetParent(parent, false);

            timeWarpPanel = warpPanelObj.GetComponent<RectTransform>();
            timeWarpPanel.sizeDelta = new Vector2(340f, 64f);

            if (modePanel != null)
            {
                timeWarpPanel.anchorMin = new Vector2(0.5f, 0.5f);
                timeWarpPanel.anchorMax = new Vector2(0.5f, 0.5f);
                timeWarpPanel.pivot = new Vector2(0.5f, 0.5f);
                timeWarpPanel.anchoredPosition = new Vector2(0f, -112f);
            }
            else
            {
                timeWarpPanel.anchorMin = new Vector2(0.5f, 0f);
                timeWarpPanel.anchorMax = new Vector2(0.5f, 0f);
                timeWarpPanel.pivot = new Vector2(0.5f, 0f);
                timeWarpPanel.anchoredPosition = new Vector2(0f, -125f);
            }

            // 1. Заголовок УСКОРЕНИЕ ПОЛЁТА
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(warpPanelObj.transform, false);
            timeWarpTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            timeWarpTitleText.text = "<b><color=#38E0FF>УСКОРЕНИЕ ПОЛЁТА:  1x</color></b>";
            timeWarpTitleText.fontSize = 11.5f;
            timeWarpTitleText.alignment = TextAlignmentOptions.Center;
            timeWarpTitleText.color = new Color(0.2f, 0.88f, 1f, 0.95f);

            RectTransform titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, 0f);
            titleRt.sizeDelta = new Vector2(340f, 18f);

            // 2. Кнопки 1x, 10x, 25x
            float btnW = 108f;
            float btnH = 36f;
            float yPos = -38f;

            btnWarp1x = CreateWarpButton(warpPanelObj.transform, "Btn_Warp_1x", "1x", () => SetTimeWarp(1), new Vector2(-114f, yPos), new Vector2(btnW, btnH), out btnWarp1xBg, out btnWarp1xText);
            btnWarp10x = CreateWarpButton(warpPanelObj.transform, "Btn_Warp_10x", "10x", () => SetTimeWarp(10), new Vector2(0f, yPos), new Vector2(btnW, btnH), out btnWarp10xBg, out btnWarp10xText);
            btnWarp25x = CreateWarpButton(warpPanelObj.transform, "Btn_Warp_25x", "25x", () => SetTimeWarp(25), new Vector2(114f, yPos), new Vector2(btnW, btnH), out btnWarp25xBg, out btnWarp25xText);

            UpdateTimeWarpVisuals();
        }

        private Button CreateWarpButton(Transform parent, string objName, string label, UnityEngine.Events.UnityAction action, Vector2 pos, Vector2 size, out Image bgImage, out TMP_Text textComponent)
        {
            GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            bgImage = btnObj.GetComponent<Image>();
            bgImage.color = new Color(0.04f, 0.12f, 0.22f, 0.85f);

            Button btn = btnObj.GetComponent<Button>();
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.targetGraphic = bgImage;
            btn.onClick.AddListener(action);

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            textComponent = textObj.GetComponent<TextMeshProUGUI>();
            textComponent.text = "<b>" + label + "</b>";
            textComponent.fontSize = 14f;
            textComponent.alignment = TextAlignmentOptions.Center;
            textComponent.color = Color.white;

            RectTransform trt = textObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;

            return btn;
        }

        public void UpdateTimeWarpVisuals()
        {
            if (_bridge == null) _bridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (_bridge == null) return;

            int currentWarp = _bridge.TimeWarp;

            Color activeBg = new Color(0.04f, 0.72f, 0.40f, 0.95f);    // Изумрудно-зеленый неон
            Color inactiveBg = new Color(0.04f, 0.12f, 0.22f, 0.85f);  // Тёмный космос
            Color activeText = Color.white;
            Color inactiveText = new Color(0.65f, 0.82f, 1f, 0.85f);

            // 1. Крупные кнопки в правой панели
            if (btnWarp1xBg != null) btnWarp1xBg.color = currentWarp == 1 ? activeBg : inactiveBg;
            if (btnWarp10xBg != null) btnWarp10xBg.color = currentWarp == 10 ? activeBg : inactiveBg;
            if (btnWarp25xBg != null) btnWarp25xBg.color = currentWarp == 25 ? activeBg : inactiveBg;

            if (btnWarp1xText != null) btnWarp1xText.color = currentWarp == 1 ? activeText : inactiveText;
            if (btnWarp10xText != null) btnWarp10xText.color = currentWarp == 10 ? activeText : inactiveText;
            if (btnWarp25xText != null) btnWarp25xText.color = currentWarp == 25 ? activeText : inactiveText;

            if (timeWarpTitleText != null)
            {
                timeWarpTitleText.text = $"<b><color=#38E0FF>УСКОРЕНИЕ ПОЛЁТА:  {currentWarp}x</color></b>";
            }

            // 2. Мини-кнопки в верхнем правом виджете масштаба
            if (btnTopWarp1xBg != null) btnTopWarp1xBg.color = currentWarp == 1 ? activeBg : inactiveBg;
            if (btnTopWarp10xBg != null) btnTopWarp10xBg.color = currentWarp == 10 ? activeBg : inactiveBg;
            if (btnTopWarp25xBg != null) btnTopWarp25xBg.color = currentWarp == 25 ? activeBg : inactiveBg;

            if (btnTopWarp1xText != null) btnTopWarp1xText.color = currentWarp == 1 ? activeText : inactiveText;
            if (btnTopWarp10xText != null) btnTopWarp10xText.color = currentWarp == 10 ? activeText : inactiveText;
            if (btnTopWarp25xText != null) btnTopWarp25xText.color = currentWarp == 25 ? activeText : inactiveText;

            // 3. Бейдж ускорения и аэротермодинамика в верхней плашке заголовка
            if (topBar != null)
            {
                TMP_Text titleTxt = topBar.GetComponentInChildren<TMP_Text>();
                if (titleTxt != null)
                {
                    string warpSuffix = currentWarp > 1 ? $"  <color=#00FFAA>[{currentWarp}x]</color>" : "";
                    if (_bridge.State != null)
                    {
                        var st = _bridge.State;
                        double missErr = System.Math.Abs(st.PredictedImpactX - RocketParameters.PadB_X);
                        string impactHex = missErr <= RocketParameters.BargeTargetRadius
                            ? "#00FF88"
                            : (missErr <= 250.0 ? "#FFD166" : "#FF6B6B");

                        string aeroLine = $"\n<size=11.5><color=#9FD8FF>ФАЗА: {st.FlightPhase}  |  M {st.MachNumber:F2}  |  Q {st.DynamicPressure / 1000.0:F1} кПа  |  TPS {st.SkinTemperature:F0}°C</color></size>";
                        string predLine = $"\n<size=11.0><color={impactHex}>ПРОГНОЗ ПОСАДКИ: {missErr:F1} м от B</color><color=#B8D4E8>  |  ВЕТЕР {st.WindSpeedX:F1} м/с  |  ШТОК ОПОР {st.LegStroke * 100.0:F1} см</color></size>";
                        titleTxt.text = "Суборбитальный симулятор" + warpSuffix + aeroLine + predLine;
                    }
                    else
                    {
                        titleTxt.text = "Суборбитальный симулятор" + warpSuffix;
                    }
                }
            }
        }

        public void SetTimeWarp(int warp)
        {
            if (_bridge == null) _bridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (_bridge != null)
            {
                _bridge.TimeWarp = warp;
            }
            UpdateTimeWarpVisuals();
        }

        public void CycleTimeWarp(bool forward)
        {
            if (_bridge == null) _bridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (_bridge == null) return;

            int current = _bridge.TimeWarp;
            int next = current;
            if (forward)
            {
                if (current < 10) next = 10;
                else if (current < 25) next = 25;
                else next = 25;
            }
            else
            {
                if (current > 10) next = 10;
                else if (current > 1) next = 1;
                else next = 1;
            }

            SetTimeWarp(next);
        }

        /// <summary>
        /// Создает красивую кнопку запуска ракеты под панелью автопилота.
        /// </summary>
        public void SetupLaunchButton()
        {
            if (btnLaunch != null || rightPanel == null) return;

            Transform modePanel = rightPanel.Find("ControlModePanel");
            Transform parent = modePanel != null ? modePanel : rightPanel;

            GameObject launchObj = new GameObject("Btn_LaunchRocket", typeof(RectTransform), typeof(Image), typeof(Button));
            launchObj.transform.SetParent(parent, false);

            RectTransform rt = launchObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(340f, 44f);

            if (modePanel != null)
            {
                // Настраиваем размер и позицию в панели режимов
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -52f);

                // Позиционируем AutoPilotText и ManualText красиво сверху
                Transform autoTf = modePanel.Find("AutoPilotText");
                if (autoTf != null)
                {
                    RectTransform aRt = autoTf.GetComponent<RectTransform>();
                    if (aRt != null)
                    {
                        aRt.sizeDelta = new Vector2(340f, 38f);
                        aRt.anchoredPosition = new Vector2(0f, 50f);
                    }
                }
                Transform manTf = modePanel.Find("ManualText");
                if (manTf != null)
                {
                    RectTransform mRt = manTf.GetComponent<RectTransform>();
                    if (mRt != null)
                    {
                        mRt.sizeDelta = new Vector2(340f, 38f);
                        mRt.anchoredPosition = new Vector2(0f, 4f);
                    }
                }
            }
            else
            {
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, -60f);
            }

            launchBtnBg = launchObj.GetComponent<Image>();
            launchBtnBg.color = new Color(0.05f, 0.72f, 0.38f, 0.95f);

            btnLaunch = launchObj.GetComponent<Button>();
            btnLaunch.navigation = new Navigation { mode = Navigation.Mode.None };
            btnLaunch.targetGraphic = launchBtnBg;
            btnLaunch.onClick.AddListener(OnLaunchButtonClicked);

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(launchObj.transform, false);
            launchBtnText = textObj.GetComponent<TextMeshProUGUI>();
            launchBtnText.text = "СТАРТ РАКЕТЫ (ПРОБЕЛ)";
            launchBtnText.fontSize = 14f;
            launchBtnText.fontStyle = FontStyles.Bold;
            launchBtnText.alignment = TextAlignmentOptions.Center;
            launchBtnText.color = Color.white;

            RectTransform trt = textObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;
        }

        private void OnLaunchButtonClicked()
        {
            if (_bridge == null) _bridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (_bridge != null)
            {
                if (!_bridge.IsSimulationActive)
                {
                    _bridge.StartSimulation();
                    if (!_bridge.IsAutopilotEnabled && _bridge.ManualThrottle < 0.5f)
                    {
                        _bridge.ManualThrottle = 1.0f;
                    }
                }
                else
                {
                    _bridge.ToggleSimulation();
                }
                UpdateLaunchButtonState();
            }
        }

        private void UpdateLaunchButtonState()
        {
            if (launchBtnText == null || launchBtnBg == null) return;
            if (_bridge == null) _bridge = FindAnyObjectByType<RocketPhysicsBridge>();

            if (_bridge != null)
            {
                if (!_bridge.IsSimulationActive)
                {
                    bool onPad = _bridge.State == null || !_bridge.State.HasLiftoff;
                    if (onPad)
                    {
                        launchBtnText.text = "СТАРТ РАКЕТЫ (ПРОБЕЛ)";
                        launchBtnBg.color = new Color(0.04f, 0.72f, 0.40f, 0.95f); // Изумрудный неон
                    }
                    else
                    {
                        launchBtnText.text = "ПРОДОЛЖИТЬ (ПРОБЕЛ)";
                        launchBtnBg.color = new Color(0.95f, 0.65f, 0.12f, 0.95f); // Янтарный
                    }
                }
                else
                {
                    launchBtnText.text = "ПАУЗА ПОЛЕТА (ESC)";
                    launchBtnBg.color = new Color(0.05f, 0.22f, 0.45f, 0.85f); // Аэрокосмический синий
                }
            }
        }

        private Button CreateMiniButton(Transform parent, string label, UnityEngine.Events.UnityAction action, float width)
        {
            GameObject btnObj = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 28f);

            Image img = btnObj.GetComponent<Image>();
            img.color = new Color(0.05f, 0.15f, 0.28f, 0.85f);

            Button btn = btnObj.GetComponent<Button>();
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.08f, 0.25f, 0.45f, 0.9f);
            cb.highlightedColor = new Color(0.15f, 0.5f, 0.85f, 1f);
            cb.pressedColor = new Color(0f, 0.8f, 1f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(action);

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 14f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            RectTransform trt = textObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;

            return btn;
        }

        /// <summary>
        /// Отключает автоматическую навигацию клавиатуры на всех кнопках Canvas, чтобы пробел не приближал интерфейс.
        /// </summary>
        public void DisableAllButtonNavigation()
        {
            foreach (var btn in GetComponentsInChildren<Button>(true))
            {
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
            }
        }

        public void ApplyScale(float scale)
        {
            hudScale = Mathf.Clamp(scale, 0.4f, 1.3f);
            Vector3 sVector = Vector3.one * hudScale;

            if (leftPanel != null) leftPanel.localScale = sVector;
            if (rightPanel != null) rightPanel.localScale = sVector;
            
            // Авиагоризонт в нижнем левом углу пропорционален и компактен
            if (centerPanel != null) centerPanel.localScale = Vector3.one * (hudScale * 0.65f);

            UpdateScaleText();
            PlayerPrefs.SetFloat(PrefsScaleKey, hudScale);
        }

        public void AdjustScale(float delta)
        {
            ApplyScale(hudScale + delta);
        }

        public void SetScale(float newScale)
        {
            ApplyScale(newScale);
        }

        public void ToggleHorizon()
        {
            showHorizon = !showHorizon;
            if (centerPanel != null)
            {
                centerPanel.gameObject.SetActive(showHorizon);
            }
        }

        public void ToggleMissionUI()
        {
            if (missionUI != null)
            {
                missionUI.SetActive(!missionUI.activeSelf);
            }
        }

        private void UpdateScaleText()
        {
            if (scaleText != null)
            {
                scaleText.text = $"HUD: {Mathf.RoundToInt(hudScale * 100f)}%";
            }
        }
    }
}
