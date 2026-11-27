using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DSTU.VTVL.HUD
{
    using DSTU.VTVL.PhysicsCore;
    using DSTU.VTVL.UnityAdapters;
    using DSTU.VTVL.Visuals;

    /// <summary>
    /// Единый современный контроллер боевого HUD (на базе ассетов Freedom-715/HUD123)
    /// и всех меню симулятора (Главное меню с выбором сложности и случайной целью Pad B,
    /// Меню паузы по Esc и Экран итогов миссии с разбором допусков).
    /// Полностью совместим с Legacy Input Manager и блокирует перехват клавиши Space кнопками UI.
    /// </summary>
    public class HUD123FlightUI : MonoBehaviour
    {
        [Header("Связи с симулятором")]
        public RocketPhysicsBridge PhysicsBridge;
        public WorldTerrainController TerrainController;
        public RocketCameraFollow CameraFollow;
        public TelemetryLogger Telemetry;

        [Header("Корневой Canvas и группы")]
        public RectTransform ScaledHudRoot;
        public GameObject FlightHudGroup;
        public GameObject MainMenuPanel;
        public GameObject PauseMenuPanel;
        public GameObject ResultMenuPanel;

        [Header("HUD123: Верхний левый стек (Скорость, Высота, Вариометр)")]
        public TMP_Text SpeedValueText;
        public TMP_Text MachValueText;
        public TMP_Text AltitudeValueText;
        public TMP_Text AglValueText;
        public TMP_Text VariometerValueText;

        [Header("HUD123: Верхний правый стек (Перегрузка, Топливо, Автопилот)")]
        public TMP_Text GForceValueText;
        public TMP_Text FuelPercentText;
        public TMP_Text FuelMassText;
        public TMP_Text ThrottleText;
        public Image FuelBarFill;
        public TMP_Text AutopilotStatusText;
        public Button AutopilotToggleBtn;

        [Header("HUD123: Авиагоризонт (Bottom-Left)")]
        public GameObject HorizonRoot;
        public RectTransform HorizonSkyEarth;
        public RectTransform PitchIndicatorLine;
        public TMP_Text HorizonAttitudeText;

        [Header("Верхняя телеметрия (Фаза, Pad B, Ветер, Aero, TimeWarp)")]
        public TMP_Text TopHeaderPhaseText;
        public TMP_Text TopHeaderTargetText;
        public TMP_Text TopHeaderWindAeroText;
        public TMP_Text DifficultyBadgeText;
        public Image[] WarpButtonBgs; // 1x, 10x, 25x
        public Button Warp1xBtn;
        public Button Warp10xBtn;
        public Button Warp25xBtn;
        public Button[] CameraButtons; // 1..6

        [Header("Нижний правый блок и быстрые действия")]
        public Button QuickLaunchBtn;
        public Button QuickNewTargetBtn;
        public Button QuickPauseBtn;

        [Header("3D-маркер цели Pad B на экране")]
        public RectTransform PadBReticle;
        public TMP_Text PadBReticleText;

        [Header("Главное меню (Сложность + Случайная цель + Старт)")]
        public Button[] MainDiffButtons; // Easy, Normal, Hard
        public Image[] MainDiffBgs;
        public TMP_Text MainMissionBriefText;
        public TMP_Text MainDiffDetailsText;
        public TMP_Text MainControlModeText;
        public Button MainControlToggleBtn;
        public Button MainRegenTargetBtn;
        public Button MainStartMissionBtn;

        [Header("Меню паузы (Esc)")]
        public Button PauseResumeBtn;
        public Button PauseRestartSameBtn;
        public Button PauseNewRandomBtn;
        public Button[] PauseDiffButtons;
        public Image[] PauseDiffBgs;
        public Button PauseScaleDownBtn;
        public Button PauseScaleUpBtn;
        public TMP_Text PauseScaleLabelText;
        public Button PauseMainMenuBtn;

        [Header("Экран итогов (ResultUI)")]
        public TMP_Text ResultTitleText;
        public TMP_Text ResultSubtitleText;
        public TMP_Text ResultMetricsText;
        public TMP_Text ResultExportStatusText;
        public Button ResultNewRandomBtn;
        public Button ResultRetrySameBtn;
        public Button ResultExportBtn;
        public Button ResultMainMenuBtn;

        [Range(0.55f, 1.25f)]
        public float HudScale = 1.0f;

        private bool _isInMainMenu = true;
        private bool _isPaused = false;
        private bool _resultShown = false;
        private bool _horizonVisible = true;
        private bool _listenersBound = false;
        private float _peakWindSpeed = 0f;
        private float _peakSpeed = 0f;
        private float _peakTempC = 0f;
        private Camera _mainCam;

        private void Awake()
        {
            ResolveSceneDependencies();
            DisableButtonKeyboardNavigation();
            BindButtonEvents();
            HudScale = PlayerPrefs.GetFloat("VTVL_HUD_SCALE_V2", 1.0f);
            ApplyHudScale();
        }

        private void Start()
        {
            ResolveSceneDependencies();
            BindButtonEvents();
            DisableButtonKeyboardNavigation();

            if (PhysicsBridge != null)
            {
                PhysicsBridge.OnMissionReset += HandleMissionReset;
            }

            if (Application.isBatchMode)
            {
                EnterFlightMode(startImmediately: false);
            }
            else
            {
                ShowMainMenu();
            }
        }

        private void OnDestroy()
        {
            if (PhysicsBridge != null)
            {
                PhysicsBridge.OnMissionReset -= HandleMissionReset;
            }
        }

        private void ResolveSceneDependencies()
        {
            if (PhysicsBridge == null) PhysicsBridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (TerrainController == null) TerrainController = FindAnyObjectByType<WorldTerrainController>();
            if (CameraFollow == null) CameraFollow = FindAnyObjectByType<RocketCameraFollow>();
            if (Telemetry == null) Telemetry = FindAnyObjectByType<TelemetryLogger>();
            if (_mainCam == null) _mainCam = Camera.main;
        }

        public void DisableButtonKeyboardNavigation()
        {
            Button[] buttons = GetComponentsInChildren<Button>(true);
            foreach (Button btn in buttons)
            {
                if (btn == null) continue;
                Navigation nav = btn.navigation;
                nav.mode = Navigation.Mode.None;
                btn.navigation = nav;
            }
        }

        private void BindButtonEvents()
        {
            if (_listenersBound) return;
            _listenersBound = true;

            if (AutopilotToggleBtn != null)
                AutopilotToggleBtn.onClick.AddListener(ToggleAutopilot);

            if (Warp1xBtn != null) Warp1xBtn.onClick.AddListener(() => SetTimeWarp(1));
            if (Warp10xBtn != null) Warp10xBtn.onClick.AddListener(() => SetTimeWarp(10));
            if (Warp25xBtn != null) Warp25xBtn.onClick.AddListener(() => SetTimeWarp(25));

            if (CameraButtons != null)
            {
                for (int i = 0; i < CameraButtons.Length; i++)
                {
                    int camIdx = i;
                    if (CameraButtons[i] != null)
                        CameraButtons[i].onClick.AddListener(() => SelectCamera(camIdx));
                }
            }

            if (QuickLaunchBtn != null) QuickLaunchBtn.onClick.AddListener(TriggerLaunchFromHud);
            if (QuickNewTargetBtn != null) QuickNewTargetBtn.onClick.AddListener(RegenerateRandomMission);
            if (QuickPauseBtn != null) QuickPauseBtn.onClick.AddListener(TogglePauseMenu);

            if (MainDiffButtons != null)
            {
                for (int i = 0; i < MainDiffButtons.Length && i < 3; i++)
                {
                    SimulationDifficulty d = (SimulationDifficulty)i;
                    if (MainDiffButtons[i] != null)
                        MainDiffButtons[i].onClick.AddListener(() => SetDifficulty(d));
                }
            }
            if (MainControlToggleBtn != null) MainControlToggleBtn.onClick.AddListener(ToggleAutopilot);
            if (MainRegenTargetBtn != null) MainRegenTargetBtn.onClick.AddListener(RegenerateRandomMission);
            if (MainStartMissionBtn != null) MainStartMissionBtn.onClick.AddListener(() => EnterFlightMode(startImmediately: true));

            if (PauseResumeBtn != null) PauseResumeBtn.onClick.AddListener(() => SetPaused(false));
            if (PauseRestartSameBtn != null) PauseRestartSameBtn.onClick.AddListener(RestartSameTarget);
            if (PauseNewRandomBtn != null) PauseNewRandomBtn.onClick.AddListener(StartNewRandomFlight);
            if (PauseDiffButtons != null)
            {
                for (int i = 0; i < PauseDiffButtons.Length && i < 3; i++)
                {
                    SimulationDifficulty d = (SimulationDifficulty)i;
                    if (PauseDiffButtons[i] != null)
                        PauseDiffButtons[i].onClick.AddListener(() => SetDifficulty(d));
                }
            }
            if (PauseScaleDownBtn != null) PauseScaleDownBtn.onClick.AddListener(() => ChangeHudScale(-0.05f));
            if (PauseScaleUpBtn != null) PauseScaleUpBtn.onClick.AddListener(() => ChangeHudScale(+0.05f));
            if (PauseMainMenuBtn != null) PauseMainMenuBtn.onClick.AddListener(ShowMainMenu);

            if (ResultNewRandomBtn != null) ResultNewRandomBtn.onClick.AddListener(StartNewRandomFlight);
            if (ResultRetrySameBtn != null) ResultRetrySameBtn.onClick.AddListener(RestartSameTarget);
            if (ResultExportBtn != null) ResultExportBtn.onClick.AddListener(ExportTelemetryReport);
            if (ResultMainMenuBtn != null) ResultMainMenuBtn.onClick.AddListener(ShowMainMenu);
        }

        private void HandleMissionReset()
        {
            _resultShown = false;
            _peakWindSpeed = 0f;
            _peakSpeed = 0f;
            _peakTempC = 0f;
            if (ResultMenuPanel != null) ResultMenuPanel.SetActive(false);
            RefreshMenusStaticInfo();
        }

        private void Update()
        {
            ResolveSceneDependencies();

            // Глобальные горячие клавиши UI (H - авиагоризонт, Esc - пауза)
            if (Input.GetKeyDown(KeyCode.H) && !_isInMainMenu)
            {
                _horizonVisible = !_horizonVisible;
                if (HorizonRoot != null) HorizonRoot.SetActive(_horizonVisible);
            }

            if (Input.GetKeyDown(KeyCode.Escape) && !_isInMainMenu && !_resultShown)
            {
                TogglePauseMenu();
            }

            if (PhysicsBridge == null || PhysicsBridge.State == null) return;
            RocketState s = PhysicsBridge.State;

            if ((float)s.TotalWindSpeed > _peakWindSpeed) _peakWindSpeed = (float)s.TotalWindSpeed;
            if ((float)s.TotalVelocity > _peakSpeed) _peakSpeed = (float)s.TotalVelocity;
            if ((float)s.SkinTemperature > _peakTempC) _peakTempC = (float)s.SkinTemperature;

            // Если пользователь нажал Пробел в Главном меню — плавно запускаем миссию
            if (_isInMainMenu && Input.GetKeyDown(KeyCode.Space))
            {
                EnterFlightMode(startImmediately: true);
                return;
            }

            UpdateFlightHudTelemetry(s);
            UpdateTargetReticle(s);

            if (_resultShown && !s.IsLanded && !s.IsCrashed)
            {
                _resultShown = false;
                if (ResultMenuPanel != null) ResultMenuPanel.SetActive(false);
                Time.timeScale = 1f;
            }

            if (!_resultShown && (s.IsLanded || s.IsCrashed) && s.HasLiftoff)
            {
                _resultShown = true;
                ShowResultMenu(s);
            }
        }

        private void UpdateFlightHudTelemetry(RocketState s)
        {
            DifficultyProfile profile = DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty);

            // 1. Top-Left (Speed, Altitude, Variometer)
            float spd = Mathf.Clamp((float)s.TotalVelocity, 0f, 20000f);
            if (SpeedValueText != null) SpeedValueText.text = $"{Mathf.RoundToInt(spd):N0} м/с";
            if (MachValueText != null) MachValueText.text = $"M {s.MachNumber:F2}";

            if (AltitudeValueText != null)
            {
                AltitudeValueText.text = s.PosY >= 10000.0
                    ? $"{s.PosY / 1000.0:F2} км"
                    : $"{Mathf.RoundToInt((float)s.PosY):N0} м";
            }
            if (AglValueText != null)
            {
                AglValueText.text = s.AltitudeAGL >= 10000.0
                    ? $"AGL {s.AltitudeAGL / 1000.0:F2} км"
                    : $"AGL {s.AltitudeAGL:F0} м";
            }

            if (VariometerValueText != null)
            {
                float vy = Mathf.Clamp((float)s.VelY, -2500f, 2500f);
                string sign = vy > 0.5f ? "+" : "";
                VariometerValueText.text = $"{sign}{Mathf.RoundToInt(vy)} м/с";
                VariometerValueText.color = vy < -25f ? new Color(0.851f, 0.608f, 0.149f) : new Color(0.953f, 0.957f, 0.965f);
            }

            // 2. Top-Right (G-Force, Fuel, Autopilot)
            if (GForceValueText != null)
            {
                float gf = (float)s.GForce;
                GForceValueText.text = $"{gf:F1} G";
                if (gf >= profile.MaxGForce * 0.9f)
                    GForceValueText.color = new Color(0.839f, 0.271f, 0.271f);
                else if (gf >= profile.MaxGForce * 0.65f)
                    GForceValueText.color = new Color(0.851f, 0.608f, 0.149f);
                else
                    GForceValueText.color = new Color(0.953f, 0.957f, 0.965f);
            }

            float fuelPct = Mathf.Clamp01((float)(s.Fuel / RocketParameters.PropellantMassInitial));
            if (FuelBarFill != null) FuelBarFill.fillAmount = fuelPct;
            if (FuelPercentText != null) FuelPercentText.text = $"{Mathf.RoundToInt(fuelPct * 100f)} %";
            if (FuelMassText != null) FuelMassText.text = $"{Mathf.RoundToInt((float)s.Fuel):N0} кг";
            if (ThrottleText != null) ThrottleText.text = $"ТЯГА {Mathf.RoundToInt((float)s.Throttle * 100f)}%";

            bool isAuto = PhysicsBridge != null && PhysicsBridge.IsAutopilotEnabled;
            if (AutopilotStatusText != null)
            {
                AutopilotStatusText.text = isAuto ? "ВКЛ [GNC]" : "РУЧНОЙ [MAN]";
                AutopilotStatusText.color = isAuto ? new Color(0.180f, 0.620f, 0.384f) : new Color(0.839f, 0.271f, 0.271f);
            }

            // 3. HUD123 Авиагоризонт (Pitch + Roll/Bank)
            float pitchDev = (float)(s.PitchDegrees - 90.0);
            float clampedPitch = Mathf.Clamp(pitchDev, -35f, 35f);
            float bank = (float)(s.RollDegrees + Mathf.Clamp((float)(s.YawDegrees - s.TargetAzimuthDeg), -30f, 30f) * 0.25f);
            if (HorizonSkyEarth != null)
            {
                HorizonSkyEarth.localRotation = Quaternion.Euler(0f, 0f, -bank);
                HorizonSkyEarth.anchoredPosition = new Vector2(0f, -clampedPitch * 2.8f);
            }
            if (PitchIndicatorLine != null)
            {
                PitchIndicatorLine.anchoredPosition = new Vector2(PitchIndicatorLine.anchoredPosition.x, clampedPitch * 2.0f);
            }
            if (HorizonAttitudeText != null)
            {
                HorizonAttitudeText.text = $"ТАНГАЖ {s.PitchDegrees:F1}° | КУРС {((s.YawDegrees % 360.0) + 360.0) % 360.0:F0}°";
            }

            // 4. Верхняя информационная плашка (Фаза, Координаты Pad B, Ветер и Сопротивление)
            int warp = PhysicsBridge != null ? PhysicsBridge.TimeWarp : 1;
            if (TopHeaderPhaseText != null)
            {
                string warpTag = warp > 1 ? $" <color=#D99B26>[{warp}x]</color>" : "";
                TopHeaderPhaseText.text = $"{s.FlightPhase}{warpTag}";
            }

            if (DifficultyBadgeText != null)
            {
                DifficultyBadgeText.text = profile.ShortBadge;
                DifficultyBadgeText.color = profile.Difficulty == SimulationDifficulty.Easy
                    ? new Color(0.180f, 0.620f, 0.384f)
                    : (profile.Difficulty == SimulationDifficulty.Hard ? new Color(0.839f, 0.271f, 0.271f) : new Color(0.604f, 0.627f, 0.651f));
            }

            if (TopHeaderTargetText != null)
            {
                double tXKm = RocketParameters.TargetPadX / 1000.0;
                double tZKm = RocketParameters.TargetPadZ / 1000.0;
                double distKm = s.TargetDistanceHoriz / 1000.0;
                string distStr = s.TargetDistanceHoriz >= 1500.0 ? $"{distKm:F1} км" : $"{s.TargetDistanceHoriz:F0} м";
                TopHeaderTargetText.text =
                    $"ЦЕЛЬ PAD B: X {tXKm:+0.0;-0.0} км  Z {tZKm:+0.0;-0.0} км  |  H {RocketParameters.TargetPadY:F0} м  |  ДИСТ <color=#2E9E62>{distStr}</color> ({s.TargetAzimuthDeg:F0}°)  |  {RocketParameters.TargetBiomeName}";
            }

            if (TopHeaderWindAeroText != null)
            {
                string dragStr = s.DragForce >= 1000.0 ? $"{s.DragForce / 1000.0:F1} кН" : $"{s.DragForce:F0} Н";
                TopHeaderWindAeroText.text =
                    $"ВЕТЕР <color=#D99B26>{s.TotalWindSpeed:F1} м/с ({s.WindDirectionDeg:F0}°)</color>  |  DRAG {dragStr}  |  Q {s.DynamicPressure / 1000.0:F1} кПа  |  TPS {s.SkinTemperature:F0}°C  |  ОПОРЫ {s.LegStroke * 100.0:F0} см";
            }

            // Подсветка TimeWarp кнопок (активный #2E9E62, неактивный #1C1E21)
            if (WarpButtonBgs != null && WarpButtonBgs.Length >= 3)
            {
                int[] warps = { 1, 10, 25 };
                for (int i = 0; i < 3; i++)
                {
                    if (WarpButtonBgs[i] != null)
                        WarpButtonBgs[i].color = (warp == warps[i]) ? new Color(0.180f, 0.620f, 0.384f, 0.98f) : new Color(0.110f, 0.118f, 0.129f, 0.96f);
                }
            }
        }

        private void UpdateTargetReticle(RocketState s)
        {
            if (PadBReticle == null || _isInMainMenu) return;
            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null || !s.HasLiftoff && s.PosY < 10.0)
            {
                if (PadBReticle.gameObject.activeSelf) PadBReticle.gameObject.SetActive(false);
                return;
            }

            if (!PadBReticle.gameObject.activeSelf) PadBReticle.gameObject.SetActive(true);

            Vector3 worldTarget = new Vector3(
                (float)RocketParameters.TargetPadX,
                (float)RocketParameters.TargetPadY + 25f,
                (float)RocketParameters.TargetPadZ);
            Vector3 sp = _mainCam.WorldToScreenPoint(worldTarget);
            if (sp.z < 0f)
            {
                sp.x = Screen.width - sp.x;
                sp.y = 40f;
            }

            float margin = 48f;
            sp.x = Mathf.Clamp(sp.x, margin, Screen.width - margin);
            sp.y = Mathf.Clamp(sp.y, margin, Screen.height - margin);
            PadBReticle.position = new Vector3(sp.x, sp.y, 0f);

            if (PadBReticleText != null)
            {
                string dist = s.TargetDistanceHoriz >= 1500.0
                    ? $"{s.TargetDistanceHoriz / 1000.0:F1} км"
                    : $"{s.TargetDistanceHoriz:F0} м";
                PadBReticleText.text = $"[B] PAD B\n{dist}";
            }
        }

        // =========================================================
        // УПРАВЛЕНИЕ МЕНЮ И СОСТОЯНИЯМИ
        // =========================================================

        public void ShowMainMenu()
        {
            _isInMainMenu = true;
            _isPaused = false;
            _resultShown = false;
            Time.timeScale = 1f;
            if (PhysicsBridge != null) PhysicsBridge.ResetSimulation();

            if (MainMenuPanel != null) MainMenuPanel.SetActive(true);
            if (PauseMenuPanel != null) PauseMenuPanel.SetActive(false);
            if (ResultMenuPanel != null) ResultMenuPanel.SetActive(false);
            if (FlightHudGroup != null) FlightHudGroup.SetActive(false);
            if (PadBReticle != null) PadBReticle.gameObject.SetActive(false);

            RefreshMenusStaticInfo();
        }

        public void EnterFlightMode(bool startImmediately)
        {
            _isInMainMenu = false;
            _isPaused = false;
            _resultShown = false;
            Time.timeScale = 1f;

            if (MainMenuPanel != null) MainMenuPanel.SetActive(false);
            if (PauseMenuPanel != null) PauseMenuPanel.SetActive(false);
            if (ResultMenuPanel != null) ResultMenuPanel.SetActive(false);
            if (FlightHudGroup != null) FlightHudGroup.SetActive(true);
            if (HorizonRoot != null) HorizonRoot.SetActive(_horizonVisible);

            if (startImmediately && PhysicsBridge != null)
            {
                PhysicsBridge.StartSimulation();
            }
            RefreshMenusStaticInfo();
        }

        public void TogglePauseMenu()
        {
            SetPaused(!_isPaused);
        }

        public void SetPaused(bool paused)
        {
            if (_isInMainMenu || _resultShown) return;
            _isPaused = paused;
            Time.timeScale = _isPaused ? 0f : 1f;
            if (PauseMenuPanel != null) PauseMenuPanel.SetActive(_isPaused);
            RefreshMenusStaticInfo();
        }

        private void ShowResultMenu(RocketState s)
        {
            _isPaused = false;
            Time.timeScale = 0f;
            if (PauseMenuPanel != null) PauseMenuPanel.SetActive(false);
            if (ResultMenuPanel != null) ResultMenuPanel.SetActive(true);

            DifficultyProfile p = DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty);
            double vHoriz = Math.Sqrt(s.VelX * s.VelX + s.VelZ * s.VelZ);
            double tilt = Math.Abs(s.PitchDegrees - 90.0);
            double dx = s.PosX - RocketParameters.TargetPadX;
            double dz = s.PosZ - RocketParameters.TargetPadZ;
            double err = Math.Sqrt(dx * dx + dz * dz);

            if (ResultTitleText != null)
            {
                ResultTitleText.text = s.IsLanded ? "МИССИЯ ВЫПОЛНЕНА: УСПЕШНАЯ ПОСАДКА" : "МИССИЯ ПРОВАЛЕНА: АВАРИЯ";
                ResultTitleText.color = s.IsLanded ? new Color(0.180f, 0.620f, 0.384f) : new Color(0.839f, 0.271f, 0.271f);
            }

            if (ResultSubtitleText != null)
            {
                ResultSubtitleText.text = s.IsLanded
                    ? $"Сложность {p.ShortBadge}  |  Посадка в биоме \"{RocketParameters.TargetBiomeName}\" (Seed #{RocketParameters.MissionSeed})"
                    : $"Сложность {p.ShortBadge}  |  {s.CrashReason}";
            }

            if (ResultMetricsText != null)
            {
                ResultMetricsText.text =
                    $"<b>ДИСТАНЦИЯ ДО ЦЕЛИ PAD B:</b>   {err:F1} м   (допуск {p.MaxPadRadiusM:F0} м)\n" +
                    $"<b>ВЕРТИКАЛЬНАЯ СКОРОСТЬ |Vy|:</b>   {Math.Abs(s.VelY):F2} м/с   (лимит <= {p.MaxVy:F1} м/с)\n" +
                    $"<b>ГОРИЗОНТАЛЬНЫЙ СНОС Vh:</b>   {vHoriz:F2} м/с   (лимит <= {p.MaxVh:F1} м/с)\n" +
                    $"<b>НАКЛОН ПРИ КАСАНИИ:</b>   {tilt:F2}°   (лимит <= {p.MaxTiltDeg:F0}°)\n" +
                    $"<b>ХОД ШТОКА АМОРТИЗАТОРОВ:</b>   {s.LegStroke * 100.0:F1} см / 120.0 см\n" +
                    $"<b>АПОГЕЙ (КОСМОС):</b>   {s.MaxAltitude / 1000.0:F2} км   |   <b>МАКС. СКОРОСТЬ:</b>   {_peakSpeed:F0} м/с\n" +
                    $"<b>ПИК НАГРЕВА TPS:</b>   {_peakTempC:F0}°C   |   <b>ПИКОВЫЙ ВЕТЕР:</b>   {_peakWindSpeed:F1} м/с\n" +
                    $"<b>ОСТАТОК ТОПЛИВА:</b>   {s.Fuel:F0} кг   |   <b>ВРЕМЯ ПОЛЁТА:</b>   {s.Time:F1} с";
            }

            if (ResultExportStatusText != null) ResultExportStatusText.text = "";
        }

        private void RefreshMenusStaticInfo()
        {
            DifficultyProfile p = DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty);
            int dIdx = (int)RocketParameters.ActiveDifficulty;

            Color activeDiffCol = new Color(0.180f, 0.620f, 0.384f, 0.98f);
            Color idleDiffCol = new Color(0.149f, 0.161f, 0.180f, 0.96f);

            if (MainDiffBgs != null)
            {
                for (int i = 0; i < MainDiffBgs.Length; i++)
                    if (MainDiffBgs[i] != null) MainDiffBgs[i].color = (i == dIdx) ? activeDiffCol : idleDiffCol;
            }
            if (PauseDiffBgs != null)
            {
                for (int i = 0; i < PauseDiffBgs.Length; i++)
                    if (PauseDiffBgs[i] != null) PauseDiffBgs[i].color = (i == dIdx) ? activeDiffCol : idleDiffCol;
            }

            if (MainDiffDetailsText != null)
            {
                MainDiffDetailsText.text =
                    $"<b>{p.DisplayName}</b>:  |Vy| <= {p.MaxVy:F1} м/с   |   Vh <= {p.MaxVh:F1} м/с   |   Наклон <= {p.MaxTiltDeg:F0}°   |   Круг Pad B <= {p.MaxPadRadiusM:F0} м\n" +
                    $"Макс. перегрузка <= {p.MaxGForce:F1} G   |   Ветер у земли {p.WindSpeed10m:F0} м/с (порывы +/-{p.WindGustAmp:F1} м/с, струя до {p.JetStreamPeak:F0} м/с)";
            }

            double rangeKm = Math.Sqrt(RocketParameters.TargetPadX * RocketParameters.TargetPadX + RocketParameters.TargetPadZ * RocketParameters.TargetPadZ) / 1000.0;
            double azDeg = (Math.Atan2(RocketParameters.TargetPadZ, RocketParameters.TargetPadX) * 180.0 / Math.PI + 360.0) % 360.0;
            double windDeg = (RocketParameters.WindAzimuthRad * 180.0 / Math.PI + 360.0) % 360.0;

            if (MainMissionBriefText != null)
            {
                MainMissionBriefText.text =
                    $"<b>СЛУЧАЙНЫЙ ПОЛИГОН #{RocketParameters.MissionSeed}:</b>\n" +
                    $"- Старт Pad A: <b>{WorldTerrainModel.GetBiomeNameRu(WorldTerrainModel.PadA_Biome)}</b> (X: 0 м, Z: 0 м, H: 0 м)\n" +
                    $"- Посадка Pad B: <b>{RocketParameters.TargetBiomeName}</b> (X: {RocketParameters.TargetPadX / 1000.0:+0.0;-0.0} км, Z: {RocketParameters.TargetPadZ / 1000.0:+0.0;-0.0} км, Плато: {RocketParameters.TargetPadY:F0} м)\n" +
                    $"- Дальность: <b>{rangeKm:F1} км</b>  |  Азимут: <b>{azDeg:F0}°</b>  |  Ветер: <b>{p.WindSpeed10m:F0} м/с</b> (курс {windDeg:F0}°)";
            }

            if (MainControlModeText != null && PhysicsBridge != null)
            {
                MainControlModeText.text = PhysicsBridge.IsAutopilotEnabled
                    ? "РЕЖИМ: <color=#2E9E62>АВТОПИЛОТ GNC</color>"
                    : "РЕЖИМ: <color=#D99B26>РУЧНОЕ УПРАВЛЕНИЕ (W/S A/D Q/E)</color>";
            }

            if (PauseScaleLabelText != null)
            {
                PauseScaleLabelText.text = $"МАСШТАБ HUD: {Mathf.RoundToInt(HudScale * 100f)}%";
            }
        }

        // =========================================================
        // ОБРАБОТЧИКИ КНОПОК
        // =========================================================

        public void SetDifficulty(SimulationDifficulty diff)
        {
            RocketParameters.ActiveDifficulty = diff;
            if (PhysicsBridge != null) PhysicsBridge.SetDifficulty(diff);
            RefreshMenusStaticInfo();
        }

        public void RegenerateRandomMission()
        {
            if (PhysicsBridge != null)
            {
                PhysicsBridge.GenerateRandomMission();
            }
            else
            {
                RocketParameters.GenerateRandomMission();
                if (TerrainController != null) TerrainController.RebuildTerrainForActiveMission();
            }
            RefreshMenusStaticInfo();
        }

        public void StartNewRandomFlight()
        {
            RegenerateRandomMission();
            EnterFlightMode(startImmediately: true);
        }

        public void RestartSameTarget()
        {
            if (PhysicsBridge != null) PhysicsBridge.ResetSimulation();
            EnterFlightMode(startImmediately: true);
        }

        public void TriggerLaunchFromHud()
        {
            if (_isInMainMenu) EnterFlightMode(startImmediately: true);
            else if (PhysicsBridge != null && !PhysicsBridge.IsSimulationActive) PhysicsBridge.StartSimulation();
        }

        public void ToggleAutopilot()
        {
            if (PhysicsBridge != null)
                PhysicsBridge.IsAutopilotEnabled = !PhysicsBridge.IsAutopilotEnabled;
            RefreshMenusStaticInfo();
        }

        public void SetTimeWarp(int warp)
        {
            if (PhysicsBridge != null) PhysicsBridge.TimeWarp = warp;
        }

        public void SelectCamera(int idx)
        {
            if (CameraFollow != null && idx >= 0 && idx <= 5)
            {
                CameraFollow.ViewMode = (CameraViewMode)idx;
                if (idx == 0) CameraFollow.TargetDistance = 45f;
                if (idx == 1) CameraFollow.TargetDistance = 65f;
            }
        }

        public void ChangeHudScale(float delta)
        {
            HudScale = Mathf.Clamp(HudScale + delta, 0.60f, 1.25f);
            PlayerPrefs.SetFloat("VTVL_HUD_SCALE_V2", HudScale);
            ApplyHudScale();
            RefreshMenusStaticInfo();
        }

        public void ApplyHudScale()
        {
            if (ScaledHudRoot != null)
            {
                ScaledHudRoot.localScale = new Vector3(HudScale, HudScale, 1f);
            }
        }

        public void ExportTelemetryReport()
        {
            if (Telemetry != null && PhysicsBridge != null && PhysicsBridge.State != null)
            {
                Telemetry.ProcessFlightCompletion(PhysicsBridge.State);
                if (ResultExportStatusText != null)
                    ResultExportStatusText.text = $"[OK] Сохранено: FlightReport_VTVL30.csv / .html ({Telemetry.SecondBySecondLog.Count} строк)";
            }
        }
    }
}
