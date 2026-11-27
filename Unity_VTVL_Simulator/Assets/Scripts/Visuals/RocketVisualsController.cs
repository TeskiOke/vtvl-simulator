using System;
using UnityEngine;

namespace DSTU.VTVL.Visuals
{
    using DSTU.VTVL.UnityAdapters;
    using DSTU.VTVL.PhysicsCore;

    /// <summary>
    /// Контроллер кинематографических визуальных эффектов корабля VTVL-Orbital:
    /// - Динамическое отклонение 4 аэродинамических рулей-флэпов (Belly-Flop);
    /// - Вакуумное расширение факела двигателя и диски Маха;
    /// - Огненная плазма гиперзвукового входа;
    /// - Мерцающий динамический свет пламени на корпусе и стартовом столе;
    /// - Газовые сопла ориентации RCS.
    /// </summary>
    public class RocketVisualsController : MonoBehaviour
    {
        [Header("Связь с мостом физики")]
        public RocketPhysicsBridge PhysicsBridge;

        [Header("Аэродинамические закрылки (Body Flaps)")]
        public Transform FlapForwardLeft;
        public Transform FlapForwardRight;
        public Transform FlapAftLeft;
        public Transform FlapAftRight;

        [Header("Системы частиц и пламя")]
        public ParticleSystem MainEnginePlume;
        public ParticleSystem MachDiamondPlume;
        public ParticleSystem ReentryPlasma;
        public ParticleSystem LandingSteam;
        public ParticleSystem RcsThrusterLeft;
        public ParticleSystem RcsThrusterRight;
        public ParticleSystem CryoVentPlume;

        [Header("Посадочные опоры (шасси), ветроуказатели и маяк")]
        public Transform[] LandingLegPivots;
        public Transform[] LandingLegPistons;
        public Transform WindsockPadA;
        public Transform WindsockPadB;
        public GameObject PadBSkyBeacon;

        [Header("Динамический свет двигателя")]
        public Light EnginePointLight;
        public float MaxLightIntensity = 8.5f;

        [Header("Сопло и подвес кардана TVC")]
        public Transform EngineGimbalCluster;

        [Header("PBR-материалы для динамического свечения")]
        public Material HeatShieldTpsMaterial;
        public Material SteelHullMaterial;
        public Material RaptorNozzleMaterial;

        private float _currentFlapAngleForward = 0f;
        private float _currentFlapAngleAft = 0f;
        private float _nozzleHeat = 0f;
        private float _legDeployVisual = 1f;
        private float[] _legAnglesDeg;
        private Vector3[] _pistonBaseLocalPos;

        private void Start()
        {
            EnsurePbrMaterialsInitialized();
            ConfigurePlumeGradients();
            CacheLegTransforms();
        }

        private void CacheLegTransforms()
        {
            if (LandingLegPivots != null && LandingLegPivots.Length > 0)
            {
                _legAnglesDeg = new float[LandingLegPivots.Length];
                for (int i = 0; i < LandingLegPivots.Length; i++)
                {
                    if (LandingLegPivots[i] != null)
                        _legAnglesDeg[i] = Mathf.Atan2(LandingLegPivots[i].localPosition.z, LandingLegPivots[i].localPosition.x) * Mathf.Rad2Deg;
                }
            }
            if (LandingLegPistons != null && LandingLegPistons.Length > 0)
            {
                _pistonBaseLocalPos = new Vector3[LandingLegPistons.Length];
                for (int i = 0; i < LandingLegPistons.Length; i++)
                {
                    if (LandingLegPistons[i] != null)
                        _pistonBaseLocalPos[i] = LandingLegPistons[i].localPosition;
                }
            }
        }

        private void OnDisable()
        {
            if (HeatShieldTpsMaterial != null && HeatShieldTpsMaterial.HasProperty("_EmissionColor"))
                HeatShieldTpsMaterial.SetColor("_EmissionColor", Color.black);
            if (RaptorNozzleMaterial != null && RaptorNozzleMaterial.HasProperty("_EmissionColor"))
                RaptorNozzleMaterial.SetColor("_EmissionColor", Color.black);
        }

