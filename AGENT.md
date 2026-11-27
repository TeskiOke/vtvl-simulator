# 🤖 AGENT.md — Единый операционный контекст и архитектура VTVL-Orbital / VTVL-30

> **Этот файл является единым источником истины (Single Source of Truth) для всех ИИ-ассистентов, работающих с данным репозиторием.**  
> Всякий раз при изменении архитектуры, физики, UI/HUD, структуры файлов или тестов этот документ **обязательно обновляется** согласно протоколу самосинхронизации в конце файла.

---

## 1. Mission & System Identity

* **Проект:** 3D-симулятор орбитальной и суборбитальной многоразовой ракетно-космической системы с управляемой вертикальной посадкой (**VTVL-Orbital / VTVL-30**).
* **Организация:** Донской государственный технический университет (ДГТУ), факультет «Информатика и вычислительная техника», Кейс 8.1, Команда №03.
* **Роль разработчика:** ИТ-1 (Главный архитектор физического ядра и ведущий разработчик).
* **Профиль миссии:** Полный 3D-замкнутый цикл космического полёта в духе SpaceX Starship / Falcon 9: старт со стола **Pad A** $(0, 0, 0)$ $\to$ выход за линию Кармана **C** ($H_{max} > 100\text{ км}$, перелёт $75\text{–}140\text{ км}$) $\to$ тормозной входной импульс **Entry Burn** ($30\text{–}64\text{ км}$) $\to$ гиперзвуковой спуск **Belly-Flop** сквозь 3D-ветер и многобиомный рельеф $\to$ разворот Flip и посадка Hoverslam на случайную приподнятую площадку **Pad B** $(X_B, Y_B, Z_B)$ в отличном от Pad A биоме.
* **Стек и среды исполнения:**
  * **Автономное физико-математическое ядро:** Чистый C# (`PhysicsCore.csproj`, `.NET Standard 2.1`, `<LangVersion>latest</LangVersion>`).
  * **Комплекс верификации:** Консольное тестовое приложение на `.NET 8.0` (`Tests/PhysicsValidationApp.csproj`).
  * **3D-симулятор и визуализация:** Unity `6000.6.3f1` (`Unity_VTVL_Simulator/`, совместим с Unity 6 / Unity 2022.3 LTS), `com.unity.ugui 2.6.0`, `com.unity.inputsystem 1.20.0`, TextMeshPro.

---

## 2. Critical Architectural Invariants (НЕ НАРУШАТЬ)

1. **КАТЕГОРИЧЕСКИЙ ЗАПРЕТ на Unity `Rigidbody` / PhysX для траектории ракеты:**
   * Вся кинематика, динамика, силы тяги, аэродинамика, гравитация и вращение рассчитываются **исключительно** чистым математическим ядром C# (14-мерная задача Коши $\frac{d\vec{Y}}{dt} = f(\vec{Y}, U, t)$) с помощью `RK4Integrator` (или `EulerIntegrator` для бенчмаркинга) внутри `RocketPhysicsBridge.FixedUpdate()`.
   * Движок Unity используется только как визуализатор (`Transform.position`, `Transform.rotation`), генератор VFX, камер и UI. Никогда не добавляйте `Rigidbody` на объект ракеты `Rocket_VTVL_Orbital`.

2. **Обязательная двусторонняя синхронизация `PhysicsCore_CSharp/` $\leftrightarrow$ `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/`:**
   * Директория `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/` является **полным зеркалом** подкаталогов `Core/`, `Guidance/` и `UnityAdapters/` из `PhysicsCore_CSharp/` (с добавленными Unity `.meta`-файлами).
   * Любое изменение любого `.cs`-файла в `PhysicsCore_CSharp/` **немедленно** переносится в `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/` (и наоборот), чтобы автономные `.NET`-тесты и сборка Unity всегда исполняли идентичный код.

3. **Детерминированный фиксированный шаг и корректный TimeWarp:**
   * Физическое ядро интегрируется с постоянным шагом (`SimulationFixedDt = 0.01f` с в `RocketPhysicsBridge`, либо `dt = 0.02` с / 50 Гц в тестах).
   * Ускорение времени (`TimeWarp`: `1x`, `10x`, `25x`) реализовано циклом из `TimeWarp` последовательных полных шагов RK4 за один `FixedUpdate` с досрочным выходом при `State.IsLanded || State.IsCrashed`.
   * **ЗАПРЕЩЕНО** умножать шаг `dt` на `TimeWarp` (это разрушит точность $O(\Delta t^4)$ и устойчивость) и **ЗАПРЕЩЕНО** использовать `Time.timeScale` для ускорения полёта (`Time.timeScale` используется только для паузы/завершения миссии в `PauseController` / `ResultUIController`).

4. **Активный 3D-ветер (`ИСС-5` + струйное течение) и матрица сложности (`SimulationDifficulty.cs`):**
   * Регуляризованный логарифмический профиль приземного ветра `ИСС-5` ($U(z) = \frac{u_*}{\kappa}\ln(1 + z/z_0)$), высотное струйное течение ($\sim 11\text{ км}$), экманов поворот и турбулентные порывы рассчитываются функцией `AerodynamicsModel.ComputeWindVector3D` и воздействуют на ОДУ (`RocketParameters.EnableWindDisturbance = true` по умолчанию).
   * Уровни сложности `Easy` / `Normal` / `Hard` (`DifficultySettings`) управляют силой ветра, порывами, предельной перегрузкой ($6.5G / 6.0G / 5.0G$) и жёсткостью допусков посадки (`|Vy|`, `|Vh|`, наклон, радиус `Pad B`).

5. **Безопасность UI-навигации кнопок:**
   * Все UI-кнопки `UnityEngine.UI.Button` в HUD **обязаны** иметь `navigation = new Navigation { mode = Navigation.Mode.None }` (обеспечивается при создании и вызовом `HUDLayoutManager.DisableAllButtonNavigation()`), а также сброс фокуса `EventSystem` при нажатии `Space`, чтобы клавиша «Пробел» (Старт / 100% тяга) никогда не вызывала случайное срабатывание кнопок масштаба или интерфейса.

