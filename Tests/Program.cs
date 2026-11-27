using System;
using System.IO;
using DSTU.VTVL.PhysicsCore;
using DSTU.VTVL.Guidance;

namespace DSTU.VTVL.Tests
{
    class Program
    {
        static int _passedCount = 0;
        static int _failedCount = 0;

        static void AssertTrue(bool condition, string testName, string details = "")
        {
            if (condition)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("[PASS] ");
                Console.ResetColor();
                Console.WriteLine($"{testName} {details}");
                _passedCount++;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.Write("[FAIL] ");
                Console.ResetColor();
                Console.WriteLine($"{testName} {details}");
                _failedCount++;
            }
        }

        static int Main(string[] args)
        {
            Console.WriteLine("================================================================================");
            Console.WriteLine("     🧪 АВТОМАТИЗИРОВАННЫЙ ТЕСТОВЫЙ КОМПЛЕКС ФИЗИЧЕСКОГО ЯДРА VTVL-30 / 180t     ");
            Console.WriteLine("     (ГОСТ 4401-81, J2, Кориолис, Саттон-Грейвс, Belly-Flop, Кельвин-Фойгт)      ");
            Console.WriteLine("================================================================================\n");

            TestAtmosphereGOST4401();
            TestGravityModelAndJ2();
            TestCoriolisAndCentrifugalForces();
            TestAeroHeatingSuttonGraves();
            TestBellyFlopAndAngleOfAttackLift();
            TestLandingGearContactMechanics();
            TestFullTrajectoryRK4Integration();
            TestCodebaseAndLifecycleIntegrity();
            TestTeamSubmissionsISS1_ISS3_ISS5_KR6();
            TestSpaceX3DDifficultyAndWind();
            TestSmoothAttitudeNoHoverAndCleanHud();

            Console.WriteLine("\n================================================================================");
            Console.WriteLine($"ИТОГИ ВЕРИФИКАЦИИ: Пройдено: {_passedCount} | Ошибок: {_failedCount}");
            if (_failedCount == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("✅ ВСЕ ФИЗИЧЕСКИЕ ТЕСТЫ УСПЕШНО ПРОЙДЕНЫ! ФИЗИКА МИРА СООТВЕТСТВУЕТ ТЗ.");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("❌ ИМЕЮТСЯ ПРОВАЛЕННЫЕ ТЕСТЫ.");
                Console.ResetColor();
            }
            Console.WriteLine("================================================================================");

            return _failedCount == 0 ? 0 : 1;
        }

        static void TestAtmosphereGOST4401()
        {
            Console.WriteLine("--- 1. Тестирование расширенной атмосферы ГОСТ 4401-81 (0 .. 250 км) ---");

            var seaLevel = AtmosphereGOST4401.GetData(0.0);
            AssertTrue(Math.Abs(seaLevel.Density - 1.225) < 1e-3, "Плотность на уровне моря", $"rho = {seaLevel.Density:F4} кг/м³ (ожидалось 1.225)");
            AssertTrue(Math.Abs(seaLevel.Temperature - 288.15) < 1e-2, "Температура на уровне моря", $"T = {seaLevel.Temperature:F2} K (ожидалось 288.15 K)");
            AssertTrue(Math.Abs(seaLevel.SoundSpeed - 340.29) < 0.5, "Скорость звука на уровне моря", $"a = {seaLevel.SoundSpeed:F2} м/с (ожидалось 340.29)");

            var karman = AtmosphereGOST4401.GetData(100000.0);
            AssertTrue(karman.Density < 1e-5 && karman.Density > 1e-7, "Плотность на линии Кармана (100 км)", $"rho = {karman.Density:E3} кг/м³");

            var thermosphere = AtmosphereGOST4401.GetData(250000.0);
            AssertTrue(thermosphere.Temperature > 900.0, "Термосферный разогрев на 250 км", $"T = {thermosphere.Temperature:F1} K (> 900 K)");
            AssertTrue(thermosphere.Density < 1e-10, "Плотность на орбите 250 км (вакуум)", $"rho = {thermosphere.Density:E3} кг/м³");
            Console.WriteLine();
        }

        static void TestGravityModelAndJ2()
        {
            Console.WriteLine("--- 2. Тестирование гравитации Ньютона и зональной гармоники J2 ---");

            double g0 = GravityModel.GetGravity(0.0);
            AssertTrue(Math.Abs(g0 - 9.80665) < 1e-4, "Ускорение g на уровне моря", $"g = {g0:F5} м/с²");

            double g120 = GravityModel.GetGravity(120000.0);
            AssertTrue(Math.Abs(g120 - 9.447) < 0.05, "Ускорение g в апогее (120 км)", $"g = {g120:F4} м/с² (теория ~9.447)");

            double aRadial, aPolar;
            GravityModel.GetGravityJ2(120000.0, 45.0 * Math.PI / 180.0, out aRadial, out aPolar);
            AssertTrue(Math.Abs(aPolar) > 0.005 && Math.Abs(aPolar) < 0.03, "Полярное ускорение J2 на широте 45°", $"a_phi = {aPolar:F4} м/с²");

            double precRate = GravityModel.GetNodalPrecessionRate(RocketParameters.EarthRadius + 250000.0, 0.001, 51.6 * Math.PI / 180.0);
            double precDegDay = precRate * (180.0 / Math.PI) * 86400.0;
            AssertTrue(precDegDay < -3.0 && precDegDay > -8.0, "Вековая прецессия долготы восходящего узла (ISS 51.6°)", $"dOmega/dt = {precDegDay:F2} град/сутки (~ -5°)");
            Console.WriteLine();
        }

