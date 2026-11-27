using System;

namespace DSTU.VTVL.Guidance
{
    using DSTU.VTVL.PhysicsCore;

    /// <summary>
    /// Вычислитель параметров посадочного тормозного импульса Hoverslam (Suicide Burn).
    /// Определяет критическую высоту включения маршевого двигателя и замкнутый контур
    /// дросселирования для гашения скорости строго у поверхности посадочной площадки.
    /// </summary>
    public static class SuicideBurnCalculator
    {
        /// <summary>
        /// Расчёт теоретической высоты включения тормозного импульса h_burn (м)
        /// с учётом модели задержки зажигания и набора тяги КР-3 (tau_d = 0.5 с, tau_r = 1.0 с).
        /// </summary>
        /// <param name="mass">Текущая масса ракеты (кг)</param>
        /// <param name="altitude">Текущая высота (м)</param>
        /// <param name="verticalVelocity">Вертикальная скорость Vy (м/с, < 0 при падении)</param>
        /// <param name="safetyMargin">Коэффициент запаса по высоте (обычно 1.15..1.35)</param>
        public static double CalculateIgnitionAltitude(double mass, double altitude, double verticalVelocity, double safetyMargin = 1.085)
        {
            if (verticalVelocity >= 0.0) return 0.0;

            double gh = GravityModel.GetGravity(altitude);
            // Проектируем зажигание на 86% от максимальной тяги:
            // Это оставляет запас +14% тяги для форсирования при просадке и -46% для снижения дросселя до 40% (ThrottleMin).
            double nominalThrust = RocketParameters.ThrustMax * 0.86;
            double netAccel = (nominalThrust / mass) - gh;

            if (netAccel <= 0.1) return double.MaxValue;

            // Тормозная дистанция на установившемся режиме (гашение до целевой скорости 1.2 м/с)
            const double targetV = 1.2;
            double absVy = Math.Abs(verticalVelocity);
            double vDeltaSq = Math.Max(0.0, (absVy * absVy) - (targetV * targetV));
            double stoppingDist = vDeltaSq / (2.0 * netAccel);

            // Потеря высоты за время задержки зажигания и выхода на тягу (КР-3: tau_d = 0.5 с, tau_r = 1.0 с)
            double tRampEff = RocketParameters.EngineIgnitionDelay + 0.5 * RocketParameters.EngineRampUpTime;
            double hIgnitionLoss = absVy * tRampEff + 0.5 * gh * (tRampEff * tRampEff);

            return (stoppingDist * safetyMargin) + hIgnitionLoss;
        }

        /// <summary>
        /// Вычисляет непрерывный одноимпульсный уровень тяги для мягкого Hoverslam без зависаний и подпрыгиваний.
        /// В финальной фазе допускает глубокое дросселирование центрального двигателя до LandingThrottleMin (16%).
        /// </summary>
        public static double ComputeLandingThrottle(double mass, double altitude, double verticalVelocity, double pitchRad = Math.PI * 0.5)
        {
            double gh = GravityModel.GetGravity(altitude);
            double absVy = Math.Abs(verticalVelocity);
            double sinPitch = Math.Max(0.65, Math.Sin(pitchRad));

            if (verticalVelocity >= 0.0)
            {
                // Запрещаем дальнейший подъём вверх — сбрасываем тягу на минимальную посадку или ноль
                return altitude > 25.0 ? 0.0 : RocketParameters.LandingThrottleMin;
            }

            // Если находимся высоко (>32 м) и скорость уже почти погашена — короткая отсечка до кривой сближения
            double targetCurveAbsVy = Math.Sqrt(0.82 * 0.82 + 2.0 * 1.65 * Math.Max(0.0, altitude - 0.3));
            if (altitude > 32.0 && absVy < targetCurveAbsVy * 0.55)
            {
                return 0.0;
            }

            if (altitude <= 26.0)
            {
                // Непрерывный закон слежения по скорости спуска без остановки в воздухе (плавно сажает на -0.9 м/с)
                double velErr = absVy - targetCurveAbsVy; // > 0 => падаем быстрее кривой => нужно больше тяги
                double reqAccel = 1.65 + velErr * 2.5;
                double reqThrust = mass * Math.Max(0.0, gh + reqAccel);
                double throttle = reqThrust / (RocketParameters.ThrustMax * sinPitch);
                return Math.Max(RocketParameters.LandingThrottleMin, Math.Min(1.0, throttle));
            }

            double vSqDelta = Math.Max(0.0, (absVy * absVy) - (0.95 * 0.95));
            double requiredDecel = vSqDelta / (2.0 * Math.Max(1.0, altitude));
            double highThrust = mass * (requiredDecel + gh);
            double highThrottle = highThrust / (RocketParameters.ThrustMax * sinPitch);

            return Math.Max(RocketParameters.LandingThrottleMin, Math.Min(1.0, highThrottle));
        }

