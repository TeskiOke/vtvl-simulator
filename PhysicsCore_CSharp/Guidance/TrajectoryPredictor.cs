using System;

namespace DSTU.VTVL.Guidance
{
    using DSTU.VTVL.PhysicsCore;

    /// <summary>
    /// Нормализованный кватернион ориентации Родрига–Гамильтона Λ = [q0, q1, q2, q3]^T (КР-6).
    /// Исключает кинематическую сингулярность «шарнирный замок» (Gimbal Lock) при тангаже ±90°.
    /// </summary>
    public struct QuaternionAttitude
    {
        public double Q0;
        public double Q1;
        public double Q2;
        public double Q3;

        public QuaternionAttitude(double q0, double q1, double q2, double q3)
        {
            Q0 = q0;
            Q1 = q1;
            Q2 = q2;
            Q3 = q3;
            Normalize();
        }

        public double Norm => Math.Sqrt(Q0 * Q0 + Q1 * Q1 + Q2 * Q2 + Q3 * Q3);

        /// <summary>
        /// Принудительная унитарная нормализация кватерниона.
        /// </summary>
        public void Normalize()
        {
            double n = Norm;
            if (n > 1e-12)
            {
                double inv = 1.0 / n;
                Q0 *= inv;
                Q1 *= inv;
                Q2 *= inv;
                Q3 *= inv;
            }
            else
            {
                Q0 = 1.0;
                Q1 = 0.0;
                Q2 = 0.0;
                Q3 = 0.0;
            }
        }

        /// <summary>
        /// Построение кватерниона из углов Эйлера (тангаж theta вокруг Z, рыскание psi вокруг Y, крен gamma вокруг X).
        /// </summary>
        public static QuaternionAttitude FromEuler(double pitchRad, double yawRad, double rollRad)
        {
            double hp = pitchRad * 0.5;
            double hy = yawRad * 0.5;
            double hr = rollRad * 0.5;

            double cp = Math.Cos(hp), sp = Math.Sin(hp);
            double cy = Math.Cos(hy), sy = Math.Sin(hy);
            double cr = Math.Cos(hr), sr = Math.Sin(hr);

            // Порядок вращений: q = qYaw(Y) * qPitch(Z) * qRoll(X)
            double q0 = cy * cp * cr + sy * sp * sr;
            double q1 = cy * cp * sr - sy * sp * cr;
            double q2 = sy * cp * cr + cy * sp * sr;
            double q3 = cy * sp * cr - sy * cp * sr;

            return new QuaternionAttitude(q0, q1, q2, q3);
        }

        private static void ComputeDerivative(
            double q0, double q1, double q2, double q3,
            double wx, double wy, double wz,
            out double dq0, out double dq1, out double dq2, out double dq3)
        {
            dq0 = 0.5 * (-q1 * wx - q2 * wy - q3 * wz);
            dq1 = 0.5 * (q0 * wx + q2 * wz - q3 * wy);
            dq2 = 0.5 * (q0 * wy - q1 * wz + q3 * wx);
            dq3 = 0.5 * (q0 * wz + q1 * wy - q2 * wx);
        }

