using System;

namespace DSTU.VTVL.PhysicsCore
{
    /// <summary>
    /// Типы природных биомов процедурного рельефа мира (с выраженным цветовым контрастом).
    /// </summary>
    public enum BiomeType
    {
        LaunchSteppe = 0,
        RedCanyon = 1,
        ArcticPeaks = 2,
        EmeraldHighlands = 3,
        GoldenDesert = 4,
        VolcanicBasalt = 5
    }

    /// <summary>
    /// Детерминированная математическая модель многобиомного 3D-рельефа мира (без зависимостей Unity).
    /// Синхронизирована между физикой контакта с поверхностью и визуальным генератором меша ландшафта.
    /// </summary>
    public static class WorldTerrainModel
    {
        public static int WorldSeed { get; private set; } = 4201;
        public static double PadA_X { get; private set; } = 0.0;
        public static double PadA_Z { get; private set; } = 0.0;
        public static double PadB_X { get; private set; } = 95000.0;
        public static double PadB_Y { get; private set; } = 85.0;
        public static double PadB_Z { get; private set; } = 35000.0;

        public static BiomeType PadA_Biome { get; private set; } = BiomeType.LaunchSteppe;
        public static BiomeType PadB_Biome { get; private set; } = BiomeType.RedCanyon;

        private const double FlatPadRadius = 290.0;
        private const double BlendPadRadius = 850.0;

        /// <summary>
        /// Настраивает случайный рельеф мира и высоту целевого плато Pad B,
        /// гарантируя визуальное отличие биома Pad B от стартового комплекса Pad A.
        /// </summary>
        public static double ConfigureMissionWorld(int seed, double padBX, double padBZ)
        {
            WorldSeed = seed;
            PadA_X = 0.0;
            PadA_Z = 0.0;
            PadB_X = padBX;
            PadB_Z = padBZ;

            GetRawBiomeAndHeight(PadA_X, PadA_Z, seed, out BiomeType aBiome, out _, out _);
            PadA_Biome = aBiome;

            GetRawBiomeAndHeight(padBX, padBZ, seed, out BiomeType bBiome, out _, out double rawH);
            if (bBiome == aBiome)
            {
                int shifted = (((int)aBiome + 1 + (Math.Abs(seed) % 4)) % 5) + 1;
                bBiome = (BiomeType)shifted;
            }
            PadB_Biome = bBiome;

            double padElevation = Math.Max(18.0, Math.Min(380.0, rawH));
            PadB_Y = Math.Round(padElevation, 1);
            return PadB_Y;
        }

        /// <summary>
        /// Возвращает высоту поверхности земли Y (м) в точке (x, z) для текущей активной миссии
        /// с учётом сглаженных плоских площадок под Pad A (Y=0) и Pad B (Y=PadB_Y).
        /// </summary>
        public static double GetHeightAt(double x, double z)
        {
            return GetHeightAt(x, z, WorldSeed, PadA_X, PadA_Z, PadB_X, PadB_Z, PadB_Y, PadB_Biome);
        }

        public static double GetHeightAt(
            double x, double z, int seed,
            double padAX, double padAZ,
            double padBX, double padBZ, double padBY, BiomeType forcedPadBBiome)
        {
            GetRawBiomeAndHeight(x, z, seed, out _, out _, out double rawH);

            double distA = Math.Sqrt((x - padAX) * (x - padAX) + (z - padAZ) * (z - padAZ));
            double distB = Math.Sqrt((x - padBX) * (x - padBX) + (z - padBZ) * (z - padBZ));

            double h = rawH;

            if (distA < BlendPadRadius)
            {
                double t = SmoothStep(FlatPadRadius, BlendPadRadius, distA);
                h = Lerp(0.0, h, t);
            }

            if (distB < BlendPadRadius)
            {
                double t = SmoothStep(FlatPadRadius, BlendPadRadius, distB);
                h = Lerp(padBY, h, t);
            }

            return h;
        }

