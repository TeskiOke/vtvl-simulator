using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Физические константы и паспортные характеристики ракеты-носителя VTVL-30 (Кейс 8.1 ДГТУ).
    /// Данные верифицированы по регламенту КР-1, КР-3 и ГОСТ 4401-81.
    /// </summary>
    public static class RocketParameters
    {
        // -------------------------------------------------------------
        // Планетарные константы (Земля)
        // -------------------------------------------------------------
        /// <summary>Стандартное ускорение свободного падения на уровне моря (м/с²)</summary>
        public const double G0 = 9.80665;

        /// <summary>Экваториальный радиус Земли по WGS-84 (м)</summary>
        public const double EarthRadius = 6371000.0;

        /// <summary>Высота границы космоса (линия Кармана, м)</summary>
        public const double KarmanLine = 100000.0;

        /// <summary>Географическая широта стартового стола Pad A (градусы, полигон ДГТУ 45.0° с.ш.)</summary>
        public const double LaunchLatitudeDeg = 45.0;

        /// <summary>Географическая широта стартового стола Pad A (радианы)</summary>
        public const double LaunchLatitudeRad = LaunchLatitudeDeg * Math.PI / 180.0;

        // -------------------------------------------------------------
        // Массовые и геометрические характеристики ступени (VTVL-30)
        // -------------------------------------------------------------
        /// <summary>Полная стартовая масса ступени m0 (кг)</summary>
        public const double TotalMassInitial = 30000.0;

        /// <summary>Сухая масса конструкции ступени m_dry (кг)</summary>
        public const double DryMass = 10000.0;

        /// <summary>Начальная масса заправленного топлива m_prop (кг)</summary>
        public const double PropellantMassInitial = 20000.0;
        public const double FuelMass0 = PropellantMassInitial;

        /// <summary>Внешний диаметр цилиндрической части корпуса (м)</summary>
        public const double Diameter = 1.80;

        /// <summary>Эффективный радиус затупления носовой части для аэронагрева Саттона-Грейвса (м)</summary>
        public const double NoseRadius = 0.90;

        /// <summary>Площадь поперечного сечения (мидель) КР-3 (м²)</summary>
        public const double CrossSectionArea = 2.55;

        /// <summary>Эффективная площадь торможения при спуске кормой вперед с решётчатыми рулями (м²)</summary>
        public const double BroadsideReentryArea = 16.0;

        /// <summary>Площадь проекции фюзеляжа плашмя для режима Belly-Flop (м²)</summary>
        public const double BellyArea = 39.6;

        /// <summary>Длина ступени (м)</summary>
        public const double Length = 22.0;

        // -------------------------------------------------------------
        // Двигательная установка (ДУ)
        // -------------------------------------------------------------
        /// <summary>Максимальная тяга двигателя T_max (Н)</summary>
        public const double ThrustMax = 450000.0; // 450 кН

        /// <summary>Минимальный уровень дросселирования двигателя при разгоне (40%)</summary>
        public const double ThrottleMin = 0.40;

        /// <summary>Глубокое дросселирование центрального посадочного двигателя Raptor на финальном Hoverslam (16%, TWR < 1.0 без зависания)</summary>
        public const double LandingThrottleMin = 0.16;

        /// <summary>Удельный импульс тяги на уровне моря Isp_sl (с)</summary>
        public const double SpecificImpulse = 300.0;

        /// <summary>Удельный импульс тяги в вакууме Isp_vac (с, метановая ДУ Raptor-класса)</summary>
        public const double SpecificImpulseVacuum = 385.0;

        /// <summary>
        /// Возвращает эффективный удельный импульс ДУ (с) в зависимости от высоты над уровнем моря.
        /// </summary>
        public static double GetEffectiveIsp(double altitudeM)
        {
            if (altitudeM <= 0.0) return SpecificImpulse;
            AtmosphereData atm = AtmosphereGOST4401.GetData(altitudeM);
            double vacuumFactor = Math.Max(0.0, Math.Min(1.0, 1.0 - (atm.Pressure / 101325.0)));
            return SpecificImpulse + (SpecificImpulseVacuum - SpecificImpulse) * vacuumFactor;
        }

        /// <summary>Секундный массовый расход топлива при 100% тяге q_m = T / (Isp * g0) (кг/с)</summary>
        public static readonly double MassFlowRateMax = ThrustMax / (SpecificImpulse * G0); // ~152.957432 кг/с

        // -------------------------------------------------------------
        // Навигационные координаты миссии (A -> C -> B) и случайная генерация цели
        // -------------------------------------------------------------
        /// <summary>Координата X стартового стола Pad A (м)</summary>
        public const double PadA_X = 0.0;

        /// <summary>Номинальная дистанция B по умолчанию (для обратной совместимости тестов КР-1)</summary>
        public const double PadB_X = 25270.0;

        /// <summary>Активный уровень сложности симуляции (Easy / Normal / Hard)</summary>
        public static SimulationDifficulty ActiveDifficulty = SimulationDifficulty.Normal;

        /// <summary>Динамические 3D-координаты активной цели посадки Pad B (м)</summary>
        public static double TargetPadX = 95000.0;
        public static double TargetPadY = 0.0;
        public static double TargetPadZ = 35000.0;
        public static int MissionSeed = 4201;
        public static string TargetBiomeName = "Красные Каньоны";

        /// <summary>Преобладающий азимут приземного ветра (рад)</summary>
        public static double WindAzimuthRad = 0.65;

        /// <summary>Минимальная и максимальная дистанция случайной площадки Pad B для космического профиля SpaceX (м)</summary>
        public const double RandomTargetMinRangeM = 75000.0;
        public const double RandomTargetMaxRangeM = 140000.0;

        /// <summary>
        /// Задаёт конкретные 3D-координаты площадки Pad B и синхронизирует процедурный рельеф.
        /// </summary>
        public static void SetMissionTarget(double x, double z, int seed)
        {
            MissionSeed = seed;
            TargetPadX = x;
            TargetPadZ = z;
            TargetPadY = WorldTerrainModel.ConfigureMissionWorld(seed, x, z);
            TargetBiomeName = WorldTerrainModel.GetBiomeNameRu(WorldTerrainModel.PadB_Biome);
        }

        /// <summary>
        /// Генерирует новую случайную целевую площадку Pad B в другой части мира (75–140 км, 0..360°)
        /// и случайный азимут ветра.
        /// </summary>
        public static void GenerateRandomMission(int? customSeed = null)
        {
            int seed = customSeed ?? Math.Abs(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
            Random rng = new Random(seed);
            double range = RandomTargetMinRangeM + rng.NextDouble() * (RandomTargetMaxRangeM - RandomTargetMinRangeM);
            double azimuthRad = rng.NextDouble() * Math.PI * 2.0;
            WindAzimuthRad = rng.NextDouble() * Math.PI * 2.0;

            double x = Math.Round(range * Math.Cos(azimuthRad), 1);
            double z = Math.Round(range * Math.Sin(azimuthRad), 1);
            SetMissionTarget(x, z, seed);
        }

        /// <summary>Максимально допустимая вертикальная скорость касания (м/с) по активной сложности</summary>
        public static double MaxTouchdownVy => DifficultySettings.GetProfile(ActiveDifficulty).MaxVy;

        /// <summary>Идеальная скорость мягкой посадки (м/с) по регламенту Normal</summary>
        public const double TargetTouchdownVy = 2.0;

        /// <summary>Максимально допустимая перегрузка конструкции ступени (G) по активной сложности</summary>
        public static double MaxStructuralGForce => DifficultySettings.GetProfile(ActiveDifficulty).MaxGForce;

        /// <summary>Допустимый радиус целевой посадочной площадки B (м)</summary>
        public static double BargeTargetRadius => DifficultySettings.GetProfile(ActiveDifficulty).MaxPadRadiusM;

        /// <summary>Широта полигона ДГТУ (град с.ш., КР-6)</summary>
        public const double DstuPolygonLatDeg = 47.23;

        /// <summary>Долгота полигона ДГТУ (град в.д., КР-6)</summary>
        public const double DstuPolygonLonDeg = 39.72;

        /// <summary>Широта космодрома Восточный (град с.ш., КР-6)</summary>
        public const double VostochnyLatDeg = 51.88;

        /// <summary>Долгота космодрома Восточный (град в.д., КР-6)</summary>
        public const double VostochnyLonDeg = 128.33;

        // -------------------------------------------------------------
        // Логарифмический профиль приземного ветра (ИСС-5)
        // -------------------------------------------------------------
        /// <summary>Постоянная фон Кармана κ (ИСС-5)</summary>
        public const double VonKarmanKappa = 0.40;

        /// <summary>Аэродинамическая шероховатость полигона z0 (м, степь/космодром)</summary>
        public const double DefaultRoughnessZ0 = 0.03;

        /// <summary>Аэродинамическая шероховатость морской поверхности z0 (м, для баржи ASDS)</summary>
        public const double SeaSurfaceRoughnessZ0 = 0.0002;

        /// <summary>Номинальная скорость ветра на эталонной высоте 10 м (м/с)</summary>
        public const double DefaultWindSpeed10m = 8.0;

        /// <summary>Включить аэродинамическое возмущение реальным 3D-ветром в ОДУ (активно по умолчанию)</summary>
        public static bool EnableWindDisturbance = true;

        // -------------------------------------------------------------
        // Моменты инерции и центр масс (ИСС-1 / КР-3)
        // -------------------------------------------------------------
        /// <summary>
        /// Продольный момент инерции Jx(m) (крен / roll): Jx = 0.5 * m * R² (кг·м²).
        /// </summary>
        public static double GetInertiaRoll(double mass)
        {
            double r = Diameter / 2.0;
            return 0.5 * mass * (r * r);
        }

        /// <summary>
        /// Экваториальный момент инерции Jy(m) = Jz(m) (тангаж / рыскание): Jy = 1/12 * m * (3*R² + L²) (кг·м²).
        /// </summary>
        public static double GetInertiaPitch(double mass)
        {
            double r = Diameter / 2.0;
            return (1.0 / 12.0) * mass * (3.0 * (r * r) + (Length * Length));
        }

        /// <summary>
        /// Положение центра масс x_цм(m) от донного среза двигателя (м).
        /// 11.0 м (старт m0) -> 7.5 м (пустая mdry).
        /// </summary>
        public static double GetCenterOfMass(double mass)
        {
            double massFuel = Math.Max(0.0, mass - DryMass);
            return 7.5 + (massFuel / PropellantMassInitial) * 3.5;
        }

        // -------------------------------------------------------------
        // Ограничения исполнительных органов TVC и аэродинамики (КР-1, Раздел 3.3.1)
        // -------------------------------------------------------------
        /// <summary>Максимальный угол качания сопла δ_max (град)</summary>
        public const double TvcMaxGimbalAngleDeg = 7.0;

        /// <summary>Максимальный угол качания сопла δ_max (рад)</summary>
        public const double TvcMaxGimbalAngleRad = TvcMaxGimbalAngleDeg * Math.PI / 180.0; // ~0.12217 рад

        /// <summary>Предельная скорость перекладки сопла δ_dot_max (град/с)</summary>
        public const double TvcMaxSlewRateDegPerSec = 15.0;

        /// <summary>Предельная скорость перекладки сопла δ_dot_max (рад/с)</summary>
        public const double TvcMaxSlewRateRadPerSec = TvcMaxSlewRateDegPerSec * Math.PI / 180.0; // ~0.2618 рад/с

        /// <summary>Постоянная времени привода рулевой машины T_пр (с)</summary>
        public const double TvcActuatorTimeConstant = 0.05;

        /// <summary>Производная момента демпфирования тангажа m_z^(omega_z) < 0</summary>
        public const double AerodynamicDampingMzWz = -0.20;

        /// <summary>Гарантированный посадочный резерв топлива P_L (кг) по КР-3 v3</summary>
        public const double MinLandingFuelReserve = 3500.0;

        // -------------------------------------------------------------
        // Динамика зажигания и переходных процессов ДУ (КР-3 v3, 29.09.2026)
        // -------------------------------------------------------------
        /// <summary>Чистая задержка зажигания без полезной тяги tau_ign (с)</summary>
        public const double EngineIgnitionDelay = 1.5;

        /// <summary>Время линейного набора тяги от нуля до заданного уровня tau_r (с)</summary>
        public const double EngineRampUpTime = 1.0;

        /// <summary>Полное время выхода двигателя на режим тяги tau_tot = tau_ign + tau_r (с)</summary>
        public const double EngineTotalIgnitionTime = EngineIgnitionDelay + EngineRampUpTime; // 2.5 с

        // -------------------------------------------------------------
        // Механические параметры посадочных опор (ИСС-4, Регламент 1.0)
        // -------------------------------------------------------------
        /// <summary>Количество посадочных опор (шт)</summary>
        public const int LegCount = 4;

        /// <summary>Максимальный ход штока амортизатора Delta_s_leg (м)</summary>
        public const double LegMaxStroke = 1.20;

        /// <summary>Жёсткость одного амортизатора K_leg (Н/м)</summary>
        public const double LegSpringStiffness = 80000.0;

        /// <summary>Коэффициент вязкого затухания одного амортизатора C_leg (Н·с/м)</summary>
        public const double LegDampingCoefficient = 30000.0;

        /// <summary>Радиус базы опорного контура R_stance (м)</summary>
        public const double LegStanceRadius = 5.0;

        /// <summary>Критическая вертикальная скорость смыкания опор до упора (м/с)</summary>
        public const double LegBottomingOutVelocity = 6.78;

        /// <summary>Максимально допустимый безопасный угол наклона корпуса при касании (град)</summary>
        public const double MaxSafeTouchdownTiltDeg = 5.0;

        /// <summary>Максимально допустимая безопасная горизонтальная скорость сноса (м/с)</summary>
        public const double MaxSafeHorizontalVelocity = 0.50;

        // -------------------------------------------------------------
        // Спецификация полномасштабной орбитальной ступени VTVL-180t (Паспорт ИСС-1 / КР-3)
        // -------------------------------------------------------------
        public static class Orbital180t
        {
            /// <summary>Полная стартовая масса корабля m0 (кг)</summary>
            public const double TotalMassInitial = 180000.0; // 180 тонн

            /// <summary>Сухая масса конструкции m_dry (кг, ИСС-1)</summary>
            public const double DryMass = 15000.0; // 15 тонн

            /// <summary>Начальная масса заправленного топлива m_prop (кг, ИСС-1)</summary>
            public const double PropellantMassInitial = 165000.0; // 165 тонн

            /// <summary>Внешний диаметр фюзеляжа D (м)</summary>
            public const double Diameter = 4.50;

            /// <summary>Эффективный радиус затупления носовой части (м)</summary>
            public const double NoseRadius = 2.25;

            /// <summary>Площадь проекции фюзеляжа плашмя для режима Belly-Flop (м²)</summary>
            public const double BellyArea = 225.0;

            /// <summary>Площадь поперечного сечения S_mid (м²)</summary>
            public const double CrossSectionArea = 15.904;

            /// <summary>Конструкционная длина корабля L (м, исправлено по Паспорту ИСС-1)</summary>
            public const double Length = 38.0;

            /// <summary>Координата плоскости карданов TVC от донного среза x_g (м)</summary>
            public const double GimbalPlaneX = 1.0;

            /// <summary>Максимальная суммарная тяга кластера ДУ на старте (Н)</summary>
            public const double ThrustMax = 2700000.0; // 2.7 МН (TWR0 = 1.53)

            /// <summary>Удельный импульс маршевых ДУ в пустоте Isp (с)</summary>
            public const double SpecificImpulseVacuum = 385.0;

            /// <summary>Удельный импульс маршевых ДУ на уровне моря Isp (с)</summary>
            public const double SpecificImpulseSeaLevel = 330.0;

            /// <summary>Тормозной импульс схода с орбиты (м/с)</summary>
            public const double DeltaV_Deorbit = 160.0;

            /// <summary>Резерв топлива на терминальный маневр и посадку (кг)</summary>
            public const double LandingReservePropellant = 3500.0;

            /// <summary>Целевая высота опорной орбиты (м)</summary>
            public const double TargetOrbitAltitude = 250000.0; // 250 км

            // Полиномиальные коэффициенты центровки и инерции из Паспорта ИСС-1
            private const double Sd = 240000.0;
            private const double C1 = 19.5717;
            private const double C2 = 2.1329e-5;
            private const double Bd = 6.2925e6;
            private const double B1 = 396.31;
            private const double B2 = 8.1873e-4;
            private const double B3 = 6.1376e-10;
            private const double SloshFuelCenterX = 23.19; // Центр баков при несеттлированном топливе (ИСС-1, 17.4–32.3 м)

            /// <summary>
            /// Первый статический момент масс M1(mu) относительно донного среза (кг·м).
            /// </summary>
            private static double GetFirstMoment(double mass, bool unsettledSlosh)
            {
                double mu = Math.Max(0.0, mass - DryMass);
                return unsettledSlosh
                    ? (Sd + SloshFuelCenterX * mu)
                    : (Sd + C1 * mu + C2 * mu * mu);
            }

            /// <summary>
            /// Координата центра масс x_CG(m) от донного среза сопла (м) по Паспорту ИСС-1.
            /// 22.50 м (180 т) -> 16.95 м (20.2 т Flip) -> 16.37 м (16.7 т) -> 16.00 м (15 т).
            /// При unsettledSlosh=true учитывает размазывание остатка топлива вдоль стенок баков (+0.90 м при 20.2 т).
            /// </summary>
            public static double GetCenterOfMass(double mass, bool unsettledSlosh = false)
            {
                double safeMass = Math.Max(DryMass, mass);
                return GetFirstMoment(safeMass, unsettledSlosh) / safeMass;
            }

            /// <summary>
            /// Плечо вектора тяги TVC от плоскости карданов x_g = 1.0 м (м).
            /// </summary>
            public static double GetTvcLeverArm(double mass, bool unsettledSlosh = false)
            {
                return GetCenterOfMass(mass, unsettledSlosh) - GimbalPlaneX;
            }

            /// <summary>
            /// Продольный момент инерции по крену Jx(m) = 54 944 + 2.42 * mu (кг·м²) по ИСС-1.
            /// </summary>
            public static double GetInertiaRoll(double mass)
            {
                double mu = Math.Max(0.0, mass - DryMass);
                return 54944.0 + 2.42 * mu;
            }

            /// <summary>
            /// Поперечный момент инерции тангажа/рыскания Jy(m) = Jz(m) (кг·м²) по ИСС-1.
            /// B(mu) = Bd + b1*mu + b2*mu² + b3*mu³, Jy = B(mu) - M1(mu)² / m.
            /// </summary>
            public static double GetInertiaPitch(double mass, bool unsettledSlosh = false)
            {
                double safeMass = Math.Max(DryMass, mass);
                double mu = Math.Max(0.0, safeMass - DryMass);
                double m1 = GetFirstMoment(safeMass, unsettledSlosh);

                if (unsettledSlosh)
                {
                    // Несеттлированная жидкость распределена по полной высоте баков LOX (21.58 м) и CH4 (29.03 м)
                    const double tankR = 2.20;
                    double mOx = 0.7826 * mu;
                    double mFuel = 0.2174 * mu;
                    double bOx = mOx * ((tankR * tankR) / 4.0 + (7.67 * 7.67) / 12.0 + 21.575 * 21.575);
                    double bFuel = mFuel * ((tankR * tankR) / 4.0 + (5.75 * 5.75) / 12.0 + 29.03 * 29.03);
                    double bSlosh = Bd + bOx + bFuel;
                    return bSlosh - (m1 * m1) / safeMass;
                }

                double bPoly = Bd + B1 * mu + B2 * mu * mu + B3 * mu * mu * mu;
                return bPoly - (m1 * m1) / safeMass;
            }
        }
    }
}
