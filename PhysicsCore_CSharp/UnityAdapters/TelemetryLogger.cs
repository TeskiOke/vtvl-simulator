using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;

namespace DSTU.VTVL.UnityAdapters
{
    using DSTU.VTVL.PhysicsCore;

    /// <summary>
    /// Запись параметров телеметрии за одну секунду полета.
    /// </summary>
    [Serializable]
    public struct TelemetryRecord
    {
        public float Time;
        public float PosX;
        public float PosY;
        public float VelX;
        public float VelY;
        public float TotalSpeed;
        public float PitchDeg;
        public float GimbalDeg;
        public float Mass;
        public float Fuel;
        public float ThrottlePct;
        public float GForce;
        public float Mach;
        public float DynamicPressureKPa;
        public float HeatFluxKW;
        public float SkinTempC;
        public float LiftForceKN;
        public string Phase;
    }

    /// <summary>
    /// Модуль посекундной телеметрии, построения графиков и генерации итогового отчета полёта (CSV + HTML).
    /// </summary>
    public class TelemetryLogger : MonoBehaviour
    {
        public static TelemetryLogger Instance { get; private set; }

        public RocketPhysicsBridge PhysicsBridge;

        [Header("Хранилище телеметрии")]
        public List<TelemetryRecord> SecondBySecondLog = new List<TelemetryRecord>();
        public List<Vector2> TrajectoryCurvePoints = new List<Vector2>(); // X (км) -> Y (км)
        public List<Vector2> AltitudeTimePoints = new List<Vector2>();    // t (с) -> Y (км)
        public List<Vector2> SpeedTimePoints = new List<Vector2>();       // t (с) -> V (м/с)
        public List<Vector2> GForceTimePoints = new List<Vector2>();      // t (с) -> G

        [Header("Статистика миссии")]
        public float MaxAltitudeKm = 0f;
        public float MaxSpeedMs = 0f;
        public float MaxGForce = 0f;
        public float MaxMach = 0f;
        public float MaxHeatFluxKW = 0f;
        public float MaxSkinTempC = 0f;
        public float MaxLiftForceKN = 0f;
        public float TouchdownVy = 0f;
        public float TouchdownVx = 0f;
        public float BargeDistanceError = 0f;
        public float FlightDuration = 0f;
        public float FuelBurned = 0f;
        public string MissionResult = "В ПОЛЁТЕ";
        public bool IsFlightCompleted = false;

        private float _lastSampleSecond = -1f;
        private string _csvPath;
        private string _htmlPath;

        public string GetCsvPath()
        {
            if (string.IsNullOrEmpty(_csvPath))
            {
                _csvPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../FlightReport_VTVL30.csv"));
            }
            return _csvPath;
        }

        public string GetHtmlPath()
        {
            if (string.IsNullOrEmpty(_htmlPath))
            {
                _htmlPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../FlightReport_VTVL30.html"));
            }
            return _htmlPath;
        }

        private void Awake()
        {
            Instance = this;
            if (PhysicsBridge == null)
            {
                PhysicsBridge = GetComponent<RocketPhysicsBridge>();
                if (PhysicsBridge == null)
                    PhysicsBridge = FindAnyObjectByType<RocketPhysicsBridge>();
            }
            GetCsvPath();
            GetHtmlPath();
        }

        private void Start()
        {
            ResetLogger();
        }

        public void ResetLogger()
        {
            SecondBySecondLog.Clear();
            TrajectoryCurvePoints.Clear();
            AltitudeTimePoints.Clear();
            SpeedTimePoints.Clear();
            GForceTimePoints.Clear();

            MaxAltitudeKm = 0f;
            MaxSpeedMs = 0f;
            MaxGForce = 0f;
            MaxMach = 0f;
            MaxHeatFluxKW = 0f;
            MaxSkinTempC = 0f;
            MaxLiftForceKN = 0f;
            TouchdownVy = 0f;
            TouchdownVx = 0f;
            BargeDistanceError = 0f;
            FlightDuration = 0f;
            FuelBurned = 0f;
            MissionResult = "ОЖИДАНИЕ СТАРТА";
            IsFlightCompleted = false;
            _lastSampleSecond = -1f;
        }