        /// <summary>
        /// Вычисляет исходный биом и немодифицированную высоту рельефа по координатам (x, z).
        /// </summary>
        public static void GetRawBiomeAndHeight(
            double x, double z, int seed,
            out BiomeType biome, out double biomeFactor, out double rawHeight)
        {
            // Плавный градиент перехода от стартовой степи Pad A к другим биомам по мере удаления
            double distFromOrigin = Math.Sqrt(x * x + z * z);

            double macroVal = Fbm2D(x * 0.000024 + seed * 0.13, z * 0.000024 - seed * 0.07, seed + 17, 3);
            double ridgeVal = Fbm2D(x * 0.000055 - seed * 0.05, z * 0.000055 + seed * 0.11, seed + 53, 3);
            double detail = Fbm2D(x * 0.00022, z * 0.00022, seed + 97, 3);

            // На первых 6 км вокруг старта доминирует степь космодрома
            if (distFromOrigin < 6500.0)
            {
                biome = BiomeType.LaunchSteppe;
                biomeFactor = 1.0 - SmoothStep(4000.0, 6500.0, distFromOrigin);
            }
            else
            {
                // Выбор контрастного региона по крупномасштабной климатической карте (сектор + шум)
                double az = Math.Atan2(z, x); // [-pi .. pi]
                double zoneSignal = macroVal * 0.72 + (Math.Sin(az * 2.0 + seed * 0.37) * 0.5 + 0.5) * 0.28;

                if (zoneSignal < 0.30) biome = BiomeType.RedCanyon;
                else if (zoneSignal < 0.46) biome = BiomeType.GoldenDesert;
                else if (zoneSignal < 0.62) biome = BiomeType.EmeraldHighlands;
                else if (zoneSignal < 0.78) biome = BiomeType.VolcanicBasalt;
                else biome = BiomeType.ArcticPeaks;

                // Если точка близка к Pad B, плавно подтягиваем уникальный биом Pad B для выраженного контраста
                double distB = Math.Sqrt((x - PadB_X) * (x - PadB_X) + (z - PadB_Z) * (z - PadB_Z));
                if (distB < 18000.0 && PadB_Biome != BiomeType.LaunchSteppe)
                {
                    biome = PadB_Biome;
                }

                biomeFactor = SmoothStep(6500.0, 14000.0, distFromOrigin);
            }

            double hSteppe = Math.Max(0.0, (detail - 0.35) * 140.0 + (ridgeVal - 0.4) * 90.0);
            double hSpecific;

            switch (biome)
            {
                case BiomeType.RedCanyon:
                    // Ступенчатые плато-мезы и рыжие каньоны
                    double mesa = Math.Round(ridgeVal * 5.0) / 5.0;
                    hSpecific = 45.0 + mesa * 420.0 + detail * 85.0;
                    break;

                case BiomeType.ArcticPeaks:
                    // Острые заснеженные альпийские хребты
                    double sharpRidge = 1.0 - Math.Abs(ridgeVal * 2.0 - 1.0);
                    hSpecific = 70.0 + Math.Pow(sharpRidge, 1.35) * 950.0 + detail * 160.0;
                    break;

                case BiomeType.EmeraldHighlands:
                    // Зелёные холмы и предгорья
                    hSpecific = 25.0 + ridgeVal * 380.0 + detail * 140.0;
                    break;

                case BiomeType.GoldenDesert:
                    // Песчаные барханы и дюны
                    double dunes = 0.5 + 0.5 * Math.Sin(x * 0.0009 + z * 0.0004 + detail * 4.5);
                    hSpecific = 18.0 + dunes * 165.0 + ridgeVal * 120.0;
                    break;

                case BiomeType.VolcanicBasalt:
                    // Базальтовые гряды и кратерные возвышенности
                    hSpecific = 40.0 + Math.Pow(ridgeVal, 1.4) * 680.0 + detail * 130.0;
                    break;

                case BiomeType.LaunchSteppe:
                default:
                    hSpecific = hSteppe;
                    break;
            }

            double fadeFromOrigin = SmoothStep(1200.0, 9500.0, distFromOrigin);
            rawHeight = Lerp(hSteppe * 0.25, hSpecific, fadeFromOrigin);
        }

