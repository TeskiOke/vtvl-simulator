using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Модель аэродинамических сил и коэффициентов лобового сопротивления Cd(Mach).
    /// Учитывает дозвуковой диапазон, трансзвуковой кризис (волновое сопротивление),
    /// сверхзвуковой спад и раскрытие решётчатых рулей (Grid Fins).
    /// </summary>
    public static class AerodynamicsModel
    {
        /// <summary>
        /// Возвращает коэффициент лобового сопротивления Cd ракеты в зависимости от числа Маха.
        /// Калибровано по исходному файлу 'числа маха.csv' и аэродинамическим расчётам КР-1.
        /// </summary>
        /// <param name="mach">Число Маха (M = V / a)</param>
        // Опорная сетка коэффициентов сопротивления Cd(Mach) от ИСС-3 (27.09.2026)
        private static readonly double[] MachNodes = {
            0.0, 0.2, 0.4, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1, 1.2, 1.3, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 4.5, 5.0, 5.5, 6.0
        };

        private static readonly double[] CdNodes = {
            0.42, 0.40, 0.39, 0.39, 0.40, 0.46, 0.62, 0.78, 0.74, 0.62, 0.55, 0.49, 0.45, 0.43, 0.42, 0.415, 0.41, 0.408, 0.405, 0.403, 0.40
        };

        // Производная подъёмной силы корпуса Cy_alpha (1/рад) с выходом на 10.75 на гиперзвуке M=6.0 (КР-6 / ИСС-3)
        private static readonly double[] CyAlphaNodes = {
            2.80, 2.85, 2.95, 3.10, 3.25, 3.55, 3.95, 4.40, 4.75, 5.05, 5.30, 5.80, 6.60, 7.35, 8.10, 8.75, 9.35, 9.85, 10.25, 10.55, 10.75
        };

        /// <summary>
        /// Возвращает производную коэффициента подъёмной силы Cy^alpha (1/рад) в зависимости от числа Маха.
        /// </summary>
        public static double GetLiftDerivativeCyAlpha(double mach)
        {
            if (mach <= MachNodes[0]) return CyAlphaNodes[0];
            int n = MachNodes.Length;
            if (mach >= MachNodes[n - 1]) return CyAlphaNodes[n - 1];

            for (int i = 0; i < n - 1; i++)
            {
                if (mach >= MachNodes[i] && mach <= MachNodes[i + 1])
                {
                    double t = (mach - MachNodes[i]) / (MachNodes[i + 1] - MachNodes[i]);
                    return CyAlphaNodes[i] + t * (CyAlphaNodes[i + 1] - CyAlphaNodes[i]);
                }
            }
            return CyAlphaNodes[n - 1];
        }

        /// <summary>
        /// Возвращает коэффициент лобового сопротивления Cd ракеты в зависимости от числа Маха.
        /// Точная табличная интерполяция по официальному датасету ИСС-3.
        /// </summary>
        /// <param name="mach">Число Маха (M = V / a)</param>
        public static double GetDragCoefficient(double mach)
        {
            if (mach <= MachNodes[0]) return CdNodes[0];
            int n = MachNodes.Length;
            if (mach >= MachNodes[n - 1]) return CdNodes[n - 1];

            // Табличный линейный поиск и интерполяция
            for (int i = 0; i < n - 1; i++)
            {
                if (mach >= MachNodes[i] && mach <= MachNodes[i + 1])
                {
                    double t = (mach - MachNodes[i]) / (MachNodes[i + 1] - MachNodes[i]);
                    return CdNodes[i] + t * (CdNodes[i + 1] - CdNodes[i]);
                }
            }

            return CdNodes[n - 1];
        }

        /// <summary>
        /// Расчёт вектора силы аэродинамического сопротивления F_drag (Н) в 2D-плоскости (X, Y).
        /// </summary>
        public static void ComputeDragForce(
            double vx, double vy, double altitude, bool isReentryMode,
            out double outMach, out double outQ,
            out double fDragX, out double fDragY)
        {
            ComputeDragForce(vx, vy, 0.0, altitude, isReentryMode, out outMach, out outQ, out fDragX, out fDragY, out _);
        }

        /// <summary>
        /// Расчёт полного 3D-вектора силы аэродинамического сопротивления F_drag (Н) по всем осям (X, Y, Z).
        /// </summary>
        public static void ComputeDragForce(
            double vx, double vy, double vz, double altitude, bool isReentryMode,
            out double outMach, out double outQ,
            out double fDragX, out double fDragY, out double fDragZ)
        {
            var atm = AtmosphereGOST4401.GetData(altitude);
            double v = Math.Sqrt(vx * vx + vy * vy + vz * vz);

            outMach = atm.SoundSpeed > 0.0 ? v / atm.SoundSpeed : 0.0;
            outQ = 0.5 * atm.Density * v * v;

            if (v < 1e-5 || atm.Density < 1e-12)
            {
                fDragX = 0.0;
                fDragY = 0.0;
                fDragZ = 0.0;
                return;
            }

            // Выбор площади и Cd:
            // При входе в атмосферу кормой вперёд ракета представляет собой "поршень"
            // с раскрытыми решётчатыми рулями (площадь 16 м² и Cd ~ 1.1)
            double cd = GetDragCoefficient(outMach);
            double effectiveArea = RocketParameters.CrossSectionArea;
            double effectiveCd = cd;

            if (isReentryMode && vy < 0.0 && altitude < 70000.0)
            {
                effectiveArea = RocketParameters.BroadsideReentryArea;
                effectiveCd = 1.10;
            }

            double totalDragForce = outQ * effectiveArea * effectiveCd;

            // Вектор силы сопротивления направлен строго противоположно 3D-вектору скорости
            fDragX = -totalDragForce * (vx / v);
            fDragY = -totalDragForce * (vy / v);
            fDragZ = -totalDragForce * (vz / v);
        }

        // -------------------------------------------------------------
        // Аэродинамический нагрев обшивки TPS (ИСС-4, Саттон-Грейвс)
        // -------------------------------------------------------------
        /// <summary>Константа Саттона-Грейвса для воздушной среды Земли (Вт/(м²·(кг/м³)^0.5·(м/с)³))</summary>
        public const double SuttonGravesK = 1.7415e-4;

        /// <summary>Постоянная Стефана-Больцмана sigma (Вт/(м²·К⁴))</summary>
        public const double StefanBoltzmannSigma = 5.670374e-8;

        /// <summary>Степень черноты плитки теплозащиты TPS epsilon</summary>
        public const double TpsEmissivity = 0.85;

        /// <summary>
        /// Расчёт конвективного теплового потока Саттона-Грейвса и равновесной температуры обшивки TPS.
        /// q_conv = k_SG * sqrt(rho / Rn) * V³
        /// T_skin = ((q_conv / (eps * sigma)) + T_atm⁴)^0.25 - 273.15
        /// </summary>
        /// <param name="density">Локальная плотность воздуха (кг/м³)</param>
        /// <param name="velocity">Полная скорость полета аппарата (м/с)</param>
        /// <param name="noseRadius">Эффективный радиус затупления носовой части (м)</param>
        /// <param name="ambientTempKelvin">Температура окружающего воздуха (К)</param>
        /// <param name="heatFluxWatts">Выходной тепловой поток (Вт/м²)</param>
        /// <param name="skinTempCelsius">Выходная температура поверхности плитки (°C)</param>
        public static void ComputeAeroHeating(
            double density, double velocity, double noseRadius, double ambientTempKelvin,
            out double heatFluxWatts, out double skinTempCelsius)
        {
            if (velocity < 10.0 || density < 1e-12 || noseRadius <= 0.0)
            {
                heatFluxWatts = 0.0;
                skinTempCelsius = Math.Max(-273.15, ambientTempKelvin - 273.15);
                return;
            }

            // Конвективный тепловой поток Саттона-Грейвса
            heatFluxWatts = SuttonGravesK * Math.Sqrt(density / noseRadius) * (velocity * velocity * velocity);

            // Равновесная температура излучения по закону Стефана-Больцмана
            double radTerm = heatFluxWatts / (TpsEmissivity * StefanBoltzmannSigma);
            double ambientPow4 = Math.Pow(Math.Max(1.0, ambientTempKelvin), 4.0);
            double tEquilibriumKelvin = Math.Pow(radTerm + ambientPow4, 0.25);

            skinTempCelsius = tEquilibriumKelvin - 273.15;
        }

        // -------------------------------------------------------------
        // Аэродинамика режима Belly-Flop и бокового маневра Cross-Range (ИСС-3)
        // -------------------------------------------------------------
        /// <summary>
        /// Расчет полной аэродинамики спуска в режиме Belly-Flop: лобовое сопротивление и боковая подъемная сила.
        /// </summary>
        /// <param name="q">Скоростной напор (Па)</param>
        /// <param name="alphaDeg">Угол атаки (град, 60° для Belly-Flop)</param>
        /// <param name="bankAngleRad">Угол крена для бокового маневра (радианы)</param>
        /// <param name="bellyArea">Площадь проекции фюзеляжа плашмя (м²)</param>
        /// <param name="dragForce">Сила лобового сопротивления (Н)</param>
        /// <param name="liftVertical">Вертикальная составляющая подъемной силы (Н)</param>
        /// <param name="liftLateral">Боковая составляющая подъемной силы для Cross-Range (Н)</param>
        public static void ComputeBellyFlopAero(
            double q, double alphaDeg, double bankAngleRad, double bellyArea,
            out double dragForce, out double liftVertical, out double liftLateral)
        {
            // По датасету ИСС-3: при alpha=60°: Cd ~ 1.35, Cl ~ 0.75
            // При сбалансированном угле планирования alpha=42°: Cd ~ 0.88, Cl ~ 0.75 (L/D = 0.85)
            double cd = 1.35;
            double cl = 0.75;

            if (alphaDeg <= 45.0)
            {
                cd = 0.8824;
                cl = 0.75;
            }

            dragForce = q * bellyArea * cd;
            double totalLift = q * bellyArea * cl;

            // Разложение подъемной силы вектором крена
            liftVertical = totalLift * Math.Cos(bankAngleRad);
            liftLateral = totalLift * Math.Sin(bankAngleRad);
        }

        // -------------------------------------------------------------
        // Логарифмический профиль приземного ветра (ИСС-5, закон Прандтля–фон Кармана)
        // Регуляризован у земли (1 + z / z0) для исключения сингулярности ln(0)
        // -------------------------------------------------------------

        /// <summary>
        /// Вычисляет динамическую скорость трения u* (м/с) по известной скорости ветра W10 на высоте 10 м.
        /// </summary>
        public static double ComputeFrictionVelocity(
            double windSpeedAt10m = RocketParameters.DefaultWindSpeed10m,
            double z0 = RocketParameters.DefaultRoughnessZ0,
            double kappa = RocketParameters.VonKarmanKappa)
        {
            double safeZ0 = Math.Max(1e-5, z0);
            double safeKappa = Math.Max(0.1, kappa);
            double denom = Math.Log(1.0 + 10.0 / safeZ0);
            return denom > 1e-9 ? (safeKappa * windSpeedAt10m) / denom : 0.0;
        }

        /// <summary>
        /// Расчёт скорости приземного ветра U(z) = (u*/kappa) * ln(1 + z/z0) с плавным затуханием выше пограничного слоя (2000 м).
        /// Исключает деление на ноль и -Infinity при z = 0 м.
        /// </summary>
        public static double ComputeLogWindSpeed(
            double altitude,
            double uStar,
            double z0 = RocketParameters.DefaultRoughnessZ0,
            double kappa = RocketParameters.VonKarmanKappa)
        {
            if (altitude <= 0.0) return 0.0;
            double safeZ0 = Math.Max(1e-5, z0);
            double safeKappa = Math.Max(0.1, kappa);

            double clampedZ = Math.Min(altitude, 2000.0);
            double baseWind = (uStar / safeKappa) * Math.Log(1.0 + clampedZ / safeZ0);

            if (altitude > 2000.0)
            {
                baseWind *= Math.Exp(-(altitude - 2000.0) / 3000.0);
            }
            return baseWind;
        }

        /// <summary>
        /// Вертикальный градиент (сдвиг) скорости ветра dU/dz = u* / (kappa * (z + z0)) (1/с).
        /// </summary>
        public static double ComputeLogWindGradient(
            double altitude,
            double uStar,
            double z0 = RocketParameters.DefaultRoughnessZ0,
            double kappa = RocketParameters.VonKarmanKappa)
        {
            double safeZ = Math.Max(0.0, altitude);
            double safeZ0 = Math.Max(1e-5, z0);
            double safeKappa = Math.Max(0.1, kappa);
            return uStar / (safeKappa * (safeZ + safeZ0));
        }

        /// <summary>
        /// Вычисляет полный 3D-вектор атмосферного ветра (X, Z) с учётом:
        /// - логарифмического приземного слоя (ИСС-5);
        /// - высотного струйного течения (Jet Stream на ~11 км с поворотом азимута);
        /// - детерминированных турбулентных порывов, зависящих от сложности.
        /// </summary>
        public static void ComputeWindVector3D(
            double altitudeAGL,
            double timeSec,
            SimulationDifficulty difficulty,
            double baseAzimuthRad,
            out double windX,
            out double windZ,
            out double windSpeed,
            out double windDirDeg)
        {
            if (altitudeAGL <= 0.1 || altitudeAGL >= 50000.0)
            {
                windX = 0.0;
                windZ = 0.0;
                windSpeed = 0.0;
                windDirDeg = (baseAzimuthRad * 180.0 / Math.PI + 360.0) % 360.0;
                return;
            }

            DifficultyProfile profile = DifficultySettings.GetProfile(difficulty);
            double uStar = ComputeFrictionVelocity(profile.WindSpeed10m, RocketParameters.DefaultRoughnessZ0, RocketParameters.VonKarmanKappa);
            double surfaceWind = ComputeLogWindSpeed(altitudeAGL, uStar, RocketParameters.DefaultRoughnessZ0, RocketParameters.VonKarmanKappa);

            // Тропосферное струйное течение на высоте 8..16 км (пик ~11 км)
            double jetRatio = (altitudeAGL - 11000.0) / 3800.0;
            double jetStream = profile.JetStreamPeak * Math.Exp(-jetRatio * jetRatio);

            // Плавный сдвиг направления ветра с высотой (экмановский разворот до +38°)
            double dirShiftRad = 0.66 * Math.Min(1.0, altitudeAGL / 12000.0)
                               + 0.14 * Math.Sin(timeSec * 0.17 + altitudeAGL * 0.0005);
            double currentAz = baseAzimuthRad + dirShiftRad;

            // Турбулентные порывы (наиболее сильны в приземном слое и среднем тропосферном слое)
            double gustLayerFactor = Math.Exp(-Math.Max(0.0, altitudeAGL - 1500.0) / 14000.0);
            double gust = profile.WindGustAmp * gustLayerFactor
                        * (0.6 * Math.Sin(timeSec * 0.55 + altitudeAGL * 0.012)
                         + 0.4 * Math.Cos(timeSec * 1.15 - altitudeAGL * 0.025));

            // Затухание разреженного ветра в стратосфере/мезосфере (> 25 км)
            double highAltDamping = altitudeAGL > 22000.0
                ? Math.Exp(-(altitudeAGL - 22000.0) / 5500.0)
                : 1.0;

            windSpeed = Math.Max(0.0, (surfaceWind + jetStream + gust) * highAltDamping);
            windX = windSpeed * Math.Cos(currentAz);
            windZ = windSpeed * Math.Sin(currentAz);
            windDirDeg = (currentAz * 180.0 / Math.PI) % 360.0;
            if (windDirDeg < 0.0) windDirDeg += 360.0;
        }
    }
}