        /// <summary>
        /// Интегрирование кинематических уравнений Эйлера–Пуассона на один шаг RK4 с унитарной перенормировкой.
        /// </summary>
        public void StepRK4(double omegaX, double omegaY, double omegaZ, double dt)
        {
            ComputeDerivative(Q0, Q1, Q2, Q3, omegaX, omegaY, omegaZ, out double k10, out double k11, out double k12, out double k13);

            double halfDt = 0.5 * dt;
            ComputeDerivative(Q0 + k10 * halfDt, Q1 + k11 * halfDt, Q2 + k12 * halfDt, Q3 + k13 * halfDt,
                omegaX, omegaY, omegaZ, out double k20, out double k21, out double k22, out double k23);

            ComputeDerivative(Q0 + k20 * halfDt, Q1 + k21 * halfDt, Q2 + k22 * halfDt, Q3 + k23 * halfDt,
                omegaX, omegaY, omegaZ, out double k30, out double k31, out double k32, out double k33);

            ComputeDerivative(Q0 + k30 * dt, Q1 + k31 * dt, Q2 + k32 * dt, Q3 + k33 * dt,
                omegaX, omegaY, omegaZ, out double k40, out double k41, out double k42, out double k43);

            double dt6 = dt / 6.0;
            Q0 += dt6 * (k10 + 2.0 * k20 + 2.0 * k30 + k40);
            Q1 += dt6 * (k11 + 2.0 * k21 + 2.0 * k31 + k41);
            Q2 += dt6 * (k12 + 2.0 * k22 + 2.0 * k32 + k42);
            Q3 += dt6 * (k13 + 2.0 * k23 + 2.0 * k33 + k43);

            Normalize();
        }

        /// <summary>
        /// Извлечение угла тангажа в радианах без сингулярности при 90°.
        /// </summary>
        public double ToPitchRadians()
        {
            return Math.Atan2(2.0 * (Q0 * Q3 + Q1 * Q2), 1.0 - 2.0 * (Q2 * Q2 + Q3 * Q3));
        }

        /// <summary>
        /// Угол тангажа в градусах.
        /// </summary>
        public double ToPitchDegrees() => ToPitchRadians() * (180.0 / Math.PI);
    }

    /// <summary>
    /// Модуль траекторного предиктора и навигационно-энергетического анализа (КР-6).
    /// Реализует прогноз точки падения, орбитальное смещение от вращения Земли и прецессии J2,
    /// высотную декомпозицию тяги, ограничитель TWR <= 4.0 и кватернионную кинематику.
    /// </summary>
    public static class TrajectoryPredictor
    {
        /// <summary>
        /// Прогноз 3D-точки баллистического падения (X, Z) на уровень целевой площадки targetY (м).
        /// </summary>
        public static void PredictBallisticImpactXZ(
            double posX, double posY, double posZ,
            double velX, double velY, double velZ,
            double targetY,
            out double impactX, out double impactZ)
        {
            double dy = posY - targetY;
            if (dy <= 0.0 && velY <= 0.0)
            {
                impactX = posX;
                impactZ = posZ;
                return;
            }

            double g = GravityModel.GetGravity(Math.Max(0.0, posY * 0.5));
            double disc = Math.Max(0.0, velY * velY + 2.0 * g * Math.Max(0.0, dy));
            double timeToImpact = (velY + Math.Sqrt(disc)) / g;
            double safeTime = Math.Max(0.0, timeToImpact);

            impactX = posX + velX * safeTime;
            impactZ = posZ + velZ * safeTime;
        }

        /// <summary>
        /// Задача 1 (КР-6): Прогноз горизонтальной координаты баллистического падения X (м).
        /// </summary>
        public static double PredictBallisticImpactX(double posX, double posY, double velX, double velY)
        {
            if (posY <= 0.0 && velY <= 0.0)
            {
                return posX;
            }

            double g = GravityModel.GetGravity(Math.Max(0.0, posY * 0.5));
            double disc = Math.Max(0.0, velY * velY + 2.0 * g * Math.Max(0.0, posY));
            double timeToImpact = (velY + Math.Sqrt(disc)) / g;

            return posX + velX * Math.Max(0.0, timeToImpact);
        }

        /// <summary>
        /// Сдвиг долготы трассы за счёт суточного вращения Земли за время спуска (рад, КР-6).
        /// </summary>
        public static double ComputeEarthRotationShiftRad(double deorbitTimeSec = 1164.0)
        {
            return GravityModel.EarthAngularVelocity * Math.Max(0.0, deorbitTimeSec);
        }

        /// <summary>
        /// Сдвиг долготы трассы за счёт суточного вращения Земли (градусы).
        /// </summary>
        public static double ComputeEarthRotationShiftDeg(double deorbitTimeSec = 1164.0)
        {
            return ComputeEarthRotationShiftRad(deorbitTimeSec) * (180.0 / Math.PI);
        }