6. **Дисциплина Git (`.gitignore`):**
   * В корне `.gitignore` исключает корневые папки `/Docs/`, `/Source_Documents/`, `/DGTY_SOFT/`, `/Project_Management/`, `/Simulation_Web/`, `/Scripts/`, а также `*.html`, `FlightReport*.csv`, `*.docx`, `*.xlsx`, `*.pdf`, `*.pages`, `*.txt` (кроме `Unity_VTVL_Simulator/ProjectSettings/ProjectVersion.txt`) и сборочные каталоги Unity (`Library/`, `Temp/`, `Obj/`, `Builds/`, `Logs/`, `UserSettings/`).
   * Отслеживаются: `AGENT.md`, `README.md`, `PhysicsCore_CSharp/` (кроме `bin/`/`obj/`), `Tests/` (кроме `bin/`/`obj/`), `Data/`, `Unity_VTVL_Simulator/Assets/` (включая `Assets/Scripts/`), `Packages/`, `ProjectSettings/`.

---

## 3. Core Mathematical & Physics Reference

### 3.1. Координатные базисы и правила знаков
* **Топоцентрическая стартовая ИСК / ENU (`RocketState.cs`):**
  * Начало координат $(0, 0, 0)$ — стартовый стол **Pad A** (`PadA_X = 0.0`, `Y = 0.0` м).
  * Целевая площадка **Pad B** (`TargetPadX`, `TargetPadY`, `TargetPadZ`) генерируется на каждую миссию процедурно в диапазоне дальности $75\text{–}140\text{ км}$ и азимуте $0^\circ\text{–}360^\circ$ на плато с высотой $18\text{–}380\text{ м}$ и обязательным контрастом биомов (`WorldTerrainModel.PadB_Biome != PadA_Biome`); базовый детерминированный сид — `202` (`GenerateRandomMission(seed)`).
  * $Y$ (`PosY`) — абсолютная высота (м), `AltitudeAGL = PosY - WorldTerrainModel.GetHeightAt(PosX, PosZ)`.
  * В Unity: `transform.rotation = Quaternion.Euler(0f, -(float)State.YawDegrees, (float)(State.PitchDegrees - 90.0))` + `VisualVerticalOffset = 24.7f`.
  * Рыскание $\psi$ (`Yaw`, рад), крен $\gamma$ (`Roll`, рад).

### 3.2. Вектор состояния задачи Коши (14-DOF, `RocketState.cs`)
1. `PosX`, `PosY`, `PosZ` — координаты центра масс (м);
2. `VelX`, `VelY`, `VelZ` — линейные скорости центра масс (м/с);
3. `Pitch` ($\vartheta$), `Yaw` ($\psi$), `Roll` ($\gamma$) — углы ориентации корпуса (рад);
4. `AngularVelPitch` ($\omega_z$), `AngularVelYaw` ($\omega_y$), `AngularVelRoll` ($\omega_x$) — угловые скорости вокруг связанных осей (рад/с);
5. `Mass` ($m = m_{dry} + m_{fuel}$, кг), `Fuel` ($m_{fuel}$, кг) — переменные массы.

*(Дополнительно в `RocketState` хранятся вычисляемые поля телеметрии: `Throttle`, `GForce`, `KinematicAccel`, `MachNumber`, `DynamicPressure`, `ThrustForce`, `GimbalAngleDegrees`, `DragForce`, `LiftForce`, `LiftForceX/Y/Z`, `AngleOfAttackDeg`, `HeatFlux`, `SkinTemperature`, `CoriolisAccelX/Y/Z`, `CentrifugalAccelY/Z`, `GravityJ2_Radial/Polar`, `LegStroke`, `WindSpeedX`, `PredictedImpactX`, флаги `HasLiftoff`, `IsLanded`, `IsCrashed`, `IsRcsActive`, `IsGridFinsActive`, `IsHoverslamActive`, `FlightPhase`.)*

### 3.3. Паспортные характеристики ракет (`RocketParameters.cs`)

| Параметр | Активная ступень `VTVL-30` | Полномасштабная `Orbital180t` (Паспорт ИСС-1 / КР-3) |
| :--- | :--- | :--- |
| Стартовая масса $m_0$ | `30 000` кг | `180 000` кг |
| Сухая масса $m_{dry}$ | `10 000` кг | `15 000` кг (Паспорт ИСС-1) |
| Запас топлива $m_{prop,0}$ | `20 000` кг (резерв посадки `MinLandingFuelReserve = 3 500` кг) | `165 000` кг (посадочный резерв `3 500` кг) |
| Габариты ($D$ / $R_n$ / $L$) | `1.80` м / `0.90` м / `22.0` м | `4.50` м / `2.25` м / `38.0` м (Паспорт ИСС-1) |
| Площади ($S_{mid}$ / $S_{reentry}$ / $S_{belly}$) | `2.55` м² / `16.0` м² / `39.6` м² | `15.904` м² / — / `225.0` м² |
| Макс. тяга $T_{max}$ и дроссель | `450 000` Н ($450$ кН), `ThrottleMin = 0.40` ($40\%$) | `2 700 000` Н ($2.7$ МН) |
| Удельный импульс $I_{sp}$ | `300.0` с ($\dot{m}_{max} \approx 152.96$ кг/с) | `330.0` с (земля) / `385.0` с (вакуум) |
| TVC (качание сопла) и ДУ | $\delta_{max} = \pm 7.0^\circ$, $\dot{\delta}_{max} = 15.0^\circ/\text{с}$, $T_{пр} = 0.05$ с; $\tau_{ign} = 1.5$ с, $\tau_r = 1.0$ с | `GimbalPlaneX = 1.0` м, полиномы $x_{CG}(m), J_x(m), J_y(m)$ с slosh |
| Ограничения и полигоны | $\|V_y\| \le 3.5$ м/с (`MaxTouchdownVy`, цель `2.0` м/с), $n_{max} \le 6.0\,g$, `BargeTargetRadius = 50.0` м | Линия Кармана `100 000` м; орбита `250 000` м; ДГТУ ($47.23^\circ, 39.72^\circ$), Восточный ($51.88^\circ, 128.33^\circ$) |

### 3.4. Основные уравнения и физические модели

1. **Уравнения поступательного движения Мещерского и расхода массы (`CauchyDerivatives.Evaluate`):**
   $$m\frac{d\vec{V}}{dt} = \vec{T}(u, \vartheta) + \vec{F}_{drag} + \vec{F}_{lift} + m\vec{g}_{J2}(\vec{r}) + m\vec{a}_{cor}$$
   $$\frac{dm}{dt} = \frac{dm_{fuel}}{dt} = -\frac{T}{I_{sp} g_0}, \quad g_0 = 9.80665\text{ м/с}^2$$
   При нахождении на стартовом столе (`PosY <= 0 && ay <= 0 && !HasLiftoff`) реакция опоры обнуляет ускорения (`ax = ay = az = 0`, `feltG = 1.0`). Ощущаемая перегрузка $n$ (`GForce`) считается исключительно по **негравитационным** силам: $n = |\vec{T} + \vec{F}_{drag} + \vec{F}_{lift}| / (m g_0)$.