        private void LateUpdate()
        {
            if (PhysicsBridge == null || PhysicsBridge.State == null) return;

            var s = PhysicsBridge.State;

            // Обновление пиковых метрик
            float curAltKm = (float)(s.PosY / 1000.0);
            float curSpeed = (float)s.TotalVelocity;
            float curG = (float)s.GForce;
            float curMach = (float)s.MachNumber;
            float curHeat = (float)(s.HeatFlux / 1000.0);
            float curSkin = (float)s.SkinTemperature;
            float curLift = (float)(s.LiftForce / 1000.0);

            if (curAltKm > MaxAltitudeKm) MaxAltitudeKm = curAltKm;
            if (curSpeed > MaxSpeedMs) MaxSpeedMs = curSpeed;
            if (curG > MaxGForce) MaxGForce = curG;
            if (curMach > MaxMach) MaxMach = curMach;
            if (curHeat > MaxHeatFluxKW) MaxHeatFluxKW = curHeat;
            if (curSkin > MaxSkinTempC) MaxSkinTempC = curSkin;
            if (curLift > MaxLiftForceKN) MaxLiftForceKN = curLift;

            // Посекундная фиксация (каждую целую секунду)
            float t = (float)s.Time;
            if (t >= _lastSampleSecond + 1.0f || (s.HasLiftoff && _lastSampleSecond < 0f))
            {
                _lastSampleSecond = Mathf.Floor(t);
                RecordSample(s);
            }

            // Обработка посадки или аварии
            if ((s.IsLanded || s.IsCrashed) && !IsFlightCompleted && s.HasLiftoff)
            {
                ProcessFlightCompletion(s);
            }
        }

        public void ProcessFlightCompletion(RocketState s)
        {
            IsFlightCompleted = true;
            FlightDuration = (float)s.Time;
            TouchdownVy = (float)s.VelY;
            TouchdownVx = (float)Math.Sqrt(s.VelX * s.VelX + s.VelZ * s.VelZ);
            double dx = s.PosX - RocketParameters.TargetPadX;
            double dz = s.PosZ - RocketParameters.TargetPadZ;
            BargeDistanceError = (float)Math.Sqrt(dx * dx + dz * dz);
            FuelBurned = (float)(RocketParameters.PropellantMassInitial - s.Fuel);

            string badge = DifficultySettings.GetProfile(RocketParameters.ActiveDifficulty).ShortBadge;
            if (s.IsLanded)
            {
                MissionResult = Math.Abs(TouchdownVy) <= (float)RocketParameters.MaxTouchdownVy
                    ? $"МЯГКАЯ ПОСАДКА [{badge}] (PASS)"
                    : $"ГРУБАЯ ПОСАДКА [{badge}]";
            }
            else
            {
                MissionResult = $"💥 КРУШЕНИЕ [{badge}]: {s.CrashReason}";
            }

            // Записываем финальную точку
            RecordSample(s);

            // Автоматический экспорт CSV и красивого HTML отчёта
            ExportCsvReport();
            ExportHtmlReport();
        }

