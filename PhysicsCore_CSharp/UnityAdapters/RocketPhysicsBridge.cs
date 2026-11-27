using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSTU.VTVL.UnityAdapters
{
    using DSTU.VTVL.PhysicsCore;
    using DSTU.VTVL.Guidance;

    /// <summary>
    /// Выбор численного метода интегрирования.
    /// </summary>
    public enum IntegratorType
    {
        RungeKutta4,
        EulerExplicit
    }

    /// <summary>
    /// Мост между физико-математическим ядром (ОДУ Коши) и графическим движком Unity.
    /// Вычисляет движение ракеты VTVL-30 в FixedUpdate без PhysX / Rigidbody.
    /// Поддерживает ручное управление, отрисовку 3D-траектории и реалистичные визуальные эффекты.
    /// </summary>
    public class RocketPhysicsBridge : MonoBehaviour
    {
        [Header("Настройки численного решателя")]
        [Tooltip("Выбор численного интегратора: RK4 (точность O(dt^4)) или Euler (1-й порядок)")]
        public IntegratorType Integrator = IntegratorType.RungeKutta4;

        [Tooltip("Фиксированный шаг физического времени (с)")]
        [Range(0.001f, 0.05f)]
        public float SimulationFixedDt = 0.01f;

        [Tooltip("Множитель ускорения времени (Time Warp: 1x, 10x, 25x)")]
        [Range(1, 25)]
        public int TimeWarp = 1;

        [Header("Режим управления")]
        public bool IsAutopilotEnabled = true;

        [Range(0f, 1f)]
        public float ManualThrottle = 0f;

        [Range(0f, 180f)]
        public float ManualPitchDegrees = 90f;

        [Range(-180f, 180f)]
        public float ManualYawDegrees = 0f;

        /// <summary>Событие перегенерации случайной цели / рельефа мира</summary>
        public event Action OnMissionReset;

        [Header("Визуализация 3D Траектории")]
        public bool ShowTrajectory = true;
        public LineRenderer TrajectoryLine;
        private List<Vector3> _trajectoryPoints = new List<Vector3>();
        private float _lastTrajectoryRecordTime = 0f;

        [Header("Визуальное смещение 3D-модели")]
        [Tooltip("Вертикальное смещение от центра 3D-модели ракеты до башмаков посадочных опор (м)")]
        public float VisualVerticalOffset = 24.7f;

        [Header("Визуальные эффекты (VFX)")]
        public Transform EngineNozzle;
        public ParticleSystem MainEnginePlume;
        public ParticleSystem LandingSteamPlume;
        public ParticleSystem ReentryPlasmaGlow;
        public ParticleSystem LeftRcsPlume;
        public ParticleSystem RightRcsPlume;
        public GameObject GridFinsModel;
        public AudioSource EngineAudio;

        // Внутреннее математическое состояние
        public RocketState State { get; private set; }
        public AutopilotGNC Autopilot { get; private set; }

        private bool _isSimulationActive = false;
        private bool _touchdownEvaluated = false;
        private bool _hasVisualsController = false;

        public void EnsureInitialized()
        {
            if (State == null) State = new RocketState();
            if (Autopilot == null) Autopilot = new AutopilotGNC();
            _hasVisualsController = GetComponent("RocketVisualsController") != null;
        }

        private void Awake()
        {
            EnsureInitialized();
            if (RocketParameters.TargetPadY <= 0.0)
            {
                RocketParameters.GenerateRandomMission();
            }
            Time.fixedDeltaTime = SimulationFixedDt;
        }

        private void OnEnable()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            EnsureInitialized();
            ResetSimulation();
        }

        public void SetDifficulty(SimulationDifficulty difficulty)
        {
            RocketParameters.ActiveDifficulty = difficulty;
        }

        public void GenerateRandomMission(int? customSeed = null)
        {
            RocketParameters.GenerateRandomMission(customSeed);
            ResetSimulation();
            OnMissionReset?.Invoke();
        }

        public bool IsSimulationActive => _isSimulationActive;

        private void Update()
        {
            // Старт / Запуск по клавише ПРОБЕЛ
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (!_isSimulationActive)
                {
                    StartSimulation();
                    if (!IsAutopilotEnabled && ManualThrottle < 0.5f)
                    {
                        ManualThrottle = 1.0f;
                    }
                    Debug.Log($"[SIM] Запуск симуляции по клавише ПРОБЕЛ! Режим: {(IsAutopilotEnabled ? "АВТОПИЛОТ" : "РУЧНОЕ УПРАВЛЕНИЕ")}");
                }
                else
                {
                    // В ручном режиме пробел даёт 100% форсаж тяги
                    if (!IsAutopilotEnabled)
                    {
                        ManualThrottle = 1.0f;
                    }
                }
            }

            // Переключение автопилота по TAB
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                IsAutopilotEnabled = !IsAutopilotEnabled;
                Debug.Log($"[GNC] Режим переключен: {(IsAutopilotEnabled ? "АВТОПИЛОТ" : "РУЧНОЕ УПРАВЛЕНИЕ")}");
            }

            if (!IsAutopilotEnabled)
            {
                // Управление тягой W / S (или стрелки вверх / вниз)
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                {
                    if (!_isSimulationActive) StartSimulation();
                    ManualThrottle = Mathf.Clamp01(ManualThrottle + 0.6f * Time.unscaledDeltaTime);
                }
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                {
                    ManualThrottle = Mathf.Clamp01(ManualThrottle - 0.6f * Time.unscaledDeltaTime);
                }

                // Управление тангажом A / D (наклон корпуса влево / вправо)
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                {
                    ManualPitchDegrees = Mathf.Clamp(ManualPitchDegrees + 25f * Time.unscaledDeltaTime, 0f, 180f);
                }
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                {
                    ManualPitchDegrees = Mathf.Clamp(ManualPitchDegrees - 25f * Time.unscaledDeltaTime, 0f, 180f);
                }

                // Управление курсом Q / E (рыскание на азимут цели Pad B)
                if (Input.GetKey(KeyCode.Q))
                {
                    ManualYawDegrees += 35f * Time.unscaledDeltaTime;
                }
                if (Input.GetKey(KeyCode.E))
                {
                    ManualYawDegrees -= 35f * Time.unscaledDeltaTime;
                }

                // Мягкая автостабилизация на сложности Easy при отпущенных клавишах
                if (DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty).ManualAssist &&
                    !Input.GetKey(KeyCode.A) && !Input.GetKey(KeyCode.D) &&
                    !Input.GetKey(KeyCode.LeftArrow) && !Input.GetKey(KeyCode.RightArrow) &&
                    State != null && State.VelY < 0.0 && State.AltitudeAGL < 2500.0)
                {
                    ManualPitchDegrees = Mathf.MoveTowards(ManualPitchDegrees, 90f, 12f * Time.unscaledDeltaTime);
                }

                // Сброс тяги X
                if (Input.GetKeyDown(KeyCode.X)) ManualThrottle = 0.0f;
            }

            // Отклонение сопла в Update() только до старта (в ручном режиме), в полёте расчёт идёт в StepSimulationPhysics
            if (!_isSimulationActive && !IsAutopilotEnabled)
            {
                float targetGimbal = 0f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                    targetGimbal = (float)RocketParameters.TvcMaxGimbalAngleDeg;
                else if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                    targetGimbal = -(float)RocketParameters.TvcMaxGimbalAngleDeg;

                State.GimbalAngleDegrees = Mathf.MoveTowards(
                    (float)State.GimbalAngleDegrees,
                    targetGimbal,
                    (float)RocketParameters.TvcMaxSlewRateDegPerSec * Time.unscaledDeltaTime);
            }

            // Сброс сцены R
            if (Input.GetKeyDown(KeyCode.R)) ResetSimulation();

            // Переключение траектории T
            if (Input.GetKeyDown(KeyCode.T))
            {
                ShowTrajectory = !ShowTrajectory;
                if (TrajectoryLine != null) TrajectoryLine.enabled = ShowTrajectory;
            }

            // Пауза по Escape только во время активного полёта (не запускает ракету на стартовом столе)
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State != null && State.HasLiftoff && !State.IsLanded && !State.IsCrashed && Time.timeScale > 0f)
                {
                    ToggleSimulation();
                }
            }

            // Ускорение времени [ и ] (1x -> 10x -> 25x)
            if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                if (TimeWarp >= 25) TimeWarp = 10;
                else if (TimeWarp >= 10) TimeWarp = 1;
                else TimeWarp = 1;
            }
            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                if (TimeWarp <= 1) TimeWarp = 10;
                else if (TimeWarp <= 10) TimeWarp = 25;
                else TimeWarp = 25;
            }
        }

        /// <summary>
        /// Запуск или возобновление симуляции.
        /// </summary>
        public void StartSimulation()
        {
            _isSimulationActive = true;
        }

        /// <summary>
        /// Приостановка симуляции.
        /// </summary>
        public void PauseSimulation()
        {
            _isSimulationActive = false;
        }

        public void ToggleSimulation()
        {
            _isSimulationActive = !_isSimulationActive;
        }

        /// <summary>
        /// Сброс ракеты на стартовый стол A.
        /// </summary>
        public void ResetSimulation()
        {
            EnsureInitialized();
            _isSimulationActive = false;
            _touchdownEvaluated = false;
            Time.timeScale = 1f;
            State.Reset();
            Autopilot.Reset();
            ManualThrottle = 0f;
            ManualPitchDegrees = 90f;
            ManualYawDegrees = (float)(Math.Atan2(RocketParameters.TargetPadZ, RocketParameters.TargetPadX) * 180.0 / Math.PI);
            State.MissionAzimuthRad = (ManualYawDegrees * Math.PI) / 180.0;
            State.Yaw = State.MissionAzimuthRad;
            SyncTransformWithState();
            UpdateVisuals(0.0, 90.0, false, false);

            _trajectoryPoints.Clear();
            if (TrajectoryLine != null)
            {
                TrajectoryLine.positionCount = 0;
            }
            if (TelemetryLogger.Instance != null)
            {
                TelemetryLogger.Instance.ResetLogger();
            }
        }

        private void FixedUpdate()
        {
            EnsureInitialized();
            if (!_isSimulationActive || State.IsLanded || State.IsCrashed)
            {
                return;
            }

            // Выполнение шагов с учётом TimeWarp
            for (int step = 0; step < TimeWarp; step++)
            {
                if (State.IsLanded || State.IsCrashed) break;
                StepSimulationPhysics(SimulationFixedDt);
            }

            // 5. Синхронизация визуального представления в Unity
            SyncTransformWithState();
            UpdateVisuals(State.Throttle, State.PitchDegrees, State.IsRcsActive, State.IsGridFinsActive);

            // 6. Запись 3D-траектории
            if (Time.time - _lastTrajectoryRecordTime > 0.15f)
            {
                _lastTrajectoryRecordTime = Time.time;
                RecordTrajectoryPoint(transform.position);
            }
        }

        /// <summary>
        /// Выполняет один численный шаг физики и систем наведения.
        /// </summary>
        public void StepSimulationPhysics(double dt)
        {
            EnsureInitialized();
            if (State.IsLanded || State.IsCrashed) return;

            // 1. Управление (Автопилот или Ручное)
            double throttleCmd;
            double pitchCmdRad;
            double terrainY = WorldTerrainModel.GetHeightAt(State.PosX, State.PosZ);
            double agl = State.PosY - terrainY;
            State.TerrainHeightUnderRocket = terrainY;
            State.AltitudeAGL = Math.Max(0.0, agl);
            bool isReentry = (State.VelY < 0.0 && agl < 75000.0);

            if (IsAutopilotEnabled)
            {
                var cmd = Autopilot.Update(State, dt);
                throttleCmd = cmd.Throttle;
                pitchCmdRad = State.Pitch;
                ManualThrottle = (float)cmd.Throttle;
                ManualPitchDegrees = (float)(cmd.PitchAngle * 180.0 / Math.PI);
                ManualYawDegrees = (float)State.YawDegrees;
            }
            else
            {
                throttleCmd = ManualThrottle;
                pitchCmdRad = (ManualPitchDegrees * Math.PI) / 180.0;
                double manualYawRad = (ManualYawDegrees * Math.PI) / 180.0;
                State.Pitch = pitchCmdRad;
                State.Yaw = manualYawRad;
                State.MissionAzimuthRad = manualYawRad;
                State.BodyAxisX = Math.Cos(pitchCmdRad) * Math.Cos(manualYawRad);
                State.BodyAxisY = Math.Sin(pitchCmdRad);
                State.BodyAxisZ = Math.Cos(pitchCmdRad) * Math.Sin(manualYawRad);
                State.FlightPhase = "РУЧНОЕ УПРАВЛЕНИЕ";
                if (agl < 180.0 && State.VelY < 0.0)
                    State.LandingGearDeployProgress = Math.Min(1.0, Math.Max(State.LandingGearDeployProgress, (180.0 - agl) / 110.0));
            }

            // Динамика сопла TVC (Gimbal) — единый расчёт в физическом шаге
            float targetGimbal = 0f;
            if (!IsAutopilotEnabled)
            {
                targetGimbal = Mathf.Clamp(90f - ManualPitchDegrees, -(float)RocketParameters.TvcMaxGimbalAngleDeg, (float)RocketParameters.TvcMaxGimbalAngleDeg);
            }
            else
            {
                float pitchErrDeg = (float)(ManualPitchDegrees - State.PitchDegrees);
                float pitchRateDeg = (float)(State.AngularVelPitch * 180.0 / Math.PI);
                targetGimbal = Mathf.Clamp(
                    pitchErrDeg * 0.45f - pitchRateDeg * 1.2f,
                    -(float)RocketParameters.TvcMaxGimbalAngleDeg,
                    (float)RocketParameters.TvcMaxGimbalAngleDeg);
            }
            State.GimbalAngleDegrees = Mathf.MoveTowards((float)State.GimbalAngleDegrees, targetGimbal, (float)RocketParameters.TvcMaxSlewRateDegPerSec * (float)dt);

            // 2. Численное интегрирование ОДУ
            if (Integrator == IntegratorType.RungeKutta4)
            {
                RK4Integrator.Step(State, dt, throttleCmd, pitchCmdRad, isReentry);
            }
            else
            {
                EulerIntegrator.Step(State, dt, throttleCmd, pitchCmdRad, isReentry);
            }

            // 3. Обработка касания локального рельефа / площадки (AGL <= 0) или завершения посадки автопилотом
            double postTerrainY = WorldTerrainModel.GetHeightAt(State.PosX, State.PosZ);
            double postAgl = State.PosY - postTerrainY;
            State.TerrainHeightUnderRocket = postTerrainY;
            State.AltitudeAGL = Math.Max(0.0, postAgl);

            if (postAgl <= 0.0)
            {
                State.PosY = postTerrainY;
                State.AltitudeAGL = 0.0;
                if (!State.HasLiftoff)
                {
                    State.VelY = 0.0;
                    State.VelX = 0.0;
                    State.VelZ = 0.0;
                }
                else if (!_touchdownEvaluated)
                {
                    EvaluateTouchdown();
                }
            }
            else if ((State.IsLanded || State.IsCrashed) && State.HasLiftoff && !_touchdownEvaluated)
            {
                EvaluateTouchdown();
            }

            // 4. Проверка разрушения перегрузкой
            if (State.GForce > RocketParameters.MaxStructuralGForce && State.HasLiftoff)
            {
                State.IsCrashed = true;
                State.CrashReason = $"Разрушение от перегрузки: {State.GForce:F1}G > {RocketParameters.MaxStructuralGForce:F1}G ({DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty).ShortBadge})";
                _isSimulationActive = false;
            }
        }

        private void SyncTransformWithState()
        {
            float groundY = (float)Math.Max(0.0, State.TerrainHeightUnderRocket);
            float visualY = (float)Math.Max(groundY, State.PosY - State.LegStroke) + VisualVerticalOffset;
            transform.position = new Vector3((float)State.PosX, visualY, (float)State.PosZ);

            // Ориентация 3D без закручивания (twist-free): продольная ось корабля = BodyAxis,
            // теплозащитный экран TPS (+Z корпуса) остаётся направлен в плоскость курса миссии (и вниз к Земле в космосе).
            Vector3 noseUp = new Vector3((float)State.BodyAxisX, (float)State.BodyAxisY, (float)State.BodyAxisZ);
            if (noseUp.sqrMagnitude < 0.01f) noseUp = Vector3.up;
            noseUp.Normalize();

            float azRad = (float)State.MissionAzimuthRad;
            Vector3 missionFwd = new Vector3(Mathf.Cos(azRad), 0f, Mathf.Sin(azRad));
            Vector3 missionRight = new Vector3(-missionFwd.z, 0f, missionFwd.x); // Cross(Up, missionFwd) = (sin, 0, -cos) = -(-sin, 0, cos)

            // Хотим bellyForward = Cross(rightDir, noseUp) == Down (0,-1,0) когда noseUp == missionFwd
            Vector3 rightDir = new Vector3(missionFwd.z, 0f, -missionFwd.x);
            Vector3 bellyForward = Vector3.Cross(rightDir, noseUp);
            if (bellyForward.sqrMagnitude < 1e-4f)
            {
                bellyForward = Vector3.Cross(missionFwd, noseUp);
            }
            bellyForward.Normalize();

            transform.rotation = Quaternion.LookRotation(bellyForward, noseUp);
        }

        private void UpdateVisuals(double throttle, double pitchDeg, bool rcsActive, bool gridFinsActive)
        {
            // 0. Качание сопла маршевого двигателя (TVC Gimbal) без лишнего переворота на 180°
            if (EngineNozzle != null)
            {
                EngineNozzle.localRotation = Quaternion.Euler(0f, 0f, (float)State.GimbalAngleDegrees);
            }

            // 1. Пламя основного двигателя (делегируется RocketVisualsController, если он присутствует на объекте)
            if (!_hasVisualsController && MainEnginePlume != null)
            {
                if (throttle > 0.0 && State.Fuel > 0.0)
                {
                    if (!MainEnginePlume.isPlaying) MainEnginePlume.Play();
                    var main = MainEnginePlume.main;
                    main.startSize = (float)(1.0 + throttle * 3.5);
                    main.startSpeed = (float)(15.0 + throttle * 35.0);
                }
                else
                {
                    if (MainEnginePlume.isPlaying) MainEnginePlume.Stop();
                }
            }

            // 2. Пар и пыль от выхлопа у земли при посадке / старте (AGL < 38м)
            if (LandingSteamPlume != null)
            {
                bool nearDeck = (State.AltitudeAGL < 38.0 && throttle > 0.1);
                if (nearDeck && !LandingSteamPlume.isPlaying) LandingSteamPlume.Play();
                else if (!nearDeck && LandingSteamPlume.isPlaying) LandingSteamPlume.Stop();
            }

            // 3. Плазменный ударный след при спуске в атмосфере (делегируется RocketVisualsController, если он присутствует)
            if (!_hasVisualsController && ReentryPlasmaGlow != null)
            {
                double speed = Math.Sqrt(State.VelX * State.VelX + State.VelY * State.VelY);
                bool isReentryGlow = (State.VelY < -100.0 && State.PosY < 65000.0 && State.PosY > 15000.0 && speed > 450.0);
                if (isReentryGlow && !ReentryPlasmaGlow.isPlaying) ReentryPlasmaGlow.Play();
                else if (!isReentryGlow && ReentryPlasmaGlow.isPlaying) ReentryPlasmaGlow.Stop();
            }

            // 4. Маневровые сопла RCS
            if (LeftRcsPlume != null)
            {
                if (rcsActive && !LeftRcsPlume.isPlaying) LeftRcsPlume.Play();
                else if (!rcsActive && LeftRcsPlume.isPlaying) LeftRcsPlume.Stop();
            }
            if (RightRcsPlume != null)
            {
                if (rcsActive && !RightRcsPlume.isPlaying) RightRcsPlume.Play();
                else if (!rcsActive && RightRcsPlume.isPlaying) RightRcsPlume.Stop();
            }

            // 5. Решётчатые рули
            if (GridFinsModel != null)
            {
                GridFinsModel.SetActive(gridFinsActive);
            }

            // 6. Звук двигателя
            if (EngineAudio != null)
            {
                if (throttle > 0.0 && State.Fuel > 0.0)
                {
                    if (!EngineAudio.isPlaying) EngineAudio.Play();
                    EngineAudio.volume = (float)(0.3 + throttle * 0.7);
                    EngineAudio.pitch = (float)(0.8 + throttle * 0.4);
                }
                else
                {
                    if (EngineAudio.isPlaying) EngineAudio.Stop();
                }
            }
        }

        private void RecordTrajectoryPoint(Vector3 pt)
        {
            if (TrajectoryLine == null) return;

            if (_trajectoryPoints.Count == 0 || Vector3.Distance(_trajectoryPoints[_trajectoryPoints.Count - 1], pt) > 15f)
            {
                _trajectoryPoints.Add(pt);
                TrajectoryLine.positionCount = _trajectoryPoints.Count;
                TrajectoryLine.SetPosition(_trajectoryPoints.Count - 1, pt);
            }
        }

        private void EvaluateTouchdown()
        {
            _isSimulationActive = false;
            _touchdownEvaluated = true;

            double vy = Math.Abs(State.VelY);
            double vHoriz = Math.Sqrt(State.VelX * State.VelX + State.VelZ * State.VelZ);
            double pitchError = Math.Abs(State.PitchDegrees - 90.0);
            double dx = State.PosX - RocketParameters.TargetPadX;
            double dz = State.PosZ - RocketParameters.TargetPadZ;
            double distToTargetPad = Math.Sqrt(dx * dx + dz * dz);
            double agl = Math.Max(0.0, State.PosY - WorldTerrainModel.GetHeightAt(State.PosX, State.PosZ));

            var contact = LandingGearContact.Evaluate(
                agl, State.VelY, vHoriz, pitchError, State.Mass,
                RocketParameters.ActiveDifficulty, distToTargetPad, checkDifficultyLimits: true);
            State.LegStroke = contact.Stroke;

            if (contact.IsLanded)
            {
                State.IsLanded = true;
                State.IsCrashed = false;
                Debug.Log($"<color=lime>[ПОСАДКА УСПЕШНА] {contact.Message} | Vy={vy:F2} м/с, Vh={vHoriz:F2} м/с, Тангаж={pitchError:F1}°, До цели={distToTargetPad:F1} м, Топливо={State.Fuel:F0} кг.</color>");
            }
            else
            {
                State.IsLanded = false;
                State.IsCrashed = true;
                State.CrashReason = contact.Message;
                Debug.LogError($"<color=red>[КРУШЕНИЕ] {State.CrashReason}</color>");
            }
        }
    }
}
