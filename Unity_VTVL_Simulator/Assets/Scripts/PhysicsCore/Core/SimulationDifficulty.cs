using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Уровень сложности симуляции согласно регламенту критериев посадки и безопасности (Раздел 6).
    /// </summary>
    public enum SimulationDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    /// <summary>
    /// Профиль параметров среды, допусков посадки и ограничений перегрузки для выбранной сложности.
    /// </summary>
    public struct DifficultyProfile
    {
        public SimulationDifficulty Difficulty;
        public string DisplayName;
        public string ShortBadge;

        /// <summary>Предельная вертикальная скорость касания |Vy| (м/с)</summary>
        public double MaxVy;

        /// <summary>Предельная горизонтальная скорость сноса |Vh| (м/с)</summary>
        public double MaxVh;

        /// <summary>Предельный угол отклонения от вертикали при касании (град)</summary>
        public double MaxTiltDeg;

        /// <summary>Допустимый радиус зачётного попадания в цель Pad B (м)</summary>
        public double MaxPadRadiusM;

        /// <summary>Предельная допустимая перегрузка конструкции (G)</summary>
        public double MaxGForce;

        /// <summary>Базовая скорость приземного ветра на высоте 10 м (м/с, ИСС-5)</summary>
        public double WindSpeed10m;

        /// <summary>Амплитуда турбулентных порывов ветра (м/с)</summary>
        public double WindGustAmp;

        /// <summary>Пиковая скорость высотного струйного течения на ~11 км (м/с)</summary>
        public double JetStreamPeak;

        /// <summary>Помощь стабилизации в ручном режиме</summary>
        public bool ManualAssist;
    }

    /// <summary>
    /// Таблица профилей сложности по матрице регламента критериев посадки (Easy / Normal / Hard).
    /// </summary>
    public static class DifficultySettings
    {
        public static DifficultyProfile GetProfile(SimulationDifficulty difficulty)
        {
            switch (difficulty)
            {
                case SimulationDifficulty.Easy:
                    return new DifficultyProfile
                    {
                        Difficulty = SimulationDifficulty.Easy,
                        DisplayName = "ЛЁГКИЙ (EASY)",
                        ShortBadge = "EASY",
                        MaxVy = 3.0,
                        MaxVh = 1.0,
                        MaxTiltDeg = 10.0,
                        MaxPadRadiusM = 30.0,
                        MaxGForce = 6.5,
                        WindSpeed10m = 4.0,
                        WindGustAmp = 1.5,
                        JetStreamPeak = 12.0,
                        ManualAssist = true
                    };

                case SimulationDifficulty.Hard:
                    return new DifficultyProfile
                    {
                        Difficulty = SimulationDifficulty.Hard,
                        DisplayName = "СЛОЖНЫЙ (HARD)",
                        ShortBadge = "HARD",
                        MaxVy = 1.5,
                        MaxVh = 0.3,
                        MaxTiltDeg = 3.0,
                        MaxPadRadiusM = 15.0,
                        MaxGForce = 5.0,
                        WindSpeed10m = 18.0,
                        WindGustAmp = 8.5,
                        JetStreamPeak = 45.0,
                        ManualAssist = false
                    };

                case SimulationDifficulty.Normal:
                default:
                    return new DifficultyProfile
                    {
                        Difficulty = SimulationDifficulty.Normal,
                        DisplayName = "НОРМАЛЬНЫЙ (NORMAL)",
                        ShortBadge = "NORMAL",
                        MaxVy = 2.0,
                        MaxVh = 0.5,
                        MaxTiltDeg = 5.0,
                        MaxPadRadiusM = 15.0,
                        MaxGForce = 6.0,
                        WindSpeed10m = 10.0,
                        WindGustAmp = 4.5,
                        JetStreamPeak = 28.0,
                        ManualAssist = false
                    };
            }
        }
    }
}
