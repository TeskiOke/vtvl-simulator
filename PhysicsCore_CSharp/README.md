# PhysicsCore_CSharp

Автономная библиотека физического моделирования и наведения для симулятора VTVL-Orbital / VTVL-30 (.NET Standard 2.1).

## Модули

- `Core/` — параметры ракеты (`RocketParameters`), уровни сложности (`SimulationDifficulty`), вектор состояния 14-DOF (`RocketState`), правые части ОДУ (`CauchyDerivatives`), интеграторы `RK4Integrator` и `EulerIntegrator`, атмосфера ГОСТ 4401-81 (`AtmosphereGOST4401`), аэродинамика и 3D-ветер (`AerodynamicsModel`), гравитация с J2 и Кориолисом (`GravityModel`), контактная модель опор (`LandingGearContact`), рельеф (`WorldTerrainModel`).
- `Guidance/` — 7-фазный автопилот (`AutopilotGNC`), расчёт посадочного импульса (`SuicideBurnCalculator`), предиктор траектории (`TrajectoryPredictor`).
- `UnityAdapters/` — связка с Unity без PhysX (`RocketPhysicsBridge`) и экспорт телеметрии в CSV/HTML (`TelemetryLogger`).

## Сборка и тесты

```bash
dotnet build PhysicsCore_CSharp/PhysicsCore.csproj
dotnet run --project Tests/PhysicsValidationApp.csproj
```

Исходные файлы синхронизируются с `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/`.