        private void Update()
        {
            if (PhysicsBridge == null)
            {
                PhysicsBridge = GetComponent<RocketPhysicsBridge>();
                if (PhysicsBridge == null) return;
            }

            RocketState state = PhysicsBridge.State;
            if (state == null) return;

            UpdateFlapsArticulation(state);
            UpdateLandingGearVisuals(state);
            UpdateEnginePlumeAndLight(state);
            UpdateReentryPlasma(state);
            UpdateRcsThrusters(state);
            UpdateThermalGlowAndNozzleEmission(state);
            UpdateEnvironmentVisuals(state);
        }

        /// <summary>
        /// Управление углами отклонения 4 аэродинамических закрылков-флэпов.
        /// </summary>
        private void UpdateFlapsArticulation(RocketState state)
        {
            float targetAngleForward = 0f;
            float targetAngleAft = 0f;

            string phase = state.FlightPhase ?? "";

            if (phase.Contains("АТМОСФЕРНОЕ ТОРМОЖЕНИЕ") || phase.Contains("BELLY") || phase.Contains("ПЛАНИРОВАНИЕ") || phase.Contains("СПУСК") || phase.Contains("РАЗВОРОТ RCS"))
            {
                // Режим Belly-Flop: закрылки раскрыты на ~65° для балансировки лобового сопротивления
                targetAngleForward = 65f;
                targetAngleAft = 55f;

                // Небольшой тримминг по углу тангажа
                float pitchError = (float)(state.PitchDegrees - 60.0);
                targetAngleForward += pitchError * 0.5f;
                targetAngleAft -= pitchError * 0.5f;
            }
            else if (phase.Contains("ПЕРЕВОРОТ") || phase.Contains("FLIP"))
            {
                // Динамический переворот перед посадкой
                targetAngleForward = 85f;
                targetAngleAft = 20f;
            }
            else if (phase.Contains("ПОСАДКА") || phase.Contains("HOVERSLAM"))
            {
                // Заход на посадку
                targetAngleForward = 30f;
                targetAngleAft = 30f;
            }
            else
            {
                // На активном участке выведения закрылки прижаты к корпусу для минимизации Cx
                targetAngleForward = 5f;
                targetAngleAft = 5f;
            }

            _currentFlapAngleForward = Mathf.Lerp(_currentFlapAngleForward, targetAngleForward, Time.deltaTime * 6f);
            _currentFlapAngleAft = Mathf.Lerp(_currentFlapAngleAft, targetAngleAft, Time.deltaTime * 6f);

            // Применяем вращение к трансфоррмам закрылков
            if (FlapForwardLeft != null) FlapForwardLeft.localRotation = Quaternion.Euler(0f, 0f, _currentFlapAngleForward);
            if (FlapForwardRight != null) FlapForwardRight.localRotation = Quaternion.Euler(0f, 0f, -_currentFlapAngleForward);
            if (FlapAftLeft != null) FlapAftLeft.localRotation = Quaternion.Euler(0f, 0f, _currentFlapAngleAft);
            if (FlapAftRight != null) FlapAftRight.localRotation = Quaternion.Euler(0f, 0f, -_currentFlapAngleAft);
        }

