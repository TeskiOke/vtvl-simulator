using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using TMPro;
using DSTU.VTVL.HUD;

namespace DSTU.VTVL.EditorTools
{
    /// <summary>
    /// Программный строитель префаба HUD_Canvas.prefab (индустриальная тёмно-графитовая авионика):
    /// - Генерирует 9-slice подложку карточек hud_card_9slice.png (#141518 с 1px рамкой #3A3F47)
    ///   и чистую белую 9-slice подложку кнопок hud_btn_9slice.png (для корректной тонировки без затемнения);
    /// - Автоматически пересобирает устаревшую сцену/префаб при перекомпиляции в открытом Unity Editor;
    /// - Использует крупный читаемый шрифт без неподдерживаемых TMP-глифов.
    /// </summary>
    [InitializeOnLoad]
    public static class HUDPrefabBuilder
    {
        private static TMP_FontAsset _cachedFont;

        // Матовая тёмно-графитовая палитра (Obsidian / Graphite Avionics)
        private static readonly Color ColBackdrop = new Color(0.035f, 0.038f, 0.045f, 0.88f);
        private static readonly Color ColSurface = new Color(0.110f, 0.118f, 0.129f, 0.96f);       // #1C1E21
        private static readonly Color ColBtnIdle = new Color(0.149f, 0.161f, 0.180f, 0.96f);       // #26292E
        private static readonly Color ColBtnDanger = new Color(0.55f, 0.20f, 0.22f, 0.96f);
        private static readonly Color ColNominalGreen = new Color(0.180f, 0.620f, 0.384f, 0.98f);  // #2E9E62
        private static readonly Color ColAccentAmber = new Color(0.851f, 0.608f, 0.149f, 1f);      // #D99B26
        private static readonly Color ColTextPrimary = new Color(0.953f, 0.957f, 0.965f, 1f);      // #F3F4F6
        private static readonly Color ColTextSecondary = new Color(0.706f, 0.729f, 0.761f, 1f);    // #B4BAC2
        private static readonly Color ColTextMuted = new Color(0.604f, 0.627f, 0.651f, 1f);        // #9AA0A6

