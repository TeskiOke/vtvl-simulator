using System;

namespace DSTU.VTVL.Guidance
{
    using DSTU.VTVL.PhysicsCore;

    /// <summary>
    /// Фазы полета (строгий конечный автомат состояний).
    /// Исключает ложные переходы назад при торможении у земли.
    /// </summary>
    public enum FlightStage
    {
        PadA_Prelaunch = 0,
        Ascent_Vertical = 1,
        Ascent_GravityTurn = 2,
        Coast_To_Apogee = 3,
        Descent_Aerodynamic = 4,
        Landing_Hoverslam = 5,
        Touchdown_Success = 6
    }

    /// <summary>
    /// Выходная управляющая команда автопилота GNC.
    /// </summary>
    public struct AutopilotCommand
    {
        public double Throttle;
        public double PitchAngle;
        public string PhaseName;
        public string PhaseDescription;
        public bool RcsActive;
        public bool GridFinsActive;
        public bool HoverslamActive;
    }

    /// <summary>
    /// Система наведения, навигации и управления (GNC) 2-го порядка без закручивания (twist-free):
    /// старт Pad A -> гравитационный разворот -> горизонтальный перелёт 90° в космосе (>100 км)
    /// -> плавный вход без переброса стороны (Entry Burn + Belly-Flop) -> одноимпульсный Hoverslam на Pad B.
    /// </summary>
    public class AutopilotGNC
    {
        public FlightStage Stage = FlightStage.PadA_Prelaunch;

        /// <summary>Базовая скорость переориентации корпуса (рад/с)</summary>
        public double MaxPitchRate = 0.25;

        /// <summary>Базовая скорость рыскания (не используется для вращения корпуса вокруг Y при twist-free)</summary>
        public double MaxYawRate = 0.65;

        private bool _entryBurnActive = false;
        private bool _entryBurnCompleted = false;
        private double _filtWindX = 0.0;
        private double _filtWindZ = 0.0;

        public void Reset()
        {
            Stage = FlightStage.PadA_Prelaunch;
            _entryBurnActive = false;
            _entryBurnCompleted = false;
            _filtWindX = 0.0;
            _filtWindZ = 0.0;
        }

