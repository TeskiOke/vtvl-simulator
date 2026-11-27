using System;
using UnityEngine;

namespace DSTU.VTVL.Visuals
{
    using DSTU.VTVL.PhysicsCore;
    using DSTU.VTVL.UnityAdapters;

    /// <summary>
    /// Процедурный генератор многобиомного 3D-рельефа мира (взамен плоского океана).
    /// Синхронизирован с WorldTerrainModel: строит макроландшафт (380x380 км) и
    /// высокодетализированные локальные плато (5x5 км) под стартом Pad A и случайной целью Pad B.
    /// </summary>
    public class WorldTerrainController : MonoBehaviour
    {
        [Header("Связи сцены")]
        public RocketPhysicsBridge PhysicsBridge;
        public Transform LandingComplexPadB;
        public RocketCameraFollow CameraFollow;
        public Material TerrainMaterial;

        private GameObject _macroObj;
        private GameObject _padAObj;
        private GameObject _padBObj;
        private Material _detailMaterial;
        private int _builtSeed = int.MinValue;
        private double _builtPadBX = double.NaN;
        private double _builtPadBZ = double.NaN;

        private void Awake()
        {
            if (PhysicsBridge == null) PhysicsBridge = FindAnyObjectByType<RocketPhysicsBridge>();
            if (CameraFollow == null) CameraFollow = FindAnyObjectByType<RocketCameraFollow>();
        }

        private void OnEnable()
        {
            if (PhysicsBridge != null)
            {
                PhysicsBridge.OnMissionReset += HandleMissionReset;
            }
        }

        private void OnDisable()
        {
            if (PhysicsBridge != null)
            {
                PhysicsBridge.OnMissionReset -= HandleMissionReset;
            }
        }

        private void Start()
        {
            RebuildTerrainForActiveMission();
        }

        private void HandleMissionReset()
        {
            RebuildTerrainForActiveMission();
        }

        /// <summary>
        /// Перестраивает весь рельеф с цветами биомов под текущий MissionSeed и случайную цель Pad B.
        /// </summary>
        public void RebuildTerrainForActiveMission()
        {
            if (_builtSeed == RocketParameters.MissionSeed &&
                Math.Abs(_builtPadBX - RocketParameters.TargetPadX) < 0.1 &&
                Math.Abs(_builtPadBZ - RocketParameters.TargetPadZ) < 0.1 &&
                _macroObj != null)
            {
                AlignPadBObjects();
                return;
            }

            _builtSeed = RocketParameters.MissionSeed;
            _builtPadBX = RocketParameters.TargetPadX;
            _builtPadBZ = RocketParameters.TargetPadZ;

            EnsureTerrainMaterial();

            // 1. Макрорельеф всего района полёта (420 x 420 км с центром между A и B)
            Vector2 midXZ = new Vector2((float)(RocketParameters.TargetPadX * 0.5), (float)(RocketParameters.TargetPadZ * 0.5));
            if (TerrainMaterial != null)
            {
                if (TerrainMaterial.HasProperty("_CenterXZ"))
                    TerrainMaterial.SetVector("_CenterXZ", new Vector4(midXZ.x, midXZ.y, 0f, 0f));
                if (TerrainMaterial.HasProperty("_FadeStart"))
                    TerrainMaterial.SetFloat("_FadeStart", 155000f);
                if (TerrainMaterial.HasProperty("_FadeEnd"))
                    TerrainMaterial.SetFloat("_FadeEnd", 208000f);
            }

            BuildPatch(
                ref _macroObj, "Terrain_Macro_Biomes",
                centerX: midXZ.x, centerZ: midXZ.y,
                sizeX: 420000f, sizeZ: 420000f,
                resX: 160, resZ: 160,
                uvScale: 130f,
                yOffset: -1.6f,
                isMacroPatch: true,
                macroMidXZ: midXZ,
                mat: TerrainMaterial);

            // 2. Детальный участок вокруг стартового комплекса Pad A (4.2 x 4.2 км, шаг ~43.75 м)
            BuildPatch(
                ref _padAObj, "Terrain_Detail_PadA",
                centerX: 0f, centerZ: 0f,
                sizeX: 4200f, sizeZ: 4200f,
                resX: 96, resZ: 96,
                uvScale: 22f,
                yOffset: -0.18f,
                isMacroPatch: false,
                macroMidXZ: midXZ,
                mat: _detailMaterial);

            // 3. Детальный участок вокруг случайной целевой площадки Pad B (4.2 x 4.2 км, шаг ~43.75 м)
            BuildPatch(
                ref _padBObj, "Terrain_Detail_PadB",
                centerX: (float)RocketParameters.TargetPadX, centerZ: (float)RocketParameters.TargetPadZ,
                sizeX: 4200f, sizeZ: 4200f,
                resX: 96, resZ: 96,
                uvScale: 22f,
                yOffset: -0.18f,
                isMacroPatch: false,
                macroMidXZ: midXZ,
                mat: _detailMaterial);

            AlignPadBObjects();
        }