        public void RecordSample(RocketState s)
        {
            float curAltKm = (float)(s.PosY / 1000.0);
            float curSpeed = (float)s.TotalVelocity;
            float curG = (float)s.GForce;
            float curMach = (float)s.MachNumber;
            float curHeat = (float)(s.HeatFlux / 1000.0);
            float curSkin = (float)s.SkinTemperature;
            float curLift = (float)(s.LiftForce / 1000.0);

            if (curAltKm > MaxAltitudeKm) MaxAltitudeKm = curAltKm;
            if (curSpeed > MaxSpeedMs) MaxSpeedMs = curSpeed;
            if (curG > MaxGForce) MaxGForce = curG;
            if (curMach > MaxMach) MaxMach = curMach;
            if (curHeat > MaxHeatFluxKW) MaxHeatFluxKW = curHeat;
            if (curSkin > MaxSkinTempC) MaxSkinTempC = curSkin;
            if (curLift > MaxLiftForceKN) MaxLiftForceKN = curLift;

            TelemetryRecord rec = new TelemetryRecord
            {
                Time = (float)s.Time,
                PosX = (float)s.PosX,
                PosY = (float)s.PosY,
                VelX = (float)s.VelX,
                VelY = (float)s.VelY,
                TotalSpeed = (float)s.TotalVelocity,
                PitchDeg = (float)s.PitchDegrees,
                GimbalDeg = (float)s.GimbalAngleDegrees,
                Mass = (float)s.Mass,
                Fuel = (float)s.Fuel,
                ThrottlePct = (float)(s.Throttle * 100.0),
                GForce = (float)s.GForce,
                Mach = (float)s.MachNumber,
                DynamicPressureKPa = (float)(s.DynamicPressure / 1000.0),
                HeatFluxKW = curHeat,
                SkinTempC = curSkin,
                LiftForceKN = curLift,
                Phase = s.FlightPhase
            };

            SecondBySecondLog.Add(rec);

            // Точки для графиков
            TrajectoryCurvePoints.Add(new Vector2((float)(s.PosX / 1000.0), (float)(s.PosY / 1000.0)));
            AltitudeTimePoints.Add(new Vector2((float)s.Time, (float)(s.PosY / 1000.0)));
            SpeedTimePoints.Add(new Vector2((float)s.Time, (float)s.TotalVelocity));
            GForceTimePoints.Add(new Vector2((float)s.Time, (float)s.GForce));
        }

        /// <summary>
        /// Экспорт посекундной телеметрии в стандартный CSV файл в корне проекта.
        /// </summary>
        public void ExportCsvReport()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Time_s,Altitude_m,Downrange_m,VelY_ms,VelX_ms,TotalSpeed_ms,Pitch_deg,TVC_Gimbal_deg,Mass_kg,Fuel_kg,Throttle_pct,GForce_g,Mach,DynamicPressure_kPa,HeatFlux_kW_m2,SkinTemp_C,LiftForce_kN,Phase");

                foreach (var r in SecondBySecondLog)
                {
                    sb.AppendLine(string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "{0:F1},{1:F1},{2:F1},{3:F2},{4:F2},{5:F2},{6:F1},{7:F1},{8:F0},{9:F0},{10:F1},{11:F2},{12:F2},{13:F2},{14:F1},{15:F1},{16:F1},\"{17}\"",
                        r.Time, r.PosY, r.PosX, r.VelY, r.VelX, r.TotalSpeed, r.PitchDeg, r.GimbalDeg, r.Mass, r.Fuel, r.ThrottlePct, r.GForce, r.Mach, r.DynamicPressureKPa, r.HeatFluxKW, r.SkinTempC, r.LiftForceKN, r.Phase
                    ));
                }