2. **Переменные моменты инерции и центр масс (`RocketParameters.cs`):**
   * Для `VTVL-30`:
     $$J_x(m) = 0.5\,m R^2, \qquad J_y(m) = J_z(m) = \frac{1}{12}m(3R^2 + L^2), \qquad x_{CG}(m) = 7.5 + 3.5\cdot\frac{\max(0, m - m_{dry})}{m_{prop,0}}$$
   * Для `Orbital180t` (Паспорт ИСС-1, $\mu = m - 15\,000$): полиномиальные модели `GetCenterOfMass(mass, unsettledSlosh)`, `GetTvcLeverArm`, `GetInertiaRoll` ($54\,944 + 2.42\mu$) и `GetInertiaPitch` ($B(\mu) - M_1(\mu)^2/m$, плюс режим `unsettledSlosh`).

3. **Численное интегрирование (`RK4Integrator.cs`, `EulerIntegrator.cs`):**
   $$\vec{y}_{n+1} = \vec{y}_n + \frac{\Delta t}{6}(\vec{k}_1 + 2\vec{k}_2 + 2\vec{k}_3 + \vec{k}_4), \quad \Delta t \in [0.01, 0.02]\text{ с}$$

4. **Стандартная атмосфера ГОСТ 4401-81 / термосфера 0–250 км (`AtmosphereGOST4401.cs`):**
   * 21 опорный узел от $h=0\text{ м}$ ($T=288.15\text{ K}, P=101\,325\text{ Па}, \rho=1.225\text{ кг/м}^3, a=340.29\text{ м/с}$) до $h=250\,000\text{ м}$ ($T=941.34\text{ K}, \rho=5.9238\times 10^{-11}\text{ кг/м}^3$). Выше $250\text{ км}$ — космический вакуум ($\rho = 0, P = 0$).
   * Интерполяция: линейная для $T(h)$ и скорости звука $a(h)$, барометрическая логарифмическая для $P(h)$ и $\rho(h)$.

5. **Аэродинамика, ветер и аэротермодинамика (`AerodynamicsModel.cs`):**
   * **Лобовое сопротивление $C_d(M)$ и подъёмная сила $C_y^\alpha(M)$:** Табличная интерполяция по 21 узлу (`MachNodes` от $0.0$ до $6.0$, трансзвуковой пик $C_d(1.0) = 0.78$, `GetLiftDerivativeCyAlpha` до $10.75\text{ рад}^{-1}$ при $M=6.0$). При ретроградном входе (`isReentryMode && VelY < 0 && altitude < 70 000`) используется площадь с решётчатыми рулями $S_{reentry} = 16.0\text{ м}^2$ и $C_d = 1.10$.
   * **Регуляризованный логарифмический профиль ветра (`ИСС-5`):** `ComputeFrictionVelocity`, `ComputeLogWindSpeed` ($U(z) = \frac{u_*}{\kappa}\ln(1 + z/z_0)$ с затуханием выше $2000\text{ м}$, без сингулярности при $z=0$) и градиент `ComputeLogWindGradient` ($\kappa = 0.40, z_0 = 0.03\text{ м}, W_{10} = 8.0\text{ м/с}$).
   * **Подъёмная сила угла атаки $\alpha = \vartheta - \gamma_{traj}$ (`CauchyDerivatives.cs`):** $C_L(\alpha) = \text{clamp}(1.8\sin(2\alpha), -0.85, 0.85)$.
   * **Режим Belly-Flop & Cross-Range (`ComputeBellyFlopAero`):** при $\alpha = 60^\circ \implies C_d = 1.35, C_l = 0.75$ (при $\alpha \le 45^\circ \implies C_d = 0.8824, C_l = 0.75$). Разложение креном $\gamma$: $L_{vert} = L\cos\gamma$, $L_{lat} = L\sin\gamma$.
   * **Конвективный нагрев Саттона–Грейвса и температура плиток TPS по Стефану–Больцману (`ComputeAeroHeating`):**
     $$q_{conv} = k_{SG}\sqrt{\frac{\rho}{R_n}}V^3 \quad (k_{SG} = 1.7415\times 10^{-4}), \qquad T_{skin} = \left(\frac{q_{conv}}{\varepsilon\sigma} + T_{atm}^4\right)^{0.25} - 273.15^\circ\text{C} \quad (\varepsilon = 0.85, \sigma = 5.670374\times 10^{-8})$$

6. **Гравитационное поле, гармоника $J_2$ и силы инерции вращения Земли (`GravityModel.cs`):**
   * Центральное поле: $g(h) = g_0\left(\frac{R_E}{R_E + h}\right)^2$, $R_E = 6\,371\,000\text{ м}$, $\mu_\oplus = 3.986004418\times 10^{14}\text{ м}^3/\text{с}^2$.
   * Зональная гармоника геоида $J_2 = 1.08263\times 10^{-3}$: радиальная добавка $\Delta a_{J2,r}$ к $F_{gy}$, полярное ускорение $a_{J2,\phi}$ к $F_{gz}$, а также расчёт вековой прецессии долготы восходящего узла `GetNodalPrecessionRate(a, e, i)`.
   * Кориолисово ускорение на широте $\varphi = 45.0^\circ\text{ с.ш.}$ ($\omega_\oplus = 7.292115\times 10^{-5}\text{ рад/с}$):
     $$a_{cor,x} = 2\omega_\oplus(\sin\varphi\,V_z - \cos\varphi\,V_y), \quad a_{cor,y} = 2\omega_\oplus\cos\varphi\,V_x \text{ (эффект Этвеша)}, \quad a_{cor,z} = -2\omega_\oplus\sin\varphi\,V_x$$
   * Центробежное ускорение: `ComputeCentrifugalAcceleration`.

