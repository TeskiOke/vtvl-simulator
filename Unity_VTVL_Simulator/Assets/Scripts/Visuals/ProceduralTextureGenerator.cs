using System.Collections.Generic;
using UnityEngine;

namespace DSTU.VTVL.Visuals
{
    /// <summary>
    /// Генератор процедурных PBR-текстур (Albedo, Tangent-Space Normal Map, Emission Mask)
    /// для ракеты Starship/VTVL-30, двигателей Raptor, стартового стола, баржи ASDS, океана и Земли.
    /// Полностью совместим с Built-in Render Pipeline (Standard) и URP (через fallback-свойства).
    /// </summary>
    public static class ProceduralTextureGenerator
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Очищает внутренний кэш процедурных текстур (полезно при пересборке сцены в редакторе).
        /// </summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }

        /// <summary>
        /// Применяет набор PBR-карт к материалу, корректно активируя ключевые слова Standard/URP.
        /// </summary>
        public static void ApplyPbrMaps(
            Material mat,
            Texture2D albedo,
            Texture2D normal = null,
            Texture2D emission = null,
            float metallic = -1f,
            float smoothness = -1f,
            float bumpScale = 1.0f,
            Color? emissionColor = null,
            Vector2? tiling = null)
        {
            if (mat == null) return;

            if (albedo != null)
            {
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (tiling.HasValue)
                {
                    mat.mainTextureScale = tiling.Value;
                    if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
                }
            }

            if (normal != null)
            {
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emission != null)
            {
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emission);
                mat.EnableKeyword("_EMISSION");
                Color em = emissionColor ?? Color.black;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", em);
            }
            else if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor.Value);
            }

            if (metallic >= 0f && mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);

            if (smoothness >= 0f)
            {
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            }
        }

        /// <summary>
        /// Генерирует карты Albedo и Normal для корпуса из нержавеющей стали AISI 304L (512x512):
        /// горизонтальная шлифовка металла, кольцевые сварные швы и вертикальные стыки обечаек.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) CreateSteelHullTextures()
        {
            if (Cache.TryGetValue("SteelAlbedo", out var cachedA) && cachedA != null &&
                Cache.TryGetValue("SteelNormal", out var cachedN) && cachedN != null)
            {
                return (cachedA, cachedN);
            }

            const int size = 512;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                // Кольцевые сварные швы каждые 64 пикселя
                int ringIdx = y / 64;
                float ringLocalY = (y % 64) / 64f;
                float horizWeld = Mathf.Exp(-Mathf.Pow((y % 64 - 2f) / 1.8f, 2f));
                float ringTone = ((Hash2D(ringIdx, 17) - 0.5f) * 0.045f);

                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Горизонтальная микрошлифовка (анизотропия вдоль окружности обечайки)
                    float brush = (PeriodicNoise(u * 6f, v * 96f, 6, 96, 11) - 0.5f) * 0.06f
                                + (PeriodicNoise(u * 18f, v * 256f, 18, 256, 23) - 0.5f) * 0.035f;

                    // Смещённые вертикальные сварные стыки по обечайкам
                    int seamOffset = (ringIdx % 2 == 0) ? 0 : 64;
                    int vx = (x + seamOffset) % 128;
                    float vertWeld = Mathf.Exp(-Mathf.Pow((vx - 2f) / 1.4f, 2f));

                    // Заклёпки/точки контактной сварки вдоль шва
                    float spot = 0f;
                    if (y % 64 < 6)
                    {
                        float spotX = (x % 16) - 8f;
                        float spotY = (y % 64) - 2.5f;
                        spot = Mathf.Exp(-(spotX * spotX + spotY * spotY) * 0.25f) * 0.35f;
                    }

                    float weldHeatTint = Mathf.Clamp01(horizWeld * 0.85f + vertWeld * 0.7f);
                    float baseLum = Mathf.Clamp(0.88f + ringTone + brush - weldHeatTint * 0.14f - spot * 0.08f, 0.45f, 0.99f);

                    // Холодный оттенок стали 304L с лёгкой тепловой побежалостью на сварных швах
                    Color steel = new Color(
                        baseLum * (0.96f + weldHeatTint * 0.04f),
                        baseLum * (0.98f - weldHeatTint * 0.02f),
                        baseLum * (1.00f - weldHeatTint * 0.06f),
                        Mathf.Clamp01(0.86f + brush - weldHeatTint * 0.35f) // Smoothness в Alpha
                    );

                    int idx = y * size + x;
                    colors[idx] = steel;
                    heights[idx] = 0.5f + brush * 0.5f - horizWeld * 0.28f - vertWeld * 0.20f + spot * 0.15f;
                }
            }

            Texture2D albedo = CreateTexture2D("Steel_304L_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("Steel_304L_Normal", size, size, heights, 3.2f, TextureWrapMode.Repeat);
            Cache["SteelAlbedo"] = albedo;
            Cache["SteelNormal"] = normal;
            return (albedo, normal);
        }

        /// <summary>
        /// Генерирует карты Albedo, Normal и Emission для шестигранной керамической теплозащиты TPS (512x512).
        /// </summary>
        public static (Texture2D albedo, Texture2D normal, Texture2D emission) CreateHexTpsTextures()
        {
            if (Cache.TryGetValue("TpsAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("TpsNormal", out var cN) && cN != null &&
                Cache.TryGetValue("TpsEmission", out var cE) && cE != null)
            {
                return (cA, cN, cE);
            }

            const int size = 512;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];
            Color[] emiss = new Color[size * size];

            // Параметры тайлящейся гексагональной сетки
            const float cols = 12f;
            const float rows = 14f;

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    HexGridInfo(u * cols, v * rows, out float edgeDist, out int cellX, out int cellY);

                    float tileSeed = Hash2D((cellX % 12 + 12) % 12, (cellY % 14 + 14) % 14);
                    float grain = (PeriodicNoise(u * 48f, v * 48f, 48, 48, 41) - 0.5f) * 0.045f;

                    // Зазор между плитками при edgeDist < 0.09
                    float mortarMask = 1f - Mathf.SmoothStep(0.04f, 0.12f, edgeDist);
                    float bevel = Mathf.SmoothStep(0.06f, 0.18f, edgeDist);

                    float tileShade = 0.065f + tileSeed * 0.045f + grain;
                    float lum = Mathf.Lerp(tileShade, 0.018f, mortarMask);

                    int idx = y * size + x;
                    colors[idx] = new Color(lum * 0.96f, lum * 0.98f, lum * 1.04f, Mathf.Lerp(0.28f, 0.08f, mortarMask));
                    heights[idx] = Mathf.Lerp(0.12f, 0.85f + tileSeed * 0.06f + grain * 0.8f, bevel);

                    // Маска свечения: разогретые плитки и яркие кромки в тепловом потоке
                    float edgeHot = Mathf.Exp(-Mathf.Pow((edgeDist - 0.13f) / 0.08f, 2f)) * 0.35f;
                    float emVal = Mathf.Clamp01((0.72f + tileSeed * 0.25f) * (1f - mortarMask * 0.7f) + edgeHot);
                    emiss[idx] = new Color(emVal, emVal * 0.42f, emVal * 0.14f, 1f);
                }
            }

            Texture2D albedo = CreateTexture2D("TPS_Hex_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("TPS_Hex_Normal", size, size, heights, 4.5f, TextureWrapMode.Repeat);
            Texture2D emission = CreateTexture2D("TPS_Hex_Emission", size, size, emiss, false, TextureWrapMode.Repeat);
            Cache["TpsAlbedo"] = albedo;
            Cache["TpsNormal"] = normal;
            Cache["TpsEmission"] = emission;
            return (albedo, normal, emission);
        }

        /// <summary>
        /// Генерирует карты Albedo, Normal и Emission для сопел Raptor (256x256):
        /// продольные каналы регенеративного охлаждения, силовые бандажи и зона теплового отжига.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal, Texture2D emission) CreateRaptorNozzleTextures()
        {
            if (Cache.TryGetValue("RaptorAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("RaptorNormal", out var cN) && cN != null &&
                Cache.TryGetValue("RaptorEmission", out var cE) && cE != null)
            {
                return (cA, cN, cE);
            }

            const int size = 256;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];
            Color[] emiss = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size; // 0 = срез сопла (ниже), 1 = критическое сечение/горловина
                // Силовые бандажные кольца жёсткости
                float stiffenerRing = Mathf.Exp(-Mathf.Pow(Mathf.Sin(v * Mathf.PI * 5f), 2f) * 28f);
                // Тепловая зона прогрева ближе к срезу/середине колокола
                float heatZone = Mathf.SmoothStep(0.9f, 0.1f, v);

                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Вертикальные трубки регенеративного охлаждения (72 канала)
                    float flute = 0.5f + 0.5f * Mathf.Cos(u * Mathf.PI * 2f * 72f);
                    float microNoise = (PeriodicNoise(u * 24f, v * 24f, 24, 24, 67) - 0.5f) * 0.04f;

                    float r = Mathf.Lerp(0.18f, 0.28f, heatZone * 0.65f) + flute * 0.04f + stiffenerRing * 0.06f + microNoise;
                    float g = Mathf.Lerp(0.19f, 0.22f, heatZone * 0.5f) + flute * 0.04f + stiffenerRing * 0.05f + microNoise;
                    float b = Mathf.Lerp(0.23f, 0.20f, heatZone * 0.4f) + flute * 0.045f + stiffenerRing * 0.05f + microNoise;

                    int idx = y * size + x;
                    colors[idx] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 0.72f);
                    heights[idx] = 0.35f + flute * 0.32f + stiffenerRing * 0.38f + microNoise;

                    float emIntensity = Mathf.Clamp01(0.25f + 0.75f * Mathf.Pow(1f - v, 0.75f) * (0.7f + 0.3f * flute));
                    emiss[idx] = new Color(emIntensity, emIntensity * 0.45f, emIntensity * 0.12f, 1f);
                }
            }

            Texture2D albedo = CreateTexture2D("Raptor_Inconel_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("Raptor_Inconel_Normal", size, size, heights, 3.8f, TextureWrapMode.Repeat);
            Texture2D emission = CreateTexture2D("Raptor_Inconel_Emission", size, size, emiss, false, TextureWrapMode.Repeat);
            Cache["RaptorAlbedo"] = albedo;
            Cache["RaptorNormal"] = normal;
            Cache["RaptorEmission"] = emission;
            return (albedo, normal, emission);
        }

        /// <summary>
        /// Генерирует карты Albedo и Normal для палубы морской баржи ASDS Barge B (1024x1024):
        /// сварные палубные листы, следы гари от посадок, разметка посадочного круга и желто-черная кромка.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) CreateBargeDeckTexture()
        {
            if (Cache.TryGetValue("BargeAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("BargeNormal", out var cN) && cN != null)
            {
                return (cA, cN);
            }

            const int size = 1024;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];
            const float aspect = 95f / 52f; // Габариты баржи 95 м x 52 м

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                float plateSeamY = Mathf.Exp(-Mathf.Pow((y % 64) / 1.5f, 2f));
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float plateSeamX = Mathf.Exp(-Mathf.Pow((x % 64) / 1.5f, 2f));
                    int px = x / 64;
                    int py = y / 64;
                    float plateVar = (Hash2D(px, py) - 0.5f) * 0.035f;
                    float wear = (PeriodicNoise(u * 14f, v * 10f, 14, 10, 91) - 0.5f) * 0.06f;

                    // Стальной настил палубы
                    Color col = new Color(
                        0.15f + plateVar + wear - (plateSeamX + plateSeamY) * 0.03f,
                        0.17f + plateVar + wear - (plateSeamX + plateSeamY) * 0.03f,
                        0.20f + plateVar + wear - (plateSeamX + plateSeamY) * 0.03f,
                        0.52f
                    );

                    // Следы термической гари в центре палубы от предыдущих посадок
                    float cx = (u - 0.5f) * aspect;
                    float cy = (v - 0.5f);
                    float distCenter = Mathf.Sqrt(cx * cx + cy * cy);
                    float scorch = Mathf.Exp(-distCenter * distCenter * 24f) * (0.65f + 0.35f * PeriodicNoise(u * 18f, v * 12f, 18, 12, 105));
                    col = Color.Lerp(col, new Color(0.055f, 0.055f, 0.062f, 0.25f), Mathf.Clamp01(scorch * 0.78f));

                    // Концентрические посадочные кольца и центральный X (с коррекцией пропорций 95x52)
                    float outerRing = Mathf.Exp(-Mathf.Pow((distCenter - 0.40f) / 0.011f, 2f));
                    float innerRing = Mathf.Exp(-Mathf.Pow((distCenter - 0.20f) / 0.008f, 2f));
                    float diag1 = Mathf.Abs(cx - cy);
                    float diag2 = Mathf.Abs(cx + cy);
                    float crossMask = (distCenter < 0.16f && (diag1 < 0.014f || diag2 < 0.014f)) ? 1f : 0f;

                    col = Color.Lerp(col, new Color(0.82f, 0.90f, 0.95f, 0.65f), outerRing * 0.85f);
                    col = Color.Lerp(col, new Color(0.10f, 0.85f, 0.45f, 0.65f), innerRing * 0.85f);
                    col = Color.Lerp(col, new Color(0.95f, 0.78f, 0.14f, 0.6f), crossMask * 0.85f);

                    // Желто-черная предупреждающая разметка по периметру палубы
                    float borderDist = Mathf.Min(Mathf.Min(u, 1f - u) * aspect, Mathf.Min(v, 1f - v));
                    if (borderDist < 0.036f)
                    {
                        float chevron = Mathf.Repeat((u * aspect + v) * 28f, 1f) < 0.5f ? 1f : 0f;
                        Color hazard = chevron > 0.5f ? new Color(0.90f, 0.68f, 0.08f, 0.55f) : new Color(0.09f, 0.09f, 0.11f, 0.55f);
                        col = Color.Lerp(col, hazard, 0.9f);
                    }

                    int idx = y * size + x;
                    colors[idx] = col;
                    heights[idx] = 0.55f + wear * 0.5f - Mathf.Max(plateSeamX, plateSeamY) * 0.25f;
                }
            }

            Texture2D albedo = CreateTexture2D("Barge_Deck_Albedo", size, size, colors, false, TextureWrapMode.Clamp);
            Texture2D normal = BuildNormalMapFromHeight("Barge_Deck_Normal", size, size, heights, 3.0f, TextureWrapMode.Clamp);
            Cache["BargeAlbedo"] = albedo;
            Cache["BargeNormal"] = normal;
            return (albedo, normal);
        }

        /// <summary>
        /// Генерирует карты Albedo и Normal для бетонного покрытия стартового комплекса Pad A (512x512).
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) CreateLaunchPadConcreteTexture()
        {
            if (Cache.TryGetValue("PadAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("PadNormal", out var cN) && cN != null)
            {
                return (cA, cN);
            }

            const int size = 512;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                float seamY = Mathf.Exp(-Mathf.Pow((y % 128) / 2.2f, 2f));
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float seamX = Mathf.Exp(-Mathf.Pow((x % 128) / 2.2f, 2f));

                    float aggregate = (PeriodicNoise(u * 40f, v * 40f, 40, 40, 131) - 0.5f) * 0.08f
                                    + (PeriodicNoise(u * 12f, v * 12f, 12, 12, 149) - 0.5f) * 0.07f;

                    float baseGrey = 0.42f + aggregate - Mathf.Max(seamX, seamY) * 0.14f;
                    // Небольшой нагар ближе к центру стартовой плиты
                    float dx = u - 0.5f;
                    float dy = v - 0.5f;
                    float scorch = Mathf.Exp(-(dx * dx + dy * dy) * 18f) * 0.45f;

                    float lum = Mathf.Clamp(baseGrey * (1f - scorch), 0.08f, 0.72f);
                    int idx = y * size + x;
                    colors[idx] = new Color(lum * 0.99f, lum * 1.00f, lum * 1.03f, 0.25f);
                    heights[idx] = 0.6f + aggregate * 1.1f - Mathf.Max(seamX, seamY) * 0.35f;
                }
            }

            Texture2D albedo = CreateTexture2D("LaunchPad_Concrete_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("LaunchPad_Concrete_Normal", size, size, heights, 3.6f, TextureWrapMode.Repeat);
            Cache["PadAlbedo"] = albedo;
            Cache["PadNormal"] = normal;
            return (albedo, normal);
        }

        /// <summary>
        /// Генерирует бесшовные текстуры воды и пенных гребней для динамического океана (512x512).
        /// </summary>
        public static (Texture2D foamAlbedo, Texture2D normal) CreateOceanNormalAndFoamTextures()
        {
            if (Cache.TryGetValue("OceanAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("OceanNormal", out var cN) && cN != null)
            {
                return (cA, cN);
            }

            const int size = 512;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float a1 = Mathf.Sin((u * 4f + v * 2f) * Mathf.PI * 2f) * 0.35f;
                    float a2 = Mathf.Cos((u * 7f - v * 5f) * Mathf.PI * 2f) * 0.22f;
                    float a3 = (PeriodicNoise(u * 16f, v * 16f, 16, 16, 173) - 0.5f) * 0.45f;
                    float a4 = (PeriodicNoise(u * 32f, v * 32f, 32, 32, 199) - 0.5f) * 0.20f;

                    float h = 0.5f + (a1 + a2 + a3 + a4) * 0.35f;
                    float foam = Mathf.SmoothStep(0.68f, 0.88f, h);

                    int idx = y * size + x;
                    heights[idx] = h;
                    Color deep = new Color(0.03f, 0.17f, 0.31f, 0.94f);
                    Color crest = new Color(0.75f, 0.88f, 0.95f, 0.85f);
                    colors[idx] = Color.Lerp(deep, crest, foam * 0.55f);
                }
            }

            Texture2D albedo = CreateTexture2D("Ocean_Foam_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("Ocean_Ripples_Normal", size, size, heights, 4.2f, TextureWrapMode.Repeat);
            Cache["OceanAlbedo"] = albedo;
            Cache["OceanNormal"] = normal;
            return (albedo, normal);
        }

        /// <summary>
        /// Генерирует процедурную равнопромежуточную карту Земли из космоса (1024x512):
        /// глубокие океаны, континенты с рельефом, полярные шапки и облачные фронты.
        /// </summary>
        public static Texture2D CreateEarthFromSpaceTexture()
        {
            if (Cache.TryGetValue("EarthAlbedo", out var cA) && cA != null)
            {
                return cA;
            }

            const int width = 1024;
            const int height = 512;
            Color[] colors = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)height;
                float lat = Mathf.Abs(v * 2f - 1f); // 0 экватор, 1 полюса
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width;

                    float continent = PeriodicFbm(u * 6f, v * 3f, 6, 3, 211);
                    float detail = PeriodicFbm(u * 18f, v * 9f, 18, 9, 227);
                    float elevation = continent * 0.72f + detail * 0.28f;

                    // Полярные шапки + горные снега
                    float polarIce = Mathf.SmoothStep(0.76f, 0.90f, lat + (detail - 0.5f) * 0.08f);

                    Color surface;
                    if (elevation > 0.525f)
                    {
                        float landFactor = Mathf.Clamp01((elevation - 0.525f) * 4.0f);
                        float arid = Mathf.SmoothStep(0.12f, 0.42f, lat) * (1f - Mathf.SmoothStep(0.45f, 0.65f, lat));
                        Color forest = new Color(0.11f, 0.28f, 0.14f);
                        Color steppe = new Color(0.42f, 0.36f, 0.22f);
                        Color mountain = new Color(0.46f, 0.44f, 0.40f);
                        surface = Color.Lerp(forest, steppe, arid * 0.75f);
                        surface = Color.Lerp(surface, mountain, Mathf.SmoothStep(0.55f, 0.95f, landFactor));
                    }
                    else
                    {
                        float shallow = Mathf.SmoothStep(0.44f, 0.525f, elevation);
                        Color abyss = new Color(0.03f, 0.11f, 0.27f);
                        Color shelf = new Color(0.07f, 0.28f, 0.49f);
                        surface = Color.Lerp(abyss, shelf, shallow);
                    }

                    surface = Color.Lerp(surface, new Color(0.88f, 0.93f, 0.97f), polarIce);

                    // Закрученный слой циклонической облачности
                    float warpU = u + (PeriodicFbm(u * 8f, v * 4f, 8, 4, 251) - 0.5f) * 0.18f;
                    float warpV = v + (PeriodicFbm(u * 8f + 1.3f, v * 4f, 8, 4, 269) - 0.5f) * 0.14f;
                    float clouds = PeriodicFbm(warpU * 10f, warpV * 5f, 10, 5, 283);
                    float cloudAlpha = Mathf.SmoothStep(0.50f, 0.78f, clouds) * 0.78f;

                    Color finalCol = Color.Lerp(surface, new Color(0.92f, 0.96f, 1.0f), cloudAlpha);
                    finalCol.a = Mathf.Lerp(0.75f, 0.25f, cloudAlpha); // Океан чуть более глянцевый, суша/облака матовые
                    colors[y * width + x] = finalCol;
                }
            }

            Texture2D earthTex = CreateTexture2D("Earth_Space_Albedo", width, height, colors, false, TextureWrapMode.Repeat);
            Cache["EarthAlbedo"] = earthTex;
            return earthTex;
        }

        /// <summary>
        /// Генерирует чистые неэмиссивные PBR-карты Albedo и Normal для титановых стоек и композитных лап шасси (256x256).
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) CreateLandingGearTextures()
        {
            if (Cache.TryGetValue("GearAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("GearNormal", out var cN) && cN != null)
            {
                return (cA, cN);
            }

            const int size = 256;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                float collar = Mathf.Exp(-Mathf.Pow((y % 64 - 2f) / 1.6f, 2f));
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float weave = (Mathf.Sin(u * Mathf.PI * 32f) * Mathf.Cos(v * Mathf.PI * 32f)) * 0.04f;
                    float micro = (PeriodicNoise(u * 24f, v * 24f, 24, 24, 307) - 0.5f) * 0.05f;
                    float lum = Mathf.Clamp(0.28f + weave + micro - collar * 0.06f, 0.12f, 0.52f);

                    int idx = y * size + x;
                    colors[idx] = new Color(lum * 0.96f, lum * 0.99f, lum * 1.05f, 0.62f);
                    heights[idx] = 0.5f + weave * 2.5f + micro - collar * 0.25f;
                }
            }

            Texture2D albedo = CreateTexture2D("LandingGear_Titanium_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("LandingGear_Titanium_Normal", size, size, heights, 3.0f, TextureWrapMode.Repeat);
            Cache["GearAlbedo"] = albedo;
            Cache["GearNormal"] = normal;
            return (albedo, normal);
        }

        /// <summary>
        /// Генерирует бесшовные микродетальные карты Albedo и Normal для многобиомного рельефа (512x512).
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) CreateTerrainDetailTextures()
        {
            if (Cache.TryGetValue("TerrAlbedo", out var cA) && cA != null &&
                Cache.TryGetValue("TerrNormal", out var cN) && cN != null)
            {
                return (cA, cN);
            }

            const int size = 512;
            float[] heights = new float[size * size];
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float n1 = PeriodicFbm(u * 12f, v * 12f, 12, 12, 331);
                    float n2 = PeriodicNoise(u * 48f, v * 48f, 48, 48, 353);
                    float pebble = n1 * 0.65f + n2 * 0.35f;
                    float shade = Mathf.Clamp(0.56f + (pebble - 0.5f) * 0.42f, 0.34f, 0.92f);

                    int idx = y * size + x;
                    colors[idx] = new Color(shade, shade, shade, 0.16f);
                    heights[idx] = pebble;
                }
            }

            Texture2D albedo = CreateTexture2D("Terrain_Detail_Albedo", size, size, colors, false, TextureWrapMode.Repeat);
            Texture2D normal = BuildNormalMapFromHeight("Terrain_Detail_Normal", size, size, heights, 4.0f, TextureWrapMode.Repeat);
            Cache["TerrAlbedo"] = albedo;
            Cache["TerrNormal"] = normal;
            return (albedo, normal);
        }

        private static Texture2D CreateTexture2D(string name, int width, int height, Color[] pixels, bool linear, TextureWrapMode wrapMode)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true, linear);
            tex.name = name;
            tex.wrapMode = wrapMode;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildNormalMapFromHeight(string name, int width, int height, float[] heights, float strength, TextureWrapMode wrapMode)
        {
            Color[] normals = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                int yUp = (y + 1) % height;
                int yDn = (y - 1 + height) % height;
                for (int x = 0; x < width; x++)
                {
                    int xRt = (x + 1) % width;
                    int xLt = (x - 1 + width) % width;

                    float dX = (heights[y * width + xRt] - heights[y * width + xLt]) * strength;
                    float dY = (heights[yUp * width + x] - heights[yDn * width + x]) * strength;

                    Vector3 n = new Vector3(-dX, -dY, 1f).normalized;
                    normals[y * width + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            return CreateTexture2D(name, width, height, normals, true, wrapMode);
        }

        private static void HexGridInfo(float x, float y, out float edgeDist, out int cellX, out int cellY)
        {
            // Прямоугольная проекция плотной гексагональной сетки с периодом по x и y
            float rx = x;
            float ry = y * 1.1547005f; // 2 / sqrt(3)
            int row = Mathf.FloorToInt(ry);
            float localY = ry - row;
            float shift = (row & 1) == 1 ? 0.5f : 0f;
            int col = Mathf.FloorToInt(rx - shift);
            float localX = (rx - shift) - col;

            // Расстояние до 3 ближайших центров гексагонов
            float bestD1 = 999f;
            float bestD2 = 999f;
            int bestC = col;
            int bestR = row;

            for (int dr = -1; dr <= 1; dr++)
            {
                int rr = row + dr;
                float s = (rr & 1) == 1 ? 0.5f : 0f;
                for (int dc = -1; dc <= 1; dc++)
                {
                    int cc = col + dc;
                    float cx = cc + s + 0.5f;
                    float cy = rr + 0.5f;
                    float dx = (rx - cx);
                    float dy = (ry - cy) * 0.8660254f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < bestD1)
                    {
                        bestD2 = bestD1;
                        bestD1 = d;
                        bestC = cc;
                        bestR = rr;
                    }
                    else if (d < bestD2)
                    {
                        bestD2 = d;
                    }
                }
            }

            edgeDist = Mathf.Max(0f, bestD2 - bestD1);
            cellX = bestC;
            cellY = bestR;
        }

        private static float PeriodicFbm(float x, float y, int periodX, int periodY, int seed)
        {
            float sum = 0f;
            float amp = 0.5f;
            float freq = 1f;
            for (int i = 0; i < 4; i++)
            {
                sum += amp * PeriodicNoise(x * freq, y * freq, Mathf.Max(1, Mathf.RoundToInt(periodX * freq)), Mathf.Max(1, Mathf.RoundToInt(periodY * freq)), seed + i * 37);
                freq *= 2f;
                amp *= 0.5f;
            }
            return sum;
        }

        private static float PeriodicNoise(float x, float y, int periodX, int periodY, int seed)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            int x0 = ((ix % periodX) + periodX) % periodX;
            int x1 = (x0 + 1) % periodX;
            int y0 = ((iy % periodY) + periodY) % periodY;
            int y1 = (y0 + 1) % periodY;

            float n00 = Hash2D(x0 + seed * 13, y0 + seed * 29);
            float n10 = Hash2D(x1 + seed * 13, y0 + seed * 29);
            float n01 = Hash2D(x0 + seed * 13, y1 + seed * 29);
            float n11 = Hash2D(x1 + seed * 13, y1 + seed * 29);

            float nx0 = Mathf.Lerp(n00, n10, ux);
            float nx1 = Mathf.Lerp(n01, n11, ux);
            return Mathf.Lerp(nx0, nx1, uy);
        }

        private static float Hash2D(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177U;
                return ((h ^ (h >> 16)) & 0x00FFFFFFU) / 16777215f;
            }
        }
    }
}