        /// <summary>
        /// Динамика факела: вакуумное расширение струи, диски Маха и пульсирующий свет.
        /// </summary>
        private void UpdateEnginePlumeAndLight(RocketState state)
        {
            float throttle = (float)state.Throttle;
            bool engineFiring = throttle > 0.01f && state.Fuel > 0.1f && !state.IsLanded && !state.IsCrashed;

            float altKm = (float)(state.PosY / 1000.0);

            // 1. Вакуумное расширение струи (при падении атмосферного давления струя расширяется)
            // У земли радиус струи ~1.2м, на высоте 60+ км расширяется до ~4.5м
            float vacuumExpansion = Mathf.Lerp(1.0f, 3.8f, Mathf.Clamp01(altKm / 55f));

            if (MainEnginePlume != null)
            {
                var main = MainEnginePlume.main;
                var emission = MainEnginePlume.emission;
                var shape = MainEnginePlume.shape;

                if (engineFiring)
                {
                    if (!MainEnginePlume.isPlaying) MainEnginePlume.Play();
                    emission.rateOverTime = Mathf.Lerp(80f, 320f, throttle);
                    main.startSize = Mathf.Lerp(2.0f, 4.4f, throttle) * vacuumExpansion;
                    main.startSpeed = Mathf.Lerp(32f, 68f, throttle);
                    shape.angle = Mathf.Lerp(4.5f, 24f, Mathf.Clamp01(altKm / 55f)); // В вакууме струя раскрывается колоколом
                    main.startColor = Color.Lerp(
                        new Color(0.95f, 0.72f, 0.42f, 0.92f),
                        new Color(0.68f, 0.80f, 1.00f, 0.82f),
                        Mathf.Clamp01(altKm / 45f));
                }
                else
                {
                    if (MainEnginePlume.isPlaying) MainEnginePlume.Stop();
                }
            }

            // Диски Маха (Mach Diamonds) видны преимущественно в плотной атмосфере
            if (MachDiamondPlume != null)
            {
                var machMain = MachDiamondPlume.main;
                var machEmission = MachDiamondPlume.emission;
                if (engineFiring && altKm < 35f && throttle > 0.55f)
                {
                    if (!MachDiamondPlume.isPlaying) MachDiamondPlume.Play();
                    machEmission.rateOverTime = Mathf.Lerp(25f, 75f, throttle);
                    machMain.startColor = Color.Lerp(new Color(0.55f, 0.78f, 1f, 0.92f), new Color(1f, 0.92f, 0.74f, 0.98f), throttle);
                }
                else
                {
                    if (MachDiamondPlume.isPlaying) MachDiamondPlume.Stop();
                }
            }

            // 2. Динамический источник света пламени
            if (EnginePointLight != null)
            {
                if (engineFiring)
                {
                    EnginePointLight.enabled = true;
                    // Реалистичное мерцание горения метана (15–20 Гц)
                    float flicker = Mathf.PerlinNoise(Time.time * 22f, 0f) * 0.35f + 0.85f;
                    EnginePointLight.intensity = MaxLightIntensity * throttle * flicker;
                    EnginePointLight.color = Color.Lerp(new Color(1f, 0.55f, 0.15f), new Color(0.4f, 0.75f, 1.0f), Mathf.Clamp01(altKm / 70f));
                }
                else
                {
                    EnginePointLight.enabled = false;
                }
            }

            // 3. Качание сопел (TVC Gimbal)
            if (EngineGimbalCluster != null)
            {
                float gimbalDeg = (float)state.GimbalAngleDegrees;
                EngineGimbalCluster.localRotation = Quaternion.Euler(0f, 0f, gimbalDeg);
            }
        }

        /// <summary>
        /// Плазменный кокон при гиперзвуковом входе в атмосферу.
        /// </summary>
        private void UpdateReentryPlasma(RocketState state)
        {
            if (ReentryPlasma == null) return;

            float altKm = (float)(state.PosY / 1000.0);
            float totalSpeed = (float)state.TotalSpeed;

            // Плазма зажигается при спуске со скоростью > 450 м/с на высотах 15-85 км
            bool isHypersonicReentry = (altKm > 15f && altKm < 85f && state.VelY < -100.0 && totalSpeed > 450f);

            if (isHypersonicReentry)
            {
                if (!ReentryPlasma.isPlaying) ReentryPlasma.Play();

                var main = ReentryPlasma.main;
                var emission = ReentryPlasma.emission;

                float intensity = Mathf.Clamp01((totalSpeed - 450f) / 1000f);
                emission.rateOverTime = Mathf.Lerp(50f, 250f, intensity);
                main.startSize = Mathf.Lerp(3f, 8f, intensity);

                // От огненно-оранжевого к фиолетово-белому свечению
                main.startColor = Color.Lerp(new Color(1f, 0.25f, 0.05f, 0.8f), new Color(0.85f, 0.5f, 1f, 0.95f), intensity);
            }
            else
            {
                if (ReentryPlasma.isPlaying) ReentryPlasma.Stop();
            }
        }