        public AutopilotCommand Update(RocketState s, double dt)
        {
            double targetX = RocketParameters.TargetPadX;
            double targetY = RocketParameters.TargetPadY;
            double targetZ = RocketParameters.TargetPadZ;

            double terrainY = WorldTerrainModel.GetHeightAt(s.PosX, s.PosZ);
            double agl = Math.Max(0.0, s.PosY - terrainY);
            double aglTargetPad = s.PosY - targetY;

            double wAlpha = Math.Min(1.0, Math.Max(0.0, dt) * 0.25);
            _filtWindX += (s.WindSpeedX - _filtWindX) * wAlpha;
            _filtWindZ += (s.WindSpeedZ - _filtWindZ) * wAlpha;

            double dx = targetX - s.PosX;
            double dz = targetZ - s.PosZ;
            double distHoriz = Math.Sqrt(dx * dx + dz * dz);
            double targetAzimuthRad = Math.Atan2(dz, dx);

            // Фиксируем опорную плоскость курса миссии один раз, чтобы ракета не крутилась волчком вокруг оси Y
            if (Stage == FlightStage.PadA_Prelaunch || Math.Abs(s.MissionAzimuthRad) < 1e-9 && s.Time < 0.1)
            {
                s.MissionAzimuthRad = targetAzimuthRad;
            }
            double azRad = s.MissionAzimuthRad;
            double fwdX = Math.Cos(azRad);
            double fwdZ = Math.Sin(azRad);
            double rightX = -fwdZ;
            double rightZ = fwdX;

            AutopilotCommand cmd = new AutopilotCommand
            {
                Throttle = 0.0,
                PitchAngle = Math.PI / 2.0,
                PhaseName = "СТАРТОВЫЙ СТОЛ A",
                PhaseDescription = "Ожидание команды на запуск двигателей",
                RcsActive = false,
                GridFinsActive = false,
                HoverslamActive = false
            };

            double gh = GravityModel.GetGravity(s.PosY);
            double estimatedApogee = s.VelY > 0.0 ? s.PosY + (s.VelY * s.VelY) / (2.0 * gh) : s.PosY;
            double targetRangeTotal = Math.Max(1000.0, Math.Sqrt(targetX * targetX + targetZ * targetZ));

            s.IsBellyFlopActive = false;
            s.IsHoverslamActive = false;

            double tx = 0.0, ty = 1.0, tz = 0.0;
            double slewMaxRate = 0.22;
            double slewMaxAccel = 0.30;

            switch (Stage)
            {
                case FlightStage.PadA_Prelaunch:
                    s.MissionAzimuthRad = targetAzimuthRad;
                    s.Yaw = targetAzimuthRad;
                    s.BodyAxisX = 0.0;
                    s.BodyAxisY = 1.0;
                    s.BodyAxisZ = 0.0;
                    s.BodyRateX = 0.0;
                    s.BodyRateY = 0.0;
                    s.BodyRateZ = 0.0;
                    if (s.HasLiftoff || s.Time > 0.0)
                    {
                        Stage = FlightStage.Ascent_Vertical;
                    }
                    cmd.Throttle = 1.0;
                    cmd.PitchAngle = Math.PI / 2.0;
                    cmd.PhaseName = "ВЕРТИКАЛЬНЫЙ ПОДЪЁМ";
                    cmd.PhaseDescription = "Старт со стола Pad A, уход от башни обслуживания";
                    break;

                case FlightStage.Ascent_Vertical:
                    cmd.Throttle = 1.0;
                    tx = 0.0; ty = 1.0; tz = 0.0;
                    slewMaxRate = 0.16;
                    slewMaxAccel = 0.20;
                    cmd.PitchAngle = Math.PI / 2.0;
                    cmd.PhaseName = "ВЕРТИКАЛЬНЫЙ ПОДЪЁМ";
                    cmd.PhaseDescription = $"Высота {agl:F0} м - курс на Pad B ({azRad * 180.0 / Math.PI:F0}°)";

                    if (agl >= 220.0)
                    {
                        Stage = FlightStage.Ascent_GravityTurn;
                    }
                    break;

                case FlightStage.Ascent_GravityTurn:
                    cmd.Throttle = 1.0;

                    TrajectoryPredictor.PredictBallisticImpactXZ(
                        s.PosX, s.PosY, s.PosZ, s.VelX, s.VelY, s.VelZ, targetY,
                        out double predX, out double predZ);
                    double rawRangeEst = Math.Sqrt(targetX * targetX + targetZ * targetZ);
                    double atmoRangeFactor = 0.885 + Math.Min(0.065, Math.Max(0.0, rawRangeEst - 92000.0) * 0.0000018);
                    double effPredX = s.PosX + (predX - s.PosX) * atmoRangeFactor;
                    double effPredZ = s.PosZ + (predZ - s.PosZ) * atmoRangeFactor;

                    double targetDistFromStart = Math.Max(1000.0, Math.Sqrt(targetX * targetX + targetZ * targetZ));
                    double uxT = targetX / targetDistFromStart;
                    double uzT = targetZ / targetDistFromStart;

                    double effProjOnTarget = effPredX * uxT + effPredZ * uzT;
                    double crossErr = (effPredZ * uxT - effPredX * uzT);
                    double yawLeadRad = Math.Max(-0.30, Math.Min(0.30, -crossErr / Math.Max(15000.0, targetDistFromStart) * 2.4));

                    double targetApogee = 108000.0 + Math.Min(12000.0, Math.Max(0.0, targetRangeTotal - 60000.0) * 0.16);
                    double turnProgress = Math.Min(1.0, Math.Pow(Math.Max(0.0, agl - 220.0) / 36000.0, 0.85));
                    double rangeNorm = Math.Max(0.0, Math.Min(1.0, (targetDistFromStart - 45000.0) / 95000.0));
                    double cruisePitchDeg = 80.5 - 15.0 * rangeNorm;
                    double basePitchDeg = 90.0 - (90.0 - cruisePitchDeg) * turnProgress;

                    double rangeRatio = effProjOnTarget / targetDistFromStart;
                    double apogeeRatio = estimatedApogee / targetApogee;
                    double pitchTrimDeg = turnProgress > 0.25 ? (rangeRatio - apogeeRatio) * 36.0 : 0.0;
                    double targetPitchDeg = Math.Max(46.0, Math.Min(88.5, basePitchDeg + pitchTrimDeg));
                    if (rangeRatio >= 0.985) targetPitchDeg = Math.Max(targetPitchDeg, 89.0);

                    double pRad = (targetPitchDeg * Math.PI) / 180.0;
                    double cosP = Math.Cos(pRad);
                    double sinP = Math.Sin(pRad);
                    double steerX = fwdX + rightX * yawLeadRad;
                    double steerZ = fwdZ + rightZ * yawLeadRad;
                    double steerLen = Math.Sqrt(steerX * steerX + steerZ * steerZ);
                    tx = cosP * (steerX / steerLen);
                    ty = sinP;
                    tz = cosP * (steerZ / steerLen);

                    slewMaxRate = 0.45;
                    slewMaxAccel = 0.65;
                    cmd.PitchAngle = pRad;
                    cmd.PhaseName = "ГРАВИТАЦИОННЫЙ РАЗВОРОТ (ВЫВЕДЕНИЕ)";
                    cmd.PhaseDescription = $"Тангаж {targetPitchDeg:F1}° -> Апогей {estimatedApogee / 1000.0:F1} км, Прогноз {effProjOnTarget / 1000.0:F1}/{targetDistFromStart / 1000.0:F1} км";

                    bool targetEnergyReached = (estimatedApogee >= targetApogee && rangeRatio >= 0.985) || rangeRatio >= 1.015;
                    if (targetEnergyReached || s.Fuel <= RocketParameters.MinLandingFuelReserve + 1200.0)
                    {
                        Stage = FlightStage.Coast_To_Apogee;
                    }
                    break;

                case FlightStage.Coast_To_Apogee:
                    cmd.Throttle = 0.0;
                    cmd.RcsActive = s.PosY > 75000.0;

                    // Плавный разворот носом вперёд в горизонтальное положение (90° от вертикали, TPS вниз к Земле)
                    double horzBlend = SmoothStep(580.0, 120.0, s.VelY);
                    double coastElevRad = (1.0 - horzBlend) * (24.0 * Math.PI / 180.0);
                    tx = Math.Cos(coastElevRad) * fwdX;
                    ty = Math.Sin(coastElevRad);
                    tz = Math.Cos(coastElevRad) * fwdZ;

                    slewMaxRate = 0.14;
                    slewMaxAccel = 0.12;
                    cmd.PitchAngle = coastElevRad;
                    cmd.PhaseName = s.PosY >= RocketParameters.KarmanLine ? "ПОЛЁТ В КОСМОСЕ (>100 км)" : "ВЫХОД НА АПОГЕЙ";
                    cmd.PhaseDescription = $"Горизонтальный перелёт 90° | Дистанция до B: {distHoriz / 1000.0:F1} км";

                    if (s.VelY <= 0.0)
                    {
                        Stage = FlightStage.Descent_Aerodynamic;
                    }
                    break;

                case FlightStage.Descent_Aerodynamic:
                    cmd.Throttle = 0.0;
                    cmd.RcsActive = (aglTargetPad > 38000.0);
                    cmd.GridFinsActive = (aglTargetPad <= 70000.0);
                    s.IsBellyFlopActive = (aglTargetPad > 950.0 && aglTargetPad <= 68000.0);

                    if (!_entryBurnCompleted && !_entryBurnActive &&
                        aglTargetPad < 62000.0 && aglTargetPad > 30000.0 &&
                        s.VelY < -825.0 && s.Fuel > RocketParameters.MinLandingFuelReserve - 100.0)
                    {
                        _entryBurnActive = true;
                    }
                    if (_entryBurnActive && (s.VelY >= -720.0 || aglTargetPad <= 29000.0 || s.Fuel <= RocketParameters.MinLandingFuelReserve - 100.0))
                    {
                        _entryBurnActive = false;
                        _entryBurnCompleted = true;
                    }
                    bool needEntryBurn = _entryBurnActive;

                    if (aglTargetPad > 88000.0 && !needEntryBurn)
                    {
                        // В окрестности апогея (>88 км) сохраняем чистый горизонтальный полёт 90° без скачков и смены стороны
                        tx = fwdX;
                        ty = 0.0;
                        tz = fwdZ;
                        slewMaxRate = 0.14;
                        slewMaxAccel = 0.12;
                        cmd.PhaseName = "КОСМИЧЕСКИЙ СПУСК (ГОРИЗОНТ 90°)";
                        cmd.PhaseDescription = $"Наведение 3D: промах {distHoriz:F0} м | H {s.PosY / 1000.0:F1} км";
                    }
                    else if (aglTargetPad > 64000.0 && !needEntryBurn)
                    {
                        // Плавный разворот носа вверх (88 -> 65 км) до начала Entry Burn, без паразитной тяги вперёд
                        double prepT = SmoothStep(88000.0, 65000.0, aglTargetPad);
                        double prepElevRad = prepT * (Math.PI * 0.5);
                        tx = Math.Cos(prepElevRad) * fwdX;
                        ty = Math.Sin(prepElevRad);
                        tz = Math.Cos(prepElevRad) * fwdZ;
                        slewMaxRate = 0.22;
                        slewMaxAccel = 0.20;
                        cmd.PhaseName = "ОРИЕНТАЦИЯ ПЕРЕД ВХОДОМ В АТМОСФЕРУ";
                        cmd.PhaseDescription = $"Наведение 3D: промах {distHoriz:F0} м | AGL {aglTargetPad / 1000.0:F2} км";
                    }
                    else if (needEntryBurn)
                    {
                        cmd.Throttle = 0.58;
                        s.IsBellyFlopActive = false;

                        TrajectoryPredictor.PredictBallisticImpactXZ(
                            s.PosX, s.PosY, s.PosZ, s.VelX, s.VelY, s.VelZ, targetY,
                            out double ebPredX, out double ebPredZ);
                        double ebAtmoFactor = 0.855 + Math.Min(0.055, Math.Max(0.0, targetRangeTotal - 85000.0) * 0.0000014);
                        double ebEffX = s.PosX + (ebPredX - s.PosX) * ebAtmoFactor;
                        double ebEffZ = s.PosZ + (ebPredZ - s.PosZ) * ebAtmoFactor;
                        double ebErrX = targetX - ebEffX;
                        double ebErrZ = targetZ - ebEffZ;
                        double ebErrMag = Math.Sqrt(ebErrX * ebErrX + ebErrZ * ebErrZ);

                        if (ebErrMag > 30.0)
                        {
                            double ebTilt = Math.Min(0.48, ebErrMag * 0.00026);
                            double sinT = Math.Sin(ebTilt);
                            tx = sinT * (ebErrX / ebErrMag);
                            ty = Math.Cos(ebTilt);
                            tz = sinT * (ebErrZ / ebErrMag);
                        }
                        else
                        {
                            tx = 0.0; ty = 1.0; tz = 0.0;
                        }
                        slewMaxRate = 0.32;
                        slewMaxAccel = 0.42;
                        cmd.PhaseName = "ENTRY BURN (ТОРМОЖЕНИЕ ВХОДА)";
                        cmd.PhaseDescription = $"Наведение 3D: промах {distHoriz:F0} м | AGL {aglTargetPad / 1000.0:F2} км | TPS {s.SkinTemperature:F0}°C";
                    }
                    else
                    {
                        // Плавный демпфированный 3D Belly-Flop с ФНЧ ветра (_filtWindX/Z, tau = 4.0 с) без запаздывания по скорости
                        double descentTimeRem = Math.Max(8.0, aglTargetPad / Math.Max(75.0, Math.Abs(s.VelY)));
                        double reqVx = Math.Max(-240.0, Math.Min(240.0, dx / descentTimeRem));
                        double reqVz = Math.Max(-240.0, Math.Min(240.0, dz / descentTimeRem));
                        double strongWindFf = (aglTargetPad < 25000.0) ? 0.46 : 0.24;
                        double errVx = reqVx - s.VelX - _filtWindX * strongWindFf;
                        double errVz = reqVz - s.VelZ - _filtWindZ * strongWindFf;
                        double errVMag = Math.Sqrt(errVx * errVx + errVz * errVz);

                        double qGuard = s.DynamicPressure > 12000.0 ? Math.Max(0.22, 12000.0 / s.DynamicPressure) : 1.0;
                        double lowAltTaper = 0.42 + 0.58 * SmoothStep(1200.0, 3800.0, aglTargetPad);
                        double maxAlphaCmd = (s.IsBellyFlopActive ? 0.62 : 0.34) * qGuard * lowAltTaper;
                        double alphaCmd = Math.Min(maxAlphaCmd, errVMag * 0.046);

                        if (errVMag > 1e-4 && alphaCmd > 1e-4)
                        {
                            double dirX = errVx / errVMag;
                            double dirZ = errVz / errVMag;
                            double vxAir = s.VelX - _filtWindX;
                            double vzAir = s.VelZ - _filtWindZ;
                            double vAirAlongDesired = vxAir * dirX + vzAir * dirZ;
                            double blendAir = Math.Min(1.0, errVMag / 12.0);
                            double airFlightAngleOffset = blendAir * Math.Atan2(vAirAlongDesired, Math.Max(20.0, Math.Abs(s.VelY)));
                            double bfPitchRad = Math.Max(Math.PI * 0.20, Math.Min(Math.PI * 0.80, (Math.PI * 0.5) + airFlightAngleOffset + alphaCmd));

                            double cosBf = Math.Cos(bfPitchRad);
                            tx = cosBf * dirX;
                            ty = Math.Sin(bfPitchRad);
                            tz = cosBf * dirZ;
                        }
                        else
                        {
                            tx = 0.0;
                            ty = 1.0;
                            tz = 0.0;
                        }

                        slewMaxRate = 0.20;
                        slewMaxAccel = 0.30;
                        cmd.PhaseName = s.IsBellyFlopActive ? "АЭРОДИНАМИЧЕСКИЙ СПУСК (BELLY-FLOP)" : "ПОДГОТОВКА К FLIP-РАЗВОРОТУ";
                        cmd.PhaseDescription = $"Наведение 3D: промах {distHoriz:F0} м | AGL {aglTargetPad / 1000.0:F2} км | TPS {s.SkinTemperature:F0}°C";
                    }

                    // Плавная привязка Pitch в телеметрии
                    cmd.PitchAngle = Math.Asin(Math.Max(-1.0, Math.Min(1.0, ty)));

                    double activeAgl = Math.Min(agl, aglTargetPad);
                    double divertMargin = distHoriz > 40.0 ? Math.Min(1.94, 1.50 + distHoriz * 0.0010) : 1.46;
                    double hBurn = SuicideBurnCalculator.CalculateIgnitionAltitude(s.Mass, activeAgl, s.VelY, divertMargin);
                    double minDivertAlt = distHoriz > 110.0 ? Math.Min(1160.0, 620.0 + (distHoriz - 110.0) * 1.55) : 0.0;
                    if (activeAgl <= Math.Max(hBurn, minDivertAlt) && activeAgl < 4800.0 && s.VelY < -8.0 && s.Fuel > 0.0)
                    {
                        Stage = FlightStage.Landing_Hoverslam;
                    }
                    break;

                case FlightStage.Landing_Hoverslam:
                    cmd.HoverslamActive = true;
                    s.IsHoverslamActive = true;
                    cmd.GridFinsActive = true;
                    s.IsBellyFlopActive = false;
                    cmd.PhaseName = "ПОСАДКА: FLIP И HOVERSLAM";

                    double hsAgl = Math.Min(agl, aglTargetPad);
                    SuicideBurnCalculator.Compute3DSteeringAxis(
                        s.PosX, s.PosZ, targetX, targetZ, s.VelX, s.VelZ, s.WindSpeedX, s.WindSpeedZ, hsAgl,
                        out tx, out ty, out tz);

                    slewMaxRate = hsAgl > 80.0 ? 0.45 : (hsAgl > 20.0 ? 0.38 : 0.32);
                    slewMaxAccel = 0.80;
                    cmd.PitchAngle = Math.Asin(Math.Max(-1.0, Math.Min(1.0, ty)));
                    cmd.Throttle = SuicideBurnCalculator.ComputeLandingThrottle(s.Mass, hsAgl, s.VelY, s.Pitch);

                    if (hsAgl <= 180.0)
                    {
                        s.LandingGearDeployProgress = Math.Min(1.0, Math.Max(s.LandingGearDeployProgress, (180.0 - hsAgl) / 110.0));
                    }

                    cmd.PhaseDescription = $"Hoverslam | AGL={hsAgl:F1} м, Vy={s.VelY:F1} м/с, до цели {distHoriz:F1} м";

                    if (hsAgl <= 0.45 || (hsAgl <= 1.2 && Math.Abs(s.VelY) <= 1.25 && s.Time > 30.0))
                    {
                        Stage = FlightStage.Touchdown_Success;
                    }
                    break;

                case FlightStage.Touchdown_Success:
                    cmd.Throttle = 0.0;
                    tx = 0.0; ty = 1.0; tz = 0.0;
                    slewMaxRate = 0.35;
                    slewMaxAccel = 0.60;
                    cmd.PitchAngle = Math.PI / 2.0;
                    s.LandingGearDeployProgress = 1.0;
                    double vHoriz = Math.Sqrt(s.VelX * s.VelX + s.VelZ * s.VelZ);
                    var contact = LandingGearContact.Evaluate(
                        aglTargetPad, s.VelY, vHoriz, Math.Abs(s.PitchDegrees - 90.0), s.Mass,
                        RocketParameters.ActiveDifficulty, distHoriz, checkDifficultyLimits: true);
                    s.LegStroke = contact.Stroke;
                    if (contact.IsLanded)
                    {
                        s.IsLanded = true;
                        cmd.PhaseName = $"ПОСАДКА НА PAD B ({contact.OutcomeCategory})";
                        cmd.PhaseDescription = contact.Message;
                    }
                    else
                    {
                        s.IsCrashed = true;
                        s.CrashReason = contact.Message;
                        cmd.PhaseName = "АВАРИЯ ПРИ ПОСАДКЕ";
                        cmd.PhaseDescription = contact.Message;
                    }
                    break;
            }

            if (Stage != FlightStage.PadA_Prelaunch)
            {
                SlewBodyAxisSmoothly(s, tx, ty, tz, slewMaxRate, slewMaxAccel, dt);
            }

            // Производные углы и скорости из 3D-вектора оси (без рыскания вокруг Y)
            s.Pitch = Math.Asin(Math.Max(-1.0, Math.Min(1.0, s.BodyAxisY)));
            double horizRate = Math.Sqrt(s.BodyRateX * s.BodyRateX + s.BodyRateZ * s.BodyRateZ);
            s.AngularVelPitch = s.BodyRateX * (-fwdZ) + s.BodyRateZ * fwdX;
            s.AngularVelRoll = s.BodyRateX * fwdX + s.BodyRateZ * fwdZ;
            s.AngularVelYaw = 0.0;
            s.Yaw = s.MissionAzimuthRad;
            if (horizRate > s.MaxBodyAxisRateRadPerSec) s.MaxBodyAxisRateRadPerSec = horizRate;

            double sideDot = Math.Max(-1.0, Math.Min(1.0, s.BodyAxisX * rightX + s.BodyAxisZ * rightZ));
            s.Roll = Math.Asin(sideDot);

            s.IsRcsActive = cmd.RcsActive;
            s.IsGridFinsActive = cmd.GridFinsActive;
            s.FlightPhase = cmd.PhaseName;

            return cmd;
        }