        /// <summary>
        /// Смещение долготы восходящего узла ΔΩ_2 за 2 витка опорной орбиты под действием гармоники J2 (град, КР-6).
        /// </summary>
        public static double ComputeTwoOrbitNodalPrecessionDeg(double altitudeM = 200000.0, double inclinationDeg = 51.6)
        {
            double a = RocketParameters.EarthRadius + Math.Max(0.0, altitudeM);
            double n = Math.Sqrt(GravityModel.EarthMu / (a * a * a));
            double orbitPeriodSec = (2.0 * Math.PI) / n;
            double rateRadSec = GravityModel.GetNodalPrecessionRate(a, 0.0, inclinationDeg * Math.PI / 180.0);
            return rateRadSec * (2.0 * orbitPeriodSec) * (180.0 / Math.PI);
        }

        /// <summary>
        /// Пространственный промах до центра целевой баржи в горизонтальной плоскости XZ (м).
        /// </summary>
        public static double ComputeSpatialMissDistance(
            double posX,
            double posZ,
            double targetX = RocketParameters.PadB_X,
            double targetZ = 0.0)
        {
            double dx = posX - targetX;
            double dz = posZ - targetZ;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Задача 2 (КР-6): Предельно допустимый уровень дросселя [0..1], ограничивающий перегрузку TWR <= maxTwr (по умолчанию 4.0g).
        /// </summary>
        public static double ComputeMaxSafeThrottleForTWR(
            double mass,
            double maxTwr = 4.0,
            double maxThrust = RocketParameters.ThrustMax)
        {
            double safeMass = Math.Max(RocketParameters.DryMass, mass);
            if (maxThrust <= 1e-6) return 0.0;
            double allowedThrust = maxTwr * safeMass * RocketParameters.G0;
            return Math.Max(0.0, Math.Min(1.0, allowedThrust / maxThrust));
        }

        /// <summary>
        /// Идеальное приращение скорости Δv на посадочном импульсе по формуле Циолковского с учётом гравитационных потерь (м/с, КР-6).
        /// </summary>
        public static double ComputeIdealLandingDeltaV(
            double initialMass,
            double dryMass,
            double isp,
            double burnTimeSec,
            out double throttleCmd)
        {
            double safeDry = Math.Max(1.0, dryMass);
            double safeInit = Math.Max(safeDry, initialMass);
            double propUsed = safeInit - safeDry;
            double safeTime = Math.Max(1e-3, burnTimeSec);
            double safeMaxMassFlow = RocketParameters.ThrustMax / (Math.Max(1.0, isp) * RocketParameters.G0);

            throttleCmd = Math.Max(0.0, Math.Min(1.0, (propUsed / safeTime) / safeMaxMassFlow));

            double idealTs = isp * RocketParameters.G0 * Math.Log(safeInit / safeDry);
            double gravLoss = RocketParameters.G0 * safeTime;
            return Math.Max(0.0, idealTs - gravLoss);
        }

        /// <summary>
        /// Задача 3 (КР-6): Высотная декомпозиция тяги ЖРД с учётом атмосферного противодавления:
        /// T(t, h) = u * (T_vac - p_атм(h) * A_сопла).
        /// </summary>
        public static double ComputeAltitudeThrust(
            double throttle,
            double altitudeM,
            double thrustVac = 640530.0,
            double nozzleAreaM2 = 0.40)
        {
            double u = Math.Max(0.0, Math.Min(1.0, throttle));
            if (u <= 0.0) return 0.0;

            AtmosphereData atm = AtmosphereGOST4401.GetData(Math.Max(0.0, altitudeM));
            double fullThrust = Math.Max(0.0, thrustVac - atm.Pressure * Math.Max(0.0, nozzleAreaM2));
            return u * fullThrust;
        }
    }
}