        /// <summary>
        /// Эффект струй газодинамической ориентации (RCS) при маневрах в вакууме.
        /// </summary>
        private void UpdateRcsThrusters(RocketState state)
        {
            float altKm = (float)(state.PosY / 1000.0);
            float angularVel = (float)state.AngularVelocity;

            // RCS работают преимущественно на высоте > 35 км при угловых ускорениях или по команде автопилота
            bool isRcsActive = state.IsRcsActive || (altKm > 35f && Mathf.Abs(angularVel) > 0.02f);
            bool fireLeft = isRcsActive && (angularVel > 0.02f || (state.IsRcsActive && Mathf.Abs(angularVel) <= 0.02f));
            bool fireRight = isRcsActive && (angularVel < -0.02f || (state.IsRcsActive && Mathf.Abs(angularVel) <= 0.02f));

            if (RcsThrusterLeft != null)
            {
                if (fireLeft)
                {
                    if (!RcsThrusterLeft.isPlaying) RcsThrusterLeft.Play();
                }
                else
                {
                    if (RcsThrusterLeft.isPlaying) RcsThrusterLeft.Stop();
                }
            }

            if (RcsThrusterRight != null)
            {
                if (fireRight)
                {
                    if (!RcsThrusterRight.isPlaying) RcsThrusterRight.Play();
                }
                else
                {
                    if (RcsThrusterRight.isPlaying) RcsThrusterRight.Stop();
                }
            }
        }

        private void EnsurePbrMaterialsInitialized()
        {
            if (SteelHullMaterial != null &&
                (!SteelHullMaterial.HasProperty("_MainTex") || SteelHullMaterial.GetTexture("_MainTex") == null ||
                 !SteelHullMaterial.HasProperty("_BumpMap") || SteelHullMaterial.GetTexture("_BumpMap") == null))
            {
                var (albedo, normal) = ProceduralTextureGenerator.CreateSteelHullTextures();
                ProceduralTextureGenerator.ApplyPbrMaps(
                    SteelHullMaterial, albedo, normal, null,
                    metallic: 0.96f, smoothness: 0.90f, bumpScale: 0.65f,
                    tiling: new Vector2(4f, 6f));
            }

            if (HeatShieldTpsMaterial != null &&
                (!HeatShieldTpsMaterial.HasProperty("_MainTex") || HeatShieldTpsMaterial.GetTexture("_MainTex") == null ||
                 !HeatShieldTpsMaterial.HasProperty("_BumpMap") || HeatShieldTpsMaterial.GetTexture("_BumpMap") == null))
            {
                var (albedo, normal, emission) = ProceduralTextureGenerator.CreateHexTpsTextures();
                ProceduralTextureGenerator.ApplyPbrMaps(
                    HeatShieldTpsMaterial, albedo, normal, emission,
                    metallic: 0.06f, smoothness: 0.24f, bumpScale: 1.15f,
                    emissionColor: Color.black,
                    tiling: new Vector2(4f, 6f));
            }

            if (RaptorNozzleMaterial != null &&
                (!RaptorNozzleMaterial.HasProperty("_MainTex") || RaptorNozzleMaterial.GetTexture("_MainTex") == null ||
                 !RaptorNozzleMaterial.HasProperty("_BumpMap") || RaptorNozzleMaterial.GetTexture("_BumpMap") == null))
            {
                var (albedo, normal, emission) = ProceduralTextureGenerator.CreateRaptorNozzleTextures();
                ProceduralTextureGenerator.ApplyPbrMaps(
                    RaptorNozzleMaterial, albedo, normal, emission,
                    metallic: 0.88f, smoothness: 0.74f, bumpScale: 0.9f,
                    emissionColor: Color.black);
            }
        }