7. **Автопилот GNC и Hoverslam (`AutopilotGNC.cs`, `SuicideBurnCalculator.cs`):**
   * Конечный автомат 7 состояний `FlightStage` (без обратных переходов):
     `PadA_Prelaunch (0)` $\to$ `Ascent_Vertical (1)` ($h < 300\text{ м}$) $\to$ `Ascent_GravityTurn (2)` ($\vartheta: 90^\circ \to 75.1^\circ$ по степенному закону с показателем `1.25`, отсечка MECO при $\hat{H}_{apo} \ge 105\,000\text{ м}$ или `Fuel <= 3500 кг`) $\to$ `Coast_To_Apogee (3)` ($V_y > 0$) $\to$ `Descent_Aerodynamic (4)` (RCS при $h > 40\text{ км}$, Grid Fins при $h \le 65\text{ км}$, пропорциональное наведение по `dx = PadB_X - PosX`) $\to$ `Landing_Hoverslam (5)` ($h \le h_{burn}$ при $h < 3000\text{ м}$) $\to$ `Touchdown_Success (6)` ($h \le 1.0\text{ м}$ или $h \le 2.5\text{ м}, |V_y| \le 2.0\text{ м/с}$).
   * Скорость перекладки угла тангажа автопилотом ограничена `MaxPitchRate = 0.08` рад/с ($\approx 4.58^\circ/\text{с}$).
   * Высота зажигания `CalculateIgnitionAltitude` проектируется на `86%` от $T_{max}$, с коэффициентом запаса `safetyMargin = 1.085`, целевой скоростью касания `1.2` м/с и учётом потери высоты за время задержки/набора тяги $t_{eff} = \tau_{ign} + 0.5\tau_r = 2.0\text{ с}$.

8. **Упруго-диссипативная модель посадочных опор Кельвина–Фойгта (`LandingGearContact.cs`):**
   * 4 опоры: $K_{total} = 4 \times 80\,000 = 320\text{ кН/м}$, $C_{total} = 4 \times 30\,000 = 120\text{ кН}\cdot\text{с/м}$, макс. ход штока `LegMaxStroke = 1.20` м, предельная скорость смыкания `LegBottomingOutVelocity = 6.78` м/с.
   * Сила контакта: $F = \max(0, K_{total}s + C_{total}\max(0, -V_y))$.
   * Классификация исходов ("Doghouse criteria"):
     * `Overturned`: $\Delta\vartheta > 15^\circ$ или ($V_{horiz} > 1.0\text{ м/с}$ и $|V_y| < 1.0\text{ м/с}$);
     * `Crash`: $s \ge 1.20\text{ м}$ или $|V_y| \ge 6.78\text{ м/с}$;
     * `Hard (Precision)`: $|V_y| \le 1.5\text{ м/с}, V_{horiz} \le 0.3\text{ м/с}, \Delta\vartheta \le 3^\circ$;
     * `Normal`: $|V_y| \le 2.0\text{ м/с}, V_{horiz} \le 0.5\text{ м/с}, \Delta\vartheta \le 5^\circ$;
     * `Easy`: $|V_y| \le 3.0\text{ м/с}, V_{horiz} \le 1.0\text{ м/с}, \Delta\vartheta \le 10^\circ$;
     * `Rough`: $|V_y| \le 5.0\text{ м/с}$.

---

## 4. Codebase & File Responsibility Map

### 4.1. `PhysicsCore_CSharp/` *(зеркалируется в `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/`)*
* `PhysicsCore.csproj` — сборка чистой библиотеки `.NET Standard 2.1` (исключает `UnityAdapters/**`).
* `Core/RocketParameters.cs` — все физические, массовые, инерционные, геометрические, двигательные константы `VTVL-30` / `Orbital180t`, высотный $I_{sp}(h)$, миссионные координаты `TargetPadX/Y/Z`, генератор случайных миссий `GenerateRandomMission(seed)`, `ActiveDifficulty` и `EnableWindDisturbance = true`.
* `Core/SimulationDifficulty.cs` — перечисление `SimulationDifficulty` (`Easy`, `Normal`, `Hard`), структура `DifficultyProfile` и таблица `DifficultySettings` из регламента.
* `Core/WorldTerrainModel.cs` — детерминированная многобиомная модель рельефа (6 биомов: `LaunchSteppe`, `RedCanyon`, `ArcticPeaks`, `EmeraldHighlands`, `GoldenDesert`, `VolcanicBasalt`) со сглаженными плато (`FlatPadRadius = 290 м`, `BlendPadRadius = 850 м`) под Pad A / Pad B и плавной интерполяцией `GetSmoothBiomeColorRGB(...)`.
* `Core/RocketState.cs` — класс 14-DOF вектора состояния задачи Коши, 3D-вектора оси корпуса (`BodyAxisX/Y/Z`, `BodyRateX/Y/Z`, `MissionAzimuthRad`, `MaxBodyAxisRateRadPerSec`) и методов `Reset()` / `CopyFrom()`.
* `Core/CauchyDerivatives.cs` — структура `StateDerivatives` и вычислитель правых частей ОДУ (тяга по `BodyAxis` без Y-закрутки и глубокое дросселирование посадки `LandingThrottleMin = 0.16`, аэродинамика, нагрев, $J_2$-гравитация, Кориолис, опора стола, расход топлива).
* `Core/RK4Integrator.cs` — численный интегратор Рунге–Кутты 4-го порядка точности.
* `Core/EulerIntegrator.cs` — явный интегратор Эйлера 1-го порядка для сравнительного бенчмаркинга.
* `Core/AtmosphereGOST4401.cs` — таблично-интерполяционная модель атмосферы 0–250 км (ГОСТ 4401-81 + термосфера).
* `Core/AerodynamicsModel.cs` — интерполяция $C_d(M)$, расчёт сопротивления, аэронагрева Саттона–Грейвса/Стефана–Больцмана и аэродинамики Belly-Flop / Cross-Range.
* `Core/GravityModel.cs` — центральная гравитация $g(h)$, возмущения $J_2$, прецессия орбиты, ускорения Кориолиса и центробежное.
* `Core/LandingGearContact.cs` — модель контакта 4-опорного шасси Кельвина–Фойгта и классификатор посадки.
* `Guidance/AutopilotGNC.cs` — конечный автомат 7 фаз полёта с фиксированным курсом `MissionAzimuthRad`, бескрутковым 2nd-order Родриговым разворотом `SlewBodyAxisSmoothly`, плавным выходом на `0°` от горизонта (`90°` от вертикали) в космосе (`>88 км`), гистерезисом `Entry Burn` (`-825 -> -720 м/с`) и одноимпульсным `Hoverslam` без зависания.
* `Guidance/SuicideBurnCalculator.cs` — расчёт высоты зажигания $h_{burn}$, непрерывного закона слежения `ComputeLandingThrottle` (с `LandingThrottleMin = 0.16`) и критически демпфированного 3D-наведения `Compute3DSteeringAxis` без перескоков Yaw.
* `Guidance/TrajectoryPredictor.cs` — модуль траекторного предиктора КР-6: прогноз точки падения, сдвиг вращением Земли ($4.864^\circ$) и 2-витковая прецессия $J_2$ ($-0.684^\circ$), пространственный промах $XZ$, высотная декомпозиция тяги $T_{vac} - p A_{nozzle}$, ограничитель перегрузки `TWR <= 4.0`, $\Delta v_{ideal}$ и кватернионный интегратор `QuaternionAttitude` ($\vec{\Lambda}$) без Gimbal Lock.
* `UnityAdapters/RocketPhysicsBridge.cs` — `MonoBehaviour`-мост без PhysX: шаг симуляции в `FixedUpdate`, цикл `TimeWarp`, ручной ввод клавиатуры, ТВК-сопло, `LineRenderer` 3D-траектории и базовые VFX/аудио.
* `UnityAdapters/TelemetryLogger.cs` — посекундный бортовой самописец (`SecondBySecondLog`), пиковые метрики миссии, автоэкспорт `FlightReport_VTVL30.csv` и интерактивного HTML-отчёта `FlightReport_VTVL30.html` (Chart.js).

