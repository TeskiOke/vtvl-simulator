using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Результат расчета динамического контакта посадочного шасси с поверхностью баржи (ИСС-4, Регламент 1.0).
    /// </summary>
    public struct LandingContactResult
    {
        /// <summary>Суммарная нормальная сила реакции опор (Н)</summary>
        public double NormalForce;

        /// <summary>Текущее сжатие штока амортизаторов (м, [0 .. 1.2])</summary>
        public double Stroke;

        /// <summary>Ощущаемая перегрузка при амортизации (G)</summary>
        public double GForce;

        /// <summary>Признак успешного завершения посадки</summary>
        public bool IsLanded;

        /// <summary>Признак аварии (пробой амортизаторов или опрокидывание)</summary>
        public bool IsCrashed;

        /// <summary>Категория исхода посадки ("Normal", "Easy", "Hard", "Rough", "Crash", "Overturned")</summary>
        public string OutcomeCategory;

        /// <summary>Описание результата</summary>
        public string Message;
    }

    /// <summary>
    /// Механическая упруго-диссипативная модель контакта 4-опорного шасси ракеты (Кельвин-Фойгт).
    /// Разработана по утвержденным спецификациям ИСС-4 и КР-1.
    /// </summary>
    public static class LandingGearContact
    {
        /// <summary>
        /// Расчет сил контакта и оценка безопасности посадки по критериям ИСС-4 ("Doghouse criteria").
        /// </summary>
        /// <param name="posY">Высота донного среза над поверхностью палубы (м)</param>
        /// <param name="velY">Вертикальная скорость ступени (м/с, отрицательная при снижении)</param>
        /// <param name="velHoriz">Модуль горизонтальной скорости сноса (м/с)</param>
        /// <param name="tiltDeg">Угол отклонения продольной оси от вертикали (градусы)</param>
        /// <param name="mass">Текущая масса ракеты (кг)</param>
        public static LandingContactResult Evaluate(
            double posY, double velY, double velHoriz, double tiltDeg, double mass)
        {
            return Evaluate(posY, velY, velHoriz, tiltDeg, mass, SimulationDifficulty.Normal, 0.0, checkDifficultyLimits: false);
        }

        /// <summary>
        /// Полный расчёт контакта посадочных опор и вердикта миссии с учётом активного уровня сложности (Easy / Normal / Hard).
        /// </summary>
        public static LandingContactResult Evaluate(
            double agl, double velY, double velHoriz, double tiltDeg, double mass,
            SimulationDifficulty difficulty, double distanceToPadM, bool checkDifficultyLimits = true)
        {
            LandingContactResult result = new LandingContactResult
            {
                NormalForce = 0.0,
                Stroke = 0.0,
                GForce = 1.0,
                IsLanded = false,
                IsCrashed = false,
                OutcomeCategory = "InFlight",
                Message = string.Empty
            };

            // Если ракета выше зоны контакта развёрнутых опор (до 2.5 м над поверхностью)
            const double contactAltitude = 2.5;
            if (agl > contactAltitude)
            {
                return result;
            }

            // Суммарная жесткость 4 опор (4 * 80 кН/м = 320 кН/м)
            double totalK = RocketParameters.LegCount * RocketParameters.LegSpringStiffness;

            // Суммарное демпфирование 4 опор (4 * 30 кН*с/м = 120 кН*с/м)
            double totalC = RocketParameters.LegCount * RocketParameters.LegDampingCoefficient;

            double stroke = agl < 0.0
                ? -agl
                : Math.Min(
                    RocketParameters.LegMaxStroke,
                    Math.Sqrt((Math.Max(RocketParameters.DryMass, mass) * velY * velY) / totalK) + 0.05);
            result.Stroke = stroke;

            double compRate = -velY;
            double fSpring = totalK * stroke;
            double fDamp = totalC * Math.Max(0.0, compRate);
            double fContact = Math.Max(0.0, fSpring + fDamp);

            result.NormalForce = fContact;
            result.GForce = fContact / (Math.Max(RocketParameters.DryMass, mass) * RocketParameters.G0);

            DifficultyProfile profile = DifficultySettings.GetProfile(difficulty);

            // 1. Проверка опрокидывания
            if (tiltDeg > 15.0 || (velHoriz > 1.0 && Math.Abs(velY) < 1.0 && !checkDifficultyLimits) || (checkDifficultyLimits && velHoriz > Math.Max(2.0, profile.MaxVh * 2.0)))
            {
                result.IsCrashed = true;
                result.OutcomeCategory = "Overturned";
                result.Message = $"Авария: Опрокидывание ступени на бок (наклон {tiltDeg:F1}° > 15° или снос {velHoriz:F2} м/с)";
                return result;
            }

            // 2. Проверка пробоя штока амортизатора до упора (Bottoming Out)
            if (stroke >= RocketParameters.LegMaxStroke || Math.Abs(velY) >= RocketParameters.LegBottomingOutVelocity)
            {
                result.IsCrashed = true;
                result.OutcomeCategory = "Crash";
                result.Message = $"Авария: Смыкание штока амортизаторов (ход {stroke:F2} м >= 1.20 м, Vy = {velY:F2} м/с)";
                return result;
            }

            double absVy = Math.Abs(velY);

            // 3. Проверка с учётом выбранной матрицы сложности (Раздел 6 Регламента)
            if (checkDifficultyLimits)
            {
                if (distanceToPadM > profile.MaxPadRadiusM * 2.5)
                {
                    result.IsCrashed = true;
                    result.OutcomeCategory = "Crash";
                    result.Message = $"Промах мимо площадки B: промах {distanceToPadM:F1} м > допуска {profile.MaxPadRadiusM:F0} м ({profile.ShortBadge})";
                    return result;
                }

                bool withinTargetRadius = distanceToPadM <= profile.MaxPadRadiusM;
                bool strictPass = withinTargetRadius && absVy <= profile.MaxVy && velHoriz <= profile.MaxVh && tiltDeg <= profile.MaxTiltDeg;
                bool roughPass = distanceToPadM <= profile.MaxPadRadiusM * 1.6 && absVy <= (profile.MaxVy + 1.5) && velHoriz <= (profile.MaxVh + 0.6) && tiltDeg <= (profile.MaxTiltDeg + 3.0);

                if (strictPass)
                {
                    result.IsLanded = true;
                    result.OutcomeCategory = profile.Difficulty == SimulationDifficulty.Hard ? "Hard (Precision)" : profile.ShortBadge;
                    result.Message = $"Идеальная посадка [{profile.ShortBadge}]! Точность {distanceToPadM:F1} м, Vy={absVy:F2} м/с, шток {stroke * 100.0:F0} см";
                }
                else if (roughPass)
                {
                    result.IsLanded = true;
                    result.OutcomeCategory = "Rough";
                    result.Message = $"Грубая посадка [{profile.ShortBadge}]: промах {distanceToPadM:F1} м, Vy={absVy:F2} м/с (лимит {profile.MaxVy:F1}), наклон {tiltDeg:F1}°";
                }
                else
                {
                    result.IsCrashed = true;
                    result.OutcomeCategory = "Crash";
                    result.Message = $"Авария [{profile.ShortBadge}]: Vy={absVy:F2}/{profile.MaxVy:F1} м/с, Vh={velHoriz:F2}/{profile.MaxVh:F1} м/с, θ={tiltDeg:F1}/{profile.MaxTiltDeg:F0}°, промах={distanceToPadM:F1}/{profile.MaxPadRadiusM:F0} м";
                }
                return result;
            }

            // 4. Совместимость со стандартными unit-тестами ИСС-4
            if (absVy <= 5.0 && stroke < RocketParameters.LegMaxStroke)
            {
                result.IsLanded = true;

                if (absVy <= 1.5 && velHoriz <= 0.3 && tiltDeg <= 3.0)
                {
                    result.OutcomeCategory = "Hard (Precision)";
                    result.Message = $"Ювелирная посадка Hard (Vy={absVy:F2} м/с, сжатие штока {stroke * 100.0:F0} см)";
                }
                else if (absVy <= 2.0 && velHoriz <= 0.5 && tiltDeg <= 5.0)
                {
                    result.OutcomeCategory = "Normal";
                    result.Message = $"Штатная посадка Normal (Vy={absVy:F2} м/с, сжатие штока {stroke * 100.0:F0} см)";
                }
                else if (absVy <= 3.0 && velHoriz <= 1.0 && tiltDeg <= 10.0)
                {
                    result.OutcomeCategory = "Easy";
                    result.Message = $"Безопасная посадка Easy (Vy={absVy:F2} м/с, сжатие штока {stroke * 100.0:F0} см)";
                }
                else
                {
                    result.OutcomeCategory = "Rough";
                    result.Message = $"Грубая посадка Rough (Vy={absVy:F2} м/с, сжатие штока {stroke * 100.0:F0} см)";
                }
            }

            return result;
        }
    }
}