        static void TestCoriolisAndCentrifugalForces()
        {
            Console.WriteLine("--- 3. Тестирование сил инерции вращения Земли (Кориолис и центробежная) ---");

            double latRad = 45.0 * Math.PI / 180.0;
            double aCorX, aCorY, aCorZ;

            // Движение на восток (vx = 500 м/с): эффект Этвеша дает направленное вверх ускорение
            GravityModel.ComputeCoriolisAcceleration(500.0, 0.0, 0.0, latRad, out aCorX, out aCorY, out aCorZ);
            AssertTrue(aCorY > 0.0, "Эффект Этвеша (полет на восток -> подъем вверх)", $"a_cor,y = {aCorY:F4} м/с² > 0");
            AssertTrue(aCorZ < 0.0, "Отклонение вправо в Сев. полушарии (полет на восток -> смещение к югу)", $"a_cor,z = {aCorZ:F4} м/с² < 0");

            // Движение вертикально вверх (vy = 1000 м/с): смещение на запад
            GravityModel.ComputeCoriolisAcceleration(0.0, 1000.0, 0.0, latRad, out aCorX, out aCorY, out aCorZ);
            AssertTrue(aCorX < 0.0, "Кориолисово отклонение набора высоты (на запад, отрицательный X)", $"a_cor,x = {aCorX:F4} м/с² < 0");

            double aCfX, aCfY, aCfZ;
            GravityModel.ComputeCentrifugalAcceleration(0.0, latRad, out aCfX, out aCfY, out aCfZ);
            AssertTrue(aCfY > 0.015 && aCfY < 0.025, "Центробежное ускорение Земли на уровне моря (вертикаль)", $"a_cf,y = {aCfY:F4} м/с² (~0.017)");
            Console.WriteLine();
        }

        static void TestAeroHeatingSuttonGraves()
        {
            Console.WriteLine("--- 4. Тестирование аэродинамического нагрева Саттона-Грейвса ---");

            double heatFlux, skinTemp;
            // Скорость 1000 м/с в стратосфере (h=20 км, rho=0.0889 кг/м³, T=216.65 K)
            AerodynamicsModel.ComputeAeroHeating(0.0889, 1000.0, 0.90, 216.65, out heatFlux, out skinTemp);
            double heatFluxKW = heatFlux / 1000.0;

            AssertTrue(heatFluxKW > 40.0 && heatFluxKW < 70.0, "Тепловой поток Саттона-Грейвса при V=1000 м/с", $"q = {heatFluxKW:F1} кВт/м² (~54.7 кВт/м²)");
            AssertTrue(skinTemp > 650.0 && skinTemp < 850.0, "Равновесная температура плитки TPS (Стефан-Больцман)", $"T_skin = {skinTemp:F1} °C (~750 °C)");
            Console.WriteLine();
        }

        static void TestBellyFlopAndAngleOfAttackLift()
        {
            Console.WriteLine("--- 5. Тестирование аэродинамики Belly-Flop и подъемной силы ---");

            double dragForce, liftVert, liftLat;
            double q = 10000.0; // 10 кПа скоростной напор
            AerodynamicsModel.ComputeBellyFlopAero(q, 60.0, 0.0, RocketParameters.BellyArea, out dragForce, out liftVert, out liftLat);

            double expectedCd = 1.35;
            double expectedCl = 0.75;
            double calcCd = dragForce / (q * RocketParameters.BellyArea);
            double calcCl = liftVert / (q * RocketParameters.BellyArea);

            AssertTrue(Math.Abs(calcCd - expectedCd) < 1e-3, "Коэффициент лобового сопротивления Belly-Flop Cd (alpha=60°)", $"Cd = {calcCd:F2}");
            AssertTrue(Math.Abs(calcCl - expectedCl) < 1e-3, "Коэффициент подъемной силы Belly-Flop Cl (alpha=60°)", $"Cl = {calcCl:F2}");

            // Проверка бокового маневра Cross-Range при крене 45 градусов
            AerodynamicsModel.ComputeBellyFlopAero(q, 60.0, Math.PI / 4.0, RocketParameters.BellyArea, out dragForce, out liftVert, out liftLat);
            AssertTrue(Math.Abs(liftVert - liftLat) < 1.0, "Симметрия боковой и вертикальной подъемной силы при крене 45°", $"L_vert={liftVert:F0} Н, L_lat={liftLat:F0} Н");
            Console.WriteLine();
        }

        static void TestLandingGearContactMechanics()
        {
            Console.WriteLine("--- 6. Тестирование упруго-диссипативной модели посадочных опор (Кельвин-Фойгт) ---");

            // Идеальное мягкое касание (Vy = -1.0 м/с, снос 0.1 м/с, наклон 1.0°)
            var contactNormal = LandingGearContact.Evaluate(-0.25, -1.0, 0.1, 1.0, 13500.0);
            AssertTrue(contactNormal.IsLanded && !contactNormal.IsCrashed, "Штатная посадка Normal (Vy=1.0 м/с)", $"{contactNormal.OutcomeCategory}: {contactNormal.Message}");

            // Аварийное касание с пробоем амортизаторов (Vy = -7.5 м/с > 6.78 м/с)
            var contactHardCrash = LandingGearContact.Evaluate(-1.25, -7.5, 0.1, 1.0, 13500.0);
            AssertTrue(contactHardCrash.IsCrashed, "Авария: пробой амортизаторов (Bottoming Out)", $"{contactHardCrash.OutcomeCategory}: {contactHardCrash.Message}");

            // Аварийное опрокидывание ступени (наклон 18° > 15°)
            var contactTiltCrash = LandingGearContact.Evaluate(-0.2, -1.0, 0.1, 18.0, 13500.0);
            AssertTrue(contactTiltCrash.IsCrashed && contactTiltCrash.OutcomeCategory == "Overturned", "Авария: опрокидывание на бок при наклоне 18°", $"{contactTiltCrash.OutcomeCategory}: {contactTiltCrash.Message}");
            Console.WriteLine();
        }