### 4.2. `Tests/`
* `Tests/PhysicsValidationApp.csproj` — консольный проект `.NET 8.0`, ссылающийся на `PhysicsCore_CSharp/PhysicsCore.csproj`.
* `Tests/Program.cs` — **64** автоматизированных модульных, сквозных и интеграционно-архитектурных проверок (ГОСТ 4401-81, $g(h)$ и $J_2$, Кориолис, Саттон–Грейвс, Belly-Flop, Кельвин–Фойгт, 3D SpaceX-траектория RK4 с Entry Burn и посадкой на случайную Pad B, повторный старт `Reset()`, zero-allocation `CopyFrom`, побайтовая синхронизация 16 зеркальных `.cs`-файлов, PBR-ассеты, `HUD123`, Kenney CC0 VFX, рельеф, ИСС-1/3/5/КР-6, матрица Easy/Normal/Hard на 4 случайных миссиях и регрессионный тест 11 на отсутствие зависания `Hoverslam`, плавный `90°`-перелёт без `Yaw`-вращения, отсутствие неподдерживаемых TMP Unicode-глифов и наличие `hud_card_9slice.png`).

### 4.3. `Unity_VTVL_Simulator/Assets/` (скрипты, шейдеры, текстуры, HUD123, VFX)
* **Камера (`Camera/`):**
  * `RocketCameraFollow.cs` — 6 режимов камеры (`ChaseCamera`, `SideTrackCamera`, `PadACamera`, `BargeBCamera`, `OnboardBellyCamera`, `EngineClusterCamera`), 360° орбита мышью, зум колёсиком (`farClipPlane = 2 500 000 м` в `Main Camera`).
* **Среда и визуал (`Environment/`, `Visuals/`, `Shaders/`, `Materials/`, `Textures/`):**
  * `Environment/WorldTerrainController.cs` + `Shaders/VTVLBiomeTerrain.shader` — плавно смешанный многобиомный 3D-рельеф (макро-меш 420×420 км `160×160` со сферической кривизной, выемкой `-45 м` под плато A/B, микро-шумом `vnoise` и растворением периметра к `_HorizonColor` + детальные плато `4.2×4.2 км` `96×96`).
  * `Environment/AtmosphereSkyController.cs` — высотный переход неба (`SolidColor`, `skybox = null`, истинно-чёрный космос `#020204`), звёздного поля и сферического горизонта планеты (`CurvedPlanetHorizon.asset`, 2400×2400 км `80×80` без белых разрывов).
  * `Visuals/ProceduralTextureGenerator.cs` — генератор PBR-карт (нержавейка 304L, TPS, Raptor Inconel, палубы, детальные карты террейна, неэмиссионные `LandingGear_Titanium.mat` и `LandingGear_Carbon.mat`).
  * `Visuals/RocketVisualsController.cs` — кинематика 4 телескопических складных опор (`LandingLegPivots`/`Pistons` + `LegStroke`), закрылки, метановый факел/диски Маха, плазма, тепловое свечение TPS/Raptor (без окраски опор), флюгеры `WindsockPadA`/`B`, ветровой снос дыма и высотный небесный маяк `PadBSkyBeacon`.
  * `Assets/Textures/VFX_Kenney_CC0/` + `Assets/Materials/VFX/` — 9 CC0-текстур Kenney Particle Pack (`flame_01/04`, `flare_01`, `light_02`, `fire_01/02`, `smoke_04/07`, `circle_05`, `LICENSE.txt`) и 7 аддитивных/дымовых `.mat` для всех 7 систем частиц.
* **Пользовательский интерфейс uGUI Canvas (`HUD/` + `Assets/Sprites/HUD123/`):**
  * `Sprites/HUD123/` — интегрированные спрайты из `Freedom-715/HUD123` (`hud_icon_speed`, `hud_icon_altitude`, `hud_icon_variometer`, `hud_icon_fuel`, `hud_icon_gforce`, `hud_icon_autopilot`, `hud_icon_hotkeys`, `hud_panel_bg`, `hud_horizon_frame`, `hud_horizon_pointer`) + процедурные маски `hud_circle_mask` / `hud_solid_white`.
  * `HUD/HUD123FlightUI.cs` — единый контроллер интерфейса: главное меню выбора сложности и случайной цели Pad B (`MainMenuPanel`), рабочий лётный HUD на ассетах HUD123 с авиагоризонтом, 3-строчной верхней панелью (`Mach`, `Q`, `TPS`, ветер, координаты цели `Pad B`, маркер `PadB_Reticle`), меню паузы (`Esc`) и экран результатов миссии (`ResultMenuPanel`).
  * *(Устаревший `HUDLayoutManager.cs` и вспомогательные скрипты заменены/обернуты сборкой `HUD123FlightUI` в `HUDPrefabBuilder.cs` $\to$ `Assets/Prefabs/HUD_Canvas.prefab`.)*
