using System;
using UnityEngine;
using DSTU.VTVL.UnityAdapters;
using DSTU.VTVL.PhysicsCore;

namespace DSTU.VTVL.HUD
{
    /// <summary>
    /// Мост интеграции телеметрии (ИТ-1 -> ИТ-2 / ИТ-4).
    /// Передает реальные данные физического ядра (RocketPhysicsBridge, RocketState)
    /// во все компоненты пользовательского интерфейса HUD:
    /// - Приборные шкалы и круговые индикаторы (HUDController)
    /// - Авиагоризонт PFD (ArtificialHorizonController)
    /// - Переключатель автопилота / ручного режима (ControlModeController)
    /// - Параметры космического маршрута A -> C -> B (MissionParametersController)
    /// - Окно итогов полета (ResultUIController)
    /// </summary>
    public class HUDTelemetryBridge : MonoBehaviour
    {
        [Header("Связи с физикой (ИТ-1)")]
        public RocketPhysicsBridge PhysicsBridge;

        [Header("Компоненты HUD (ИТ-2)")]
        public HUDController HUD;
        public ArtificialHorizonController Horizon;
        public ControlModeController ControlMode;
        public ResultUIController ResultUI;
        public MissionParametersController MissionParams;
        public MissionConfirmation MissionConfirm;

        private bool _resultHandled = false;
        private bool _wasAutopilot = true;

        private void Awake()
        {
            FindComponents();
        }

        public void FindComponents()
        {
            if (PhysicsBridge == null)
                PhysicsBridge = FindAnyObjectByType<RocketPhysicsBridge>();

            if (HUD == null)
                HUD = GetComponent<HUDController>() ?? FindAnyObjectByType<HUDController>();

            if (Horizon == null)
                Horizon = FindAnyObjectByType<ArtificialHorizonController>();

            if (ControlMode == null)
                ControlMode = FindAnyObjectByType<ControlModeController>();

            if (ResultUI == null)
                ResultUI = FindAnyObjectByType<ResultUIController>();

            if (MissionParams == null)
                MissionParams = FindAnyObjectByType<MissionParametersController>();

            if (MissionConfirm == null)
                MissionConfirm = FindAnyObjectByType<MissionConfirmation>();
        }

        private void Start()
        {
            FindComponents();

            // Отключаем тестовый генератор случайных синусоид, если есть реальная физика
            if (PhysicsBridge != null)
            {
                var testData = FindAnyObjectByType<HUDTestData>();
                if (testData != null)
                {
                    testData.enabled = false;
                }
            }

            // Заполнение параметров космического маршрута полигона по регламенту КР-1 / КР-3
            if (MissionParams != null)
            {
                if (MissionParams.targetValue != null)
                    MissionParams.targetValue.text = "A (Pad A) → C (Космос >100 км) → B (Баржа ASDS)";
                if (MissionParams.apogeeValue != null)
                    MissionParams.apogeeValue.text = "105.6 км";
                if (MissionParams.flightTimeValue != null)
                    MissionParams.flightTimeValue.text = "442.2 с";
                if (MissionParams.rangeValue != null)
                    MissionParams.rangeValue.text = $"{RocketParameters.PadB_X:N0} м";
            }

            if (ControlMode != null && PhysicsBridge != null)
            {
                ControlMode.SetAutopilotMode(PhysicsBridge.IsAutopilotEnabled);
                _wasAutopilot = PhysicsBridge.IsAutopilotEnabled;
            }
        }

        private void Update()
        {
            if (PhysicsBridge == null || PhysicsBridge.State == null)
            {
                FindComponents();
                if (PhysicsBridge == null || PhysicsBridge.State == null) return;
            }

            var s = PhysicsBridge.State;

            // 1. Подача параметров на шкалы и индикаторы HUD
            if (HUD != null)
            {
                // Скорость в м/с
                HUD.SetSpeed((float)s.TotalVelocity);

                // Высота в метрах
                HUD.SetAltitude((float)s.PosY);

                // Вертикальная скорость Vy (+/- м/с)
                HUD.SetVerticalSpeed((float)s.VelY);

                // Процент запаса топлива (0..100%) и масса в кг
                float fuelPercent = (float)((s.Fuel / RocketParameters.PropellantMassInitial) * 100.0);
                HUD.SetFuel(fuelPercent, (float)s.Fuel);

                // Перегрузка акселерометра в G
                HUD.SetGForce((float)s.GForce);
            }

            // 2. Авиагоризонт PFD (тангаж и крен)
            if (Horizon != null)
            {
                // При 90° тангажа (вертикально вверх) авиагоризонт центрирован на 0°
                float pitchDev = (float)(s.PitchDegrees - 90.0);
                float rollAngle = (float)s.RollDegrees;
                Horizon.SetAttitude(pitchDev, rollAngle);
            }

            // 3. Синхронизация статуса автопилота с клавишей TAB
            if (ControlMode != null)
            {
                // Если пользователь переключил режим в UI
                if (ControlMode.IsAutopilot != _wasAutopilot)
                {
                    _wasAutopilot = ControlMode.IsAutopilot;
                    PhysicsBridge.IsAutopilotEnabled = _wasAutopilot;
                }
                // Если автопилот переключился внешним кодом
                else if (PhysicsBridge.IsAutopilotEnabled != _wasAutopilot)
                {
                    _wasAutopilot = PhysicsBridge.IsAutopilotEnabled;
                    ControlMode.SetAutopilotMode(_wasAutopilot);
                }
            }

            // 4. Сброс состояния экрана результатов при перезапуске симуляции (клавиша R)
            if (_resultHandled && !s.IsLanded && !s.IsCrashed)
            {
                _resultHandled = false;
                Time.timeScale = 1f;
                if (ResultUI != null && ResultUI.resultUI != null)
                {
                    ResultUI.resultUI.SetActive(false);
                }
            }

            // 5. Фиксация победы / крушения на экране результатов
            if (!_resultHandled && ResultUI != null)
            {
                if (s.IsLanded)
                {
                    _resultHandled = true;
                    ResultUI.ShowVictory();
                }
                else if (s.IsCrashed)
                {
                    _resultHandled = true;
                    ResultUI.ShowCrash();
                }
            }
        }
    }
}