        static void TestFullTrajectoryRK4Integration()
        {
            Console.WriteLine("--- 7. Сквозной интеграционный тест полной 3D-траектории SpaceX VTVL-30 (RK4) ---");

            RocketParameters.ActiveDifficulty = SimulationDifficulty.Normal;
            RocketParameters.EnableWindDisturbance = true;
            RocketParameters.GenerateRandomMission(202);

            RocketState state = new RocketState();
            AutopilotGNC autopilot = new AutopilotGNC();

            double dt = 0.02; // 50 Гц
            double maxHeatFlux = 0.0;
            double maxSkinTemp = 0.0;
            double maxAlt = 0.0;
            double maxGForce = 0.0;
            double maxSpeed = 0.0;

            while (state.Time < 900.0)
            {
                double terrainY = WorldTerrainModel.GetHeightAt(state.PosX, state.PosZ);
                double agl = state.PosY - terrainY;
                state.TerrainHeightUnderRocket = terrainY;
                state.AltitudeAGL = Math.Max(0.0, agl);

                var cmd = autopilot.Update(state, dt);
                bool isReentry = (state.VelY < 0.0 && agl < 75000.0);

                RK4Integrator.Step(state, dt, cmd.Throttle, state.Pitch, isReentry);

                if (state.PosY > maxAlt) maxAlt = state.PosY;
                if (state.GForce > maxGForce) maxGForce = state.GForce;
                double speed = state.TotalVelocity;
                if (speed > maxSpeed) maxSpeed = speed;
                if (state.HeatFlux > maxHeatFlux) maxHeatFlux = state.HeatFlux;
                if (state.SkinTemperature > maxSkinTemp) maxSkinTemp = state.SkinTemperature;

                double postTerrainY = WorldTerrainModel.GetHeightAt(state.PosX, state.PosZ);
                double postAgl = state.PosY - postTerrainY;
                state.TerrainHeightUnderRocket = postTerrainY;
                state.AltitudeAGL = Math.Max(0.0, postAgl);

                if ((postAgl <= 0.0 && state.HasLiftoff) || state.IsLanded || state.IsCrashed)
                {
                    if (postAgl < 0.0) state.PosY = postTerrainY;
                    double vH = Math.Sqrt(state.VelX * state.VelX + state.VelZ * state.VelZ);
                    double tiltDeg = Math.Abs(state.PitchDegrees - 90.0);
                    double padDist = Math.Sqrt(
                        Math.Pow(state.PosX - RocketParameters.TargetPadX, 2) +
                        Math.Pow(state.PosZ - RocketParameters.TargetPadZ, 2));
                    var contact = LandingGearContact.Evaluate(
                        postAgl, state.VelY, vH, tiltDeg, state.Mass,
                        RocketParameters.ActiveDifficulty, padDist, checkDifficultyLimits: true);
                    state.LegStroke = contact.Stroke;
                    state.IsLanded = contact.IsLanded;
                    state.IsCrashed = contact.IsCrashed;
                    break;
                }
            }

            double distToPadB3D = Math.Sqrt(
                Math.Pow(state.PosX - RocketParameters.TargetPadX, 2) +
                Math.Pow(state.PosZ - RocketParameters.TargetPadZ, 2));
            double range3D = Math.Sqrt(
                RocketParameters.TargetPadX * RocketParameters.TargetPadX +
                RocketParameters.TargetPadZ * RocketParameters.TargetPadZ);

            AssertTrue(maxAlt >= RocketParameters.KarmanLine, "Выход в космос за линию Кармана (> 100 км)", $"H_max = {maxAlt / 1000.0:F2} км");
            AssertTrue(range3D >= 75000.0, "Дальность космического перелёта >= 75 км", $"Range = {range3D / 1000.0:F2} км ({RocketParameters.TargetBiomeName})");
            AssertTrue(maxGForce <= 6.0, "Безопасная перегрузка при Entry Burn (G_max <= 6.0 G)", $"G_max = {maxGForce:F2} G");
            AssertTrue(maxSkinTemp >= 400.0, "Регистрация нагрева плитки TPS (T_skin >= 400 °C)", $"T_skin_max = {maxSkinTemp:F0} °C, Q_max = {maxHeatFlux / 1000.0:F1} кВт/м²");
            AssertTrue(state.IsLanded && !state.IsCrashed, "Успешная мягкая 3D-посадка на случайную Pad B (PASS)", $"Исход: IsLanded={state.IsLanded}");
            AssertTrue(Math.Abs(state.VelY) <= 2.0, "Вертикальная скорость касания [Normal] (|Vy| <= 2.0 м/с)", $"Vy = {state.VelY:F2} м/с");
            AssertTrue(distToPadB3D <= 15.0, "Точность 3D-попадания на Pad B (<= 15 м)", $"Ошибка = {distToPadB3D:F2} м (Pad B=({RocketParameters.TargetPadX:F0}, {RocketParameters.TargetPadY:F0}, {RocketParameters.TargetPadZ:F0}))");
            Console.WriteLine();
        }