* **Инструменты редактора Unity (`Editor/`):**
  * `VTVLSceneBuilder.cs` — пересобирает `Assets/Scenes/VTVL_MainFlight.unity` с многобиомным рельефом, стартом `LaunchComplex_PadA`, приподнятым комплексом `LandingComplex_PadB` (фундаментная юбка `-16 м`, прожекторы, маяки, `PadB_SkyBeacon`), ракетой с 4 складными ногами, Kenney CC0 VFX, камерой и `HUD_Canvas.prefab`.
  * `HUDPrefabBuilder.cs` — настраивает импорт спрайтов `HUD123` и собирает `Assets/Prefabs/HUD_Canvas.prefab`.
  * `FlightTestRunner.cs` — пакетный тест `RunFastFlightSimulation` (сид `202`, `Normal`, лимит `900 с`, активный 3D-ветер).

### 4.4. `Data/` и `Docs/`
* `Data/` — таблицы `Aerodynamics_Cd_Mach_Base.csv`, `Aerodynamics_Cd_Mach_Interpolated.csv`, эталон `FlightReport_VTVL30.csv`.
* `Docs/` *(в `.gitignore`)* — исходные отчёты смежников (`Source_Documents/`), управление проектом (`Project_Management/`), документация ИТ-1 (`DGTY_SOFT/`), веб-прототип (`Simulation_Web/`), скрипты генерации (`Scripts/`), `PROJECT_OVERVIEW.md`, `PROJECT_UPDATES.md`, регламент `.docx` и веб-отчёт `FlightReport_VTVL30.html`.

---

## 5. UI / UX & Design System Guidelines

### 5.1. Архитектура активного HUD (`HUD_Canvas.prefab` + `HUD123FlightUI.cs`)
Основным интерфейсом в рабочей сцене `VTVL_MainFlight.unity` является **uGUI Canvas HUD123** на базе спрайтов `Freedom-715/HUD123` (`Assets/Sprites/HUD123/`):
* **Главное меню (`MainMenuPanel`):** Выбор уровня сложности (`Easy` / `Normal` / `Hard`) с описанием лимитов и силы ветра, выбор или генерация новой случайной цели `Pad B` (координаты, биом, дистанция, высота плато), переключение `АВТОПИЛОТ` / `РУЧНОЕ`, запуск симуляции.
* **Топ-лево (`LeftPanel`):** Круговые шкалы и показания скорости, высоты, вариометра (с иконками `HUD123`).
* **Топ-право (`RightPanel`):** Перегрузка (G-Force), Топливо (`%` и `кг`), кнопка сброса `Новая цель / Меню`, переключатель режима и блок `TimeWarp` (`1x` / `10x` / `25x`), масштаб HUD (`HUD_ScaleWidget`).
* **Верхняя панель (`TopBar`):** 3-строчная сводка миссии — фаза полёта + маркер сложности + TimeWarp; число Маха `M`, скоростной напор `Q (кПа)`, нагрев `TPS (°C)`, аэродинамическое сопротивление; координаты `Pad B`, промах до цели, 3D-ветер (`м/с` и румб) и ход опор (`LegStroke`).
* **Авиагоризонт PFD (`BottomLeft`):** Живой прибор с маской `184×184` строго внутри кольца `236×236` (`hud_horizon_frame.png` / `hud_horizon_pointer.png`), приглушёнными цветами неба/земли (`#3A546E` / `#5A422B`), графитовой плашкой цифрового отсчёта `ТАНГАЖ | КУРС` (скрывается клавишей `H`), плюс наэкранный маркер `PadB_Reticle` с дистанцией до площадки.
* **Горячие клавиши (`BottomRight`):** Карточка `HotkeysCard` с двухколоночной легендой без переполнения и 3 кнопками (`СТАРТ`, `ЦЕЛЬ B`, `МЕНЮ`).
* **Меню паузы (`PauseMenuPanel`) и экран результатов (`ResultMenuPanel`):** Пауза по `Esc`, повторный пролёт или генерация новой миссии после касания/аварии.

### 5.2. Утверждённая цветовая палитра (Matte Obsidian / Graphite Avionics)
* **Фон 9-slice карточек (`hud_card_9slice.png`, `Color.white` tint) и кнопок (`hud_btn_9slice.png`, чистый белый для тонировки):** Матовый графит `#141518` (`alpha = 238`) с `1px` рамкой `#3A3F47`, крупный масштаб `HudScale = 1.0f` (`15–28 px`) без сжатия капсул.
* **Вторичные поверхности и кнопки:** Графит `#1C1E21` (idle кнопки/подложки) и `#26292E` (активные/интерактивные блоки).
* **Типографика:** Основной текст `#F3F4F6`, вторичные подписи `#9AA0A6`; только символы, присутствующие в `LiberationSans SDF` (без `□`-глифов `◆`, `•`, `≤`, emoji).
* **Семантические акценты:** Штатный зелёный `#2E9E62`, предупреждение/акцент янтарь `#D99B26`, тревожный красный `#D64545`, траектория `LineRenderer` — тонкий серебристо-янтарный градиент (`1.4 -> 0.45 м`).

### 5.3. Карта горячих клавиш (Hotkeys)
* `Space` — Старт ракеты / В ручном режиме: тяга 100% (фокус UI сбрасывается)
* `Tab` — Переключение `АВТОПИЛОТ GNC` $\leftrightarrow$ `РУЧНОЕ УПРАВЛЕНИЕ`
* `[` / `]` — Замедлить / Ускорить TimeWarp (`1x` $\leftrightarrow$ `10x` $\leftrightarrow$ `25x`)
* `W` / `S` (или `↑` / `↓`) — Увеличить / уменьшить газ в ручном режиме; `X` — отсечка тяги (`0%`)
* `A` / `D` (или `←` / `→`) — Тангаж и отклонение сопла TVC в ручном режиме; `Q` / `E` — рыскание по курсу `Yaw` на азимут `Pad B`
* `R` — Сброс симуляции на стартовый стол Pad A
* `T` — Включить/выключить 3D-линию траектории
* `H` — Скрыть/показать авиагоризонт PFD
* `M` — Открыть/закрыть окно планирования `MissionUI`
* `-` / `+` / `0` — Изменить масштаб HUD (по умолчанию `70%`)
* `Esc` — Пауза/возобновление (`RocketPhysicsBridge` и `PauseController`)
* `1`..`6` — Камеры (`1` Chase Orbit 360°, `2` Side Profile, `3` Pad A, `4` Barge B, `5` Onboard Belly Cam, `6` Engine Cam) + ПКМ (или `Alt`+ЛКМ) для вращения, колёсико для зума
* `F1` / `G` — Скрыть IMGUI-оверлей / Открыть окно графиков и лога в `SimulatorHUD` (если компонент активен на сцене)