        private void AlignPadBObjects()
        {
            if (LandingComplexPadB == null)
            {
                GameObject padB = GameObject.Find("LandingComplex_PadB") ?? GameObject.Find("DroneShip_ASDS_BargeB");
                if (padB != null) LandingComplexPadB = padB.transform;
            }

            Vector3 padBPos = new Vector3((float)RocketParameters.TargetPadX, (float)RocketParameters.TargetPadY, (float)RocketParameters.TargetPadZ);
            if (LandingComplexPadB != null)
            {
                LandingComplexPadB.position = padBPos;
            }

            if (CameraFollow != null)
            {
                CameraFollow.BargeBPosition = padBPos + new Vector3(-75f, 16f, 85f);
            }
        }

        private void EnsureTerrainMaterial()
        {
            if (TerrainMaterial == null)
            {
                Shader shader = Shader.Find("VTVL/BiomeTerrainStandard") ?? Shader.Find("Standard");
                TerrainMaterial = new Material(shader);
                TerrainMaterial.name = "BiomeTerrain_Mat";
                var (albedo, normal) = ProceduralTextureGenerator.CreateTerrainDetailTextures();
                ProceduralTextureGenerator.ApplyPbrMaps(
                    TerrainMaterial, albedo, normal, null,
                    metallic: 0.04f, smoothness: 0.14f, bumpScale: 0.85f);
            }

            if (_detailMaterial == null)
            {
                _detailMaterial = new Material(TerrainMaterial);
                _detailMaterial.name = "BiomeTerrain_Detail_Mat";
                if (_detailMaterial.HasProperty("_FadeStart")) _detailMaterial.SetFloat("_FadeStart", 1e9f);
                if (_detailMaterial.HasProperty("_FadeEnd")) _detailMaterial.SetFloat("_FadeEnd", 2e9f);
            }
        }

        private void BuildPatch(
            ref GameObject holder, string patchName,
            float centerX, float centerZ,
            float sizeX, float sizeZ,
            int resX, int resZ,
            float uvScale, float yOffset,
            bool isMacroPatch, Vector2 macroMidXZ, Material mat)
        {
            if (holder == null)
            {
                Transform existing = transform.Find(patchName);
                if (existing != null) holder = existing.gameObject;
                else
                {
                    holder = new GameObject(patchName);
                    holder.transform.SetParent(transform, false);
                    holder.AddComponent<MeshFilter>();
                    holder.AddComponent<MeshRenderer>();
                }
            }

            holder.transform.localPosition = Vector3.zero;
            MeshRenderer mr = holder.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat != null ? mat : TerrainMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;

            MeshFilter mf = holder.GetComponent<MeshFilter>();
            Mesh mesh = mf.sharedMesh;
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = patchName + "_Mesh";
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mf.sharedMesh = mesh;
            }
            else
            {
                mesh.Clear();
            }

            int vCount = (resX + 1) * (resZ + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[resX * resZ * 6];

            float dx = sizeX / resX;
            float dz = sizeZ / resZ;
            float startX = centerX - sizeX * 0.5f;
            float startZ = centerZ - sizeZ * 0.5f;
            float eps = Mathf.Max(20f, dx * 0.25f);
            const double twoRe = 2.0 * 6371000.0;

            int idx = 0;
            for (int z = 0; z <= resZ; z++)
            {
                float wz = startZ + z * dz;
                for (int x = 0; x <= resX; x++)
                {
                    float wx = startX + x * dx;
                    double h = WorldTerrainModel.GetHeightAt(wx, wz);
                    double hx = WorldTerrainModel.GetHeightAt(wx + eps, wz);
                    double hz = WorldTerrainModel.GetHeightAt(wx, wz + eps);
                    double slope = Math.Sqrt((hx - h) * (hx - h) + (hz - h) * (hz - h)) / eps;

                    WorldTerrainModel.GetSmoothBiomeColorRGB(wx, wz, WorldTerrainModel.WorldSeed, h, slope, out float r, out float g, out float b);

                    float finalY = (float)h + yOffset;
                    if (isMacroPatch)
                    {
                        // Углубление макро-меша под детальными патчами Pad A и Pad B, чтобы склоны не протыкали плато и палубу
                        double distA = Math.Sqrt((double)wx * wx + (double)wz * wz);
                        double dBx = wx - RocketParameters.TargetPadX;
                        double dBz = wz - RocketParameters.TargetPadZ;
                        double distB = Math.Sqrt(dBx * dBx + dBz * dBz);
                        double minPadDist = Math.Min(distA, distB);
                        if (minPadDist < 3000.0)
                        {
                            float depressT = minPadDist <= 2200.0
                                ? 1.0f
                                : 1.0f - (float)((minPadDist - 2200.0) / 800.0);
                            float smoothDepress = depressT * depressT * (3f - 2f * depressT);
                            finalY -= 45f * smoothDepress;
                        }

                        // Сферическая кривизна планеты за пределами 12 км от обеих площадок
                        if (minPadDist > 12000.0)
                        {
                            double curveR = minPadDist - 12000.0;
                            finalY -= (float)((curveR * curveR) / twoRe);
                        }
                    }

                    verts[idx] = new Vector3(wx, finalY, wz);
                    uvs[idx] = new Vector2((float)x / resX * uvScale, (float)z / resZ * uvScale);
                    cols[idx] = new Color(r, g, b, 1f);
                    idx++;
                }
            }

            int tIdx = 0;
            for (int z = 0; z < resZ; z++)
            {
                for (int x = 0; x < resX; x++)
                {
                    int r0 = z * (resX + 1);
                    int r1 = (z + 1) * (resX + 1);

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
        }
    }
}
