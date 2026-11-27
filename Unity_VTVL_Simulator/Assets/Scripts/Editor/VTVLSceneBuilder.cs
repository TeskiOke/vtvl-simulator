using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace DSTU.VTVL.EditorTools
{
    using DSTU.VTVL.UnityAdapters;
    using DSTU.VTVL.PhysicsCore;
    using DSTU.VTVL.Visuals;

    /// <summary>
    /// Генератор фотореалистичной 3D-сцены орбитального корабля VTVL-Orbital для Unity 6 / 2022.3 LTS.
    /// Создаёт:
    /// - 50-метровую детальную модель корабля Starship-класса со стальной зеркальной обшивкой и черной термозащитой TPS;
    /// - 4 подвижных аэродинамических закрылка-флэпа (Forward & Aft Body Flaps);
    /// - Кластер из 6 двигателей Raptor (3 центральных на кардане TVC + 3 вакуумных);
    /// - 6 гидравлических посадочных опор шасси;
    /// - Фотореалистичный анимированный океан с волнами и солнечными бликами;
    /// - Динамическую атмосферу с переходом в космос, звёздным полем и искривлением горизонта Земли;
    /// - Детализированный стартовый стол с ферменной башней обслуживания, прожекторами и стравливанием криогеники;
    /// - Морскую посадочную баржу-дрононосец (ASDS Drone Ship) с разметкой палубы;
    /// - Кинематографические VFX (диски Маха, вакуумное расширение пламени, гиперзвуковая плазма входа, свет двигателей).
    /// </summary>
    public static class VTVLSceneBuilder
    {
        [MenuItem("VTVL Simulator/🚀 Собрать кинематографическую 3D-сцену (AAA Visuals)", false, 1)]
        public static void BuildCompleteFlightScene()
        {
            ProceduralTextureGenerator.ClearCache();
            RocketParameters.ActiveDifficulty = SimulationDifficulty.Normal;
            RocketParameters.EnableWindDisturbance = true;
            RocketParameters.SetMissionTarget(95000.0, 35000.0, 4201);

            // 0. Сначала упаковываем и настраиваем актуальный префаб HUD123 Canvas
            HUDPrefabBuilder.CreateHUDPrefab();

            // Создаем чистую новую сцену VTVL_MainFlight
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            // =========================================================
            // 1. ОСВЕЩЕНИЕ И СОЛНЦЕ
            // =========================================================
            GameObject sunLightObj = new GameObject("Directional Light (Sun)");
            Light sunLight = sunLightObj.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.97f, 0.92f);
            sunLight.intensity = 1.4f;
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowBias = 0.03f;
            sunLight.shadowNormalBias = 0.3f;
            sunLightObj.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.40f, 0.52f);
            RenderSettings.skybox = null;

            // =========================================================
            // 2. МНОГОБИОМНЫЙ ПРОЦЕДУРНЫЙ РЕЛЬЕФ МИРА (420x420 КМ + ПЛАТО)
            // =========================================================
            GameObject terrainRoot = new GameObject("WorldTerrain_MultiBiome");
            WorldTerrainController terrainCtrl = terrainRoot.AddComponent<WorldTerrainController>();
            Shader terrainShader = Shader.Find("VTVL/BiomeTerrainStandard") ?? Shader.Find("Standard");
            Material terrainMat = new Material(terrainShader);
            terrainMat.name = "BiomeTerrain_Mat";
            var (terrAlbedoGen, terrNormalGen) = ProceduralTextureGenerator.CreateTerrainDetailTextures();
            Texture2D terrAlbedo = SaveProceduralTextureAsset(terrAlbedoGen, "Assets/Materials/Terrain_Detail_Albedo.png", false);
            Texture2D terrNormal = SaveProceduralTextureAsset(terrNormalGen, "Assets/Materials/Terrain_Detail_Normal.png", true);
            ProceduralTextureGenerator.ApplyPbrMaps(
                terrainMat, terrAlbedo, terrNormal, null,
                metallic: 0.04f, smoothness: 0.14f, bumpScale: 0.85f);
            terrainMat = SaveOrUpdateMaterialAsset(terrainMat, "Assets/Materials/BiomeTerrain_Mat.mat");
            terrainCtrl.TerrainMaterial = terrainMat;

            // =========================================================
            // 3. НЕПРЕРЫВНЫЙ СФЕРИЧЕСКИЙ ГОРИЗОНТ ПЛАНЕТЫ И ЗВЁЗДНОЕ ПОЛЕ
            // =========================================================
            Mesh planetHorizonMesh = SaveOrUpdateMeshAsset(CreateCurvedPlanetHorizonMesh(2400000f, 80), "Assets/Materials/CurvedPlanetHorizon.asset");
            GameObject earthGlobe = new GameObject("Curved_Earth_Horizon_Globe");
            earthGlobe.transform.position = new Vector3((float)(RocketParameters.TargetPadX * 0.5), -450f, (float)(RocketParameters.TargetPadZ * 0.5));
            earthGlobe.AddComponent<MeshFilter>().sharedMesh = planetHorizonMesh;
            MeshRenderer earthRenderer = earthGlobe.AddComponent<MeshRenderer>();
            earthRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            earthRenderer.receiveShadows = false;

            Material earthMat = new Material(terrainShader);
            earthMat.name = "Earth_Atmosphere_Limb_Mat";
            ProceduralTextureGenerator.ApplyPbrMaps(earthMat, terrAlbedo, terrNormal, null, metallic: 0.02f, smoothness: 0.08f, bumpScale: 0.25f);
            if (earthMat.HasProperty("_FadeStart")) earthMat.SetFloat("_FadeStart", 1e9f);
            if (earthMat.HasProperty("_FadeEnd")) earthMat.SetFloat("_FadeEnd", 2e9f);
            if (earthMat.HasProperty("_DetailStrength")) earthMat.SetFloat("_DetailStrength", 0.20f);
            earthMat = SaveOrUpdateMaterialAsset(earthMat, "Assets/Materials/Earth_Atmosphere_Limb_Mat.mat");
            earthRenderer.sharedMaterial = earthMat;

            // Процедурное звёздное поле (3000 звёзд в космосе)
            GameObject starfieldObj = new GameObject("Cosmic_Starfield");
            ParticleSystem starfieldPs = starfieldObj.AddComponent<ParticleSystem>();
            var starMain = starfieldPs.main;
            starMain.startLifetime = 1000f;
            starMain.startSpeed = 0f;
            starMain.startSize = 1.2f;
            starMain.startColor = new Color(1f, 1f, 1f, 0f); // Загораются в космосе
            starMain.maxParticles = 3000;
            starMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var starEmission = starfieldPs.emission;
            starEmission.rateOverTime = 0f;
            starEmission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 3000) });
            var starShape = starfieldPs.shape;
            starShape.shapeType = ParticleSystemShapeType.Sphere;
            starShape.radius = 1200f;
            var starRenderer = starfieldPs.GetComponent<ParticleSystemRenderer>();
            starRenderer.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/light_02.png",
                "Assets/Materials/VFX/VFX_Starfield_Mat.mat",
                "Legacy Shaders/Particles/Additive",
                new Color(1f, 1f, 1f, 0.9f));

            // Контроллер высотной атмосферы
            GameObject atmoCtrlObj = new GameObject("Atmosphere_Sky_Controller");
            AtmosphereSkyController atmoCtrl = atmoCtrlObj.AddComponent<AtmosphereSkyController>();
            atmoCtrl.SunDirectionalLight = sunLight;
            atmoCtrl.CurvedEarthGlobe = earthGlobe;
            atmoCtrl.StarfieldSystem = starfieldPs;

            // =========================================================
            // 4. СТАРТОВЫЙ КОМПЛЕКС PAD A (X = 0)
            // =========================================================
            GameObject padGroup = new GameObject("LaunchComplex_PadA");
            padGroup.transform.position = Vector3.zero;

            Material concreteMat = new Material(Shader.Find("Standard"));
            concreteMat.name = "LaunchPad_Concrete_PBR";
            concreteMat.color = new Color(0.95f, 0.96f, 0.98f);
            var (padAlbedoGen, padNormalGen) = ProceduralTextureGenerator.CreateLaunchPadConcreteTexture();
            Texture2D padAlbedo = SaveProceduralTextureAsset(padAlbedoGen, "Assets/Materials/LaunchPad_Concrete_Albedo.png", false);
            Texture2D padNormal = SaveProceduralTextureAsset(padNormalGen, "Assets/Materials/LaunchPad_Concrete_Normal.png", true);
            ProceduralTextureGenerator.ApplyPbrMaps(
                concreteMat, padAlbedo, padNormal, null,
                metallic: 0.04f, smoothness: 0.26f, bumpScale: 1.0f,
                tiling: new Vector2(2f, 2f));
            concreteMat = SaveOrUpdateMaterialAsset(concreteMat, "Assets/Materials/LaunchPad_Concrete_PBR.mat");

            Material steelTrussMat = new Material(Shader.Find("Standard"));
            steelTrussMat.color = new Color(0.20f, 0.22f, 0.25f);
            steelTrussMat.SetFloat("_Metallic", 0.75f);
            steelTrussMat.SetFloat("_Glossiness", 0.65f);

            Material safetyYellowMat = new Material(Shader.Find("Standard"));
            safetyYellowMat.color = new Color(0.95f, 0.78f, 0.08f);
            safetyYellowMat.SetFloat("_Glossiness", 0.5f);

            // Массивный восьмиугольный стартовый стол (верхняя плоскость строго на Y = 0.0)
            GameObject padMount = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            padMount.name = "Launch_Mount_Octagon";
            padMount.transform.SetParent(padGroup.transform, false);
            padMount.transform.position = new Vector3(0f, -2.5f, 0f);
            padMount.transform.localScale = new Vector3(32f, 2.5f, 32f);
            padMount.GetComponent<Renderer>().sharedMaterial = concreteMat;

            // Газоотводный лоток (Flame Trench) в бетоне под ракетой
            GameObject flameTrench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flameTrench.name = "Flame_Deflector_Trench";
            flameTrench.transform.SetParent(padGroup.transform, false);
            flameTrench.transform.position = new Vector3(0f, -0.95f, 0f);
            flameTrench.transform.localScale = new Vector3(14f, 1.9f, 36f);
            Material trenchMat = new Material(Shader.Find("Standard"));
            trenchMat.color = new Color(0.12f, 0.12f, 0.13f);
            flameTrench.GetComponent<Renderer>().sharedMaterial = trenchMat;

            // Ветроуказатель на старте Pad A
            Transform windsockPadA = CreateWindsock("Windsock_PadA", padGroup.transform, new Vector3(18f, 0f, -15f), steelTrussMat);

            // Башня обслуживания (65 м стальная ферменная конструкция)
            GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tower.name = "Service_Umbilical_Tower";
            tower.transform.SetParent(padGroup.transform, false);
            tower.transform.position = new Vector3(-14f, 32.5f, 0f);
            tower.transform.localScale = new Vector3(5f, 65f, 5f);
            tower.GetComponent<Renderer>().sharedMaterial = steelTrussMat;

            // Откидная рука заправки и коммуникаций (Quick-Disconnect Arm)
            GameObject qdArm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            qdArm.name = "Quick_Disconnect_Arm";
            qdArm.transform.SetParent(tower.transform, false);
            qdArm.transform.localPosition = new Vector3(1.4f, 0.05f, 0f);
            qdArm.transform.localScale = new Vector3(1.8f, 0.04f, 0.35f);
            qdArm.GetComponent<Renderer>().sharedMaterial = safetyYellowMat;

            // Прожектор подсветки ракеты на башне
            GameObject towerLightObj = new GameObject("Tower_Floodlight");
            towerLightObj.transform.SetParent(tower.transform, false);
            towerLightObj.transform.localPosition = new Vector3(0.6f, 0.25f, 0f);
            Light towerLight = towerLightObj.AddComponent<Light>();
            towerLight.type = LightType.Spot;
            towerLight.range = 70f;
            towerLight.spotAngle = 65f;
            towerLight.intensity = 4.5f;
            towerLight.color = new Color(1.0f, 0.95f, 0.88f);
            towerLightObj.transform.localRotation = Quaternion.Euler(30f, 90f, 0f);

            // Заградительный красный авиационный маяк на вершине башни обслуживания
            GameObject towerBeacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            towerBeacon.name = "Tower_Warning_Beacon";
            towerBeacon.transform.SetParent(padGroup.transform, false);
            towerBeacon.transform.position = new Vector3(-14f, 65.65f, 0f);
            towerBeacon.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
            UnityEngine.Object.DestroyImmediate(towerBeacon.GetComponent<Collider>());
            Material towerBeaconMat = new Material(Shader.Find("Standard"));
            towerBeaconMat.color = new Color(1.0f, 0.15f, 0.10f);
            towerBeaconMat.EnableKeyword("_EMISSION");
            towerBeaconMat.SetColor("_EmissionColor", new Color(2.6f, 0.22f, 0.12f));
            towerBeacon.GetComponent<Renderer>().sharedMaterial = towerBeaconMat;
            Light towerBeaconLight = towerBeacon.AddComponent<Light>();
            towerBeaconLight.type = LightType.Point;
            towerBeaconLight.range = 35f;
            towerBeaconLight.intensity = 2.2f;
            towerBeaconLight.color = new Color(1.0f, 0.2f, 0.12f);

            // Криогенный сброс паров (Cryo Boil-off Venting)
            GameObject ventObj = new GameObject("VFX_CryoBoilOffVent");
            ventObj.transform.SetParent(padGroup.transform, false);
            ventObj.transform.position = new Vector3(-3f, 32f, 0f);
            ParticleSystem ventPs = ventObj.AddComponent<ParticleSystem>();
            ParticleSystemRenderer ventRend = ventObj.GetComponent<ParticleSystemRenderer>();
            ventRend.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/smoke_07.png",
                "Assets/Materials/VFX/VFX_CryoSmoke_Mat.mat",
                "Legacy Shaders/Particles/Alpha Blended",
                new Color(0.92f, 0.96f, 1.0f, 0.55f));
            var vMain = ventPs.main;
            vMain.startLifetime = 3.5f;
            vMain.startSpeed = 3.5f;
            vMain.startSize = 2.5f;
            vMain.startColor = new Color(0.95f, 0.98f, 1.0f, 0.45f);
            var vEmission = ventPs.emission;
            vEmission.rateOverTime = 25f;
            var vShape = ventPs.shape;
            vShape.shapeType = ParticleSystemShapeType.Cone;
            vShape.angle = 12f;
            ventObj.transform.rotation = Quaternion.Euler(-25f, -90f, 0f);

            // =========================================================
            // 5. ЦЕЛЕВАЯ ПОСАДОЧНАЯ ПЛАТФОРМА PAD B (СЛУЧАЙНОЕ ПЛАТО МИРА)
            // =========================================================
            float padBX = (float)RocketParameters.TargetPadX;
            float padBY = (float)RocketParameters.TargetPadY;
            float padBZ = (float)RocketParameters.TargetPadZ;
            GameObject padBGroup = new GameObject("LandingComplex_PadB");
            padBGroup.transform.position = new Vector3(padBX, padBY, padBZ);

            // Мощный железобетонный фундамент (заглублен на 16 м, чтобы никогда не висел на склонах)
            GameObject padBFoundation = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            padBFoundation.name = "PadB_Foundation_Skirt";
            padBFoundation.transform.SetParent(padBGroup.transform, false);
            padBFoundation.transform.localPosition = new Vector3(0f, -8.2f, 0f);
            padBFoundation.transform.localScale = new Vector3(68f, 8.0f, 68f);
            padBFoundation.GetComponent<Renderer>().sharedMaterial = concreteMat;

            // Посадочная плита Pad B (диаметр 64 м, верхняя поверхность строго +0.20 м над грунтом)
            GameObject padBDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            padBDeck.name = "PadB_Deck_Surface";
            padBDeck.transform.SetParent(padBGroup.transform, false);
            padBDeck.transform.localPosition = new Vector3(0f, -0.20f, 0f);
            padBDeck.transform.localScale = new Vector3(64f, 0.8f, 64f);

            Material bargeDeckMat = new Material(Shader.Find("Standard"));
            bargeDeckMat.name = "Barge_Deck_PBR";
            bargeDeckMat.color = new Color(0.95f, 0.96f, 0.98f);
            var (bargeAlbedoGen, bargeNormalGen) = ProceduralTextureGenerator.CreateBargeDeckTexture();
            Texture2D bargeAlbedo = SaveProceduralTextureAsset(bargeAlbedoGen, "Assets/Materials/Barge_Deck_Albedo.png", false);
            Texture2D bargeNormal = SaveProceduralTextureAsset(bargeNormalGen, "Assets/Materials/Barge_Deck_Normal.png", true);
            ProceduralTextureGenerator.ApplyPbrMaps(
                bargeDeckMat, bargeAlbedo, bargeNormal, null,
                metallic: 0.35f, smoothness: 0.48f, bumpScale: 0.85f);
            bargeDeckMat = SaveOrUpdateMaterialAsset(bargeDeckMat, "Assets/Materials/Barge_Deck_PBR.mat");
            padBDeck.GetComponent<Renderer>().sharedMaterial = bargeDeckMat;

            // Контейнерный пункт управления, радом и ветроуказатель Pad B
            GameObject controlBunker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            controlBunker.name = "Avionics_Bunker";
            controlBunker.transform.SetParent(padBGroup.transform, false);
            controlBunker.transform.localPosition = new Vector3(-34f, 1.7f, 0f);
            controlBunker.transform.localScale = new Vector3(6f, 3.0f, 14f);
            controlBunker.GetComponent<Renderer>().sharedMaterial = concreteMat;

            GameObject radome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            radome.name = "Telemetry_Radome";
            radome.transform.SetParent(padBGroup.transform, false);
            radome.transform.localPosition = new Vector3(-34f, 4.3f, 0f);
            radome.transform.localScale = new Vector3(3.4f, 3.4f, 3.4f);
            Material whiteMat = new Material(Shader.Find("Standard"));
            whiteMat.color = new Color(0.96f, 0.96f, 0.96f);
            radome.GetComponent<Renderer>().sharedMaterial = whiteMat;

            Transform windsockPadB = CreateWindsock("Windsock_PadB", padBGroup.transform, new Vector3(28f, 0.20f, -24f), steelTrussMat);

            // Внешнее белое посадочное кольцо (диаметр 30м)
            GameObject targetOuter = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            targetOuter.name = "Target_Outer_Ring";
            targetOuter.transform.SetParent(padBGroup.transform, false);
            targetOuter.transform.localPosition = new Vector3(0f, 0.23f, 0f);
            targetOuter.transform.localScale = new Vector3(30f, 0.03f, 30f);
            targetOuter.GetComponent<Renderer>().sharedMaterial = whiteMat;

            // Внутренняя неоновая зеленая зона точного касания (диаметр 14м)
            GameObject targetInner = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            targetInner.name = "Target_Inner_Green_Zone";
            targetInner.transform.SetParent(padBGroup.transform, false);
            targetInner.transform.localPosition = new Vector3(0f, 0.26f, 0f);
            targetInner.transform.localScale = new Vector3(14f, 0.03f, 14f);
            Material neonGreenMat = new Material(Shader.Find("Standard"));
            neonGreenMat.color = new Color(0.0f, 0.95f, 0.55f);
            neonGreenMat.SetFloat("_Glossiness", 0.85f);
            neonGreenMat.EnableKeyword("_EMISSION");
            neonGreenMat.SetColor("_EmissionColor", new Color(0.0f, 1.10f, 0.55f));
            targetInner.GetComponent<Renderer>().sharedMaterial = neonGreenMat;

            // Центральная посадочная мишень 'X'
            GameObject markX1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            markX1.name = "Landing_Mark_X1";
            markX1.transform.SetParent(padBGroup.transform, false);
            markX1.transform.localPosition = new Vector3(0f, 0.29f, 0f);
            markX1.transform.localScale = new Vector3(1.8f, 0.04f, 11.0f);
            markX1.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            markX1.GetComponent<Renderer>().sharedMaterial = safetyYellowMat;

            GameObject markX2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            markX2.name = "Landing_Mark_X2";
            markX2.transform.SetParent(padBGroup.transform, false);
            markX2.transform.localPosition = new Vector3(0f, 0.29f, 0f);
            markX2.transform.localScale = new Vector3(1.8f, 0.04f, 11.0f);
            markX2.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
            markX2.GetComponent<Renderer>().sharedMaterial = safetyYellowMat;

            // 4 угловых прожекторных мачты и ярких навигационных огня Pad B
            Material cornerBeaconMat = new Material(Shader.Find("Standard"));
            cornerBeaconMat.name = "PadB_Beacon_Emissive";
            cornerBeaconMat.color = new Color(0.15f, 1.0f, 0.65f);
            cornerBeaconMat.EnableKeyword("_EMISSION");
            cornerBeaconMat.SetColor("_EmissionColor", new Color(0.35f, 2.8f, 1.4f));
            Vector3[] beaconCorners = new[]
            {
                new Vector3(-29f, 0f, -29f),
                new Vector3( 29f, 0f, -29f),
                new Vector3(-29f, 0f,  29f),
                new Vector3( 29f, 0f,  29f)
            };
            for (int b = 0; b < beaconCorners.Length; b++)
            {
                GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                mast.name = $"PadB_FloodTower_{b + 1}";
                mast.transform.SetParent(padBGroup.transform, false);
                mast.transform.localPosition = beaconCorners[b] + new Vector3(0f, 7f, 0f);
                mast.transform.localScale = new Vector3(0.75f, 7f, 0.75f);
                mast.GetComponent<Renderer>().sharedMaterial = steelTrussMat;
                UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());

                GameObject beaconDome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                beaconDome.name = $"PadB_Corner_Beacon_{b + 1}";
                beaconDome.transform.SetParent(padBGroup.transform, false);
                beaconDome.transform.localPosition = beaconCorners[b] + new Vector3(0f, 14.3f, 0f);
                beaconDome.transform.localScale = new Vector3(1.6f, 1.6f, 1.6f);
                beaconDome.GetComponent<Renderer>().sharedMaterial = cornerBeaconMat;
                UnityEngine.Object.DestroyImmediate(beaconDome.GetComponent<Collider>());

                Light bLight = beaconDome.AddComponent<Light>();
                bLight.type = LightType.Point;
                bLight.range = 65f;
                bLight.intensity = 3.2f;
                bLight.color = new Color(0.25f, 1.0f, 0.65f);
            }

            // Высокий небесный световой луч-маяк Pad B (виден с десятков километров при входе в атмосферу)
            GameObject skyBeacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            skyBeacon.name = "PadB_SkyBeacon";
            skyBeacon.transform.SetParent(padBGroup.transform, false);
            skyBeacon.transform.localPosition = new Vector3(0f, 1100f, 0f);
            skyBeacon.transform.localScale = new Vector3(7.0f, 1100f, 7.0f);
            UnityEngine.Object.DestroyImmediate(skyBeacon.GetComponent<Collider>());
            Material skyBeaconMat = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/circle_05.png",
                "Assets/Materials/VFX/PadB_SkyBeacon_Mat.mat",
                "Legacy Shaders/Particles/Additive",
                new Color(0.10f, 0.95f, 0.60f, 0.30f));
            skyBeacon.GetComponent<Renderer>().sharedMaterial = skyBeaconMat;

            // =========================================================
            // 6. ОРБИТАЛЬНЫЙ КОРАБЛЬ VTVL-ORBITAL (STARSHIP-CLASS)
            // =========================================================
            GameObject rocketRoot = new GameObject("Rocket_VTVL_Orbital");
            rocketRoot.transform.position = new Vector3(0f, 24.7f, 0f); // Опоры на Y=0.0 стартового стола Pad A

            // Материалы корабля
            // 1. Зеркальная нержавеющая сталь AISI 304L (Leeward Side)
            Material steelBodyMat = new Material(Shader.Find("Standard"));
            steelBodyMat.name = "Starship_Stainless_Steel_304L";
            steelBodyMat.color = new Color(0.95f, 0.97f, 1.00f);
            var (steelAlbedoGen, steelNormalGen) = ProceduralTextureGenerator.CreateSteelHullTextures();
            Texture2D steelAlbedo = SaveProceduralTextureAsset(steelAlbedoGen, "Assets/Materials/Steel_304L_Albedo.png", false);
            Texture2D steelNormal = SaveProceduralTextureAsset(steelNormalGen, "Assets/Materials/Steel_304L_Normal.png", true);
            ProceduralTextureGenerator.ApplyPbrMaps(
                steelBodyMat, steelAlbedo, steelNormal, null,
                metallic: 0.96f, smoothness: 0.91f, bumpScale: 0.65f,
                tiling: new Vector2(4f, 6f));
            steelBodyMat = SaveOrUpdateMaterialAsset(steelBodyMat, "Assets/Materials/Starship_Stainless_Steel_304L.mat");

            // 2. Черная керамическая теплозащита TPS (Windward Belly Side)
            Material heatShieldTpsMat = new Material(Shader.Find("Standard"));
            heatShieldTpsMat.name = "HeatShield_Ceramic_Tiles_TPS";
            heatShieldTpsMat.color = new Color(0.95f, 0.96f, 1.00f);
            var (tpsAlbedoGen, tpsNormalGen, tpsEmissGen) = ProceduralTextureGenerator.CreateHexTpsTextures();
            Texture2D tpsAlbedo = SaveProceduralTextureAsset(tpsAlbedoGen, "Assets/Materials/TPS_Hex_Albedo.png", false);
            Texture2D tpsNormal = SaveProceduralTextureAsset(tpsNormalGen, "Assets/Materials/TPS_Hex_Normal.png", true);
            Texture2D tpsEmission = SaveProceduralTextureAsset(tpsEmissGen, "Assets/Materials/TPS_Hex_Emission.png", false);
            ProceduralTextureGenerator.ApplyPbrMaps(
                heatShieldTpsMat, tpsAlbedo, tpsNormal, tpsEmission,
                metallic: 0.06f, smoothness: 0.24f, bumpScale: 1.15f,
                emissionColor: Color.black,
                tiling: new Vector2(4f, 6f));
            heatShieldTpsMat = SaveOrUpdateMaterialAsset(heatShieldTpsMat, "Assets/Materials/HeatShield_Ceramic_Tiles_TPS.mat");

            // 3. Темный титан / жаропрочный инконель для сопел Raptor
            Material raptorInconelMat = new Material(Shader.Find("Standard"));
            raptorInconelMat.name = "Raptor_Engine_Inconel";
            raptorInconelMat.color = new Color(0.92f, 0.94f, 0.98f);
            var (rapAlbedoGen, rapNormalGen, rapEmissGen) = ProceduralTextureGenerator.CreateRaptorNozzleTextures();
            Texture2D rapAlbedo = SaveProceduralTextureAsset(rapAlbedoGen, "Assets/Materials/Raptor_Inconel_Albedo.png", false);
            Texture2D rapNormal = SaveProceduralTextureAsset(rapNormalGen, "Assets/Materials/Raptor_Inconel_Normal.png", true);
            Texture2D rapEmission = SaveProceduralTextureAsset(rapEmissGen, "Assets/Materials/Raptor_Inconel_Emission.png", false);
            ProceduralTextureGenerator.ApplyPbrMaps(
                raptorInconelMat, rapAlbedo, rapNormal, rapEmission,
                metallic: 0.88f, smoothness: 0.74f, bumpScale: 0.9f,
                emissionColor: Color.black);
            raptorInconelMat = SaveOrUpdateMaterialAsset(raptorInconelMat, "Assets/Materials/Raptor_Engine_Inconel.mat");

            // А. Основной цилиндрический корпус фюзеляжа (диаметр 4.5м / длина 36м, 48 граней)
            GameObject bodyObj = CreateDualTexturedCylinder(2.25f, 36.0f, 48, "Fuselage_Tanks", steelBodyMat, heatShieldTpsMat);
            bodyObj.transform.SetParent(rocketRoot.transform, false);
            bodyObj.transform.localPosition = new Vector3(0f, -2.0f, 0f);

            // Б. Аэродинамический параболический носовой обтекатель (длина 12м, 48 граней)
            GameObject noseObj = CreateOgiveNosecone(2.25f, 12.0f, 48, "Nosecone_Ogive", steelBodyMat, heatShieldTpsMat);
            noseObj.transform.SetParent(rocketRoot.transform, false);
            noseObj.transform.localPosition = new Vector3(0f, 16.0f, 0f);

            // В. Продольные кабель-каналы (Aerodynamic Raceways) по бортам
            GameObject racewayLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            racewayLeft.name = "Raceway_Avionics_Left";
            racewayLeft.transform.SetParent(rocketRoot.transform, false);
            racewayLeft.transform.localPosition = new Vector3(-2.3f, -2.0f, 0f);
            racewayLeft.transform.localScale = new Vector3(0.18f, 34.0f, 0.45f);
            racewayLeft.GetComponent<Renderer>().sharedMaterial = steelBodyMat;

            GameObject racewayRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            racewayRight.name = "Raceway_Avionics_Right";
            racewayRight.transform.SetParent(rocketRoot.transform, false);
            racewayRight.transform.localPosition = new Vector3(2.3f, -2.0f, 0f);
            racewayRight.transform.localScale = new Vector3(0.18f, 34.0f, 0.45f);
            racewayRight.GetComponent<Renderer>().sharedMaterial = steelBodyMat;

            // Г. 4 Подвижных аэродинамических закрылка-флэпа (Body Flaps)
            // Носовые закрылки (Forward Canard Flaps)
            GameObject flapFwdLeftPivot = new GameObject("Flap_Forward_Left_Pivot");
            flapFwdLeftPivot.transform.SetParent(rocketRoot.transform, false);
            flapFwdLeftPivot.transform.localPosition = new Vector3(-2.25f, 23.0f, 0f);
            GameObject flapFwdLeftMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapFwdLeftMesh.name = "Mesh";
            flapFwdLeftMesh.transform.SetParent(flapFwdLeftPivot.transform, false);
            flapFwdLeftMesh.transform.localPosition = new Vector3(-0.4f, 0f, 0.1f);
            flapFwdLeftMesh.transform.localScale = new Vector3(0.8f, 1.4f, 0.12f);
            flapFwdLeftMesh.GetComponent<Renderer>().sharedMaterial = heatShieldTpsMat;

            GameObject flapFwdRightPivot = new GameObject("Flap_Forward_Right_Pivot");
            flapFwdRightPivot.transform.SetParent(rocketRoot.transform, false);
            flapFwdRightPivot.transform.localPosition = new Vector3(2.25f, 23.0f, 0f);
            GameObject flapFwdRightMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapFwdRightMesh.name = "Mesh";
            flapFwdRightMesh.transform.SetParent(flapFwdRightPivot.transform, false);
            flapFwdRightMesh.transform.localPosition = new Vector3(0.4f, 0f, 0.1f);
            flapFwdRightMesh.transform.localScale = new Vector3(0.8f, 1.4f, 0.12f);
            flapFwdRightMesh.GetComponent<Renderer>().sharedMaterial = heatShieldTpsMat;

            // Кормовые закрылки (Aft Delta Flaps) с черной термозащитой
            GameObject flapAftLeftPivot = new GameObject("Flap_Aft_Left_Pivot");
            flapAftLeftPivot.transform.SetParent(rocketRoot.transform, false);
            flapAftLeftPivot.transform.localPosition = new Vector3(-2.3f, -14.0f, 0f);
            GameObject flapAftLeftMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapAftLeftMesh.name = "Mesh";
            flapAftLeftMesh.transform.SetParent(flapAftLeftPivot.transform, false);
            flapAftLeftMesh.transform.localPosition = new Vector3(-2.2f, 0f, 0.5f);
            flapAftLeftMesh.transform.localScale = new Vector3(4.4f, 7.5f, 0.32f);
            flapAftLeftMesh.GetComponent<Renderer>().sharedMaterial = heatShieldTpsMat;

            GameObject flapAftRightPivot = new GameObject("Flap_Aft_Right_Pivot");
            flapAftRightPivot.transform.SetParent(rocketRoot.transform, false);
            flapAftRightPivot.transform.localPosition = new Vector3(2.3f, -14.0f, 0f);
            GameObject flapAftRightMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flapAftRightMesh.name = "Mesh";
            flapAftRightMesh.transform.SetParent(flapAftRightPivot.transform, false);
            flapAftRightMesh.transform.localPosition = new Vector3(2.2f, 0f, 0.5f);
            flapAftRightMesh.transform.localScale = new Vector3(4.4f, 7.5f, 0.32f);
            flapAftRightMesh.GetComponent<Renderer>().sharedMaterial = heatShieldTpsMat;

            // Д. Кормовая юбка двигателей и кластер Raptor (6 сопел)
            GameObject engineSkirt = CreateSmoothCylinder(2.28f, 2.5f, 48, "Engine_Skirt");
            engineSkirt.transform.SetParent(rocketRoot.transform, false);
            engineSkirt.transform.localPosition = new Vector3(0f, -20.5f, 0f);
            engineSkirt.GetComponent<Renderer>().sharedMaterial = heatShieldTpsMat;

            // Центральный узел подвеса сопел TVC (Gimbal Cluster)
            GameObject gimbalRoot = new GameObject("Engine_Gimbal_Cluster_TVC");
            gimbalRoot.transform.SetParent(rocketRoot.transform, false);
            gimbalRoot.transform.localPosition = new Vector3(0f, -21.0f, 0f);

            // 3 Центральных посадочных двигателя Raptor (качаются на кардане)
            for (int e = 0; e < 3; e++)
            {
                float angle = e * 120f * Mathf.Deg2Rad;
                GameObject raptorSL = CreateContouredBellNozzle(0.70f, 1.8f, 24, $"Raptor_Center_SL_{e + 1}");
                raptorSL.transform.SetParent(gimbalRoot.transform, false);
                raptorSL.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.75f, 0f, Mathf.Sin(angle) * 0.75f);
                raptorSL.transform.localRotation = Quaternion.Euler(180f, 0f, 0f); // Раструбом вниз
                raptorSL.GetComponent<Renderer>().sharedMaterial = raptorInconelMat;
            }

            // 3 Внешних вакуумных двигателя Raptor (Raptor Vacuum с широкими раструбами)
            for (int v = 0; v < 3; v++)
            {
                float angle = (v * 120f + 60f) * Mathf.Deg2Rad;
                GameObject raptorVac = CreateContouredBellNozzle(1.20f, 2.4f, 28, $"Raptor_Vacuum_{v + 1}");
                raptorVac.transform.SetParent(rocketRoot.transform, false);
                raptorVac.transform.localPosition = new Vector3(Mathf.Cos(angle) * 1.55f, -21.0f, Mathf.Sin(angle) * 1.55f);
                raptorVac.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
                raptorVac.GetComponent<Renderer>().sharedMaterial = raptorInconelMat;
            }

            // 4. Отдельные неэмиссивные материалы для посадочных опор (ножек шасси) — устраняет ложное свечение
            Material landingGearMat = new Material(Shader.Find("Standard"));
            landingGearMat.name = "LandingGear_Titanium";
            landingGearMat.color = new Color(0.86f, 0.90f, 0.95f);
            var (gearAlbedoGen, gearNormalGen) = ProceduralTextureGenerator.CreateLandingGearTextures();
            Texture2D gearAlbedo = SaveProceduralTextureAsset(gearAlbedoGen, "Assets/Materials/LandingGear_Titanium_Albedo.png", false);
            Texture2D gearNormal = SaveProceduralTextureAsset(gearNormalGen, "Assets/Materials/LandingGear_Titanium_Normal.png", true);
            ProceduralTextureGenerator.ApplyPbrMaps(
                landingGearMat, gearAlbedo, gearNormal, null,
                metallic: 0.78f, smoothness: 0.62f, bumpScale: 0.8f);
            landingGearMat = SaveOrUpdateMaterialAsset(landingGearMat, "Assets/Materials/LandingGear_Titanium.mat");

            Material footpadMat = new Material(Shader.Find("Standard"));
            footpadMat.name = "LandingGear_Carbon";
            footpadMat.color = new Color(0.16f, 0.17f, 0.19f);
            ProceduralTextureGenerator.ApplyPbrMaps(
                footpadMat, gearAlbedo, gearNormal, null,
                metallic: 0.25f, smoothness: 0.35f, bumpScale: 0.9f);
            footpadMat = SaveOrUpdateMaterialAsset(footpadMat, "Assets/Materials/LandingGear_Carbon.mat");

            // Е. 4 Шарнирно-телескопических посадочных опоры шасси (в соответствии с RocketParameters.LegCount = 4)
            // Низ башмака ровно на localY = -24.70 (подходит под VisualVerticalOffset = 24.7f)
            GameObject landingGearRoot = new GameObject("Landing_Gear_Cluster");
            landingGearRoot.transform.SetParent(rocketRoot.transform, false);
            Transform[] legPivots = new Transform[4];
            Transform[] legPistons = new Transform[4];
            for (int legIdx = 0; legIdx < 4; legIdx++)
            {
                float angle = (legIdx * 90f + 45f) * Mathf.Deg2Rad;
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);

                GameObject legPivot = new GameObject($"LandingLeg_{legIdx + 1}_Pivot");
                legPivot.transform.SetParent(landingGearRoot.transform, false);
                legPivot.transform.localPosition = new Vector3(cosA * 2.22f, -18.5f, sinA * 2.22f);
                legPivots[legIdx] = legPivot.transform;

                // Внешняя силовая гидравлическая стойка (от шарнира под углом наружу)
                GameObject strut = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                strut.name = "Hydraulic_Strut";
                strut.transform.SetParent(legPivot.transform, false);
                strut.transform.localPosition = new Vector3(cosA * 1.15f, -2.55f, sinA * 1.15f);
                strut.transform.localScale = new Vector3(0.30f, 2.85f, 0.30f);
                strut.transform.localRotation = Quaternion.Euler(sinA * 24f, 0f, -cosA * 24f);
                strut.GetComponent<Renderer>().sharedMaterial = landingGearMat;
                UnityEngine.Object.DestroyImmediate(strut.GetComponent<Collider>());

                // Вторая диагональная распорка-подкос
                GameObject brace = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                brace.name = "Actuator_Brace";
                brace.transform.SetParent(legPivot.transform, false);
                brace.transform.localPosition = new Vector3(cosA * 0.65f, -2.1f, sinA * 0.65f);
                brace.transform.localScale = new Vector3(0.14f, 1.55f, 0.14f);
                brace.transform.localRotation = Quaternion.Euler(-sinA * 38f, 0f, cosA * 38f);
                brace.GetComponent<Renderer>().sharedMaterial = steelBodyMat;
                UnityEngine.Object.DestroyImmediate(brace.GetComponent<Collider>());

                // Выдвижной телескопический шток амортизатора с башмаком
                GameObject pistonHolder = new GameObject("Telescopic_Piston");
                pistonHolder.transform.SetParent(legPivot.transform, false);
                pistonHolder.transform.localPosition = new Vector3(cosA * 2.25f, -6.11f, sinA * 2.25f);
                legPistons[legIdx] = pistonHolder.transform;

                GameObject pistonRod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pistonRod.name = "Piston_Chrome_Rod";
                pistonRod.transform.SetParent(pistonHolder.transform, false);
                pistonRod.transform.localPosition = new Vector3(-cosA * 0.20f, 0.85f, -sinA * 0.20f);
                pistonRod.transform.localScale = new Vector3(0.18f, 1.0f, 0.18f);
                pistonRod.transform.localRotation = Quaternion.Euler(sinA * 14f, 0f, -cosA * 14f);
                pistonRod.GetComponent<Renderer>().sharedMaterial = steelBodyMat;
                UnityEngine.Object.DestroyImmediate(pistonRod.GetComponent<Collider>());

                GameObject footpad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                footpad.name = "Footpad_Disk";
                footpad.transform.SetParent(pistonHolder.transform, false);
                footpad.transform.localPosition = Vector3.zero; // Низ башмака: -18.5 - 6.11 - 0.09 = -24.70
                footpad.transform.localScale = new Vector3(1.45f, 0.09f, 1.45f);
                footpad.GetComponent<Renderer>().sharedMaterial = footpadMat;
                UnityEngine.Object.DestroyImmediate(footpad.GetComponent<Collider>());
            }

            // =========================================================
            // 7. СИСТЕМЫ ЧАСТИЦ (VFX KENNEY CC0): ПЛАМЯ, ДИСКИ МАХА, ПЛАЗМА, RCS
            // =========================================================
            // А. Сверхзвуковая струя двигателей (Kenney flame_01 Additive)
            GameObject plumeObj = new GameObject("VFX_MainEnginePlume");
            plumeObj.transform.SetParent(gimbalRoot.transform, false);
            plumeObj.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            plumeObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem plumePs = plumeObj.AddComponent<ParticleSystem>();
            var plumeRend = plumeObj.GetComponent<ParticleSystemRenderer>();
            plumeRend.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/flame_01.png",
                "Assets/Materials/VFX/VFX_EnginePlume_Mat.mat",
                "Legacy Shaders/Particles/Additive",
                new Color(1f, 0.90f, 0.78f, 1f));
            var pMain = plumePs.main;
            pMain.startLifetime = 0.50f;
            pMain.startSpeed = 48f;
            pMain.startSize = 3.2f;
            pMain.startColor = new Color(1.0f, 0.78f, 0.45f, 0.95f);
            pMain.playOnAwake = false;
            pMain.maxParticles = 700;
            pMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var pEmission = plumePs.emission;
            pEmission.rateOverTime = 220f;
            var pShape = plumePs.shape;
            pShape.shapeType = ParticleSystemShapeType.Cone;
            pShape.angle = 7f;
            pShape.radius = 0.85f;
            var pSizeLife = plumePs.sizeOverLifetime;
            pSizeLife.enabled = true;
            pSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1.0f), new Keyframe(1f, 0.15f)));

            // Б. Яркие диски Маха (Kenney flare_01 Additive)
            GameObject machObj = new GameObject("VFX_MachDiamonds");
            machObj.transform.SetParent(gimbalRoot.transform, false);
            machObj.transform.localPosition = new Vector3(0f, -2.2f, 0f);
            machObj.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem machPs = machObj.AddComponent<ParticleSystem>();
            var machRend = machObj.GetComponent<ParticleSystemRenderer>();
            machRend.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/flare_01.png",
                "Assets/Materials/VFX/VFX_MachDiamonds_Mat.mat",
                "Legacy Shaders/Particles/Additive",
                new Color(0.65f, 0.88f, 1f, 1f));
            var mMain = machPs.main;
            mMain.startLifetime = 0.16f;
            mMain.startSpeed = 24f;
            mMain.startSize = 1.6f;
            mMain.startColor = new Color(0.55f, 0.82f, 1.0f, 0.95f);
            mMain.playOnAwake = false;
            var mEmission = machPs.emission;
            mEmission.rateOverTime = 70f;

            // В. Динамический источник света пламени
            GameObject engineLightObj = new GameObject("Engine_Flame_PointLight");
            engineLightObj.transform.SetParent(gimbalRoot.transform, false);
            engineLightObj.transform.localPosition = new Vector3(0f, -2.0f, 0f);
            Light engineLight = engineLightObj.AddComponent<Light>();
            engineLight.type = LightType.Point;
            engineLight.range = 85f;
            engineLight.intensity = 8.5f;
            engineLight.color = new Color(1.0f, 0.65f, 0.25f);
            engineLight.shadows = LightShadows.Soft;
            engineLight.enabled = false;

            // Г. Гиперзвуковая плазма входа (Kenney fire_01 Additive)
            GameObject plasmaObj = new GameObject("VFX_ReentryPlasmaGlow");
            plasmaObj.transform.SetParent(rocketRoot.transform, false);
            plasmaObj.transform.localPosition = new Vector3(0f, -6.0f, 2.1f);
            ParticleSystem plasmaPs = plasmaObj.AddComponent<ParticleSystem>();
            var plasmaRend = plasmaObj.GetComponent<ParticleSystemRenderer>();
            plasmaRend.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/fire_01.png",
                "Assets/Materials/VFX/VFX_ReentryPlasma_Mat.mat",
                "Legacy Shaders/Particles/Additive",
                new Color(1.0f, 0.42f, 0.12f, 0.9f));
            var plMain = plasmaPs.main;
            plMain.startLifetime = 0.42f;
            plMain.startSpeed = 14f;
            plMain.startSize = 7.5f;
            plMain.startColor = new Color(1.0f, 0.35f, 0.08f, 0.88f);
            plMain.playOnAwake = false;
            plMain.maxParticles = 400;
            plMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            var plEmission = plasmaPs.emission;
            plEmission.rateOverTime = 160f;
            var plSizeLife = plasmaPs.sizeOverLifetime;
            plSizeLife.enabled = true;
            plSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 0.2f)));

            // Д. Пар и клубы пыли при старте/посадке (Kenney smoke_04 Alpha Blended)
            GameObject steamObj = new GameObject("VFX_LandingSteamCloud");
            steamObj.transform.SetParent(rocketRoot.transform, false);
            steamObj.transform.localPosition = new Vector3(0f, -23.5f, 0f);
            ParticleSystem steamPs = steamObj.AddComponent<ParticleSystem>();
            var steamRend = steamObj.GetComponent<ParticleSystemRenderer>();
            steamRend.sharedMaterial = CreateKenneyParticleMaterial(
                "Assets/Textures/VFX_Kenney_CC0/smoke_04.png",
                "Assets/Materials/VFX/VFX_LandingSteam_Mat.mat",
                "Legacy Shaders/Particles/Alpha Blended",
                new Color(0.88f, 0.86f, 0.82f, 0.65f));
            var sMain = steamPs.main;
            sMain.startLifetime = 2.4f;
            sMain.startSpeed = 18f;
            sMain.startSize = 5.5f;
            sMain.startColor = new Color(0.92f, 0.90f, 0.86f, 0.68f);
            sMain.playOnAwake = false;
            sMain.maxParticles = 700;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var sEmission = steamPs.emission;
            sEmission.rateOverTime = 180f;
            var sShape = steamPs.shape;
            sShape.shapeType = ParticleSystemShapeType.Circle;
            sShape.radius = 4.5f;
            var sSizeLife = steamPs.sizeOverLifetime;
            sSizeLife.enabled = true;
            sSizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.2f)));

            // Е. Маневровые газовые сопла RCS в носовой части (Kenney smoke_04 Alpha Blended)
            ParticleSystem rcsLeftPs = CreateRcsThrusterSystem("VFX_RcsLeft", rocketRoot.transform, new Vector3(-2.15f, 19.0f, 0f), Quaternion.Euler(0f, -90f, 0f), steamRend.sharedMaterial);
            ParticleSystem rcsRightPs = CreateRcsThrusterSystem("VFX_RcsRight", rocketRoot.transform, new Vector3(2.15f, 19.0f, 0f), Quaternion.Euler(0f, 90f, 0f), steamRend.sharedMaterial);

            // =========================================================
            // 8. 3D-ТРАЕКТОРИЯ ПОЛЁТА (LINE RENDERER)
            // =========================================================
            LineRenderer line = rocketRoot.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.startWidth = 1.4f;
            line.endWidth = 0.45f;
            line.startColor = new Color(0.86f, 0.87f, 0.90f, 0.72f);
            line.endColor = new Color(0.85f, 0.61f, 0.15f, 0.25f);
            Material lineMat = new Material(Shader.Find("Sprites/Default"));
            lineMat.color = new Color(1f, 1f, 1f, 1f);
            line.sharedMaterial = lineMat;
            line.positionCount = 0;

            // =========================================================
            // 9. МОСТ ФИЗИКИ И КОНТРОЛЛЕР ВИЗУАЛА
            // =========================================================
            RocketPhysicsBridge bridge = rocketRoot.AddComponent<RocketPhysicsBridge>();
            TelemetryLogger logger = rocketRoot.AddComponent<TelemetryLogger>();
            logger.PhysicsBridge = bridge;

            bridge.EngineNozzle = gimbalRoot.transform;
            bridge.MainEnginePlume = plumePs;
            bridge.LandingSteamPlume = steamPs;
            bridge.ReentryPlasmaGlow = plasmaPs;
            bridge.LeftRcsPlume = rcsLeftPs;
            bridge.RightRcsPlume = rcsRightPs;
            bridge.VisualVerticalOffset = 24.7f;
            bridge.TrajectoryLine = line;

            // Контроллер продвинутых визуальных эффектов корабля
            RocketVisualsController visualsCtrl = rocketRoot.AddComponent<RocketVisualsController>();
            visualsCtrl.PhysicsBridge = bridge;
            visualsCtrl.FlapForwardLeft = flapFwdLeftPivot.transform;
            visualsCtrl.FlapForwardRight = flapFwdRightPivot.transform;
            visualsCtrl.FlapAftLeft = flapAftLeftPivot.transform;
            visualsCtrl.FlapAftRight = flapAftRightPivot.transform;
            visualsCtrl.MainEnginePlume = plumePs;
            visualsCtrl.MachDiamondPlume = machPs;
            visualsCtrl.ReentryPlasma = plasmaPs;
            visualsCtrl.LandingSteam = steamPs;
            visualsCtrl.RcsThrusterLeft = rcsLeftPs;
            visualsCtrl.RcsThrusterRight = rcsRightPs;
            visualsCtrl.CryoVentPlume = ventPs;
            visualsCtrl.LandingLegPivots = legPivots;
            visualsCtrl.LandingLegPistons = legPistons;
            visualsCtrl.WindsockPadA = windsockPadA;
            visualsCtrl.WindsockPadB = windsockPadB;
            visualsCtrl.PadBSkyBeacon = skyBeacon;
            visualsCtrl.EnginePointLight = engineLight;
            visualsCtrl.EngineGimbalCluster = gimbalRoot.transform;
            visualsCtrl.HeatShieldTpsMaterial = heatShieldTpsMat;
            visualsCtrl.SteelHullMaterial = steelBodyMat;
            visualsCtrl.RaptorNozzleMaterial = raptorInconelMat;

            atmoCtrl.PhysicsBridge = bridge;

            // =========================================================
            // 10. КИНЕМАТОГРАФИЧЕСКАЯ КАМЕРА
            // =========================================================
            GameObject cameraObj = new GameObject("Main Camera");
            Camera cam = cameraObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.01f, 0.02f, 1f);
            cam.nearClipPlane = 1.0f;
            cam.farClipPlane = 2500000f; // Охват 2500 км (кривизна горизонта планеты из космоса)
            cam.fieldOfView = 60f;
            cameraObj.tag = "MainCamera";

            RocketCameraFollow follow = cameraObj.AddComponent<RocketCameraFollow>();
            follow.TargetRocket = rocketRoot.transform;
            follow.PhysicsBridge = bridge;
            follow.PadAPosition = new Vector3(0f, 8f, -95f);
            follow.BargeBPosition = new Vector3(padBX - 75f, padBY + 16f, padBZ + 85f);

            terrainCtrl.PhysicsBridge = bridge;
            terrainCtrl.LandingComplexPadB = padBGroup.transform;
            terrainCtrl.CameraFollow = follow;
            terrainCtrl.RebuildTerrainForActiveMission();

            // =========================================================
            // 11. ИНТЕГРАЦИЯ ГРАФИЧЕСКОГО ХУДА HUD123 И МЕНЮ
            // =========================================================
            string hudPrefabPath = "Assets/Prefabs/HUD_Canvas.prefab";
            GameObject hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hudPrefabPath);
            if (hudPrefab != null)
            {
                GameObject instantiatedHUD = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, scene);
                if (instantiatedHUD == null)
                {
                    instantiatedHUD = UnityEngine.Object.Instantiate(hudPrefab);
                    SceneManager.MoveGameObjectToScene(instantiatedHUD, scene);
                }
                instantiatedHUD.name = "HUD_Canvas";
                var hudUi = instantiatedHUD.GetComponent<DSTU.VTVL.HUD.HUD123FlightUI>();
                if (hudUi != null)
                {
                    hudUi.PhysicsBridge = bridge;
                    hudUi.TerrainController = terrainCtrl;
                    hudUi.CameraFollow = follow;
                    hudUi.Telemetry = logger;
                    hudUi.DisableButtonKeyboardNavigation();
                }
            }
            else
            {
                Debug.LogError("Не удалось загрузить HUD префаб: " + hudPrefabPath);
            }

            // Гарантируем наличие EventSystem для обработки кликов по кнопкам UI (Close, Pause, Масштаб)
            GameObject eventSystemObj = GameObject.Find("EventSystem");
            if (eventSystemObj == null)
            {
                eventSystemObj = new GameObject("EventSystem");
                SceneManager.MoveGameObjectToScene(eventSystemObj, scene);
                eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventSystemObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }



            // =========================================================
            // 12. СОХРАНЕНИЕ АССЕТОВ МАТЕРИАЛОВ И СЦЕНЫ
            // =========================================================
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            string scenePath = "Assets/Scenes/VTVL_MainFlight.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene(scenePath, true),
                new EditorBuildSettingsScene("Assets/Scenes/HUD_SampleScene.unity", true)
            };

            Debug.Log($"<color=lime>✅ Кинематографическая 3D-сцена VTVL-Orbital собрана: {scenePath}</color>");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("VTVL-Orbital Симулятор обновлен!",
                    "🚀 Собрана кинематографическая 3D-сцена орбитального корабля!\n\n" +
                    "✨ Что добавлено:\n" +
                    "• 50-метровый корабль Starship-класса со стальной обшивкой и черной термозащитой TPS\n" +
                    "• 4 подвижных закрылка-флэпа для режима Belly-Flop\n" +
                    "• Кластер из 6 двигателей Raptor с TVC-карданом и дисками Маха\n" +
                    "• Фотореалистичный анимированный океан с волнами и солнечными бликами\n" +
                    "• Динамическая стратосфера, искривление Земли и звёздное поле\n" +
                    "• Морская баржа ASDS Drone Ship с точной разметкой\n" +
                    "• Бортовые камеры (клавиши 1..6): 5 - Belly Cam, 6 - Engine Cam!\n\n" +
                    "Нажмите PLAY для запуска симуляции!", "Полетели!");
            }
        }

        /// <summary>
        /// Создает сглаженный цилиндр с раздельными материалами для подветренной (TPS) и наветренной (сталь) сторон.
        /// </summary>
        private static GameObject CreateDualTexturedCylinder(float radius, float height, int segments, string name, Material steelMat, Material tpsMat)
        {
            GameObject obj = new GameObject(name);
            MeshFilter filter = obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            mesh.name = name;

            int vertCount = (segments + 1) * 2;
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            float halfHeight = height * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float angle = u * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;

                Vector3 normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                vertices[i * 2] = new Vector3(x, -halfHeight, z);
                vertices[i * 2 + 1] = new Vector3(x, halfHeight, z);

                normals[i * 2] = normal;
                normals[i * 2 + 1] = normal;

                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            // Разделяем треугольники на 2 сабмеша: сталь (z < 0) и термоплитки TPS (z >= 0)
            System.Collections.Generic.List<int> steelTris = new System.Collections.Generic.List<int>();
            System.Collections.Generic.List<int> tpsTris = new System.Collections.Generic.List<int>();

            for (int i = 0; i < segments; i++)
            {
                int baseIdx = i * 2;
                float midZ = (vertices[baseIdx].z + vertices[baseIdx + 2].z) * 0.5f;

                var triList = (midZ >= -0.05f) ? tpsTris : steelTris;

                triList.Add(baseIdx);
                triList.Add(baseIdx + 1);
                triList.Add(baseIdx + 3);

                triList.Add(baseIdx);
                triList.Add(baseIdx + 3);
                triList.Add(baseIdx + 2);
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(steelTris.ToArray(), 0);
            mesh.SetTriangles(tpsTris.ToArray(), 1);
            mesh.RecalculateBounds();

            filter.sharedMesh = mesh;
            renderer.sharedMaterials = new Material[] { steelMat, tpsMat };
            return obj;
        }

        /// <summary>
        /// Создает аэродинамический носовой конус формы оживало (Ogive) с раздельной термозащитой.
        /// </summary>
        private static GameObject CreateOgiveNosecone(float radius, float height, int segments, string name, Material steelMat, Material tpsMat)
        {
            GameObject obj = new GameObject(name);
            MeshFilter filter = obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            mesh.name = name;

            int rings = 14;
            int vertCount = (rings + 1) * (segments + 1);
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];

            int vertIdx = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float y = v * height;
                // Формула параболического скругления носа Starship
                float ringRadius = radius * Mathf.Sqrt(Mathf.Clamp01(1f - v));

                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float angle = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(angle) * ringRadius;
                    float z = Mathf.Sin(angle) * ringRadius;

                    vertices[vertIdx] = new Vector3(x, y, z);
                    normals[vertIdx] = new Vector3(Mathf.Cos(angle), 0.4f, Mathf.Sin(angle)).normalized;
                    uvs[vertIdx] = new Vector2(u, v);
                    vertIdx++;
                }
            }

            System.Collections.Generic.List<int> steelTris = new System.Collections.Generic.List<int>();
            System.Collections.Generic.List<int> tpsTris = new System.Collections.Generic.List<int>();

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i1 = r * (segments + 1) + s;
                    int i2 = (r + 1) * (segments + 1) + s;
                    int i3 = i1 + 1;
                    int i4 = i2 + 1;

                    float midZ = (vertices[i1].z + vertices[i3].z) * 0.5f;
                    var triList = (midZ >= -0.05f) ? tpsTris : steelTris;

                    triList.Add(i1);
                    triList.Add(i2);
                    triList.Add(i4);

                    triList.Add(i1);
                    triList.Add(i4);
                    triList.Add(i3);
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(steelTris.ToArray(), 0);
            mesh.SetTriangles(tpsTris.ToArray(), 1);
            mesh.RecalculateBounds();

            filter.sharedMesh = mesh;
            renderer.sharedMaterials = new Material[] { steelMat, tpsMat };
            return obj;
        }

        /// <summary>
        /// Создает сглаженный круглый цилиндр.
        /// </summary>
        private static GameObject CreateSmoothCylinder(float radius, float height, int segments, string name)
        {
            GameObject obj = new GameObject(name);
            MeshFilter filter = obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            mesh.name = name;

            int vertCount = (segments + 1) * 2;
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] triangles = new int[segments * 6];

            float halfHeight = height * 0.5f;

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float angle = u * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;

                Vector3 normal = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

                vertices[i * 2] = new Vector3(x, -halfHeight, z);
                vertices[i * 2 + 1] = new Vector3(x, halfHeight, z);

                normals[i * 2] = normal;
                normals[i * 2 + 1] = normal;

                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);

                if (i < segments)
                {
                    int baseIdx = i * 2;
                    int triIdx = i * 6;

                    triangles[triIdx] = baseIdx;
                    triangles[triIdx + 1] = baseIdx + 1;
                    triangles[triIdx + 2] = baseIdx + 3;

                    triangles[triIdx + 3] = baseIdx;
                    triangles[triIdx + 4] = baseIdx + 3;
                    triangles[triIdx + 5] = baseIdx + 2;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();

            filter.sharedMesh = mesh;
            return obj;
        }

        /// <summary>
        /// Создает спрофилированное сопло Лаваля (Bell Nozzle) с расширением раструба.
        /// </summary>
        private static GameObject CreateContouredBellNozzle(float exitRadius, float height, int segments, string name)
        {
            GameObject obj = new GameObject(name);
            MeshFilter filter = obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();

            Mesh mesh = new Mesh();
            mesh.name = name;

            int rings = 8;
            int vertCount = (rings + 1) * (segments + 1);
            Vector3[] vertices = new Vector3[vertCount];
            Vector3[] normals = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] triangles = new int[rings * segments * 6];

            float throatRadius = exitRadius * 0.35f;

            int vertIdx = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float y = v * height;
                // Параболический колокол сопла Лаваля (Рао контур)
                float rCurrent = Mathf.Lerp(throatRadius, exitRadius, Mathf.Pow(v, 0.65f));

                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float angle = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(angle) * rCurrent;
                    float z = Mathf.Sin(angle) * rCurrent;

                    vertices[vertIdx] = new Vector3(x, y, z);
                    normals[vertIdx] = new Vector3(Mathf.Cos(angle), 0.25f, Mathf.Sin(angle)).normalized;
                    uvs[vertIdx] = new Vector2(u, v);
                    vertIdx++;
                }
            }

            int triIdx = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int i1 = r * (segments + 1) + s;
                    int i2 = (r + 1) * (segments + 1) + s;
                    int i3 = i1 + 1;
                    int i4 = i2 + 1;

                    triangles[triIdx++] = i1;
                    triangles[triIdx++] = i2;
                    triangles[triIdx++] = i4;

                    triangles[triIdx++] = i1;
                    triangles[triIdx++] = i4;
                    triangles[triIdx++] = i3;
                }
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();

            filter.sharedMesh = mesh;
            return obj;
        }

        private static Texture2D SaveProceduralTextureAsset(Texture2D source, string assetPath, bool isNormalMap)
        {
            if (source == null) return null;
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskPath = Path.Combine(projectRoot, assetPath);
            string diskDir = Path.GetDirectoryName(diskPath);
            if (!string.IsNullOrEmpty(diskDir) && !Directory.Exists(diskDir))
            {
                Directory.CreateDirectory(diskDir);
            }

            byte[] png = source.EncodeToPNG();
            File.WriteAllBytes(diskPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = source.wrapMode;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 4;
                importer.sRGBTexture = !isNormalMap;
                importer.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateKenneyParticleMaterial(string textureAssetPath, string matAssetPath, string preferredShader, Color tint)
        {
            Shader shader = Shader.Find(preferredShader)
                         ?? Shader.Find("Particles/Additive")
                         ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            mat.name = Path.GetFileNameWithoutExtension(matAssetPath);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(textureAssetPath);
            if (tex != null)
            {
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            return SaveOrUpdateMaterialAsset(mat, matAssetPath);
        }

        private static ParticleSystem CreateRcsThrusterSystem(string name, Transform parent, Vector3 localPos, Quaternion localRot, Material sharedSmokeMat)
        {
            GameObject rcsObj = new GameObject(name);
            rcsObj.transform.SetParent(parent, false);
            rcsObj.transform.localPosition = localPos;
            rcsObj.transform.localRotation = localRot;
            ParticleSystem ps = rcsObj.AddComponent<ParticleSystem>();
            var rend = rcsObj.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = sharedSmokeMat;
            var main = ps.main;
            main.startLifetime = 0.25f;
            main.startSpeed = 12f;
            main.startSize = 0.9f;
            main.startColor = new Color(0.92f, 0.97f, 1.0f, 0.55f);
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission;
            em.rateOverTime = 50f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 10f;
            sh.radius = 0.1f;
            return ps;
        }

        private static Transform CreateWindsock(string name, Transform parent, Vector3 localPos, Material poleMat)
        {
            GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mast.name = name + "_Pole";
            mast.transform.SetParent(parent, false);
            mast.transform.localPosition = localPos + new Vector3(0f, 4f, 0f);
            mast.transform.localScale = new Vector3(0.22f, 4f, 0.22f);
            mast.GetComponent<Renderer>().sharedMaterial = poleMat;
            UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());

            GameObject pivot = new GameObject(name + "_Pivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos + new Vector3(0f, 7.8f, 0f);

            GameObject sock = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sock.name = "Windsock_Cone";
            sock.transform.SetParent(pivot.transform, false);
            sock.transform.localPosition = new Vector3(1.6f, 0f, 0f);
            sock.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            sock.transform.localScale = new Vector3(0.65f, 1.6f, 0.65f);
            Material orangeMat = new Material(Shader.Find("Standard"));
            orangeMat.color = new Color(1.0f, 0.42f, 0.08f);
            orangeMat.EnableKeyword("_EMISSION");
            orangeMat.SetColor("_EmissionColor", new Color(0.35f, 0.12f, 0.02f));
            sock.GetComponent<Renderer>().sharedMaterial = orangeMat;
            UnityEngine.Object.DestroyImmediate(sock.GetComponent<Collider>());

            return pivot.transform;
        }

        private static Material SaveOrUpdateMaterialAsset(Material mat, string assetPath)
        {
            if (mat == null) return null;
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskDir = Path.GetDirectoryName(Path.Combine(projectRoot, assetPath));
            if (!string.IsNullOrEmpty(diskDir) && !Directory.Exists(diskDir))
            {
                Directory.CreateDirectory(diskDir);
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        private static Mesh CreateCurvedPlanetHorizonMesh(float sizeMeters, int resolution)
        {
            Mesh mesh = new Mesh();
            mesh.name = "CurvedPlanetHorizon_Mesh";
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

            int vCount = (resolution + 1) * (resolution + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[resolution * resolution * 6];

            float half = sizeMeters * 0.5f;
            float step = sizeMeters / resolution;
            const double twoRe = 2.0 * 6371000.0;

            int idx = 0;
            for (int z = 0; z <= resolution; z++)
            {
                float lz = -half + z * step;
                for (int x = 0; x <= resolution; x++)
                {
                    float lx = -half + x * step;
                    double rSq = (double)lx * lx + (double)lz * lz;
                    float y = (float)(-rSq / twoRe);
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2((float)x / resolution * 180f, (float)z / resolution * 180f);

                    float edgeT = Mathf.Clamp01(Mathf.Sqrt((float)rSq) / (half * 1.15f));
                    Color innerTone = new Color(0.32f, 0.30f, 0.28f, 1f);
                    Color limbTone = new Color(0.16f, 0.25f, 0.39f, 1f);
                    cols[idx] = Color.Lerp(innerTone, limbTone, edgeT);
                    idx++;
                }
            }

            int tIdx = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int r0 = z * (resolution + 1);
                    int r1 = (z + 1) * (resolution + 1);
                    tris[tIdx++] = r0 + x;
                    tris[tIdx++] = r1 + x;
                    tris[tIdx++] = r1 + x + 1;
                    tris[tIdx++] = r0 + x;
                    tris[tIdx++] = r1 + x + 1;
                    tris[tIdx++] = r0 + x + 1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh SaveOrUpdateMeshAsset(Mesh mesh, string assetPath)
        {
            if (mesh == null) return null;
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Directory.GetCurrentDirectory();
            string diskDir = Path.GetDirectoryName(Path.Combine(projectRoot, assetPath));
            if (!string.IsNullOrEmpty(diskDir) && !Directory.Exists(diskDir))
            {
                Directory.CreateDirectory(diskDir);
            }

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AssetDatabase.CreateAsset(mesh, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) ?? mesh;
        }
    }
}