        static HUDPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
                bool needsRebuild =
                    !File.Exists(Path.Combine(projectRoot, "Assets/Sprites/HUD123/hud_card_9slice.png")) ||
                    !File.Exists(Path.Combine(projectRoot, "Assets/Sprites/HUD123/hud_btn_9slice.png")) ||
                    !File.Exists(Path.Combine(projectRoot, "Assets/Materials/CurvedPlanetHorizon.asset"));
                if (needsRebuild)
                {
                    VTVLSceneBuilder.BuildCompleteFlightScene();
                }
            };
        }

        [MenuItem("VTVL Simulator/Собрать HUD123 Canvas Prefab (Graphite)", false, 3)]
        public static void CreateHUDPrefab()
        {
            const string spritesDir = "Assets/Sprites/HUD123";
            Sprite spSpeed = LoadAsSprite($"{spritesDir}/hud_icon_speed.png");
            Sprite spAlt = LoadAsSprite($"{spritesDir}/hud_icon_altitude.png");
            Sprite spVario = LoadAsSprite($"{spritesDir}/hud_icon_variometer.png");
            Sprite spFuel = LoadAsSprite($"{spritesDir}/hud_icon_fuel.png");
            Sprite spGForce = LoadAsSprite($"{spritesDir}/hud_icon_gforce.png");
            Sprite spAuto = LoadAsSprite($"{spritesDir}/hud_icon_autopilot.png");
            Sprite spHotkeys = LoadAsSprite($"{spritesDir}/hud_icon_hotkeys.png");
            Sprite spCard9 = EnsureCard9SliceSprite();
            Sprite spBtn9 = EnsureButton9SliceSprite();
            Sprite spHorizonFrame = LoadAsSprite($"{spritesDir}/hud_horizon_frame.png");
            Sprite spPointer = LoadAsSprite($"{spritesDir}/hud_horizon_pointer.png");

            _cachedFont = ResolveTmpFont();

            GameObject root = new GameObject("HUD_Canvas");
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();
            HUD123FlightUI ui = root.AddComponent<HUD123FlightUI>();
            ui.HudScale = 1.0f;

            RectTransform scaledRoot = CreateStretchRect("ScaledHudRoot", root.transform);
            ui.ScaledHudRoot = scaledRoot;

            GameObject flightGroup = CreateStretchRect("FlightHudGroup", scaledRoot).gameObject;
            ui.FlightHudGroup = flightGroup;

            // =========================================================================
            // 1. TOP-LEFT STACK: Скорость, Высота, Вариометр (9-slice #141518, крупный текст)
            // =========================================================================
            RectTransform topLeft = CreateAnchoredPanel(
                "TopLeftPanel", flightGroup.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -18f), new Vector2(360f, 300f), Color.clear, null);

            ui.SpeedValueText = BuildMetricCard(topLeft, "SpeedCard", 0f, 92f, "СКОРОСТЬ", "0 м/с", spSpeed, spCard9, out ui.MachValueText, "M 0.00");
            ui.AltitudeValueText = BuildMetricCard(topLeft, "AltitudeCard", -104f, 92f, "ВЫСОТА", "0 м", spAlt, spCard9, out ui.AglValueText, "AGL 0 м");
            ui.VariometerValueText = BuildMetricCard(topLeft, "VariometerCard", -208f, 92f, "ВАРИОМЕТР", "0 м/с", spVario, spCard9, out _, "Вертикальная Vy");

            // =========================================================================
            // 2. TOP-RIGHT STACK: Перегрузка, Топливо, Автопилот (9-slice #141518)
            // =========================================================================
            RectTransform topRight = CreateAnchoredPanel(
                "TopRightPanel", flightGroup.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -18f), new Vector2(360f, 320f), Color.clear, null);

            ui.GForceValueText = BuildMetricCard(topRight, "GForceCard", 0f, 92f, "ПЕРЕГРУЗКА", "1.0 G", spGForce, spCard9, out _, "Лимит конструкции");

            // Карточка топлива
            RectTransform fuelCard = CreateSlicedPanel(
                "FuelCard", topRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -104f), new Vector2(0f, 118f),
                Color.white, spCard9);
            AddIcon(fuelCard, spFuel, new Vector2(16f, -18f), 44f);
            CreateLabel("FuelTitle", fuelCard, new Vector2(72f, -10f), new Vector2(145f, 22f), "ТОПЛИВО", 15f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Left);
            ui.FuelPercentText = CreateLabel("FuelPercent", fuelCard, new Vector2(220f, -8f), new Vector2(124f, 28f), "100 %", 24f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Right);
            ui.FuelMassText = CreateLabel("FuelMass", fuelCard, new Vector2(72f, -40f), new Vector2(145f, 22f), "20 000 кг", 15f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            ui.ThrottleText = CreateLabel("ThrottlePct", fuelCard, new Vector2(214f, -40f), new Vector2(130f, 22f), "ТЯГА 0%", 15f, FontStyles.Bold, ColAccentAmber, TextAlignmentOptions.Right);

            RectTransform barBg = CreateAnchoredPanel("FuelBarBg", fuelCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(-32f, 16f), ColSurface, null);
            RectTransform barFillRect = CreateStretchRect("FuelBarFill", barBg);
            Image barFillImg = barFillRect.gameObject.AddComponent<Image>();
            barFillImg.sprite = CreateSolidWhiteSprite();
            barFillImg.color = ColNominalGreen;
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFillImg.fillAmount = 1f;
            ui.FuelBarFill = barFillImg;

            // Кликабельная карточка Автопилота
            RectTransform autoCard = CreateSlicedPanel(
                "AutopilotCard", topRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -234f), new Vector2(0f, 86f),
                Color.white, spCard9);
            Button autoBtn = autoCard.gameObject.AddComponent<Button>();
            autoBtn.targetGraphic = autoCard.GetComponent<Image>();
            ui.AutopilotToggleBtn = autoBtn;
            AddIcon(autoCard, spAuto, new Vector2(16f, -21f), 44f);
            CreateLabel("AutoTitle", autoCard, new Vector2(72f, -12f), new Vector2(220f, 22f), "АВТОПИЛОТ [TAB]", 15f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Left);
            ui.AutopilotStatusText = CreateLabel("AutoStatus", autoCard, new Vector2(72f, -40f), new Vector2(260f, 32f), "ВКЛ [GNC]", 23f, FontStyles.Bold, ColNominalGreen, TextAlignmentOptions.Left);

            // =========================================================================
            // 3. TOP-CENTER BAR: Фаза, Сложность, Цель Pad B, Ветер и Drag
            // =========================================================================
            RectTransform topBar = CreateSlicedPanel(
                "TopCenterTelemetryBar", flightGroup.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(940f, 146f),
                Color.white, spCard9);

            ui.TopHeaderPhaseText = CreateLabel("PhaseText", topBar, new Vector2(20f, -10f), new Vector2(760f, 28f), "СТАРТОВЫЙ СТОЛ A", 21f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            ui.DifficultyBadgeText = CreateLabel("DiffBadge", topBar, new Vector2(786f, -12f), new Vector2(134f, 26f), "NORMAL", 16f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Right);

            ui.TopHeaderTargetText = CreateLabel("TargetPadBText", topBar, new Vector2(20f, -42f), new Vector2(900f, 24f), "ЦЕЛЬ PAD B: --", 15.5f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            ui.TopHeaderWindAeroText = CreateLabel("WindAeroText", topBar, new Vector2(20f, -70f), new Vector2(900f, 24f), "ВЕТЕР: -- | DRAG: --", 15f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);

            ui.WarpButtonBgs = new Image[3];
            ui.Warp1xBtn = BuildMiniButton(topBar, "BtnWarp1x", new Vector2(20f, -102f), new Vector2(64f, 32f), "1x", spBtn9, out ui.WarpButtonBgs[0]);
            ui.Warp10xBtn = BuildMiniButton(topBar, "BtnWarp10x", new Vector2(90f, -102f), new Vector2(64f, 32f), "10x", spBtn9, out ui.WarpButtonBgs[1]);
            ui.Warp25xBtn = BuildMiniButton(topBar, "BtnWarp25x", new Vector2(160f, -102f), new Vector2(64f, 32f), "25x", spBtn9, out ui.WarpButtonBgs[2]);

            ui.CameraButtons = new Button[6];
            string[] camLabels = { "1:Орбита", "2:Профиль", "3:Pad A", "4:Pad B", "5:Борт", "6:Сопла" };
            for (int c = 0; c < 6; c++)
            {
                ui.CameraButtons[c] = BuildMiniButton(topBar, $"BtnCam{c + 1}", new Vector2(244f + c * 114f, -102f), new Vector2(106f, 32f), camLabels[c], spBtn9, out _);
            }

            // =========================================================================
            // 4. BOTTOM-LEFT: Рабочий Авиагоризонт строго внутри кольца
            // =========================================================================
            RectTransform horizonRoot = CreateAnchoredPanel(
                "HorizonRoot", flightGroup.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 20f), new Vector2(272f, 312f), Color.clear, null);
            ui.HorizonRoot = horizonRoot.gameObject;

            RectTransform maskObj = CreateAnchoredPanel(
                "HorizonMask", horizonRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -130f), new Vector2(194f, 194f),
                Color.white, CreateCircleMaskSprite());
            Mask maskComp = maskObj.gameObject.AddComponent<Mask>();
            maskComp.showMaskGraphic = false;

            RectTransform skyEarth = CreateAnchoredPanel(
                "SkyEarthBackground", maskObj,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(400f, 560f), Color.clear, null);
            ui.HorizonSkyEarth = skyEarth;

            CreateAnchoredPanel("SkyHalf", skyEarth, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(400f, 280f), new Color(0.227f, 0.329f, 0.431f, 0.96f), null); // #3A546E
            CreateAnchoredPanel("EarthHalf", skyEarth, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(400f, 280f), new Color(0.353f, 0.259f, 0.169f, 0.96f), null); // #5A422B
            CreateAnchoredPanel("HorizonLine", skyEarth, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(380f, 2f), ColTextPrimary, null);

            for (int deg = -30; deg <= 30; deg += 10)
            {
                if (deg == 0) continue;
                float yPos = deg * 2.8f;
                CreateAnchoredPanel($"Tick_{deg}", skyEarth, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, yPos), new Vector2(Mathf.Abs(deg) % 20 == 0 ? 68f : 40f, 1.5f), new Color(0.95f, 0.96f, 0.97f, 0.78f), null);
            }

            RectTransform frameObj = CreateAnchoredPanel(
                "HorizonFrame", horizonRoot,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -130f), new Vector2(250f, 250f), Color.white, spHorizonFrame);
            frameObj.GetComponent<Image>().raycastTarget = false;

            CreateAnchoredPanel("AircraftPointer", frameObj, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(62f, 22f), ColAccentAmber, spPointer);

            ui.PitchIndicatorLine = CreateAnchoredPanel(
                "PitchIndicatorLine", frameObj,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(18f, 4f), ColNominalGreen, null);

            RectTransform attPill = CreateSlicedPanel(
                "AttitudePill", horizonRoot,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f), new Vector2(264f, 34f), Color.white, spCard9);
            ui.HorizonAttitudeText = CreateLabel("AttitudeReadout", attPill, new Vector2(6f, -4f), new Vector2(252f, 26f),
                "ТАНГАЖ 90.0° | КУРС 0°", 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);

            // =========================================================================
            // 5. BOTTOM-RIGHT: Чистая карточка клавиш (2 столбца) + 3 кнопки действий
            // =========================================================================
            RectTransform botRight = CreateAnchoredPanel(
                "BottomRightPanel", flightGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-20f, 20f), new Vector2(430f, 250f), Color.clear, null);

            RectTransform hotkeysCard = CreateSlicedPanel(
                "HotkeysCard", botRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 188f), Color.white, spCard9);

            AddIcon(hotkeysCard, spHotkeys, new Vector2(16f, -12f), 32f);
            CreateLabel("HotkeysTitle", hotkeysCard, new Vector2(56f, -14f), new Vector2(350f, 24f), "УПРАВЛЕНИЕ И КЛАВИШИ", 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);

            CreateLabel("HotkeysColLeft", hotkeysCard, new Vector2(16f, -46f), new Vector2(202f, 134f),
                "<color=#2E9E62>Space</color>  Старт / Форсаж\n" +
                "<color=#D99B26>W / S</color>  Тяга +/-\n" +
                "<color=#D99B26>A / D</color>  Тангаж\n" +
                "<color=#F3F4F6>1..6</color>   Камеры (ПКМ)\n" +
                "<color=#F3F4F6>H</color>      Горизонт",
                14.5f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.TopLeft);

            CreateLabel("HotkeysColRight", hotkeysCard, new Vector2(222f, -46f), new Vector2(194f, 134f),
                "<color=#2E9E62>Tab</color>    Автопилот\n" +
                "<color=#D99B26>X</color>      Отсечка\n" +
                "<color=#D99B26>Q / E</color>  Курс (Yaw)\n" +
                "<color=#F3F4F6>[ / ]</color>  TimeWarp\n" +
                "<color=#F3F4F6>R / Esc</color> Сброс/Пауза",
                14.5f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.TopLeft);

            ui.QuickLaunchBtn = BuildActionButton(botRight, "BtnQuickLaunch", new Vector2(0f, -200f), new Vector2(134f, 48f), "СТАРТ", ColNominalGreen, spBtn9, 15.5f);
            ui.QuickNewTargetBtn = BuildActionButton(botRight, "BtnQuickNewTarget", new Vector2(144f, -200f), new Vector2(144f, 48f), "ЦЕЛЬ B", ColBtnIdle, spBtn9, 15.5f);
            ui.QuickPauseBtn = BuildActionButton(botRight, "BtnQuickPause", new Vector2(298f, -200f), new Vector2(132f, 48f), "МЕНЮ", ColSurface, spBtn9, 15.5f);

            // =========================================================================
            // 6. 3D-МАРКЕР ЦЕЛИ PAD B НА ЭКРАНЕ
            // =========================================================================
            RectTransform reticle = CreateSlicedPanel(
                "PadB_Reticle", flightGroup.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(154f, 58f), Color.white, spCard9);
            ui.PadBReticle = reticle;
            ui.PadBReticleText = CreateLabel("ReticleText", reticle, new Vector2(6f, -5f), new Vector2(142f, 48f), "[B] PAD B\n0 км", 15f, FontStyles.Bold, ColAccentAmber, TextAlignmentOptions.Center);
            reticle.gameObject.SetActive(false);

            // =========================================================================
            // 7-9. МЕНЮ (Главное, Пауза, Итоги)
            // =========================================================================
            BuildMainMenu(root.transform, ui, spCard9, spBtn9);
            BuildPauseMenu(root.transform, ui, spCard9, spBtn9);
            BuildResultMenu(root.transform, ui, spCard9, spBtn9);

            ui.DisableButtonKeyboardNavigation();

            const string prefabDir = "Assets/Prefabs";
            if (!Directory.Exists(prefabDir)) Directory.CreateDirectory(prefabDir);
            const string prefabPath = "Assets/Prefabs/HUD_Canvas.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[OK] Matte Graphite HUD123 Canvas Prefab created: {prefabPath}");
        }

        private static void BuildMainMenu(Transform parent, HUD123FlightUI ui, Sprite spCard9, Sprite spBtn9)
        {
            RectTransform backdrop = CreateStretchRect("MainMenuPanel", parent);
            backdrop.gameObject.AddComponent<Image>().color = ColBackdrop;
            ui.MainMenuPanel = backdrop.gameObject;

            RectTransform card = CreateSlicedPanel(
                "MainCard", backdrop,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 670f), Color.white, spCard9);

            CreateLabel("Title", card, new Vector2(36f, -26f), new Vector2(888f, 42f), "VTVL-ORBITAL // КОСМИЧЕСКИЙ СИМУЛЯТОР ПОСАДКИ", 28f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            CreateLabel("Sub", card, new Vector2(36f, -72f), new Vector2(888f, 24f), "Профиль SpaceX Starship / Falcon 9 | Активный 3D-ветер (ИСС-5) | Многобиомная поверхность", 15f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.Left);

            CreateLabel("DiffSection", card, new Vector2(36f, -118f), new Vector2(580f, 24f), "1. ВЫБЕРИТЕ СЛОЖНОСТЬ СИМУЛЯЦИИ (ПО РЕГЛАМЕНТУ)", 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);

            ui.MainDiffButtons = new Button[3];
            ui.MainDiffBgs = new Image[3];
            string[] diffNames = { "ЛЁГКИЙ (EASY)\nВетер 4 м/с | Помощь", "НОРМАЛЬНЫЙ (NORMAL)\nВетер 10 м/с | Штатно", "СЛОЖНЫЙ (HARD)\nВетер 18 м/с | Допуск <= 3°" };
            for (int i = 0; i < 3; i++)
            {
                Button btn = BuildActionButton(card, $"BtnDiff_{(DSTU.VTVL.PhysicsCore.SimulationDifficulty)i}", new Vector2(36f + i * 302f, -150f), new Vector2(284f, 76f), diffNames[i], ColBtnIdle, spBtn9, 15f);
                ui.MainDiffButtons[i] = btn;
                ui.MainDiffBgs[i] = btn.GetComponent<Image>();
            }

            ui.MainDiffDetailsText = CreateLabel("DiffDetails", card, new Vector2(36f, -236f), new Vector2(888f, 52f), "", 14.5f, FontStyles.Normal, ColTextSecondary, TextAlignmentOptions.TopLeft);

            CreateLabel("MissionSection", card, new Vector2(36f, -304f), new Vector2(680f, 24f), "2. ЦЕЛЕВАЯ ПОСАДОЧНАЯ ПЛАТФОРМА PAD B (СЛУЧАЙНАЯ ЧАСТЬ МИРА)", 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            RectTransform briefBox = CreateSlicedPanel("BriefBox", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -336f), new Vector2(888f, 145f), ColSurface, spBtn9);
            ui.MainMissionBriefText = CreateLabel("MissionBrief", briefBox, new Vector2(18f, -14f), new Vector2(852f, 118f), "", 15.5f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.TopLeft);

            ui.MainRegenTargetBtn = BuildActionButton(card, "BtnRegenTarget", new Vector2(36f, -502f), new Vector2(340f, 52f), "НОВАЯ СЛУЧАЙНАЯ ЦЕЛЬ И РЕЛЬЕФ", ColBtnIdle, spBtn9, 15f);

            RectTransform modeBox = CreateSlicedPanel("ModeBox", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(394f, -502f), new Vector2(530f, 52f), ColSurface, spBtn9);
            Button modeBtn = modeBox.gameObject.AddComponent<Button>();
            modeBtn.targetGraphic = modeBox.GetComponent<Image>();
            ui.MainControlToggleBtn = modeBtn;
            ui.MainControlModeText = CreateLabel("ControlModeTxt", modeBox, new Vector2(16f, -10f), new Vector2(498f, 32f), "РЕЖИМ: АВТОПИЛОТ GNC", 16f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);

            ui.MainStartMissionBtn = BuildActionButton(card, "BtnStartMission", new Vector2(36f, -582f), new Vector2(888f, 62f), "ЗАПУСТИТЬ КОСМИЧЕСКУЮ МИССИЮ (SPACE)", ColNominalGreen, spBtn9, 19.5f);
        }

        private static void BuildPauseMenu(Transform parent, HUD123FlightUI ui, Sprite spCard9, Sprite spBtn9)
        {
            RectTransform backdrop = CreateStretchRect("PauseMenuPanel", parent);
            backdrop.gameObject.AddComponent<Image>().color = ColBackdrop;
            ui.PauseMenuPanel = backdrop.gameObject;

            RectTransform card = CreateSlicedPanel(
                "PauseCard", backdrop,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(560f, 510f), Color.white, spCard9);

            CreateLabel("PauseTitle", card, new Vector2(30f, -22f), new Vector2(500f, 40f), "ПАУЗА СИМУЛЯЦИИ", 25f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);

            ui.PauseResumeBtn = BuildActionButton(card, "BtnResume", new Vector2(40f, -80f), new Vector2(480f, 48f), "ПРОДОЛЖИТЬ ПОЛЁТ (ESC)", ColNominalGreen, spBtn9, 16f);
            ui.PauseRestartSameBtn = BuildActionButton(card, "BtnRestartSame", new Vector2(40f, -138f), new Vector2(234f, 46f), "ПОВТОРИТЬ ЦЕЛЬ", ColBtnIdle, spBtn9, 14.5f);
            ui.PauseNewRandomBtn = BuildActionButton(card, "BtnPauseNewRand", new Vector2(286f, -138f), new Vector2(234f, 46f), "НОВАЯ ЦЕЛЬ B", ColBtnIdle, spBtn9, 14.5f);

            CreateLabel("PauseDiffLbl", card, new Vector2(40f, -204f), new Vector2(480f, 24f), "УРОВЕНЬ СЛОЖНОСТИ:", 14.5f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Center);
            ui.PauseDiffButtons = new Button[3];
            ui.PauseDiffBgs = new Image[3];
            string[] names = { "EASY", "NORMAL", "HARD" };
            for (int i = 0; i < 3; i++)
            {
                Button b = BuildActionButton(card, $"BtnPauseDiff_{names[i]}", new Vector2(40f + i * 164f, -234f), new Vector2(152f, 44f), names[i], ColBtnIdle, spBtn9, 14.5f);
                ui.PauseDiffButtons[i] = b;
                ui.PauseDiffBgs[i] = b.GetComponent<Image>();
            }

            ui.PauseScaleLabelText = CreateLabel("ScaleLbl", card, new Vector2(130f, -306f), new Vector2(300f, 28f), "МАСШТАБ HUD: 100%", 15f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            ui.PauseScaleDownBtn = BuildActionButton(card, "BtnScaleDown", new Vector2(60f, -300f), new Vector2(58f, 40f), "-", ColBtnIdle, spBtn9, 20f);
            ui.PauseScaleUpBtn = BuildActionButton(card, "BtnScaleUp", new Vector2(442f, -300f), new Vector2(58f, 40f), "+", ColBtnIdle, spBtn9, 20f);

            ui.PauseMainMenuBtn = BuildActionButton(card, "BtnPauseMainMenu", new Vector2(40f, -430f), new Vector2(480f, 48f), "ВЫЙТИ В ГЛАВНОЕ МЕНЮ", ColBtnDanger, spBtn9, 15.5f);

            backdrop.gameObject.SetActive(false);
        }

        private static void BuildResultMenu(Transform parent, HUD123FlightUI ui, Sprite spCard9, Sprite spBtn9)
        {
            RectTransform backdrop = CreateStretchRect("ResultMenuPanel", parent);
            backdrop.gameObject.AddComponent<Image>().color = ColBackdrop;
            ui.ResultMenuPanel = backdrop.gameObject;

            RectTransform card = CreateSlicedPanel(
                "ResultCard", backdrop,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820f, 540f), Color.white, spCard9);

            ui.ResultTitleText = CreateLabel("ResultTitle", card, new Vector2(30f, -24f), new Vector2(760f, 40f), "ИТОГИ МИССИИ", 26f, FontStyles.Bold, ColNominalGreen, TextAlignmentOptions.Center);
            ui.ResultSubtitleText = CreateLabel("ResultSub", card, new Vector2(30f, -68f), new Vector2(760f, 28f), "", 15.5f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Center);

            RectTransform metricsBox = CreateSlicedPanel("MetricsBox", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -110f), new Vector2(748f, 270f), ColSurface, spBtn9);
            ui.ResultMetricsText = CreateLabel("ResultMetrics", metricsBox, new Vector2(20f, -16f), new Vector2(708f, 238f), "", 16f, FontStyles.Normal, ColTextPrimary, TextAlignmentOptions.TopLeft);

            ui.ResultExportStatusText = CreateLabel("ExportStatus", card, new Vector2(36f, -392f), new Vector2(748f, 24f), "", 14f, FontStyles.Normal, ColNominalGreen, TextAlignmentOptions.Center);

            ui.ResultNewRandomBtn = BuildActionButton(card, "BtnResNewRandom", new Vector2(36f, -432f), new Vector2(242f, 54f), "НОВЫЙ ПОЛЁТ", ColNominalGreen, spBtn9, 15.5f);
            ui.ResultRetrySameBtn = BuildActionButton(card, "BtnResRetry", new Vector2(290f, -432f), new Vector2(180f, 54f), "ПОВТОРИТЬ", ColBtnIdle, spBtn9, 15f);
            ui.ResultExportBtn = BuildActionButton(card, "BtnResExport", new Vector2(482f, -432f), new Vector2(154f, 54f), "CSV / HTML", ColSurface, spBtn9, 15f);
            ui.ResultMainMenuBtn = BuildActionButton(card, "BtnResMain", new Vector2(648f, -432f), new Vector2(136f, 54f), "МЕНЮ", ColBtnDanger, spBtn9, 15f);

            backdrop.gameObject.SetActive(false);
        }

        private static TMP_Text BuildMetricCard(
            Transform parent, string name, float yOffset, float height,
            string title, string initialVal, Sprite icon, Sprite card9Slice,
            out TMP_Text subText, string initialSub)
        {
            RectTransform card = CreateSlicedPanel(
                name, parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yOffset), new Vector2(0f, height),
                Color.white, card9Slice);

            AddIcon(card, icon, new Vector2(16f, -(height - 44f) * 0.5f), 44f);
            CreateLabel($"{name}_Title", card, new Vector2(72f, -10f), new Vector2(272f, 20f), title, 15f, FontStyles.Bold, ColTextSecondary, TextAlignmentOptions.Left);
            TMP_Text val = CreateLabel($"{name}_Val", card, new Vector2(72f, -31f), new Vector2(272f, 34f), initialVal, 28f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Left);
            subText = CreateLabel($"{name}_Sub", card, new Vector2(72f, -66f), new Vector2(272f, 20f), initialSub, 14.5f, FontStyles.Normal, ColTextMuted, TextAlignmentOptions.Left);
            return val;
        }

        private static Button BuildActionButton(Transform parent, string name, Vector2 pos, Vector2 size, string caption, Color bg, Sprite btn9Slice, float fontSize)
        {
            RectTransform rt = CreateSlicedPanel(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, bg, btn9Slice);
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = rt.GetComponent<Image>();
            TMP_Text txt = CreateLabel("Label", rt, Vector2.zero, size, caption, fontSize, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            RectTransform tr = txt.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(6f, 4f);
            tr.offsetMax = new Vector2(-6f, -4f);
            return btn;
        }

        private static Button BuildMiniButton(Transform parent, string name, Vector2 pos, Vector2 size, string caption, Sprite btn9Slice, out Image bgImg)
        {
            RectTransform rt = CreateSlicedPanel(name, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size, ColSurface, btn9Slice);
            bgImg = rt.GetComponent<Image>();
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            TMP_Text txt = CreateLabel("Label", rt, Vector2.zero, size, caption, 14f, FontStyles.Bold, ColTextPrimary, TextAlignmentOptions.Center);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private static void AddIcon(Transform parent, Sprite sprite, Vector2 topLeftPos, float size)
        {
            RectTransform rt = CreateAnchoredPanel("Icon", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, new Vector2(size, size), ColTextPrimary, sprite);
            Image img = rt.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static RectTransform CreateStretchRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static RectTransform CreateSlicedPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            Color tintColor, Sprite slicedSprite)
        {
            RectTransform rt = CreateAnchoredPanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, tintColor, slicedSprite);
            Image img = rt.GetComponent<Image>();
            if (img != null && slicedSprite != null)
            {
                img.type = Image.Type.Sliced;
            }
            return rt;
        }

        private static RectTransform CreateAnchoredPanel(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            Color bgColor, Sprite bgSprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            if (bgColor.a > 0.001f || bgSprite != null)
            {
                Image img = go.AddComponent<Image>();
                img.color = bgColor;
                if (bgSprite != null)
                {
                    img.sprite = bgSprite;
                    img.type = Image.Type.Simple;
                }
            }
            return rt;
        }

        private static TMP_Text CreateLabel(
            string name, Transform parent, Vector2 topLeftPos, Vector2 size,
            string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_cachedFont != null) tmp.font = _cachedFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_FontAsset ResolveTmpFont()
        {
            if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (f != null) return f;
            }
            return Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        private static Sprite LoadAsSprite(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite EnsureCard9SliceSprite()
        {
            return GenerateRounded9SliceSprite(
                "Assets/Sprites/HUD123/hud_card_9slice.png",
                new Color32(20, 21, 24, 238),    // #141518 alpha 238
                new Color32(58, 63, 71, 248));   // #3A3F47 1px hairline
        }

        private static Sprite EnsureButton9SliceSprite()
        {
            return GenerateRounded9SliceSprite(
                "Assets/Sprites/HUD123/hud_btn_9slice.png",
                new Color32(255, 255, 255, 255), // чистый белый для корректного Image.color тинта
                new Color32(230, 234, 240, 255));
        }

        private static Sprite GenerateRounded9SliceSprite(string path, Color32 fill, Color32 border)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskPath = Path.Combine(projectRoot, path);
            string dir = Path.GetDirectoryName(diskPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            const int s = 64;
            const int radius = 6;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] px = new Color32[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int dx = x < radius ? (radius - 1 - x) : (x >= s - radius ? x - (s - radius) : 0);
                    int dy = y < radius ? (radius - 1 - y) : (y >= s - radius ? y - (s - radius) : 0);
                    float cornerDist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool inCornerZone = dx > 0 && dy > 0;

                    if (inCornerZone && cornerDist > radius - 0.35f)
                    {
                        px[y * s + x] = clear;
                    }
                    else if ((inCornerZone && cornerDist >= radius - 1.45f) ||
                             x == 0 || x == s - 1 || y == 0 || y == s - 1)
                    {
                        px[y * s + x] = border;
                    }
                    else
                    {
                        px[y * s + x] = fill;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(diskPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spriteBorder = new Vector4(16f, 16f, 16f, 16f);
                ti.filterMode = FilterMode.Bilinear;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite CreateSolidWhiteSprite()
        {
            const string path = "Assets/Sprites/HUD123/hud_solid_white.png";
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskPath = Path.Combine(projectRoot, path);
            if (!File.Exists(diskPath))
            {
                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color[] px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(diskPath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return LoadAsSprite(path);
        }

        private static Sprite CreateCircleMaskSprite()
        {
            const string path = "Assets/Sprites/HUD123/hud_circle_mask.png";
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskPath = Path.Combine(projectRoot, path);
            if (!File.Exists(diskPath))
            {
                const int s = 128;
                Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                Color[] px = new Color[s * s];
                float c = (s - 1) * 0.5f;
                float r2 = (c - 1f) * (c - 1f);
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        float d2 = (x - c) * (x - c) + (y - c) * (y - c);
                        px[y * s + x] = d2 <= r2 ? Color.white : Color.clear;
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                File.WriteAllBytes(diskPath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return LoadAsSprite(path);
        }
    }
}