                string csvFile = GetCsvPath();
                File.WriteAllText(csvFile, sb.ToString(), Encoding.UTF8);
                Debug.Log($"<color=cyan>[ОТЧЁТ CSV] Посекундный лог ({SecondBySecondLog.Count} сек) сохранён: {csvFile}</color>");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ОТЧЁТ CSV] Ошибка сохранения: {ex.Message}");
            }
        }

        /// <summary>
        /// Экспорт интерактивного HTML отчёта с графиками Chart.js для жюри и комиссии ДГТУ.
        /// </summary>
        public void ExportHtmlReport()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<!DOCTYPE html>");
                sb.AppendLine("<html lang='ru'>");
                sb.AppendLine("<head>");
                sb.AppendLine("<meta charset='UTF-8'>");
                sb.AppendLine("<title>Полный отчёт полёта VTVL-30 | Кейс 8.1 ДГТУ</title>");
                sb.AppendLine("<script src='https://cdn.jsdelivr.net/npm/chart.js'></script>");
                sb.AppendLine("<style>");
                sb.AppendLine("body { font-family: 'Segoe UI', Arial, sans-serif; background: #0c1017; color: #e6edf3; margin: 0; padding: 25px; }");
                sb.AppendLine(".card { background: #161b22; border: 1px solid #30363d; border-radius: 8px; padding: 20px; margin-bottom: 25px; }");
                sb.AppendLine(".title { font-size: 24px; font-weight: bold; color: #58a6ff; margin-bottom: 10px; }");
                sb.AppendLine(".grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 15px; margin-top: 15px; }");
                sb.AppendLine(".metric { background: #21262d; padding: 15px; border-radius: 6px; border-left: 4px solid #58a6ff; }");
                sb.AppendLine(".metric-val { font-size: 20px; font-weight: bold; color: #3fb950; margin-top: 5px; }");
                sb.AppendLine(".charts-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-top: 20px; }");
                sb.AppendLine(".chbox { position: relative; height: 340px; background:#0f141b; border:1px solid #30363d; border-radius:8px; padding:10px; }");
                sb.AppendLine(".legend { display:flex; flex-wrap:wrap; gap:6px 18px; margin:8px 0 4px; font-size:13px; color:#c9d1d9; }");
                sb.AppendLine(".ph span { display:inline-block; width:12px; height:12px; border-radius:2px; margin-right:6px; vertical-align:-1px; }");
                sb.AppendLine("@media (max-width:1000px){ .charts-grid{grid-template-columns:1fr;} }");
                sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 15px; font-size: 13px; }");
                sb.AppendLine("th, td { padding: 8px 12px; text-align: right; border-bottom: 1px solid #30363d; }");
                sb.AppendLine("th { background: #21262d; color: #8b949e; }");
                sb.AppendLine("tr:hover { background: #1f242c; }");
                sb.AppendLine(".badge { padding: 4px 8px; border-radius: 4px; font-weight: bold; }");
                sb.AppendLine(".badge-pass { background: #238636; color: #fff; }");
                sb.AppendLine(".badge-fail { background: #da3633; color: #fff; }");
                sb.AppendLine("</style>");
                sb.AppendLine("</head>");
                sb.AppendLine("<body>");

                // Шапка
                sb.AppendLine("<div class='card'>");
                sb.AppendLine("<div class='title'>Телеметрический отчёт полёта VTVL-30</div>");
                sb.AppendLine("<div>Кейс 8.1 «Симулятор вертикального взлёта и посадки» | ДГТУ Группа 03 | Численное ядро: RK4 / Эйлер</div>");

                string badgeClass = MissionResult.Contains("PASS") ? "badge badge-pass" : "badge badge-fail";
                sb.AppendLine($"<div style='margin-top:15px;'><span class='{badgeClass}'>{MissionResult}</span> &nbsp; Время полёта: <b>{FlightDuration:F1} с</b> | Дистанция до баржи: <b>{BargeDistanceError:F1} м</b></div>");

                // Сетка метрик
                sb.AppendLine("<div class='grid'>");
                sb.AppendLine($"<div class='metric'><div>Апогей (макс. высота)</div><div class='metric-val'>{MaxAltitudeKm:F2} км</div></div>");
                sb.AppendLine($"<div class='metric'><div>Макс. скорость</div><div class='metric-val'>{MaxSpeedMs:F1} м/с (M {MaxMach:F2})</div></div>");
                sb.AppendLine($"<div class='metric'><div>Тепловой поток (макс)</div><div class='metric-val'>{MaxHeatFluxKW:F1} кВт/м²</div></div>");
                sb.AppendLine($"<div class='metric'><div>Темп. обшивки TPS (макс)</div><div class='metric-val'>{MaxSkinTempC:F0} °C</div></div>");
                sb.AppendLine($"<div class='metric'><div>Макс. перегрузка</div><div class='metric-val'>{MaxGForce:F2} G</div></div>");
                sb.AppendLine($"<div class='metric'><div>Касание Vy / Vx</div><div class='metric-val'>{TouchdownVy:F2} / {TouchdownVx:F2} м/с</div></div>");
                sb.AppendLine($"<div class='metric'><div>Сожжено топлива</div><div class='metric-val'>{FuelBurned:F0} кг</div></div>");
                sb.AppendLine("</div>");
                sb.AppendLine("</div>");

                // Графики
                sb.AppendLine("<div class='card'>");
                sb.AppendLine("<div class='title'>Графики полёта</div>");
                sb.AppendLine("<div id='phaseLegend' class='legend'></div>");
                sb.AppendLine("<div class='charts-grid'>");
                foreach (var cid in new[] { "chartTrajectory", "chartAltitude", "chartSpeed", "chartVy", "chartGForce", "chartThrottle", "chartHeat", "chartQ" })
                    sb.AppendLine($"<div class='chbox'><canvas id='{cid}'></canvas></div>");
                sb.AppendLine("</div>");
                sb.AppendLine("</div>");

                // Посекундная таблица
                sb.AppendLine("<div class='card'>");
                sb.AppendLine($"<div class='title'>Посекундный журнал телеметрии ({SecondBySecondLog.Count} СЕК)</div>");
                sb.AppendLine("<div style='overflow-x:auto; max-height:450px;'>");
                sb.AppendLine("<table>");
                sb.AppendLine("<thead><tr><th>t, с</th><th>Высота, м</th><th>Дальность, м</th><th>Vy, м/с</th><th>Vx, м/с</th><th>V, м/с</th><th>Тангаж, °</th><th>Сопло, °</th><th>q_тепл, кВт/м²</th><th>T_обш, °C</th><th>Тяга, %</th><th>G-Force</th><th>Масса, кг</th><th>Топливо, кг</th><th>Фаза</th></tr></thead>");
                sb.AppendLine("<tbody>");

                foreach (var r in SecondBySecondLog)
                {
                    sb.AppendLine(string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "<tr><td>{0:F0}</td><td>{1:F0}</td><td>{2:F0}</td><td>{3:F1}</td><td>{4:F1}</td><td>{5:F1}</td><td>{6:F1}°</td><td>{7:F1}°</td><td>{8:F1}</td><td>{9:F0}</td><td>{10:F0}%</td><td>{11:F2}g</td><td>{12:F0}</td><td>{13:F0}</td><td style='text-align:left;'>{14}</td></tr>",
                        r.Time, r.PosY, r.PosX, r.VelY, r.VelX, r.TotalSpeed, r.PitchDeg, r.GimbalDeg, r.HeatFluxKW, r.SkinTempC, r.ThrottlePct, r.GForce, r.Mass, r.Fuel, r.Phase
                    ));
                }

                sb.AppendLine("</tbody></table></div></div>");

                // Скрипт графиков (линейные оси, тайминги фаз полёта)
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                sb.AppendLine("<script>");
                sb.Append("const PH=[");
                {
                    int segStart = 0;
                    for (int i = 1; i <= SecondBySecondLog.Count; i++)
                    {
                        bool end = i == SecondBySecondLog.Count || SecondBySecondLog[i].Phase != SecondBySecondLog[segStart].Phase;
                        if (!end) continue;
                        double t0 = SecondBySecondLog[segStart].Time;
                        double t1 = i == SecondBySecondLog.Count ? SecondBySecondLog[i - 1].Time : SecondBySecondLog[i].Time;
                        string nm = (SecondBySecondLog[segStart].Phase ?? "").Replace("\\", "").Replace("'", "").Replace("\"", "");
                        sb.Append($"{{a:{t0.ToString(ci)},b:{t1.ToString(ci)},n:'{nm}'}},");
                        segStart = i;
                    }
                }
                sb.AppendLine("];");
                sb.Append("const SEC=[");
                foreach (var r in SecondBySecondLog)
                    sb.Append(string.Format(ci, "[{0:F0},{1:F1},{2:F1},{3:F1},{4:F1},{5:F2},{6:F1},{7:F1},{8:F2}],",
                        r.Time, r.PosX / 1000.0, r.PosY / 1000.0, r.VelY, r.TotalSpeed, r.GForce, r.ThrottlePct, r.SkinTempC, r.DynamicPressureKPa));
                sb.AppendLine("];");
                sb.Append("const HF=[");
                foreach (var r in SecondBySecondLog) sb.Append(string.Format(ci, "{0:F1},", r.HeatFluxKW));
                sb.AppendLine("];");
                sb.Append("const DG=[");
                foreach (var p in GForceTimePoints) sb.Append("{x:" + p.x.ToString("F2", ci) + ",y:" + p.y.ToString("F3", ci) + "},");
                sb.AppendLine("];");
                sb.AppendLine(@"
const COL=['#2e9e62','#58a6ff','#d99b26','#bc6bd9','#e0662e','#2cb5b5','#d64545','#8fa3b8','#a3c43a','#e58fb2'];
const bands={id:'bands',beforeDraw(c){const x=c.scales.x;if(!x||!c.options.plugins.bands)return;const a=c.chartArea,g=c.ctx;
 PH.forEach((p,i)=>{const l=Math.max(x.getPixelForValue(p.a),a.left),r=Math.min(x.getPixelForValue(p.b),a.right);if(r<=l)return;
  g.save();g.fillStyle=COL[i%COL.length]+'22';g.fillRect(l,a.top,r-l,a.bottom-a.top);g.fillStyle=COL[i%COL.length];g.fillRect(l,a.top,r-l,3);g.restore();});}};
function mk(id,title,xl,yl,sets,bandsOn){
 const cv=document.getElementById(id);
 new Chart(cv,{type:'line',data:{datasets:sets.map((s,i)=>Object.assign({borderWidth:2,pointRadius:0,pointHoverRadius:4,fill:false,tension:0},s))},
  options:{parsing:false,normalized:true,animation:false,maintainAspectRatio:false,interaction:{mode:'nearest',axis:'x',intersect:false},
   plugins:{bands:bandsOn,decimation:{enabled:true,algorithm:'min-max'},title:{display:true,text:title,color:'#e6edf3',font:{size:15}},legend:{labels:{color:'#c9d1d9'}},
    tooltip:{callbacks:{title:i=>(bandsOn?'t = ':'X = ')+i[0].parsed.x.toFixed(1)+(bandsOn?' с':' км')}}},
   scales:{x:{type:'linear',title:{display:true,text:xl,color:'#c9d1d9'},ticks:{color:'#8b949e'},grid:{color:'#2a313a'}},
           y:{title:{display:true,text:yl,color:'#c9d1d9'},ticks:{color:'#8b949e'},grid:{color:'#2a313a'}}}},plugins:[bands]});}
const col=(k)=>SEC.map(r=>({x:r[0],y:r[k]}));
mk('chartTrajectory','Траектория (высота от дальности)','Дальность X, км','Высота Y, км',[{label:'Y(X), км',borderColor:'#58a6ff',data:SEC.map(r=>({x:r[1],y:r[2]}))}],false);
mk('chartAltitude','Высота по времени','Время t, с','Высота, км',[{label:'H(t), км',borderColor:'#3fb950',data:col(2)}],true);
mk('chartSpeed','Скорость по времени','Время t, с','Скорость, м/с',[{label:'V(t), м/с',borderColor:'#d29922',data:col(4)}],true);
mk('chartVy','Вертикальная скорость','Время t, с','Vy, м/с',[{label:'Vy(t), м/с',borderColor:'#2cb5b5',data:col(3)}],true);
mk('chartGForce','Перегрузка','Время t, с','n, g',[{label:'G(t), g',borderColor:'#f85149',data:DG.length?DG:col(5)}],true);
mk('chartThrottle','Тяга двигателя','Время t, с','Дроссель, %',[{label:'Тяга, %',borderColor:'#bc6bd9',stepped:true,data:col(6)}],true);
mk('chartHeat','Нагрев теплозащиты','Время t, с','T обшивки, °C / q, кВт/м²',[{label:'T обшивки, °C',borderColor:'#e0662e',data:col(7)},{label:'Тепловой поток, кВт/м²',borderColor:'#d64545',borderDash:[5,4],data:HF.map((v,i)=>({x:SEC[i][0],y:v}))}],true);
mk('chartQ','Скоростной напор','Время t, с','Q, кПа',[{label:'Q(t), кПа',borderColor:'#a3c43a',data:col(8)}],true);
const lg=document.getElementById('phaseLegend');
PH.forEach((p,i)=>{lg.innerHTML+=`<div class='ph'><span style='background:${COL[i%COL.length]}'></span><b>${p.a.toFixed(0)}–${p.b.toFixed(0)} с</b> &nbsp;${p.n}</div>`;});
");

                sb.AppendLine("</script></body></html>");

                string htmlFile = GetHtmlPath();
                File.WriteAllText(htmlFile, sb.ToString(), Encoding.UTF8);
                Debug.Log($"<color=lime>[ОТЧЁТ HTML] Интерактивный веб-отчёт с графиками сохранён: {htmlFile}</color>");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ОТЧЁТ HTML] Ошибка сохранения: {ex.Message}");
            }
        }
    }
}