        /// <summary>
        /// Вычисляет плавный 3D-вектор целевой оси корпуса (tx, ty, tz) для гашения промаха и сноса ветром
        /// без перескоков Yaw через 180° и с плавной S-кривой вертикализации у земли.
        /// </summary>
        public static void Compute3DSteeringAxis(
            double posX, double posZ,
            double targetX, double targetZ,
            double velX, double velZ,
            double windX, double windZ,
            double agl,
            out double tx,
            out double ty,
            out double tz)
        {
            double dx = targetX - posX;
            double dz = targetZ - posZ;
            double dist = Math.Sqrt(dx * dx + dz * dz);

            // Плавный нераскачивающийся профиль сближения (без перелётов и метаний перед касанием)
            double approachCap = agl > 220.0 ? 95.0 : Math.Max(0.0, (agl - 14.0) * 0.40);
            double tGain = Math.Max(0.0, Math.Min(1.0, (agl - 60.0) / 290.0));
            double gain = 0.22 + 0.14 * tGain;
            double desiredSpeed = (dist > 0.25 && approachCap > 0.0) ? Math.Min(approachCap, dist * gain) : 0.0;
            double desiredVx = desiredSpeed > 0.0 ? desiredSpeed * (dx / dist) : 0.0;
            double desiredVz = desiredSpeed > 0.0 ? desiredSpeed * (dz / dist) : 0.0;

            double errVx = desiredVx - velX;
            double errVz = desiredVz - velZ;

            // Мягкое демпфирование скорости и ветрового сноса без колебаний
            double windComp = 0.0012;
            double velGain = agl > 50.0 ? 0.13 : 0.14;
            double posTrim = (agl > 16.0 && agl < 200.0 && dist > 1.0) ? Math.Min(0.08, dist * 0.0020) / dist : 0.0;

            double cmdX = errVx * velGain + dx * posTrim - windX * windComp;
            double cmdZ = errVz * velGain + dz * posTrim - windZ * windComp;
            double cmdHoriz = Math.Sqrt(cmdX * cmdX + cmdZ * cmdZ);

            // Спокойная S-огибающая допустимого наклона (без резких бросков перед касанием)
            double maxTiltRad;
            if (agl <= 2.5) maxTiltRad = 0.046;
            else if (agl <= 28.0)
            {
                double t = (agl - 2.5) / 25.5;
                maxTiltRad = 0.046 + (0.24 - 0.046) * (t * t * (3.0 - 2.0 * t));
            }
            else if (agl <= 120.0)
            {
                double t = (agl - 28.0) / 92.0;
                maxTiltRad = 0.24 + (0.44 - 0.24) * (t * t * (3.0 - 2.0 * t));
            }
            else maxTiltRad = 0.50;

            double tiltRad = Math.Min(maxTiltRad, cmdHoriz);
            if (cmdHoriz > 1e-5 && tiltRad > 1e-5)
            {
                double sinT = Math.Sin(tiltRad);
                double cosT = Math.Cos(tiltRad);
                tx = sinT * (cmdX / cmdHoriz);
                ty = cosT;
                tz = sinT * (cmdZ / cmdHoriz);
            }
            else
            {
                tx = 0.0;
                ty = 1.0;
                tz = 0.0;
            }
        }

        /// <summary>
        /// Совместимая обёртка для расчёта углов Pitch/Yaw из 3D-вектора наведения.
        /// </summary>
        public static void Compute3DSteering(
            double posX, double posZ,
            double targetX, double targetZ,
            double velX, double velZ,
            double windX, double windZ,
            double agl,
            out double pitchRad,
            out double yawRad)
        {
            Compute3DSteeringAxis(posX, posZ, targetX, targetZ, velX, velZ, windX, windZ, agl, out double tx, out double ty, out double tz);
            double horiz = Math.Sqrt(tx * tx + tz * tz);
            pitchRad = Math.Atan2(ty, Math.Max(1e-9, horiz));
            yawRad = horiz > 1e-5 ? Math.Atan2(tz, tx) : Math.Atan2(targetZ - posZ, targetX - posX);
        }

        /// <summary>
        /// Вычисляет корректирующий угол наклона вектора тяги для наведения на центр посадочной баржи B.
        /// </summary>
        /// <param name="currentX">Текущая координата X (м)</param>
        /// <param name="targetPadX">Координата посадочной баржи B (м)</param>
        /// <param name="currentVx">Текущая горизонтальная скорость Vx (м/с)</param>
        public static double ComputeSteeringTilt(double currentX, double targetPadX, double currentVx)
        {
            double dx = targetPadX - currentX;
            // Целевая горизонтальная скорость сближения: пропорционально смещению, макс ±15 м/с
            double targetVx = Math.Max(-15.0, Math.Min(15.0, dx * 0.10));
            double errVx = targetVx - currentVx;

            // Ограничение отклонения вектора тяги не более ±5 градусов (±0.087 радиан)
            return Math.Max(-0.087, Math.Min(0.087, -errVx * 0.035));
        }
    }
}
