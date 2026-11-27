using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Вектор состояния задачи Коши (14-DOF State Vector) для ракеты-носителя.
    /// Полностью описывает кинематику, динамику вращения, массу и топливный остаток.
    /// </summary>
    [Serializable]
    public class RocketState
    {
        // -------------------------------------------------------------
        // Время интегрирования
        // -------------------------------------------------------------
        /// <summary>Текущее время симуляции t от старта (с)</summary>
        public double Time;

        // -------------------------------------------------------------
        // 1-3. Позиция центра масс в стартовой инерциальной СК (м)
        // -------------------------------------------------------------
        /// <summary>Дальность по горизонтали X (м)</summary>
        public double PosX;

        /// <summary>Высота над уровнем моря Y (м)</summary>
        public double PosY;

        /// <summary>Боковое смещение Z (м)</summary>
        public double PosZ;

        // -------------------------------------------------------------
        // 4-6. Линейные скорости центра масс (м/с)
        // -------------------------------------------------------------
        /// <summary>Горизонтальная скорость Vx (м/с)</summary>
        public double VelX;

        /// <summary>Вертикальная скорость Vy (м/с)</summary>
        public double VelY;

        /// <summary>Боковая скорость Vz (м/с)</summary>
        public double VelZ;

        // -------------------------------------------------------------
        // 7-9. Углы ориентации корпуса (радианы)
        // -------------------------------------------------------------
        /// <summary>Угол тангажа Theta (радианы, 90° = pi/2 = вертикально вверх)</summary>
        public double Pitch;

        /// <summary>Угол рыскания Psi (радианы)</summary>
        public double Yaw;

        /// <summary>Угол крена Gamma (радианы)</summary>
        public double Roll;

        /// <summary>Единичный 3D-вектор продольной оси ракеты (нос вверх) в мировой ИСК без закручивания</summary>
        public double BodyAxisX;
        public double BodyAxisY;
        public double BodyAxisZ;

        /// <summary>Компоненты угловой скорости оси корпуса (рад/с) для плавного 2-го порядка</summary>
        public double BodyRateX;
        public double BodyRateY;
        public double BodyRateZ;

        /// <summary>Зафиксированный азимут курса миссии Pad A -> Pad B (рад, без рыскания в полёте)</summary>
        public double MissionAzimuthRad;

        /// <summary>Пиковая угловая скорость переориентации оси за полёт (рад/с)</summary>
        public double MaxBodyAxisRateRadPerSec;

        // -------------------------------------------------------------
        // 10-12. Угловые скорости вращения вокруг связанных осей (рад/с)
        // -------------------------------------------------------------
        /// <summary>Угловая скорость по тангажу Omega_z (рад/с)</summary>
        public double AngularVelPitch;

        /// <summary>Угловая скорость по рысканию Omega_y (рад/с)</summary>
        public double AngularVelYaw;

        /// <summary>Угловая скорость по крену Omega_x (рад/с)</summary>
        public double AngularVelRoll;

        // -------------------------------------------------------------
        // 13-14. Переменные массы (кг)
        // -------------------------------------------------------------
        /// <summary>Полная текущая масса ракеты m = m_dry + m_fuel (кг)</summary>
        public double Mass;

        /// <summary>Остаток жидкого топлива в баках m_fuel (кг)</summary>
        public double Fuel;

        // -------------------------------------------------------------
        // Вычисляемые параметры телеметрии и исполнительных органов
        // -------------------------------------------------------------
        /// <summary>Текущий уровень дросселя [0.0 .. 1.0]</summary>
        public double Throttle;

        /// <summary>Текущая ощущаемая перегрузка (G)</summary>
        public double GForce;

        /// <summary>Полное кинематическое ускорение ступени |a| (м/с²)</summary>
        public double KinematicAccel;

        /// <summary>Текущее число Маха полета (M)</summary>
        public double MachNumber;
        public double Mach => MachNumber;

        /// <summary>Скоростной напор q = 0.5 * rho * v² (Па)</summary>
        public double DynamicPressure;

        /// <summary>Текущая сила тяги двигателя (Н)</summary>
        public double ThrustForce;

        /// <summary>Угол качания сопла двигателя TVC (градусы, [-7°..+7°])</summary>
        public double GimbalAngleDegrees;

        /// <summary>Текущая сила аэродинамического сопротивления (Н)</summary>
        public double DragForce;

        /// <summary>Текущая подъемная сила аэродинамики (Н)</summary>
        public double LiftForce;
        public double LiftForceX;
        public double LiftForceY;
        public double LiftForceZ;

        /// <summary>Текущий угол атаки корпуса (градусы)</summary>
        public double AngleOfAttackDeg;

        /// <summary>Конвективный тепловой поток Саттона-Грейвса q_conv (Вт/м²)</summary>
        public double HeatFlux;

        /// <summary>Равновесная температура обшивки плитки TPS (°C)</summary>
        public double SkinTemperature;

        /// <summary>Кориолисово ускорение по осям (м/с²)</summary>
        public double CoriolisAccelX;
        public double CoriolisAccelY;
        public double CoriolisAccelZ;

        /// <summary>Центробежное ускорение вращения Земли (м/с²)</summary>
        public double CentrifugalAccelY;
        public double CentrifugalAccelZ;

        /// <summary>Гравитационное ускорение возмущения J2 геоида (м/с²)</summary>
        public double GravityJ2_Radial;
        public double GravityJ2_Polar;

        /// <summary>Величина сжатия штока посадочных амортизаторов (м)</summary>
        public double LegStroke;

        /// <summary>Скорость логарифмического приземного ветра по оси X (м/с, ИСС-5)</summary>
        public double WindSpeedX;

        /// <summary>Составляющая ветра по оси Z (м/с)</summary>
        public double WindSpeedZ;

        /// <summary>Полная скорость ветра |W| (м/с)</summary>
        public double TotalWindSpeed;

        /// <summary>Направление (азимут) ветра в градусах [0..360)</summary>
        public double WindDirectionDeg;

        /// <summary>Предикторная координата баллистического падения X (м, КР-6)</summary>
        public double PredictedImpactX;

        /// <summary>Предикторная координата баллистического падения Z (м, 3D)</summary>
        public double PredictedImpactZ;

        /// <summary>Локальная высота рельефа прямо под ракетой (м)</summary>
        public double TerrainHeightUnderRocket;

        /// <summary>Высота ракеты над локальным рельефом AGL (м)</summary>
        public double AltitudeAGL;

        /// <summary>Горизонтальная дистанция до активной цели Pad B (м)</summary>
        public double TargetDistanceHoriz;

        /// <summary>Азимут направления на цель Pad B (град)</summary>
        public double TargetAzimuthDeg;

        /// <summary>Прогресс выпуска посадочных опор [0..1]</summary>
        public double LandingGearDeployProgress;

        /// <summary>Флаг режима гиперзвукового планирования Belly-Flop</summary>
        public bool IsBellyFlopActive;

        /// <summary>Флаг: оторвалась ли ракета от стартового стола</summary>
        public bool HasLiftoff;

        /// <summary>Флаг: совершена ли успешная посадка на баржу</summary>
        public bool IsLanded;

        /// <summary>Флаг: потерпела ли ракета крушение</summary>
        public bool IsCrashed;

        /// <summary>Причина крушения при отказе</summary>
        public string CrashReason;

        /// <summary>Максимальная достигнутая высота апогея (м)</summary>
        public double MaxAltitude;

        /// <summary>Флаг активности маневровых сопел RCS (холодный газ)</summary>
        public bool IsRcsActive;

        /// <summary>Флаг раскрытия решётчатых рулей (Grid Fins)</summary>
        public bool IsGridFinsActive;

        /// <summary>Флаг активности тормозного импульса посадки (Hoverslam)</summary>
        public bool IsHoverslamActive;

        /// <summary>Название текущей фазы полёта</summary>
        public string FlightPhase;

        public RocketState()
        {
            Reset();
        }

        /// <summary>
        /// Сброс состояния в начальные стартовые условия на столе Pad A.
        /// </summary>
        public void Reset()
        {
            Time = 0.0;
            PosX = 0.0;
            PosY = 0.0;
            PosZ = 0.0;
            VelX = 0.0;
            VelY = 0.0;
            VelZ = 0.0;

            // Вертикальное положение носом вверх (90 градусов)
            Pitch = Math.PI / 2.0;
            MissionAzimuthRad = Math.Atan2(RocketParameters.TargetPadZ, RocketParameters.TargetPadX);
            Yaw = MissionAzimuthRad;
            Roll = 0.0;
            BodyAxisX = 0.0;
            BodyAxisY = 1.0;
            BodyAxisZ = 0.0;
            BodyRateX = 0.0;
            BodyRateY = 0.0;
            BodyRateZ = 0.0;
            MaxBodyAxisRateRadPerSec = 0.0;

            AngularVelPitch = 0.0;
            AngularVelYaw = 0.0;
            AngularVelRoll = 0.0;

            Mass = RocketParameters.TotalMassInitial;
            Fuel = RocketParameters.PropellantMassInitial;

            Throttle = 0.0;
            GForce = 1.0;
            MachNumber = 0.0;
            DynamicPressure = 0.0;
            ThrustForce = 0.0;
            DragForce = 0.0;
            LiftForce = 0.0;
            LiftForceX = 0.0;
            LiftForceY = 0.0;
            LiftForceZ = 0.0;
            AngleOfAttackDeg = 0.0;
            HeatFlux = 0.0;
            SkinTemperature = 15.0; // 288.15 K = 15°C на уровне моря
            CoriolisAccelX = 0.0;
            CoriolisAccelY = 0.0;
            CoriolisAccelZ = 0.0;
            CentrifugalAccelY = 0.0;
            CentrifugalAccelZ = 0.0;
            GravityJ2_Radial = 0.0;
            GravityJ2_Polar = 0.0;
            LegStroke = 0.0;
            WindSpeedX = 0.0;
            WindSpeedZ = 0.0;
            TotalWindSpeed = 0.0;
            WindDirectionDeg = 0.0;
            PredictedImpactX = 0.0;
            PredictedImpactZ = 0.0;
            TerrainHeightUnderRocket = 0.0;
            AltitudeAGL = 0.0;
            TargetDistanceHoriz = Math.Sqrt(RocketParameters.TargetPadX * RocketParameters.TargetPadX + RocketParameters.TargetPadZ * RocketParameters.TargetPadZ);
            TargetAzimuthDeg = Math.Atan2(RocketParameters.TargetPadZ, RocketParameters.TargetPadX) * (180.0 / Math.PI);
            if (TargetAzimuthDeg < 0.0) TargetAzimuthDeg += 360.0;
            LandingGearDeployProgress = 1.0;
            IsBellyFlopActive = false;

            HasLiftoff = false;
            IsLanded = false;
            IsCrashed = false;
            CrashReason = string.Empty;
            MaxAltitude = 0.0;

            IsRcsActive = false;
            IsGridFinsActive = false;
            IsHoverslamActive = false;
            FlightPhase = "СТАРТОВЫЙ СТОЛ A";
        }

        /// <summary>
        /// Копирование всех полей вектора состояния без выделения памяти в куче (zero-allocation для RK4).
        /// </summary>
        public void CopyFrom(RocketState other)
        {
            if (other == null) return;

            Time = other.Time;
            PosX = other.PosX;
            PosY = other.PosY;
            PosZ = other.PosZ;
            VelX = other.VelX;
            VelY = other.VelY;
            VelZ = other.VelZ;
            Pitch = other.Pitch;
            Yaw = other.Yaw;
            Roll = other.Roll;
            BodyAxisX = other.BodyAxisX;
            BodyAxisY = other.BodyAxisY;
            BodyAxisZ = other.BodyAxisZ;
            BodyRateX = other.BodyRateX;
            BodyRateY = other.BodyRateY;
            BodyRateZ = other.BodyRateZ;
            MissionAzimuthRad = other.MissionAzimuthRad;
            MaxBodyAxisRateRadPerSec = other.MaxBodyAxisRateRadPerSec;
            AngularVelPitch = other.AngularVelPitch;
            AngularVelYaw = other.AngularVelYaw;
            AngularVelRoll = other.AngularVelRoll;
            Mass = other.Mass;
            Fuel = other.Fuel;

            Throttle = other.Throttle;
            GForce = other.GForce;
            KinematicAccel = other.KinematicAccel;
            MachNumber = other.MachNumber;
            DynamicPressure = other.DynamicPressure;
            ThrustForce = other.ThrustForce;
            GimbalAngleDegrees = other.GimbalAngleDegrees;
            DragForce = other.DragForce;
            LiftForce = other.LiftForce;
            LiftForceX = other.LiftForceX;
            LiftForceY = other.LiftForceY;
            LiftForceZ = other.LiftForceZ;
            AngleOfAttackDeg = other.AngleOfAttackDeg;
            HeatFlux = other.HeatFlux;
            SkinTemperature = other.SkinTemperature;
            CoriolisAccelX = other.CoriolisAccelX;
            CoriolisAccelY = other.CoriolisAccelY;
            CoriolisAccelZ = other.CoriolisAccelZ;
            CentrifugalAccelY = other.CentrifugalAccelY;
            CentrifugalAccelZ = other.CentrifugalAccelZ;
            GravityJ2_Radial = other.GravityJ2_Radial;
            GravityJ2_Polar = other.GravityJ2_Polar;
            LegStroke = other.LegStroke;
            WindSpeedX = other.WindSpeedX;
            WindSpeedZ = other.WindSpeedZ;
            TotalWindSpeed = other.TotalWindSpeed;
            WindDirectionDeg = other.WindDirectionDeg;
            PredictedImpactX = other.PredictedImpactX;
            PredictedImpactZ = other.PredictedImpactZ;
            TerrainHeightUnderRocket = other.TerrainHeightUnderRocket;
            AltitudeAGL = other.AltitudeAGL;
            TargetDistanceHoriz = other.TargetDistanceHoriz;
            TargetAzimuthDeg = other.TargetAzimuthDeg;
            LandingGearDeployProgress = other.LandingGearDeployProgress;
            IsBellyFlopActive = other.IsBellyFlopActive;

            HasLiftoff = other.HasLiftoff;
            IsLanded = other.IsLanded;
            IsCrashed = other.IsCrashed;
            CrashReason = other.CrashReason;
            MaxAltitude = other.MaxAltitude;
            IsRcsActive = other.IsRcsActive;
            IsGridFinsActive = other.IsGridFinsActive;
            IsHoverslamActive = other.IsHoverslamActive;
            FlightPhase = other.FlightPhase;
        }

        /// <summary>
        /// Глубокое клонирование вектора состояния (необходимо для внешнего сохранения снапшотов).
        /// </summary>
        public RocketState Clone()
        {
            RocketState copy = new RocketState();
            copy.CopyFrom(this);
            return copy;
        }

        /// <summary>Полная скорость центра масс |V| (м/с)</summary>
        public double TotalVelocity => Math.Sqrt(VelX * VelX + VelY * VelY + VelZ * VelZ);
        public double TotalSpeed => TotalVelocity;

        /// <summary>Угловая скорость по тангажу (рад/с)</summary>
        public double AngularVelocity => AngularVelPitch;

        /// <summary>Угол тангажа в градусах [0..180]</summary>
        public double PitchDegrees => (Pitch * 180.0) / Math.PI;

        /// <summary>Угол крена в градусах</summary>
        public double RollDegrees => (Roll * 180.0) / Math.PI;

        /// <summary>Угол рыскания в градусах</summary>
        public double YawDegrees => (Yaw * 180.0) / Math.PI;

        /// <summary>Остаток топлива в процентах [0..100%]</summary>
        public double FuelPercent => Math.Max(0.0, Math.Min(100.0, (Fuel / RocketParameters.PropellantMassInitial) * 100.0));

        /// <summary>Текущая тяговооруженность TWR = T / (m * g0)</summary>
        public double CurrentTWR => ThrustForce / (Mass * RocketParameters.G0);

        /// <summary>Текущий продольный момент инерции Jx(m) (кг·м²)</summary>
        public double CurrentInertiaRoll => RocketParameters.GetInertiaRoll(Mass);

        /// <summary>Текущий поперечный момент инерции Jy(m) = Jz(m) (кг·м²)</summary>
        public double CurrentInertiaPitch => RocketParameters.GetInertiaPitch(Mass);

        /// <summary>Текущее положение центра масс x_цм(m) от сопла (м)</summary>
        public double CurrentCenterOfMass => RocketParameters.GetCenterOfMass(Mass);
    }
}