        private static void SlewBodyAxisSmoothly(
            RocketState s,
            double tx, double ty, double tz,
            double maxRate, double maxAccel, double dt)
        {
            if (dt <= 1e-6) return;

            double curX = s.BodyAxisX, curY = s.BodyAxisY, curZ = s.BodyAxisZ;
            double curLen = Math.Sqrt(curX * curX + curY * curY + curZ * curZ);
            if (curLen < 1e-6) { curX = 0.0; curY = 1.0; curZ = 0.0; }
            else { curX /= curLen; curY /= curLen; curZ /= curLen; }

            double tLen = Math.Sqrt(tx * tx + ty * ty + tz * tz);
            if (tLen < 1e-6) { tx = 0.0; ty = 1.0; tz = 0.0; }
            else { tx /= tLen; ty /= tLen; tz /= tLen; }

            double cx = curY * tz - curZ * ty;
            double cy = curZ * tx - curX * tz;
            double cz = curX * ty - curY * tx;
            double sinErr = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            double dotErr = Math.Max(-1.0, Math.Min(1.0, curX * tx + curY * ty + curZ * tz));
            double angleErr = Math.Atan2(sinErr, dotErr);

            double desWx = 0.0, desWy = 0.0, desWz = 0.0;
            if (sinErr > 1e-6 && angleErr > 1e-5)
            {
                double speedCmd = Math.Min(maxRate, Math.Min(3.4 * angleErr, Math.Sqrt(2.0 * maxAccel * angleErr)));
                desWx = (cx / sinErr) * speedCmd;
                desWy = (cy / sinErr) * speedCmd;
                desWz = (cz / sinErr) * speedCmd;
            }

            double dwx = desWx - s.BodyRateX;
            double dwy = desWy - s.BodyRateY;
            double dwz = desWz - s.BodyRateZ;
            double dwMag = Math.Sqrt(dwx * dwx + dwy * dwy + dwz * dwz);
            double maxDeltaW = maxAccel * dt;
            if (dwMag > maxDeltaW && dwMag > 1e-9)
            {
                double scale = maxDeltaW / dwMag;
                s.BodyRateX += dwx * scale;
                s.BodyRateY += dwy * scale;
                s.BodyRateZ += dwz * scale;
            }
            else
            {
                s.BodyRateX = desWx;
                s.BodyRateY = desWy;
                s.BodyRateZ = desWz;
            }

            double wx = s.BodyRateX, wy = s.BodyRateY, wz = s.BodyRateZ;
            double wMag = Math.Sqrt(wx * wx + wy * wy + wz * wz);
            if (wMag > s.MaxBodyAxisRateRadPerSec) s.MaxBodyAxisRateRadPerSec = wMag;

            if (wMag > 1e-8)
            {
                double theta = wMag * dt;
                double kx = wx / wMag, ky = wy / wMag, kz = wz / wMag;
                double cosT = Math.Cos(theta), sinT = Math.Sin(theta);
                double kcx = ky * curZ - kz * curY;
                double kcy = kz * curX - kx * curZ;
                double kcz = kx * curY - ky * curX;
                double kdot = kx * curX + ky * curY + kz * curZ;

                double nx = curX * cosT + kcx * sinT + kx * kdot * (1.0 - cosT);
                double ny = curY * cosT + kcy * sinT + ky * kdot * (1.0 - cosT);
                double nz = curZ * cosT + kcz * sinT + kz * kdot * (1.0 - cosT);
                double nLen = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                s.BodyAxisX = nx / nLen;
                s.BodyAxisY = ny / nLen;
                s.BodyAxisZ = nz / nLen;
            }
            else
            {
                s.BodyAxisX = curX;
                s.BodyAxisY = curY;
                s.BodyAxisZ = curZ;
            }
        }

        private static double SmoothStep(double a, double b, double x)
        {
            if (Math.Abs(b - a) < 1e-9) return 1.0;
            double t = Math.Max(0.0, Math.Min(1.0, (x - a) / (b - a)));
            return t * t * (3.0 - 2.0 * t);
        }
    }
}
