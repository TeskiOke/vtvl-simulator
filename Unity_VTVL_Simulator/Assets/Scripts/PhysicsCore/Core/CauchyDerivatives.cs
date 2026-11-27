using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Структура производных задачи Коши (dY/dt).
    /// </summary>
    public struct StateDerivatives
    {
        public double dPosX; // dx/dt = vx
        public double dPosY; // dy/dt = vy
        public double dPosZ; // dz/dt = vz

        public double dVelX; // dvx/dt = ax
        public double dVelY; // dvy/dt = ay
        public double dVelZ; // dvz/dt = az

        public double dPitch; // dTheta/dt = Omega_z
        public double dYaw;   // dPsi/dt
        public double dRoll;  // dGamma/dt

        public double dMass; // dm/dt (секундный расход топлива)
        public double dFuel; // dfuel/dt

        // Вспомогательные данные для обновления состояния
        public double ThrustForce;
        public double DragForce;
        public double LiftForce;
        public double LiftForceX;
        public double LiftForceY;
        public double LiftForceZ;
        public double GForce;
        public double KinematicAccel;
        public double Mach;
        public double DynamicPressure;
        public double AngleOfAttackDeg;
        public double HeatFlux;
        public double SkinTemperature;
        public double CoriolisAccelX;
        public double CoriolisAccelY;
        public double CoriolisAccelZ;
        public double CentrifugalAccelY;
        public double CentrifugalAccelZ;
        public double GravityJ2Radial;
        public double GravityJ2Polar;
        public double WindSpeedX;
        public double WindSpeedZ;
        public double TotalWindSpeed;
        public double WindDirectionDeg;
        public double TerrainHeightUnderRocket;
        public double AltitudeAGL;
    }

    /// <summary>
    /// Вычислитель правых частей системы 14 обыкновенных дифференциальных уравнений (ОДУ).
    /// dY/dt = f(Y, U, t) с учетом полной физики внешней среды:
    /// - Стандартная атмосфера ГОСТ 4401-81 / USSA-76 до 250 км
    /// - Аэродинамическое сопротивление и подъемная сила угла атаки / Belly-Flop
    /// - Аэродинамический нагрев Саттона-Грейвса и тепловое излучение Стефана-Больцмана
    /// - Гравитационное поле Земли с зональной гармоникой геоида J2
    /// - Кориолисово ускорение суточного вращения Земли (в топоцентрической СК ENU)
    /// </summary>
    public static class CauchyDerivatives
    {
        /// <summary>
        /// Вычисляет вектор производных состояния ракеты на основе текущих сил и управляющих воздействий.
        /// </summary>
        /// <param name="s">Текущее состояние ракеты</param>
        /// <param name="throttleCmd">Команда дросселя [0..1]</param>
        /// <param name="pitchAngle">Угол тангажа ракеты (радианы)</param>
        /// <param name="isReentryMode">Флаг аэродинамического торможения</param>
        public static StateDerivatives Evaluate(RocketState s, double throttleCmd, double pitchAngle, bool isReentryMode)
        {
            StateDerivatives d = new StateDerivatives();

            double terrainY = WorldTerrainModel.GetHeightAt(s.PosX, s.PosZ);
            double altitude = Math.Max(0.0, s.PosY);
            double agl = Math.Max(0.0, s.PosY - terrainY);
            d.TerrainHeightUnderRocket = terrainY;
            d.AltitudeAGL = agl;

            // 1. Кинематические производные координат
            d.dPosX = s.VelX;
            d.dPosY = s.VelY;
            d.dPosZ = s.VelZ;

            // 2. Дросселирование и расчёт тяги по 3D-вектору оси корпуса без закручивания
            double actualThrottle = 0.0;
            if (s.Fuel > 0.0 && throttleCmd > 0.0)
            {
                double minThrottle = s.IsHoverslamActive ? RocketParameters.LandingThrottleMin : RocketParameters.ThrottleMin;
                actualThrottle = Math.Max(minThrottle, Math.Min(1.0, throttleCmd));
            }
            double thrust = actualThrottle * RocketParameters.ThrustMax;
            d.ThrustForce = thrust;

            double ux, uy, uz;
            double axisLenSq = s.BodyAxisX * s.BodyAxisX + s.BodyAxisY * s.BodyAxisY + s.BodyAxisZ * s.BodyAxisZ;
            if (axisLenSq > 0.25)
            {
                double invLen = 1.0 / Math.Sqrt(axisLenSq);
                ux = s.BodyAxisX * invLen;
                uy = s.BodyAxisY * invLen;
                uz = s.BodyAxisZ * invLen;
            }
            else
            {
                ux = Math.Cos(pitchAngle) * Math.Cos(s.Yaw);
                uy = Math.Sin(pitchAngle);
                uz = Math.Cos(pitchAngle) * Math.Sin(s.Yaw);
            }

            double fTx = thrust * ux;
            double fTy = thrust * uy;
            double fTz = thrust * uz;

            // 3. Параметры атмосферы ГОСТ 4401-81 (0 .. 250 км) и 3D-профиль ветра ИСС-5
            AtmosphereData atm = AtmosphereGOST4401.GetData(altitude);
            AerodynamicsModel.ComputeWindVector3D(
                agl, s.Time, RocketParameters.ActiveDifficulty, RocketParameters.WindAzimuthRad,
                out double windX, out double windZ, out double windTotal, out double windDirDeg);
            d.WindSpeedX = windX;
            d.WindSpeedZ = windZ;
            d.TotalWindSpeed = windTotal;
            d.WindDirectionDeg = windDirDeg;

            double vxRel = s.VelX - (RocketParameters.EnableWindDisturbance ? windX : 0.0);
            double vyRel = s.VelY;
            double vzRel = s.VelZ - (RocketParameters.EnableWindDisturbance ? windZ : 0.0);

            // 4. Аэродинамические силы (полное 3D-сопротивление + боковой снос ветром + 3D подъемная сила)
            double mach, q, fDx, fDy, fDz;
            AerodynamicsModel.ComputeDragForce(vxRel, vyRel, vzRel, altitude, isReentryMode, out mach, out q, out fDx, out fDy, out fDz);

            // Усиленное торможение Belly-Flop фюзеляжем плашмя (BellyArea = 39.6 м², Cd = 1.35 по ИСС-3)
            if (isReentryMode && s.IsBellyFlopActive && agl > 1600.0 && altitude < 72000.0)
            {
                double extraRatio = (RocketParameters.BellyArea * 1.35) / (RocketParameters.BroadsideReentryArea * 1.10);
                fDx *= extraRatio;
                fDy *= extraRatio;
                fDz *= extraRatio;
            }

            // Поперечная парусность цилиндрического корпуса при боковом ветре (ощутимый снос на старте и посадке)
            double vRelMag = Math.Sqrt(vxRel * vxRel + vyRel * vyRel + vzRel * vzRel);
            if (vRelMag > 1e-5 && atm.Density > 1e-12 && !s.IsBellyFlopActive)
            {
                double dot = vxRel * ux + vyRel * uy + vzRel * uz;
                double perpX = vxRel - dot * ux;
                double perpY = vyRel - dot * uy;
                double perpZ = vzRel - dot * uz;
                double vPerpMag = Math.Sqrt(perpX * perpX + perpY * perpY + perpZ * perpZ);
                if (vPerpMag > 0.05)
                {
                    double qPerp = 0.5 * atm.Density * vPerpMag * vPerpMag;
                    const double sideArea = RocketParameters.Diameter * RocketParameters.Length * 0.50; // ~19.8 м²
                    double crossDrag = qPerp * sideArea * 1.05;
                    fDx -= crossDrag * (perpX / vPerpMag);
                    fDy -= crossDrag * (perpY / vPerpMag);
                    fDz -= crossDrag * (perpZ / vPerpMag);
                }
            }

            d.Mach = mach;
            d.DynamicPressure = q;
            d.DragForce = Math.Sqrt(fDx * fDx + fDy * fDy + fDz * fDz);

            // 3D-подъёмная сила от угла атаки (с усиленной площадью для режима Grid Fins / Belly-Flop)
            double vTotal = Math.Sqrt(s.VelX * s.VelX + s.VelY * s.VelY + s.VelZ * s.VelZ);
            double fLx = 0.0;
            double fLy = 0.0;
            double fLz = 0.0;
            double alphaDeg = 0.0;

            if (vRelMag > 1.0 && q > 0.01)
            {
                double vHatX = vxRel / vRelMag;
                double vHatY = vyRel / vRelMag;
                double vHatZ = vzRel / vRelMag;

                double cosAlpha = Math.Max(-1.0, Math.Min(1.0, ux * vHatX + uy * vHatY + uz * vHatZ));
                double perpX = ux - cosAlpha * vHatX;
                double perpY = uy - cosAlpha * vHatY;
                double perpZ = uz - cosAlpha * vHatZ;
                double sinAlpha = Math.Sqrt(perpX * perpX + perpY * perpY + perpZ * perpZ);

                alphaDeg = Math.Atan2(sinAlpha, cosAlpha) * (180.0 / Math.PI);
                if (sinAlpha > 1e-6)
                {
                    double liftArea = (isReentryMode && s.IsBellyFlopActive)
                        ? 24.0
                        : ((isReentryMode && s.IsGridFinsActive) ? RocketParameters.BroadsideReentryArea : RocketParameters.CrossSectionArea);

                    // Плавная формула sin(2*alpha) без разрывов на ±90°: 1.8 * 2 * sin(alpha)*cos(alpha)
                    double cL = Math.Max(-0.85, Math.Min(0.85, 3.6 * sinAlpha * cosAlpha));
                    double liftMag = q * liftArea * cL;

                    fLx = liftMag * (perpX / sinAlpha);
                    fLy = liftMag * (perpY / sinAlpha);
                    fLz = liftMag * (perpZ / sinAlpha);
                }
            }

            d.AngleOfAttackDeg = alphaDeg;
            d.LiftForceX = fLx;
            d.LiftForceY = fLy;
            d.LiftForceZ = fLz;
            d.LiftForce = Math.Sqrt(fLx * fLx + fLy * fLy + fLz * fLz);

            // 5. Аэродинамический нагрев обшивки (Саттон-Грейвс + Стефан-Больцман)
            double heatFluxWatts, skinTempCelsius;
            AerodynamicsModel.ComputeAeroHeating(
                atm.Density, vTotal, RocketParameters.NoseRadius, atm.Temperature,
                out heatFluxWatts, out skinTempCelsius);
            d.HeatFlux = heatFluxWatts;
            d.SkinTemperature = skinTempCelsius;

            // 6. Сила тяжести Ньютона с зональной гармоникой геоида J2
            double gh = GravityModel.GetGravity(altitude);
            double fGy = -s.Mass * gh;

            double aJ2Radial, aJ2Polar;
            GravityModel.GetGravityJ2(altitude, RocketParameters.LaunchLatitudeRad, out aJ2Radial, out aJ2Polar);
            // Возмущающая радиальная добавка J2 (разница с чистым монополем GM/r²)
            double r = RocketParameters.EarthRadius + altitude;
            double monopole = -(GravityModel.EarthMu / (r * r));
            double deltaJ2Radial = aJ2Radial - monopole;
            fGy += s.Mass * deltaJ2Radial;
            double fGz = s.Mass * aJ2Polar;

            d.GravityJ2Radial = deltaJ2Radial;
            d.GravityJ2Polar = aJ2Polar;

            // 7. Силы инерции во вращающейся системе координат Земли (Кориолис и центробежное ускорение)
            double aCorX, aCorY, aCorZ;
            GravityModel.ComputeCoriolisAcceleration(
                s.VelX, s.VelY, s.VelZ, RocketParameters.LaunchLatitudeRad,
                out aCorX, out aCorY, out aCorZ);
            d.CoriolisAccelX = aCorX;
            d.CoriolisAccelY = aCorY;
            d.CoriolisAccelZ = aCorZ;

            GravityModel.ComputeCentrifugalAcceleration(
                altitude, RocketParameters.LaunchLatitudeRad,
                out _, out double aCfY, out double aCfZ);
            d.CentrifugalAccelY = aCfY;
            d.CentrifugalAccelZ = aCfZ;

            // 8. Суммарные ускорения в полёте
            double massSafe = Math.Max(RocketParameters.DryMass, s.Mass);
            double ax = (fTx + fDx + fLx) / massSafe + aCorX;
            double ay = (fTy + fDy + fLy + fGy) / massSafe + aCorY;
            double az = (fTz + fDz + fLz + fGz) / massSafe + aCorZ;

            // 9. Реакция опоры стартового стола / площадки (N = mg при ay <= 0 до отрыва)
            double feltG = 1.0;
            if (agl <= 0.0 && ay <= 0.0 && !s.HasLiftoff)
            {
                ax = 0.0;
                ay = 0.0;
                az = 0.0;
                feltG = 1.0; // Состояние покоя на Земле (1 G)
            }
            else
            {
                // Ощущаемая перегрузка (акселерометр измеряет негравитационные силы)
                double fNetNonGravX = fTx + fDx + fLx;
                double fNetNonGravY = fTy + fDy + fLy;
                double fNetNonGravZ = fTz + fDz + fLz;
                double fNetNonGrav = Math.Sqrt(fNetNonGravX * fNetNonGravX + fNetNonGravY * fNetNonGravY + fNetNonGravZ * fNetNonGravZ);
                feltG = fNetNonGrav / (massSafe * RocketParameters.G0);
            }

            d.dVelX = ax;
            d.dVelY = ay;
            d.dVelZ = az;
            d.GForce = feltG;
            d.KinematicAccel = Math.Sqrt(ax * ax + ay * ay + az * az);

            // 10. Расход топлива dm/dt = - T / (Isp(h) * g0)
            double dFuel = 0.0;
            if (s.Fuel > 0.0 && actualThrottle > 0.0)
            {
                double effIsp = RocketParameters.GetEffectiveIsp(altitude);
                dFuel = -(thrust / (effIsp * RocketParameters.G0));
            }
            d.dFuel = dFuel;
            d.dMass = dFuel;

            // 11. Угловые производные
            d.dPitch = s.AngularVelPitch;
            d.dYaw = s.AngularVelYaw;
            d.dRoll = s.AngularVelRoll;

            return d;
        }
    }
}