        private void ConfigurePlumeGradients()
        {
            if (MainEnginePlume != null)
            {
                var colOverLife = MainEnginePlume.colorOverLifetime;
                colOverLife.enabled = true;
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.86f, 0.93f, 1.00f), 0.00f),
                        new GradientColorKey(new Color(0.42f, 0.62f, 1.00f), 0.28f),
                        new GradientColorKey(new Color(0.96f, 0.56f, 0.24f), 0.68f),
                        new GradientColorKey(new Color(0.45f, 0.22f, 0.14f), 1.00f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.95f, 0.00f),
                        new GradientAlphaKey(0.82f, 0.35f),
                        new GradientAlphaKey(0.35f, 0.78f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                colOverLife.color = new ParticleSystem.MinMaxGradient(grad);
            }

            if (MachDiamondPlume != null)
            {
                var colOverLife = MachDiamondPlume.colorOverLifetime;
                colOverLife.enabled = true;
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.92f, 0.97f, 1.00f), 0.00f),
                        new GradientColorKey(new Color(0.50f, 0.76f, 1.00f), 0.45f),
                        new GradientColorKey(new Color(1.00f, 0.78f, 0.38f), 1.00f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1.00f, 0.00f),
                        new GradientAlphaKey(0.75f, 0.60f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                colOverLife.color = new ParticleSystem.MinMaxGradient(grad);
            }
        }

        /// <summary>
        /// Динамическое тепловое свечение плиток TPS при гиперзвуковом входе (>450°C)
        /// и разогрев сопел Raptor от тяги двигателей с тепловой инерцией остывания.
        /// </summary>
        private void UpdateThermalGlowAndNozzleEmission(RocketState state)
        {
            if (HeatShieldTpsMaterial != null)
            {
                float tempC = (float)state.SkinTemperature;
                float heatFactor = tempC > 450f ? Mathf.Clamp01((tempC - 450f) / 950f) : 0f;
                Color cherryRed = new Color(0.65f, 0.08f, 0.015f);
                Color brightOrange = new Color(2.25f, 0.72f, 0.14f);
                Color glow = heatFactor <= 0.001f
                    ? Color.black
                    : Color.Lerp(cherryRed * (heatFactor * 2f), brightOrange, Mathf.Clamp01((heatFactor - 0.35f) / 0.65f));

                HeatShieldTpsMaterial.EnableKeyword("_EMISSION");
                if (HeatShieldTpsMaterial.HasProperty("_EmissionColor"))
                    HeatShieldTpsMaterial.SetColor("_EmissionColor", glow);
            }

            if (RaptorNozzleMaterial != null)
            {
                bool engineFiring = state.Throttle > 0.01 && state.Fuel > 0.1 && !state.IsLanded && !state.IsCrashed;
                float targetHeat = engineFiring
                    ? Mathf.Clamp01((float)state.Throttle)
                    : 0f;
                float rate = targetHeat > _nozzleHeat ? 2.2f : 0.45f; // Нагрев быстрее остывания
                _nozzleHeat = Mathf.MoveTowards(_nozzleHeat, targetHeat, Time.deltaTime * rate);

                Color nozzleGlow = _nozzleHeat <= 0.001f
                    ? Color.black
                    : Color.Lerp(new Color(0.35f, 0.06f, 0.01f), new Color(1.65f, 0.50f, 0.09f), _nozzleHeat);

                RaptorNozzleMaterial.EnableKeyword("_EMISSION");
                if (RaptorNozzleMaterial.HasProperty("_EmissionColor"))
                    RaptorNozzleMaterial.SetColor("_EmissionColor", nozzleGlow);
            }
        }

        /// <summary>
        /// Складывает посадочные опоры к корпусу при выведении и выпускает перед Hoverslam,
        /// а также анимирует сжатие телескопического штока при касании грунта (State.LegStroke).
        /// </summary>
        private void UpdateLandingGearVisuals(RocketState state)
        {
            if (LandingLegPivots == null || LandingLegPivots.Length == 0) return;
            if (_legAnglesDeg == null || _legAnglesDeg.Length != LandingLegPivots.Length) CacheLegTransforms();

            float targetDeploy;
            if (!state.HasLiftoff || state.IsLanded || state.IsCrashed)
                targetDeploy = 1f;
            else if (state.VelY < 0f && state.AltitudeAGL <= 185.0)
                targetDeploy = Mathf.Clamp01((float)((185.0 - state.AltitudeAGL) / 100.0));
            else
                targetDeploy = 0f;

            _legDeployVisual = Mathf.MoveTowards(_legDeployVisual, targetDeploy, Time.deltaTime * 1.4f);
            float foldAngle = Mathf.Lerp(108f, 0f, _legDeployVisual);

            for (int i = 0; i < LandingLegPivots.Length; i++)
            {
                Transform pivot = LandingLegPivots[i];
                if (pivot == null) continue;
                // В локальной системе стойки вращаем вокруг тангенциальной оси, чтобы нога прижималась вверх к баку
                float rad = _legAnglesDeg[i] * Mathf.Deg2Rad;
                Vector3 tangentAxis = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                pivot.localRotation = Quaternion.AngleAxis(foldAngle, tangentAxis);
            }

            if (LandingLegPistons != null && _pistonBaseLocalPos != null)
            {
                float strokeShift = Mathf.Clamp((float)state.LegStroke, 0f, 1.2f);
                for (int i = 0; i < LandingLegPistons.Length; i++)
                {
                    Transform piston = LandingLegPistons[i];
                    if (piston != null)
                        piston.localPosition = _pistonBaseLocalPos[i] + new Vector3(0f, strokeShift, 0f);
                }
            }
        }

        /// <summary>
        /// Анимирует ветроуказатели на Pad A / Pad B, снос дыма ветром и видимость небесного маяка Pad B.
        /// </summary>
        private void UpdateEnvironmentVisuals(RocketState state)
        {
            float windSpeed = (float)state.TotalWindSpeed;
            float windDirDeg = (float)state.WindDirectionDeg;
            float droopDeg = Mathf.Lerp(68f, 5f, Mathf.Clamp01(windSpeed / 18f));
            Quaternion windRot = Quaternion.Euler(0f, -windDirDeg, droopDeg);

            if (WindsockPadA != null) WindsockPadA.rotation = windRot;
            if (WindsockPadB != null) WindsockPadB.rotation = windRot;

            Vector3 windVel = new Vector3((float)state.WindSpeedX, 1.5f, (float)state.WindSpeedZ);
            ApplyParticleWind(LandingSteam, windVel * 0.65f);
            ApplyParticleWind(CryoVentPlume, windVel);

            if (PadBSkyBeacon != null)
            {
                bool hideClose = state.TargetDistanceHoriz < 450.0 && state.AltitudeAGL < 400.0;
                if (PadBSkyBeacon.activeSelf == hideClose)
                    PadBSkyBeacon.SetActive(!hideClose);
            }
        }

        private static void ApplyParticleWind(ParticleSystem ps, Vector3 windVel)
        {
            if (ps == null) return;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(windVel.x * 0.85f, windVel.x * 1.15f);
            vel.y = new ParticleSystem.MinMaxCurve(1.0f, 3.0f);
            vel.z = new ParticleSystem.MinMaxCurve(windVel.z * 0.85f, windVel.z * 1.15f);
        }
    }
}
