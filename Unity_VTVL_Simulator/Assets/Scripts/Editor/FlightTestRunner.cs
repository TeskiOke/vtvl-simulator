using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using DSTU.VTVL.PhysicsCore;
using DSTU.VTVL.UnityAdapters;

namespace DSTU.VTVL.EditorTools
{
    /// <summary>
    /// Автоматизированный тестер физики и посекундного отчёта полёта.
    /// Позволяет промоделировать весь полёт за доли секунды и проверить генерацию отчётов.
    /// </summary>
    public static class FlightTestRunner
    {
        [MenuItem("VTVL Simulator/🧪 Запустить проверочный тест полёта (Fast Sim)", false, 2)]
        public static void RunFastFlightSimulation()
        {
            RocketParameters.ActiveDifficulty = SimulationDifficulty.Normal;
            RocketParameters.EnableWindDisturbance = true;
            RocketParameters.GenerateRandomMission(202);
            double targetRangeKm = Math.Sqrt(RocketParameters.TargetPadX * RocketParameters.TargetPadX + RocketParameters.TargetPadZ * RocketParameters.TargetPadZ) / 1000.0;
            Debug.Log($"<color=cyan>--- ТЕСТ ПОЛЁТА VTVL (SpaceX профиль) | Цель Pad B: ({RocketParameters.TargetPadX / 1000.0:F1}, {RocketParameters.TargetPadZ / 1000.0:F1}) км, H={RocketParameters.TargetPadY:F0} м, дист={targetRangeKm:F1} км, ветер активен ---</color>");

            GameObject runnerObj = new GameObject("TestRocketRunner");
            RocketPhysicsBridge bridge = runnerObj.AddComponent<RocketPhysicsBridge>();
            TelemetryLogger logger = runnerObj.AddComponent<TelemetryLogger>();
            logger.PhysicsBridge = bridge;

            bridge.EnsureInitialized();
            bridge.ResetSimulation();
            bridge.IsAutopilotEnabled = true;
            bridge.StartSimulation();

            RocketState state = bridge.State;

            double dt = 0.02; // 50 Гц физический шаг
            float nextLogTime = 0f;

            int lastLoggedSec = -1;
            while (state.Time < 900.0)
            {
                bridge.StepSimulationPhysics(dt);

                // Посекундная фиксация
                float curTime = (float)state.Time;
                if (curTime >= nextLogTime)
                {
                    logger.RecordSample(state);
                    nextLogTime = Mathf.Floor(curTime) + 1.0f;

                    int curSec = (int)curTime;
                    if (curSec % 30 == 0 && curSec != lastLoggedSec)
                    {
                        lastLoggedSec = curSec;
                        Debug.Log($"[T+{curSec:D3}s] Фаза={state.FlightPhase,-22} | H={state.PosY / 1000.0,6:F2} км | X={state.PosX / 1000.0,5:F2} км | Vy={state.VelY,7:F1} м/с | q_тепл={state.HeatFlux / 1000.0,5:F1} кВт | T_обш={state.SkinTemperature,4:F0}°C | Сопло={state.GimbalAngleDegrees,5:F1}° | Топливо={state.Fuel,5:F0} кг");
                    }
                }

                if (state.IsLanded || state.IsCrashed)
                {
                    logger.ProcessFlightCompletion(state);
                    break;
                }
            }

            Debug.Log($"<color=lime>✅ ТЕСТ ЗАВЕРШЕН: {logger.MissionResult}</color>");
            Debug.Log($"📊 Итоги полёта: Время = {logger.FlightDuration:F1} с | H_max = {logger.MaxAltitudeKm:F2} км | V_max = {logger.MaxSpeedMs:F1} м/с | Q_тепл_max = {logger.MaxHeatFluxKW:F1} кВт/м² | T_обш_max = {logger.MaxSkinTempC:F0} °C | Сжатие опор = {state.LegStroke * 100.0:F1} см | Vy_touchdown = {logger.TouchdownVy:F2} м/с | Ошибка баржи = {logger.BargeDistanceError:F1} м | Топлива сожжено = {logger.FuelBurned:F0} кг");
            Debug.Log($"📈 Записано посекундных срезов: {logger.SecondBySecondLog.Count}");

            GameObject.DestroyImmediate(runnerObj);
        }
    }
}