---

## 6. Verification & Build Protocol

### 6.1. Автономные модульные и интеграционные тесты физического ядра (64 проверки)
На macOS (если `dotnet` отсутствует в `$PATH`, используется SDK внутри Unity):
```bash
/Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/Resources/Scripting/DotNetSdk/dotnet run --project Tests/PhysicsValidationApp.csproj
```

### 6.2. Пересборка сцены и пакетное сквозное моделирование в Unity (Headless Batchmode)
*(На macOS обязательно указывать `XDG_CACHE_HOME="$HOME/Library/Caches"`, чтобы `Bee.Stevedore` не падал в headless-режиме при компиляции новых `.cs`-скриптов; Unity Editor GUI с этим проектом должен быть предварительно закрыт.)*
```bash
XDG_CACHE_HOME="$HOME/Library/Caches" /Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath Unity_VTVL_Simulator \
  -executeMethod DSTU.VTVL.EditorTools.VTVLSceneBuilder.BuildCompleteFlightScene \
  -logFile -

XDG_CACHE_HOME="$HOME/Library/Caches" /Applications/Unity/Hub/Editor/6000.6.3f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit \
  -projectPath Unity_VTVL_Simulator \
  -executeMethod DSTU.VTVL.EditorTools.FlightTestRunner.RunFastFlightSimulation \
  -logFile -
```
В результате в `Assets/Materials/`, `Assets/Materials/VFX/`, `Assets/Sprites/HUD123/` (`hud_card_9slice.png`) и `Assets/Prefabs/` обновляются ассеты и пересобирается `Assets/Scenes/VTVL_MainFlight.unity`, а в корне проекта формируются актуальные отчёты `FlightReport_VTVL30.csv` и `FlightReport_VTVL30.html`.

### 6.3. Критерии успешности (Definition of Done)
1. **Unit-тесты (`Tests/Program.cs`):** Все 64 проверки пройдены (`Пройдено: 64 | Ошибок: 0`, Exit Code `0`).
2. **Космический профиль и Entry Burn:** Преодолена линия Кармана ($H_{max} \ge 100\,000\text{ м}$), прохождение апогея в горизонтальном положении (`~0°` к горизонту / `90°` от вертикали), перелёт $75\text{–}140\text{ км}$ в случайный биом, $n_{max} \le$ лимита сложности ($6.5G / 6.0G / 5.0G$).
3. **Точная 3D-посадка на Pad B:** Одноимпульсный `Hoverslam` без зависания (`T<30m <= 12 с`, `Fuel > 0`), `IsLanded == true && IsCrashed == false`, строгие допуски выбранной сложности (`Easy` / `Normal` / `Hard`) при активном 3D-ветре, промах $\le 15\text{ м}$ (`Normal`/`Hard`) или $\le 30\text{ м}$ (`Easy`).
4. **Синхронность и визуал:** 16 зеркальных `.cs`-файлов `PhysicsCore_CSharp/` и `Unity_VTVL_Simulator/Assets/Scripts/PhysicsCore/` побайтово идентичны, сборка Unity batchmode завершается с кодом `0`, в консоли Unity `0` предупреждений TMP о пропущенных глифах.

---

## 7. Coding Conventions & Best Practices

1. **Пространства имён:**
   * Физическое ядро: `DSTU.VTVL.PhysicsCore`
   * Наведение и автопилот: `DSTU.VTVL.Guidance`
   * Адаптеры и логирование Unity: `DSTU.VTVL.UnityAdapters`
   * Интерфейс Canvas HUD: `DSTU.VTVL.HUD` *(скрипты `HUDController`, `HUDArcGauge`, `ArtificialHorizonController`, `ControlModeController`, `PauseController`, `ResultUIController`, `Mission*` находятся в глобальном namespace для сохранения сериализованных ссылок в `HUD_Canvas.prefab` — не оборачивать их в namespace без миграции префаба!)*
   * Визуал и среда: `DSTU.VTVL.Visuals`
   * Редактор и тесты: `DSTU.VTVL.EditorTools`, `DSTU.VTVL.Tests`
2. **Численная безопасность (NaN / Division-by-Zero Guard):**
   * Деление на массу всегда через `Math.Max(RocketParameters.DryMass, s.Mass)`.
   * Высота и плотность ограничиваются снизу (`Math.Max(0.0, altitude)`, `Math.Max(p2.Density, 1e-12)`), при $v < 10^{-5}$ или $\rho < 10^{-12}$ аэродинамические силы возвращают строго `0.0`.
   * Углы атаки нормализуются в диапазон $[-\pi; +\pi]$; команды TVC, дросселя и `TimeWarp` жёстко клэмпятся.
3. **Zero-Allocation в физическом шаге (`FixedUpdate`):**
   * Промежуточные структуры производных и данных среды (`StateDerivatives`, `AtmosphereData`, `AutopilotCommand`, `LandingContactResult`) реализованы как `struct` (value types) без аллокаций в куче.
   * Не использовать LINQ или строковые конкатенации в горячих циклах физического шага `Evaluate`/`Step`.
4. **Язык документации:**
   * XML-комментарии `/// <summary>` и пояснения физических формул оформляются на русском языке с указанием единиц измерения (СИ) и ссылок на регламенты (`КР-1..КР-7`, `ИСС-1..4`, `ГОСТ 4401-81`).

---

## 8. Known Issues & QA Audit Backlog (Реестр найденных проблем)

Результаты технического аудита и статус устранения (актуализировано 2026-11-17):