        public static string GetBiomeNameRu(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.LaunchSteppe: return "Степь Космодрома";
                case BiomeType.RedCanyon: return "Красные Каньоны";
                case BiomeType.ArcticPeaks: return "Ледяные Хребты";
                case BiomeType.EmeraldHighlands: return "Изумрудное Нагорье";
                case BiomeType.GoldenDesert: return "Золотые Барханы";
                case BiomeType.VolcanicBasalt: return "Вулканическое Плато";
                default: return "Равнина";
            }
        }

        /// <summary>
        /// Возвращает RGB-цвет вершины рельефа по типу биома, высоте и крутизне склона (0..1)
        /// для контрастного визуального отличия разных частей мира с орбиты и при посадке.
        /// </summary>
        public static void GetBiomeColorRGB(BiomeType biome, double height, double slope, out float r, out float g, out float b)
        {
            double hNorm = Math.Max(0.0, Math.Min(1.0, height / 700.0));
            double cliff = Math.Max(0.0, Math.Min(1.0, slope * 2.2));

            switch (biome)
            {
                case BiomeType.RedCanyon:
                    r = (float)Lerp(0.76, 0.58, hNorm);
                    g = (float)Lerp(0.32, 0.24, hNorm);
                    b = (float)Lerp(0.16, 0.14, hNorm);
                    break;

                case BiomeType.ArcticPeaks:
                    double snowLine = SmoothStep(0.18, 0.55, hNorm + (1.0 - cliff) * 0.25);
                    r = (float)Lerp(0.34, 0.92, snowLine);
                    g = (float)Lerp(0.46, 0.96, snowLine);
                    b = (float)Lerp(0.58, 1.00, snowLine);
                    break;

                case BiomeType.EmeraldHighlands:
                    r = (float)Lerp(0.16, 0.34, hNorm);
                    g = (float)Lerp(0.48, 0.62, hNorm);
                    b = (float)Lerp(0.20, 0.26, hNorm);
                    break;

                case BiomeType.GoldenDesert:
                    r = (float)Lerp(0.86, 0.95, hNorm);
                    g = (float)Lerp(0.68, 0.78, hNorm);
                    b = (float)Lerp(0.34, 0.44, hNorm);
                    break;

                case BiomeType.VolcanicBasalt:
                    double emberAccent = SmoothStep(0.65, 0.95, hNorm) * cliff;
                    r = (float)Lerp(0.20, 0.42, emberAccent);
                    g = (float)Lerp(0.19, 0.22, emberAccent);
                    b = (float)Lerp(0.22, 0.18, emberAccent);
                    break;

                case BiomeType.LaunchSteppe:
                default:
                    r = (float)Lerp(0.32, 0.45, hNorm);
                    g = (float)Lerp(0.40, 0.44, hNorm);
                    b = (float)Lerp(0.25, 0.30, hNorm);
                    break;
            }

            // Подчеркивание крутых скальных обрывов более тёмным сланцем
            r = (float)Lerp(r, r * 0.68, cliff * 0.65);
            g = (float)Lerp(g, g * 0.68, cliff * 0.65);
            b = (float)Lerp(b, b * 0.72, cliff * 0.65);
        }

