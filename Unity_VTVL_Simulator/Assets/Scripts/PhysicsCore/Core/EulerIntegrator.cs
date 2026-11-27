using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Явный численный интегратор 1-го порядка точности Эйлера.
    /// Используется для сравнительного анализа точности и вычисления
    /// относительной погрешности интегрирования относительно метода RK4.
    /// </summary>
    public static class EulerIntegrator
    {
        /// <summary>
        /// Выполняет один шаг интегрирования методом Эйлера: Y_{n+1} = Y_n + dt * f(Y_n, U_n, t_n).
        /// </summary>
        /// <param name="s">Состояние ракеты</param>
        /// <param name="dt">Шаг по времени (с)</param>
        /// <param name="throttle">Команда тяги [0..1]</param>
        /// <param name="pitchAngle">Угол тангажа (радианы)</param>
        /// <param name="isReentryMode">Режим спуска в атмосфере</param>
        public static void Step(RocketState s, double dt, double throttle, double pitchAngle, bool isReentryMode)
        {
            StateDerivatives d = CauchyDerivatives.Evaluate(s, throttle, pitchAngle, isReentryMode);

            s.PosX += d.dPosX * dt;
            s.PosY += d.dPosY * dt;
            s.PosZ += d.dPosZ * dt;

            s.VelX += d.dVelX * dt;
            s.VelY += d.dVelY * dt;
            s.VelZ += d.dVelZ * dt;

            s.Mass = Math.Max(RocketParameters.DryMass, s.Mass + d.dMass * dt);
            s.Fuel = Math.Max(0.0, s.Fuel + d.dFuel * dt);

            s.Time += dt;

            s.GForce = d.GForce;
            s.MachNumber = d.Mach;
            s.DynamicPressure = d.DynamicPressure;
            s.ThrustForce = d.ThrustForce;
            s.DragForce = d.DragForce;
            s.LiftForce = d.LiftForce;
            s.LiftForceX = d.LiftForceX;
            s.LiftForceY = d.LiftForceY;
            s.LiftForceZ = d.LiftForceZ;
            s.AngleOfAttackDeg = d.AngleOfAttackDeg;
            s.HeatFlux = d.HeatFlux;
            s.SkinTemperature = d.SkinTemperature;
            s.CoriolisAccelX = d.CoriolisAccelX;
            s.CoriolisAccelY = d.CoriolisAccelY;
            s.CoriolisAccelZ = d.CoriolisAccelZ;
            s.CentrifugalAccelY = d.CentrifugalAccelY;
            s.CentrifugalAccelZ = d.CentrifugalAccelZ;
            s.GravityJ2_Radial = d.GravityJ2Radial;
            s.GravityJ2_Polar = d.GravityJ2Polar;
            s.WindSpeedX = d.WindSpeedX;
            s.WindSpeedZ = d.WindSpeedZ;
            s.TotalWindSpeed = d.TotalWindSpeed;
            s.WindDirectionDeg = d.WindDirectionDeg;
            s.TerrainHeightUnderRocket = d.TerrainHeightUnderRocket;
            s.AltitudeAGL = d.AltitudeAGL;

            DSTU.VTVL.Guidance.TrajectoryPredictor.PredictBallisticImpactXZ(
                s.PosX, s.PosY, s.PosZ, s.VelX, s.VelY, s.VelZ, RocketParameters.TargetPadY,
                out double predX, out double predZ);
            s.PredictedImpactX = predX;
            s.PredictedImpactZ = predZ;

            double rdx = RocketParameters.TargetPadX - s.PosX;
            double rdz = RocketParameters.TargetPadZ - s.PosZ;
            s.TargetDistanceHoriz = Math.Sqrt(rdx * rdx + rdz * rdz);
            double azDeg = Math.Atan2(rdz, rdx) * (180.0 / Math.PI);
            if (azDeg < 0.0) azDeg += 360.0;
            s.TargetAzimuthDeg = azDeg;
            s.Throttle = throttle;

            if (s.PosY > 2.0)
            {
                s.HasLiftoff = true;
            }
            if (s.PosY > s.MaxAltitude)
            {
                s.MaxAltitude = s.PosY;
            }
        }
    }
}