        static string FindProjectRoot()
        {
            string[] candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string start in candidates)
            {
                DirectoryInfo dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "PhysicsCore_CSharp")) &&
                        Directory.Exists(Path.Combine(dir.FullName, "Unity_VTVL_Simulator")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            return Directory.GetCurrentDirectory();
        }

        static void TestCodebaseAndLifecycleIntegrity()
        {
            Console.WriteLine("--- 8. Тестирование целостности кода, перезапуска (Reset) и синхронизации ---");

            // 1. Тест zero-allocation CopyFrom (PERF-01)
            RocketState src = new RocketState();
            src.PosX = 12345.6;
            src.PosY = 54321.0;
            src.PosZ = -12.34;
            src.VelX = 321.0;
            src.VelY = -45.6;
            src.VelZ = 7.89;
            src.Pitch = 1.1;
            src.AngularVelPitch = -0.08;
            src.Mass = 18500.0;
            src.Fuel = 8500.0;
            src.CentrifugalAccelY = 0.017;
            src.LegStroke = 0.14;
            src.FlightPhase = "ТЕСТОВАЯ ФАЗА";

            RocketState dst = new RocketState();
            dst.CopyFrom(src);
            bool copyOk = dst.PosX == src.PosX && dst.PosY == src.PosY && dst.PosZ == src.PosZ &&
                          dst.VelX == src.VelX && dst.VelY == src.VelY && dst.VelZ == src.VelZ &&
                          dst.Pitch == src.Pitch && dst.AngularVelPitch == src.AngularVelPitch &&
                          dst.Mass == src.Mass && dst.Fuel == src.Fuel &&
                          dst.CentrifugalAccelY == src.CentrifugalAccelY && dst.LegStroke == src.LegStroke &&
                          dst.FlightPhase == src.FlightPhase;
            AssertTrue(copyOk, "Zero-allocation копирование состояния RocketState.CopyFrom (PERF-01)");

            // 2. Тест 3D-сопротивления по оси Z (MAJ-03)
            AerodynamicsModel.ComputeDragForce(100.0, 0.0, 50.0, 1000.0, false, out _, out _, out double fDx, out _, out double fDz);
            AssertTrue(fDz < 0.0 && fDx < 0.0, "3D аэродинамическое сопротивление гасит боковую скорость VelZ (MAJ-03)", $"fDx={fDx:F1} Н, fDz={fDz:F1} Н");

            // 3. Тест полного цикла: Полёт #1 -> Reset -> Полёт #2 (CRIT-02, MAJ-01, MAJ-02, MAJ-03)
            RocketParameters.ActiveDifficulty = SimulationDifficulty.Normal;
            RocketParameters.EnableWindDisturbance = true;
            RocketParameters.GenerateRandomMission(202);

            RocketState state = new RocketState();
            AutopilotGNC autopilot = new AutopilotGNC();
            double dt = 0.02;
            double maxAngVel = 0.0;

            void SimulateToEnd()
            {
                while (state.Time < 900.0)
                {
                    double terrainY = WorldTerrainModel.GetHeightAt(state.PosX, state.PosZ);
                    double agl = state.PosY - terrainY;
                    state.TerrainHeightUnderRocket = terrainY;
                    state.AltitudeAGL = Math.Max(0.0, agl);

                    var cmd = autopilot.Update(state, dt);
                    bool isReentry = (state.VelY < 0.0 && agl < 75000.0);
                    RK4Integrator.Step(state, dt, cmd.Throttle, state.Pitch, isReentry);

                    if (Math.Abs(state.AngularVelPitch) > maxAngVel)
                        maxAngVel = Math.Abs(state.AngularVelPitch);

                    double postTerrainY = WorldTerrainModel.GetHeightAt(state.PosX, state.PosZ);
                    double postAgl = state.PosY - postTerrainY;
                    state.TerrainHeightUnderRocket = postTerrainY;
                    state.AltitudeAGL = Math.Max(0.0, postAgl);

                    if ((postAgl <= 0.0 && state.HasLiftoff) || state.IsLanded || state.IsCrashed)
                    {
                        if (postAgl < 0.0) state.PosY = postTerrainY;
                        double vH = Math.Sqrt(state.VelX * state.VelX + state.VelZ * state.VelZ);
                        double tiltDeg = Math.Abs(state.PitchDegrees - 90.0);
                        double padDist = Math.Sqrt(
                            Math.Pow(state.PosX - RocketParameters.TargetPadX, 2) +
                            Math.Pow(state.PosZ - RocketParameters.TargetPadZ, 2));
                        var contact = LandingGearContact.Evaluate(
                            postAgl, state.VelY, vH, tiltDeg, state.Mass,
                            RocketParameters.ActiveDifficulty, padDist, checkDifficultyLimits: true);
                        state.LegStroke = contact.Stroke;
                        state.IsLanded = contact.IsLanded;
                        state.IsCrashed = contact.IsCrashed;
                        break;
                    }
                }
            }

            SimulateToEnd();
            double flight1X = state.PosX;
            double flight1Z = state.PosZ;
            double flight1Stroke = state.LegStroke;
            double flight1CentrifugalY = state.CentrifugalAccelY;

            AssertTrue(flight1Stroke > 0.05 && flight1Stroke < RocketParameters.LegMaxStroke,
                "Срабатывание амортизаторов шасси при посадке (MAJ-01)",
                $"LegStroke = {flight1Stroke * 100.0:F1} см");
            AssertTrue(maxAngVel > 0.01,
                "Расчёт ненулевой угловой скорости тангажа AngularVelPitch (MAJ-02)",
                $"max |omega_z| = {maxAngVel:F4} рад/с");
            AssertTrue(flight1CentrifugalY > 0.015,
                "Подключение центробежного ускорения в RocketState (MAJ-03)",
                $"CentrifugalAccelY = {flight1CentrifugalY:F4} м/с²");

            // Сброс и повторный старт (CRIT-02)
            state.Reset();
            autopilot.Reset();
            SimulateToEnd();
            double flight2DistErr = Math.Sqrt(
                Math.Pow(state.PosX - RocketParameters.TargetPadX, 2) +
                Math.Pow(state.PosZ - RocketParameters.TargetPadZ, 2));
            double repeatDelta = Math.Sqrt(Math.Pow(state.PosX - flight1X, 2) + Math.Pow(state.PosZ - flight1Z, 2));

            AssertTrue(state.IsLanded && !state.IsCrashed && state.MaxAltitude >= RocketParameters.KarmanLine && flight2DistErr <= 15.0 && repeatDelta < 1e-6,
                "Повторный запуск после Reset() до точной 3D-посадки на Pad B (CRIT-02)",
                $"H2_max={state.MaxAltitude / 1000.0:F2} км, Err2={flight2DistErr:F2} м, дельта с 1-м полётом={repeatDelta:E1} м");

            // 4. Побайтовая идентичность зеркал PhysicsCore_CSharp и Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore
            string root = FindProjectRoot();
            string srcRoot = Path.Combine(root, "PhysicsCore_CSharp");
            string dstRoot = Path.Combine(root, "Unity_VTVL_Simulator", "Assets", "Scripts", "PhysicsCore");
            string[] subDirs = { "Core", "Guidance", "UnityAdapters" };
            int checkedFiles = 0;
            bool allSynced = true;
            string mismatchDetails = "";

            foreach (string sub in subDirs)
            {
                string srcDir = Path.Combine(srcRoot, sub);
                string dstDir = Path.Combine(dstRoot, sub);
                if (!Directory.Exists(srcDir) || !Directory.Exists(dstDir))
                {
                    allSynced = false;
                    mismatchDetails = $"Отсутствует каталог {sub}";
                    break;
                }

                foreach (string srcFile in Directory.GetFiles(srcDir, "*.cs"))
                {
                    string fileName = Path.GetFileName(srcFile);
                    string dstFile = Path.Combine(dstDir, fileName);
                    if (!File.Exists(dstFile) || File.ReadAllText(srcFile) != File.ReadAllText(dstFile))
                    {
                        allSynced = false;
                        mismatchDetails = $"Рассинхронизация: {sub}/{fileName}";
                        break;
                    }
                    checkedFiles++;
                }
                if (!allSynced) break;
            }

            AssertTrue(allSynced && checkedFiles >= 16,
                "Побайтовая идентичность зеркал PhysicsCore_CSharp <-> Unity PhysicsCore",
                allSynced ? $"проверено {checkedFiles} .cs-файлов" : mismatchDetails);

            string unityAssets = Path.Combine(root, "Unity_VTVL_Simulator", "Assets");
            string visualsGenPath = Path.Combine(unityAssets, "Scripts", "Visuals", "ProceduralTextureGenerator.cs");
            string matsDir = Path.Combine(unityAssets, "Materials");
            string[] expectedPbrAssets =
            {
                "Starship_Stainless_Steel_304L.mat",
                "HeatShield_Ceramic_Tiles_TPS.mat",
                "Raptor_Engine_Inconel.mat",
                "Barge_Deck_PBR.mat",
                "LaunchPad_Concrete_PBR.mat",
                "Earth_Atmosphere_Limb_Mat.mat",
                "Steel_304L_Albedo.png",
                "TPS_Hex_Albedo.png",
                "Raptor_Inconel_Albedo.png",
                "Barge_Deck_Albedo.png",
                "LaunchPad_Concrete_Albedo.png",
                "Earth_Space_Albedo.png"
            };
            bool pbrOk = File.Exists(visualsGenPath);
            if (pbrOk)
            {
                foreach (string asset in expectedPbrAssets)
                {
                    if (!File.Exists(Path.Combine(matsDir, asset)))
                    {
                        pbrOk = false;
                        break;
                    }
                }
            }
            AssertTrue(pbrOk,
                "Процедурный PBR-генератор и сгенерированные материалы/текстуры (IT-2)",
                pbrOk ? $"generator + {expectedPbrAssets.Length} PBR-ассетов в Assets/Materials" : "отсутствуют ProceduralTextureGenerator.cs или .mat/.png ассеты");

            // 5. Проверка целостности HUD123, Kenney CC0 VFX, многобиомного террейна и собранной сцены
            string[] expectedHud123 =
            {
                "hud_icon_speed.png", "hud_icon_altitude.png", "hud_icon_variometer.png",
                "hud_icon_fuel.png", "hud_icon_gforce.png", "hud_icon_autopilot.png",
                "hud_icon_hotkeys.png", "hud_panel_bg.png", "hud_horizon_frame.png",
                "hud_horizon_pointer.png"
            };
            bool hudOk = File.Exists(Path.Combine(unityAssets, "Scripts", "HUD", "HUD123FlightUI.cs")) &&
                         File.Exists(Path.Combine(unityAssets, "Prefabs", "HUD_Canvas.prefab"));
            foreach (string s in expectedHud123)
            {
                if (!File.Exists(Path.Combine(unityAssets, "Sprites", "HUD123", s))) hudOk = false;
            }
            AssertTrue(hudOk, "Интеграция HUD123 (10 спрайтов, HUD123FlightUI.cs, HUD_Canvas.prefab)");

            string[] expectedVfxTex =
            {
                "flame_01.png", "flame_04.png", "flare_01.png", "light_02.png",
                "fire_01.png", "fire_02.png", "smoke_04.png", "smoke_07.png", "circle_05.png", "LICENSE.txt"
            };
            string[] expectedVfxMat =
            {
                "VFX_EnginePlume_Mat.mat", "VFX_MachDiamonds_Mat.mat", "VFX_ReentryPlasma_Mat.mat",
                "VFX_LandingSteam_Mat.mat", "VFX_CryoSmoke_Mat.mat", "VFX_Starfield_Mat.mat", "PadB_SkyBeacon_Mat.mat"
            };
            bool vfxOk = true;
            foreach (string t in expectedVfxTex)
                if (!File.Exists(Path.Combine(unityAssets, "Textures", "VFX_Kenney_CC0", t))) vfxOk = false;
            foreach (string m in expectedVfxMat)
                if (!File.Exists(Path.Combine(unityAssets, "Materials", "VFX", m))) vfxOk = false;
            AssertTrue(vfxOk, "Ассеты и материалы VFX (9 Kenney CC0 + LICENSE.txt + 7 .mat в Assets/Materials/VFX)");

            bool worldSceneOk = File.Exists(Path.Combine(unityAssets, "Shaders", "VTVLBiomeTerrain.shader")) &&
                                File.Exists(Path.Combine(unityAssets, "Scripts", "Environment", "WorldTerrainController.cs")) &&
                                File.Exists(Path.Combine(unityAssets, "Scenes", "VTVL_MainFlight.unity"));
            AssertTrue(worldSceneOk, "Многобиомный шейдер/контроллер рельефа и главная сцена VTVL_MainFlight.unity");
            Console.WriteLine();
        }

        static void TestTeamSubmissionsISS1_ISS3_ISS5_KR6()
        {
            Console.WriteLine("--- 9. Верификация новых данных смежников (ИСС-1, ИСС-3, ИСС-5, КР-6) ---");

            // 1. ИСС-1: Полиномы центра масс x_CG(m) для 180 т (включая slosh при Flip)
            double xcg180 = RocketParameters.Orbital180t.GetCenterOfMass(180000.0);
            double xcgFlip = RocketParameters.Orbital180t.GetCenterOfMass(20200.0);
            double xcgDry = RocketParameters.Orbital180t.GetCenterOfMass(15000.0);
            double xcgFlipSlosh = RocketParameters.Orbital180t.GetCenterOfMass(20200.0, unsettledSlosh: true);
            AssertTrue(
                Math.Abs(xcg180 - 22.50) < 0.02 &&
                Math.Abs(xcgFlip - 16.95) < 0.02 &&
                Math.Abs(xcgDry - 16.00) < 0.01 &&
                Math.Abs(xcgFlipSlosh - 17.85) < 0.03,
                "ИСС-1 Полином центра масс Orbital180t (и сдвиг топлива slosh)",
                $"180т={xcg180:F2}м, Flip={xcgFlip:F2}м, Dry={xcgDry:F2}м, Slosh={xcgFlipSlosh:F2}м");

            // 2. ИСС-1: Моменты инерции Jx и Jy=Jz для 180 т -> 15 т
            double jx180 = RocketParameters.Orbital180t.GetInertiaRoll(180000.0);
            double jy180 = RocketParameters.Orbital180t.GetInertiaPitch(180000.0);
            double jyDry = RocketParameters.Orbital180t.GetInertiaPitch(15000.0);
            AssertTrue(
                Math.Abs(jx180 - 454244.0) < 10.0 &&
                Math.Abs(jy180 - 5605841.0) < 2000.0 &&
                Math.Abs(jyDry - 2452462.0) < 500.0,
                "ИСС-1 Тензор инерции Jx, Jy=Jz для Orbital180t",
                $"Jx(180т)={jx180:F0}, Jy(180т)={jy180:F0}, Jy(15т)={jyDry:F0} кг·м²");

            // 3. ИСС-3: Гиперзвуковая производная Cy^alpha(M=6.0) и качество Belly-Flop L/D=0.85 при alpha=42°
            double cyAlpha6 = AerodynamicsModel.GetLiftDerivativeCyAlpha(6.0);
            AerodynamicsModel.ComputeBellyFlopAero(10000.0, 42.0, 0.0, RocketParameters.Orbital180t.BellyArea,
                out double bfDrag, out double bfLiftV, out _);
            double trimLD = bfLiftV / bfDrag;
            AssertTrue(
                Math.Abs(cyAlpha6 - 10.75) < 1e-3 && Math.Abs(trimLD - 0.85) < 1e-3,
                "ИСС-3 Производная Cy^alpha(M=6)=10.75 и режим Belly-Flop trim L/D=0.85",
                $"Cy_alpha={cyAlpha6:F2} рад⁻¹, L/D(42°)={trimLD:F4}");

            // 4. ИСС-5: Регуляризованный логарифмический профиль ветра U(z)
            double uStar = AerodynamicsModel.ComputeFrictionVelocity(8.0, RocketParameters.DefaultRoughnessZ0, RocketParameters.VonKarmanKappa);
            double u0 = AerodynamicsModel.ComputeLogWindSpeed(0.0, uStar);
            double u10 = AerodynamicsModel.ComputeLogWindSpeed(10.0, uStar);
            double g10 = AerodynamicsModel.ComputeLogWindGradient(10.0, uStar);
            double g50 = AerodynamicsModel.ComputeLogWindGradient(50.0, uStar);
            AssertTrue(
                !double.IsNaN(u0) && u0 == 0.0 && Math.Abs(u10 - 8.0) < 1e-6 && g10 > g50 && g50 > 0.0,
                "ИСС-5 Регуляризованный логарифмический закон ветра U(z) и dU/dz",
                $"u*={uStar:F3} м/с, U(0)={u0:F1}, U(10м)={u10:F2} м/с, dU/dz(10->50)={g10:F3}->{g50:F3} 1/с");

            // 5. КР-6: Сдвиг трассы вращением Земли и 2-витковая прецессия J2
            double shiftDeg = TrajectoryPredictor.ComputeEarthRotationShiftDeg(1164.0);
            double prec2OrbitsDeg = TrajectoryPredictor.ComputeTwoOrbitNodalPrecessionDeg(200000.0, 51.6);
            AssertTrue(
                Math.Abs(shiftDeg - 4.864) < 0.05 && Math.Abs(prec2OrbitsDeg - (-0.684)) < 0.01,
                "КР-6 Сдвиг вращением Земли (4.864°) и 2-витковая прецессия J2 (-0.684°)",
                $"Δλ={shiftDeg:F3}°, ΔΩ₂={prec2OrbitsDeg:F3}°");

            // 6. КР-6: Высотная декомпозиция тяги T(h) и ограничитель TWR <= 4.0
            double thrustSea = TrajectoryPredictor.ComputeAltitudeThrust(1.0, 0.0, 640530.0, 0.40);
            double thrustVac = TrajectoryPredictor.ComputeAltitudeThrust(1.0, 250000.0, 640530.0, 0.40);
            double safeTwrThrottle = TrajectoryPredictor.ComputeMaxSafeThrottleForTWR(15000.0, 4.0, 600000.0);
            double idealDv = TrajectoryPredictor.ComputeIdealLandingDeltaV(15350.0, 15000.0, 300.0, 2.75, out _);
            AssertTrue(
                Math.Abs(thrustSea - 600000.0) < 1.0 &&
                Math.Abs(thrustVac - 640530.0) < 1.0 &&
                Math.Abs(safeTwrThrottle - 0.980665) < 0.001 &&
                Math.Abs(idealDv - 40.89) < 0.1,
                "КР-6 Высотная тяга T(h), ограничитель TWR<=4.0 и Δv_ideal",
                $"T_sl={thrustSea:F0} Н, T_vac={thrustVac:F0} Н, u_max={safeTwrThrottle * 100.0:F2}%, Δv={idealDv:F2} м/с");

            // 7. КР-6: Кватернионная кинематика без Gimbal Lock при вертикальном тангаже 90°
            QuaternionAttitude q = QuaternionAttitude.FromEuler(Math.PI / 2.0, 0.0, 0.0);
            for (int i = 0; i < 50; i++) q.StepRK4(0.0, 0.0, 0.1, 0.02); // 0.1 рад/с * 1.0 с = +0.1 рад (проход через > 90°)
            double expectedPitchDeg = (Math.PI / 2.0 + 0.1) * (180.0 / Math.PI);
            AssertTrue(
                Math.Abs(q.Norm - 1.0) < 1e-12 && Math.Abs(q.ToPitchDegrees() - expectedPitchDeg) < 1e-4,
                "КР-6 Кватернионная ориентация без Gimbal Lock (проход через 90°)",
                $"||Λ||={q.Norm:F12}, Pitch={q.ToPitchDegrees():F2}° (ожидалось {expectedPitchDeg:F2}°)");
            Console.WriteLine();
        }

        static void TestSpaceX3DDifficultyAndWind()
        {
            Console.WriteLine("--- 10. Тестирование матрицы сложности (Easy/Normal/Hard), 3D-ветра, биомов и случайных миссий SpaceX ---");

            // 1. Матрица критериев сложности
            DifficultyProfile pEasy = DifficultySettings.GetProfile(SimulationDifficulty.Easy);
            DifficultyProfile pNorm = DifficultySettings.GetProfile(SimulationDifficulty.Normal);
            DifficultyProfile pHard = DifficultySettings.GetProfile(SimulationDifficulty.Hard);
            bool profilesOk = pEasy.MaxVy == 3.0 && pEasy.MaxVh == 1.0 && pEasy.MaxTiltDeg == 10.0 && pEasy.MaxPadRadiusM == 30.0 && pEasy.MaxGForce == 6.5 &&
                              pNorm.MaxVy == 2.0 && pNorm.MaxVh == 0.5 && pNorm.MaxTiltDeg == 5.0 && pNorm.MaxPadRadiusM == 15.0 && pNorm.MaxGForce == 6.0 &&
                              pHard.MaxVy == 1.5 && pHard.MaxVh == 0.3 && pHard.MaxTiltDeg == 3.0 && pHard.MaxPadRadiusM == 15.0 && pHard.MaxGForce == 5.0;
            AssertTrue(profilesOk, "Матрица допусков сложности Easy / Normal / Hard из регламента");

            var hardBoundaryFail = LandingGearContact.Evaluate(-0.2, -1.7, 0.2, 1.0, 14000.0, SimulationDifficulty.Hard, 2.0, checkDifficultyLimits: true);
            var easySamePass = LandingGearContact.Evaluate(-0.2, -1.7, 0.2, 1.0, 14000.0, SimulationDifficulty.Easy, 2.0, checkDifficultyLimits: true);
            AssertTrue(hardBoundaryFail.OutcomeCategory == "Rough" && easySamePass.IsLanded && easySamePass.OutcomeCategory == "EASY",
                "Проверка строгого порога касания |Vy|=1.7 м/с (Hard=Rough, Easy=STRICT EASY)");

            // 2. Активный 3D-ветер и масштабирование порывов / струйного течения
            AssertTrue(RocketParameters.EnableWindDisturbance, "Флаг активного 3D-ветра EnableWindDisturbance включён по умолчанию");
            AerodynamicsModel.ComputeWindVector3D(11000.0, 12.5, SimulationDifficulty.Easy, 0.4, out _, out _, out double wEasyJet, out _);
            AerodynamicsModel.ComputeWindVector3D(11000.0, 12.5, SimulationDifficulty.Normal, 0.4, out _, out _, out double wNormJet, out _);
            AerodynamicsModel.ComputeWindVector3D(11000.0, 12.5, SimulationDifficulty.Hard, 0.4, out _, out _, out double wHardJet, out _);
            AssertTrue(wHardJet > wNormJet && wNormJet > wEasyJet && wEasyJet > 5.0,
                "Масштабирование 3D-ветра (струйное течение 11 км: Hard > Normal > Easy)",
                $"Easy={wEasyJet:F1}, Normal={wNormJet:F1}, Hard={wHardJet:F1} м/с");

            // 3. Проверка 4 случайных 3D-миссий с разными биомами и сложностями
            var scenarios = new[]
            {
                (SimulationDifficulty.Easy, 101),
                (SimulationDifficulty.Normal, 303),
                (SimulationDifficulty.Hard, 404),
                (SimulationDifficulty.Hard, 777),
            };

            foreach (var (diff, seed) in scenarios)
            {
                RocketParameters.ActiveDifficulty = diff;
                RocketParameters.EnableWindDisturbance = true;
                RocketParameters.GenerateRandomMission(seed);

                AssertTrue(WorldTerrainModel.PadA_Biome != WorldTerrainModel.PadB_Biome &&
                           Math.Abs(WorldTerrainModel.GetHeightAt(0.0, 0.0)) < 1e-4 &&
                           Math.Abs(WorldTerrainModel.GetHeightAt(RocketParameters.TargetPadX, RocketParameters.TargetPadZ) - RocketParameters.TargetPadY) < 1e-4,
                    $"Рельеф и контраст биомов миссии seed={seed} ({WorldTerrainModel.PadA_Biome} -> {WorldTerrainModel.PadB_Biome})");

                RocketState st = new RocketState();
                AutopilotGNC gnc = new AutopilotGNC();
                double dt = 0.02;
                double maxAlt = 0.0, maxG = 0.0;

                while (st.Time < 900.0 && !st.IsLanded && !st.IsCrashed)
                {
                    double tY = WorldTerrainModel.GetHeightAt(st.PosX, st.PosZ);
                    double agl = st.PosY - tY;
                    st.TerrainHeightUnderRocket = tY;
                    st.AltitudeAGL = Math.Max(0.0, agl);

                    var cmd = gnc.Update(st, dt);
                    bool reentry = st.VelY < 0.0 && agl < 75000.0;
                    RK4Integrator.Step(st, dt, cmd.Throttle, st.Pitch, reentry);

                    if (st.PosY > maxAlt) maxAlt = st.PosY;
                    if (st.GForce > maxG) maxG = st.GForce;

                    double postTY = WorldTerrainModel.GetHeightAt(st.PosX, st.PosZ);
                    double postAgl = st.PosY - postTY;
                    st.TerrainHeightUnderRocket = postTY;
                    st.AltitudeAGL = Math.Max(0.0, postAgl);

                    if ((postAgl <= 0.0 && st.HasLiftoff) || st.IsLanded || st.IsCrashed)
                    {
                        if (postAgl < 0.0) st.PosY = postTY;
                        double vH = Math.Sqrt(st.VelX * st.VelX + st.VelZ * st.VelZ);
                        double tiltDeg = Math.Abs(st.PitchDegrees - 90.0);
                        double padDist = Math.Sqrt(
                            Math.Pow(st.PosX - RocketParameters.TargetPadX, 2) +
                            Math.Pow(st.PosZ - RocketParameters.TargetPadZ, 2));
                        var c = LandingGearContact.Evaluate(
                            postAgl, st.VelY, vH, tiltDeg, st.Mass, diff, padDist, checkDifficultyLimits: true);
                        st.IsLanded = c.IsLanded;
                        st.IsCrashed = c.IsCrashed;
                        break;
                    }
                }

                double errM = Math.Sqrt(
                    Math.Pow(st.PosX - RocketParameters.TargetPadX, 2) +
                    Math.Pow(st.PosZ - RocketParameters.TargetPadZ, 2));
                DifficultyProfile prof = DifficultySettings.GetProfile(diff);
                AssertTrue(
                    st.IsLanded && !st.IsCrashed &&
                    maxAlt >= RocketParameters.KarmanLine &&
                    maxG <= prof.MaxGForce &&
                    errM <= prof.MaxPadRadiusM,
                    $"3D-полёт SpaceX [{diff}, seed={seed}] ({RocketParameters.TargetBiomeName})",
                    $"Hmax={maxAlt / 1000.0:F1}км, Gmax={maxG:F2}/{prof.MaxGForce:F1}G, Vy={st.VelY:F2}м/с, Err={errM:F2}/{prof.MaxPadRadiusM:F0}м");
            }
            Console.WriteLine();
        }

        static void TestSmoothAttitudeNoHoverAndCleanHud()
        {
            Console.WriteLine("--- 11. Регрессионный тест: Hoverslam без зависания, плавный 90° полёт, без Y-закрутки и чистый HUD ---");

            RocketParameters.ActiveDifficulty = SimulationDifficulty.Normal;
            RocketParameters.EnableWindDisturbance = true;
            RocketParameters.GenerateRandomMission(202);

            RocketState st = new RocketState();
            AutopilotGNC gnc = new AutopilotGNC();
            double dt = 0.02;

            double timeBelow30m = 0.0;
            double maxVelYBelow30m = double.NegativeInfinity;
            double maxAbsOmegaY = 0.0;
            double minAbsApogeePitchDeg = double.PositiveInfinity;
            double bellyFlopPitchPathDeg = 0.0;
            double hoverslamPitchPathDeg = 0.0;
            double prevPitchDeg = st.PitchDegrees;

            while (st.Time < 900.0 && !st.IsLanded && !st.IsCrashed)
            {
                double tY = WorldTerrainModel.GetHeightAt(st.PosX, st.PosZ);
                double agl = st.PosY - tY;
                st.TerrainHeightUnderRocket = tY;
                st.AltitudeAGL = Math.Max(0.0, agl);

                var cmd = gnc.Update(st, dt);
                bool reentry = st.VelY < 0.0 && agl < 75000.0;
                RK4Integrator.Step(st, dt, cmd.Throttle, st.Pitch, reentry);

                if (Math.Abs(st.AngularVelYaw) > maxAbsOmegaY) maxAbsOmegaY = Math.Abs(st.AngularVelYaw);
                if (st.PosY > 100000.0)
                {
                    double absPitch = Math.Abs(st.PitchDegrees);
                    if (absPitch < minAbsApogeePitchDeg) minAbsApogeePitchDeg = absPitch;
                }

                double postTY = WorldTerrainModel.GetHeightAt(st.PosX, st.PosZ);
                double postAgl = st.PosY - postTY;
                st.TerrainHeightUnderRocket = postTY;
                st.AltitudeAGL = Math.Max(0.0, postAgl);

                double dPitch = Math.Abs(st.PitchDegrees - prevPitchDeg);
                if (st.IsBellyFlopActive && postAgl < 10000.0) bellyFlopPitchPathDeg += dPitch;
                if (st.IsHoverslamActive && postAgl < 300.0) hoverslamPitchPathDeg += dPitch;
                prevPitchDeg = st.PitchDegrees;

                if (st.Time > 40.0 && postAgl < 30.0)
                {
                    timeBelow30m += dt;
                    if (st.VelY > maxVelYBelow30m) maxVelYBelow30m = st.VelY;
                }

                if ((postAgl <= 0.0 && st.HasLiftoff) || st.IsLanded || st.IsCrashed)
                {
                    if (postAgl < 0.0) st.PosY = postTY;
                    double vH = Math.Sqrt(st.VelX * st.VelX + st.VelZ * st.VelZ);
                    double tiltDeg = Math.Abs(st.PitchDegrees - 90.0);
                    double padDist = Math.Sqrt(
                        Math.Pow(st.PosX - RocketParameters.TargetPadX, 2) +
                        Math.Pow(st.PosZ - RocketParameters.TargetPadZ, 2));
                    var c = LandingGearContact.Evaluate(
                        postAgl, st.VelY, vH, tiltDeg, st.Mass, SimulationDifficulty.Normal, padDist, checkDifficultyLimits: true);
                    st.IsLanded = c.IsLanded;
                    st.IsCrashed = c.IsCrashed;
                    break;
                }
            }

            AssertTrue(
                st.IsLanded && !st.IsCrashed && st.Fuel > 0.0 && timeBelow30m <= 12.0 && maxVelYBelow30m < 0.25,
                "Hoverslam без зависания над Pad B и с запасом топлива (seed=202)",
                $"T<30m={timeBelow30m:F2}с (<=12), maxVy<30m={maxVelYBelow30m:F2} м/с (<0.25), Fuel={st.Fuel:F0} кг");

            AssertTrue(
                st.MaxBodyAxisRateRadPerSec <= 0.50 && maxAbsOmegaY < 1e-6 &&
                bellyFlopPitchPathDeg <= 150.0 && hoverslamPitchPathDeg <= 55.0,
                "Плавный 3D-разворот корпуса без раскачки Belly-Flop / Hoverslam и без Y-вращения",
                $"MaxRate={st.MaxBodyAxisRateRadPerSec:F3} рад/с (<=0.50), BF<10км ΣΔθ={bellyFlopPitchPathDeg:F1}° (<=150°), HS<300м ΣΔθ={hoverslamPitchPathDeg:F1}° (<=55°)");

            AssertTrue(
                minAbsApogeePitchDeg <= 15.0,
                "Горизонтальный проход в космосе (>100 км, 90° от вертикали / тангаж ~0°)",
                $"min|Pitch|@>100км = {minAbsApogeePitchDeg:F2}°");

            string root = FindProjectRoot();
            string hudUiPath = Path.Combine(root, "Unity_VTVL_Simulator", "Assets", "Scripts", "HUD", "HUD123FlightUI.cs");
            string hudBuilderPath = Path.Combine(root, "Unity_VTVL_Simulator", "Assets", "Scripts", "Editor", "HUDPrefabBuilder.cs");
            string hudUiSrc = File.Exists(hudUiPath) ? File.ReadAllText(hudUiPath) : "";
            string hudBuilderSrc = File.Exists(hudBuilderPath) ? File.ReadAllText(hudBuilderPath) : "";
            string[] bannedGlyphs = { "\u25C8", "◆", "•", "≤", "−", "🚀", "🎲", "⏸", "▶", "🔁", "🏠", "📊", "✅", "🎨" };
            string foundBanned = "";
            foreach (string g in bannedGlyphs)
            {
                if (hudUiSrc.Contains(g) || hudBuilderSrc.Contains(g))
                {
                    foundBanned += g + " ";
                }
            }
            AssertTrue(
                hudUiSrc.Length > 0 && hudBuilderSrc.Length > 0 && string.IsNullOrEmpty(foundBanned),
                "Отсутствие неподдерживаемых TMP Unicode-глифов в HUD123FlightUI и HUDPrefabBuilder",
                string.IsNullOrEmpty(foundBanned) ? "0 запрещённых символов" : $"найдены: {foundBanned}");

            string card9Path = Path.Combine(root, "Unity_VTVL_Simulator", "Assets", "Sprites", "HUD123", "hud_card_9slice.png");
            string btn9Path = Path.Combine(root, "Unity_VTVL_Simulator", "Assets", "Sprites", "HUD123", "hud_btn_9slice.png");
            bool slicedOk = File.Exists(card9Path) && File.Exists(btn9Path);
            AssertTrue(
                slicedOk,
                "Генерация 9-slice подложек HUD123 (hud_card_9slice.png + hud_btn_9slice.png)",
                slicedOk ? "оба файла найдены" : "файлы отсутствуют до пересборки Unity");

            Console.WriteLine();
        }
    }
}