### 🔴 CRITICAL
* ✅ **FIXED — `CRIT-01` (Провал 3D-модели ракеты под стол/воду на 24.7 м):** В [RocketPhysicsBridge.cs](file:///Users/teskioker/Documents/work/project/PhysicsCore_CSharp/UnityAdapters/RocketPhysicsBridge.cs) добавлено `VisualVerticalOffset = 25.0f` и смещение `Math.Max(0.0, State.PosY - State.LegStroke) + VisualVerticalOffset` в `SyncTransformWithState()`.
* ✅ **FIXED — `CRIT-02` (Повторный старт по клавише `R`):** В `AutopilotGNC` добавлен метод `Reset()` (`Stage = FlightStage.PadA_Prelaunch`), вызываемый в `RocketPhysicsBridge.ResetSimulation()`.
* ✅ **FIXED — `CRIT-03` (Зависание `Time.timeScale = 0` и экрана `ResultUI` при сбросе `R`):** `ResetSimulation()` восстанавливает `Time.timeScale = 1f`, а `HUDTelemetryBridge.Update()` сбрасывает `_resultHandled = false` и скрывает `ResultUI.resultUI` при перезапуске.
* ✅ **FIXED — `CRIT-04` (Конфликт `RocketPhysicsBridge.UpdateVisuals` и `RocketVisualsController`):** Убран переворот `EngineNozzle` на `180°` в `RocketPhysicsBridge.UpdateVisuals()`, управление `MainEnginePlume` и `ReentryPlasmaGlow` делегировано `RocketVisualsController` при его наличии, порог плазмы снижен до `450 м/с` (`VelY < -100`), добавлены фазы `"СПУСК"`/`"РАЗВОРОТ RCS"` и учёт `state.IsRcsActive`.

### 🟠 MAJOR
* ✅ **FIXED — `MAJ-01` (Срабатывание `EvaluateTouchdown()` и опор Кельвина–Фойгта):** `LandingGearContact.Evaluate()` работает во всей зоне контакта опор (`posY <= 2.5 м`) с расчётом динамического хода штока при касании; `AutopilotGNC` записывает `s.LegStroke`, а `RocketPhysicsBridge.StepSimulationPhysics()` гарантирует вызов `EvaluateTouchdown()` при `State.IsLanded`.
* ✅ **FIXED — `MAJ-02` (Угловая скорость тангажа `AngularVelPitch`):** `AutopilotGNC.Update()` вычисляет и сохраняет `s.AngularVelPitch = pitchStep / dt`.
* ✅ **FIXED — `MAJ-03` (Центробежное ускорение и 3D-сопротивление в `CauchyDerivatives`):** Подключён `GravityModel.ComputeCentrifugalAcceleration()` (передаётся в `RK4Integrator`/`EulerIntegrator` и `RocketState`), а `AerodynamicsModel.ComputeDragForce` перегружен для полного 3D-вектора скорости `(VelX, VelY, VelZ)`.
* ✅ **FIXED — `MAJ-04` (Конфликт `Escape`):** `RocketPhysicsBridge.Update()` обрабатывает паузу по `Escape` только в активном полёте (`HasLiftoff && !IsLanded && !IsCrashed && Time.timeScale > 0f`).
* ✅ **FIXED — `MAJ-05` (Единый расчёт `GimbalAngleDegrees`):** Удалён конфликтующий расчёт автопилотного TVC из `Update()`; единая формула по ошибке и угловой скорости тангажа выполняется в `StepSimulationPhysics()`.

### 🟡 MINOR
* ✅ **FIXED — `MIN-01` (Стартовое топливо в HUD):** `HUDController.ResetToLaunchPadState()` использует `RocketParameters.PropellantMassInitial` (`20 000 кг`) вместо `21228f`.
* ✅ **FIXED — `MIN-02` (Аэротермодинамика и баллистический прогноз на Canvas HUD):** В `HUDLayoutManager` расширена `topBar` (`760×66`) до 3 строк: фаза, число Маха `M`, напор `Q (кПа)`, `TPS (°C)`, прогноз промаха от баржи `PadB_X` (`PredictedImpactX`), ветер и ход опор (`LegStroke`).
* ✅ **FIXED — `MIN-03` (Подсказки в `SimulatorHUD.cs`):** Актуализированы клавиши `1..6` для камер и `T / H / F1` для траектории, авиагоризонта и инженерного HUD.

### 🔵 PERFORMANCE & ARCHITECTURE
* ✅ **FIXED — `PERF-01` (Zero-allocation в `RK4Integrator.Step`):** Добавлен `RocketState.CopyFrom(RocketState)` и 3 статических предвыделенных буфера `_s2`, `_s3`, `_s4` вместо `Clone()` на каждом шаге.
* ✅ **FIXED — `PERF-02` (Оптимизация `OceanWaterController.Update`):** Пересчёт волн и `RecalculateNormals()` пропускается, если камера находится выше `4000 м`.
* ✅ **FIXED — `GNC/UI/ENV-2026-11-28` (Отказ от зависания, сглаженная 3D-ориентация без маятника, крупный графитовый HUD123 и автообновление сцены):**
  * **Физика/GNC:** устранён цикл зависания у земли (`LandingThrottleMin = 0.16`), `Belly-Flop` сглажен фильтром ветра `_filtWindX/Z` (`tau = 4.0 с`, `slewMaxRate = 0.20`, без фазового запаздывания по скорости) и спокойный `Hoverslam` (`gain = 0.22..0.36`, `velGain = 0.13..0.14`, `maxTilt <= 2.6°` на касании) — исключены маятник `40°<->85°` и кружение перед посадкой; сохранён плавный выход на `0°` (`90°` от вертикали) в космосе.
  * **Среда/горизонт:** `CurvedPlanetHorizon.asset` (`2400×2400 км`), `SolidColor` без skybox (`#020204`), `vnoise` в `VTVLBiomeTerrain.shader` и приподнятая палуба `Pad B (+0.20 м)`.
  * **HUD123:** матовый графит (`hud_card_9slice.png` `#141518` для карточек + чистая белая `hud_btn_9slice.png` для тонировки кнопок без затемнения), крупная типографика (`15–28 px`, `HudScale = 1.0f` по ключу `VTVL_HUD_SCALE_V2`), `0` неподдерживаемых глифов TMP, плюс `[InitializeOnLoad]` в `HUDPrefabBuilder` для автопересборки устаревшей сцены в открытом редакторе.

---

## 9. Протокол самообновления (Self-Maintenance Protocol)

> **ПРАВИЛО СИНХРОНИЗАЦИИ `AGENT.md`:**  
> Всякий раз, когда ИИ-ассистент:
> - Добавляет, переименовывает или удаляет классы, префабы, сцены или файлы;
> - Изменяет физические формулы, коэффициенты, ТТХ или алгоритмы наведения;
> - Модифицирует UI-элементы, дизайн, палитру, структуру HUD или горячие клавиши;
> - Добавляет новые тесты или меняет протокол сборки и верификации;
>
> **ОН ОБЯЗАН** перед завершением своего ответа автоматически внести актуальные изменения в соответствующие разделы `AGENT.md`, сохраняя структуру, точность чисел и актуальность контекста.