        /// <summary>
        /// Плавная интерполяция цветов между смежными биомами без ступенчатых границ и «пиксельных пятен».
        /// </summary>
        public static void GetSmoothBiomeColorRGB(
            double x, double z, int seed, double height, double slope,
            out float r, out float g, out float b)
        {
            double distFromOrigin = Math.Sqrt(x * x + z * z);
            double macroVal = Fbm2D(x * 0.000024 + seed * 0.13, z * 0.000024 - seed * 0.07, seed + 17, 3);
            double az = Math.Atan2(z, x);
            double zoneSignal = macroVal * 0.72 + (Math.Sin(az * 2.0 + seed * 0.37) * 0.5 + 0.5) * 0.28;

            BiomeType[] belt =
            {
                BiomeType.RedCanyon,
                BiomeType.GoldenDesert,
                BiomeType.EmeraldHighlands,
                BiomeType.VolcanicBasalt,
                BiomeType.ArcticPeaks
            };
            double[] cuts = { 0.30, 0.46, 0.62, 0.78 };
            const double halfBand = 0.06;

            int idx = 4;
            for (int i = 0; i < cuts.Length; i++)
            {
                if (zoneSignal < cuts[i]) { idx = i; break; }
            }

            GetBiomeColorRGB(belt[idx], height, slope, out float br, out float bg, out float bb);

            // Плавный переход на границах биомов
            for (int i = 0; i < cuts.Length; i++)
            {
                double d = zoneSignal - cuts[i];
                if (Math.Abs(d) < halfBand)
                {
                    double w = SmoothStep(cuts[i] - halfBand, cuts[i] + halfBand, zoneSignal);
                    GetBiomeColorRGB(belt[i], height, slope, out float r1, out float g1, out float b1);
                    GetBiomeColorRGB(belt[i + 1], height, slope, out float r2, out float g2, out float b2);
                    br = (float)Lerp(r1, r2, w);
                    bg = (float)Lerp(g1, g2, w);
                    bb = (float)Lerp(b1, b2, w);
                    break;
                }
            }

            // Плавное вливание степи вокруг Pad A (4..12 км)
            double originBlend = SmoothStep(4000.0, 12000.0, distFromOrigin);
            GetBiomeColorRGB(PadA_Biome, height, slope, out float ar, out float ag, out float ab);
            r = (float)Lerp(ar, br, originBlend);
            g = (float)Lerp(ag, bg, originBlend);
            b = (float)Lerp(ab, bb, originBlend);

            // Плавное вливание целевого биома вокруг Pad B (10..24 км)
            double distB = Math.Sqrt((x - PadB_X) * (x - PadB_X) + (z - PadB_Z) * (z - PadB_Z));
            if (distB < 24000.0 && PadB_Biome != BiomeType.LaunchSteppe)
            {
                double padBBlend = 1.0 - SmoothStep(10000.0, 24000.0, distB);
                GetBiomeColorRGB(PadB_Biome, height, slope, out float pr, out float pg, out float pb);
                r = (float)Lerp(r, pr, padBBlend);
                g = (float)Lerp(g, pg, padBBlend);
                b = (float)Lerp(b, pb, padBBlend);
            }
        }

        private static double Fbm2D(double x, double y, int seed, int octaves)
        {
            double sum = 0.0;
            double amp = 0.5;
            double freq = 1.0;
            double norm = 0.0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * ValueNoise2D(x * freq, y * freq, seed + i * 31);
                norm += amp;
                freq *= 2.03;
                amp *= 0.5;
            }
            return norm > 0.0 ? sum / norm : 0.0;
        }

        private static double ValueNoise2D(double x, double y, int seed)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            double fx = x - ix;
            double fy = y - iy;
            double ux = fx * fx * (3.0 - 2.0 * fx);
            double uy = fy * fy * (3.0 - 2.0 * fy);

            double n00 = Hash(ix, iy, seed);
            double n10 = Hash(ix + 1, iy, seed);
            double n01 = Hash(ix, iy + 1, seed);
            double n11 = Hash(ix + 1, iy + 1, seed);

            return Lerp(Lerp(n00, n10, ux), Lerp(n01, n11, ux), uy);
        }

        private static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177U;
                return ((h ^ (h >> 16)) & 0x00FFFFFFU) / 16777215.0;
            }
        }

        private static double SmoothStep(double edge0, double edge1, double x)
        {
            double t = Math.Max(0.0, Math.Min(1.0, (x - edge0) / Math.Max(1e-9, edge1 - edge0)));
            return t * t * (3.0 - 2.0 * t);
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
