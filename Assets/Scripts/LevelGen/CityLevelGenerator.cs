using System;
using UnityEngine;

namespace OpenDroneSimulator.LevelGen
{
    /// <summary>
    /// Procedural city-level generator.
    ///
    /// Attach this MonoBehaviour to any GameObject in an empty scene and press
    /// Play — the entire level will be built at runtime from Unity primitives:
    ///
    ///   • Ground plane with road grid
    ///   • City blocks of varied-height buildings
    ///   • Warehouse district (large flat buildings + shipping containers)
    ///   • Crates scattered in open areas
    ///   • Street bollards along roads
    ///   • Perimeter fence
    ///   • Drone spawn point (drone built by DroneBuilder)
    ///   • Chase camera
    ///   • Directional sun light + ambient/fog
    ///
    /// Inspector knobs let you tweak the seed and density without touching code.
    /// </summary>
    public class CityLevelGenerator : MonoBehaviour
    {
        // ─────────────────────────────────────────────────────────────────────
        // Inspector settings
        // ─────────────────────────────────────────────────────────────────────

        [Header("World")]
        [Tooltip("Side length of the square play area in metres.")]
        [SerializeField] private float worldSize = 200f;

        [Tooltip("Random seed — change to get different city layouts.")]
        [SerializeField] private int seed = 42;

        [Header("City Blocks")]
        [SerializeField] private int cityBlockColumns = 4;
        [SerializeField] private int cityBlockRows    = 4;
        [Tooltip("Min/max floors per building.")]
        [SerializeField] private Vector2Int floorRange = new Vector2Int(3, 12);
        [Tooltip("Min/max footprint side length in metres.")]
        [SerializeField] private Vector2 footprintRange = new Vector2(6f, 16f);
        [Tooltip("Buildings per city block.")]
        [SerializeField] private int buildingsPerBlock = 5;

        [Header("Props")]
        [SerializeField] private int crateCount     = 40;
        [SerializeField] private int containerCount = 12;
        [SerializeField] private int bollardCount   = 60;

        [Header("Drone")]
        [Tooltip("Drone spawn position relative to world centre.")]
        [SerializeField] private Vector3 droneSpawnOffset = new Vector3(0f, 2f, 0f);

        [Header("Camera")]
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 1.5f, -3f);

        // ─────────────────────────────────────────────────────────────────────
        // Colour palette
        // ─────────────────────────────────────────────────────────────────────

        private Material _matGround;
        private Material _matRoad;
        private Material _matWallA;
        private Material _matWallB;
        private Material _matWallC;
        private Material _matRoof;
        private Material _matWarehouse;
        private Material _matWarehouseRoof;
        private Material _matCrate;
        private Material _matContainer;
        private Material _matContainerCap;
        private Material _matFencePost;
        private Material _matFenceRail;
        private Material _matBollard;

        // ─────────────────────────────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────────────────────────────

        private void Start()
        {
            Generate();
        }

        // ─────────────────────────────────────────────────────────────────────
        // Public entry point (callable from Editor tools too)
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Generates the entire level. Safe to call multiple times (clears first).</summary>
        public void Generate()
        {
            ClearChildren();
            CreateMaterials();

            var rng = new Random(seed);

            GenerateEnvironment();
            GenerateGround();
            GenerateCityBlocks(rng);
            GenerateWarehouseDistrict(rng);
            GenerateCrates(rng);
            GenerateContainers(rng);
            GenerateBollards(rng);
            GeneratePerimeterFence();
            SpawnDroneAndCamera();
        }

        // ─────────────────────────────────────────────────────────────────────
        // Generation steps
        // ─────────────────────────────────────────────────────────────────────

        private void GenerateEnvironment()
        {
            LevelGenUtils.SetupAmbient(
                new Color(0.55f, 0.62f, 0.75f),  // cool sky ambient
                new Color(0.60f, 0.65f, 0.70f),  // matching fog
                0.005f);
            LevelGenUtils.SetupDirectionalLight(
                new Color(1.0f, 0.95f, 0.85f),   // warm sun
                1.2f,
                new Vector3(52f, -25f, 0f));
        }

        private void GenerateGround()
        {
            // Main ground
            var ground = LevelGenUtils.CreateGround(worldSize, _matGround, "Ground");
            ground.transform.SetParent(transform);

            // Road grid — thin flat boxes on top of the ground
            float roadWidth  = 8f;
            float half       = worldSize * 0.5f;
            int   roadCount  = cityBlockColumns + 1; // roads = blocks + 1

            float blockWidth  = (worldSize - roadWidth * (cityBlockColumns + 1)) / cityBlockColumns;
            float blockDepth  = (worldSize - roadWidth * (cityBlockRows    + 1)) / cityBlockRows;

            var roadParent = new GameObject("Roads");
            roadParent.transform.SetParent(transform);

            for (int i = 0; i <= cityBlockColumns; i++)
            {
                float x = -half + roadWidth * i + blockWidth * i + roadWidth * 0.5f;
                LevelGenUtils.SpawnBox(
                    new Vector3(x, 0.01f, 0f),
                    new Vector3(roadWidth, 0.02f, worldSize),
                    _matRoad, "Road_V_" + i, roadParent.transform);
            }
            for (int j = 0; j <= cityBlockRows; j++)
            {
                float z = -half + roadWidth * j + blockDepth * j + roadWidth * 0.5f;
                LevelGenUtils.SpawnBox(
                    new Vector3(0f, 0.01f, z),
                    new Vector3(worldSize, 0.02f, roadWidth),
                    _matRoad, "Road_H_" + j, roadParent.transform);
            }
        }

        private void GenerateCityBlocks(Random rng)
        {
            float half       = worldSize * 0.5f;
            float roadWidth  = 8f;
            float blockWidth = (worldSize - roadWidth * (cityBlockColumns + 1)) / cityBlockColumns;
            float blockDepth = (worldSize - roadWidth * (cityBlockRows    + 1)) / cityBlockRows;

            var cityParent = new GameObject("CityBlocks");
            cityParent.transform.SetParent(transform);

            // City occupies 3 of the 4 blocks (one quadrant is warehouse district)
            for (int col = 0; col < cityBlockColumns; col++)
            {
                for (int row = 0; row < cityBlockRows; row++)
                {
                    // Reserve top-right quadrant for warehouse
                    if (col >= cityBlockColumns / 2 && row >= cityBlockRows / 2)
                        continue;

                    float blockCentreX = -half + roadWidth * (col + 1) + blockWidth * col + blockWidth * 0.5f;
                    float blockCentreZ = -half + roadWidth * (row + 1) + blockDepth * row + blockDepth * 0.5f;
                    Vector2 blockArea  = new Vector2(blockWidth * 0.45f, blockDepth * 0.45f);

                    for (int b = 0; b < buildingsPerBlock; b++)
                    {
                        float bx = blockCentreX + (float)(rng.NextDouble() * 2.0 - 1.0) * blockArea.x;
                        float bz = blockCentreZ + (float)(rng.NextDouble() * 2.0 - 1.0) * blockArea.y;

                        float fpW    = Lerp(footprintRange.x, footprintRange.y, (float)rng.NextDouble());
                        float fpD    = Lerp(footprintRange.x, footprintRange.y, (float)rng.NextDouble());
                        int   floors = rng.Next(floorRange.x, floorRange.y + 1);
                        float floorH = 3.0f;

                        Material wall = PickRandom(rng, _matWallA, _matWallB, _matWallC);

                        LevelGenUtils.SpawnBuilding(
                            new Vector3(bx, 0f, bz),
                            new Vector2(fpW, fpD),
                            floors, floorH,
                            wall, _matRoof,
                            $"Building_{col}_{row}_{b}",
                            cityParent.transform);
                    }
                }
            }
        }

        private void GenerateWarehouseDistrict(Random rng)
        {
            float half      = worldSize * 0.5f;
            float roadWidth = 8f;
            float bw        = (worldSize - roadWidth * (cityBlockColumns + 1)) / cityBlockColumns;
            float bd        = (worldSize - roadWidth * (cityBlockRows    + 1)) / cityBlockRows;
            float col       = cityBlockColumns / 2f;
            float row       = cityBlockRows    / 2f;

            float centreX = -half + roadWidth * (col + 1) + bw * col + bw * (cityBlockColumns - col) * 0.5f;
            float centreZ = -half + roadWidth * (row + 1) + bd * row + bd * (cityBlockRows    - row) * 0.5f;

            var whParent = new GameObject("WarehouseDistrict");
            whParent.transform.SetParent(transform);

            // Large warehouse sheds
            int warehouses = 4;
            for (int w = 0; w < warehouses; w++)
            {
                float wx = centreX + (float)(rng.NextDouble() * 2.0 - 1.0) * 25f;
                float wz = centreZ + (float)(rng.NextDouble() * 2.0 - 1.0) * 25f;
                float fpW = Lerp(20f, 35f, (float)rng.NextDouble());
                float fpD = Lerp(12f, 20f, (float)rng.NextDouble());
                float ht  = Lerp(5f,  9f,  (float)rng.NextDouble());
                int   fl  = Mathf.RoundToInt(ht / 4f);

                LevelGenUtils.SpawnBuilding(
                    new Vector3(wx, 0f, wz),
                    new Vector2(fpW, fpD),
                    Mathf.Max(1, fl), 4f,
                    _matWarehouse, _matWarehouseRoof,
                    "Warehouse_" + w, whParent.transform);
            }
        }

        private void GenerateCrates(Random rng)
        {
            float half  = worldSize * 0.5f * 0.85f;
            var parent = new GameObject("Crates");
            parent.transform.SetParent(transform);

            LevelGenUtils.ScatterObjects(
                Vector3.zero, new Vector2(half, half), crateCount,
                pos =>
                {
                    float size = Lerp(0.5f, 1.2f, (float)rng.NextDouble());
                    float rot  = (float)rng.NextDouble() * 360f;
                    return LevelGenUtils.SpawnCrate(
                        pos, size, _matCrate, rot, "Crate", parent.transform);
                }, rng);
        }

        private void GenerateContainers(Random rng)
        {
            float half  = worldSize * 0.5f * 0.85f;
            var parent = new GameObject("Containers");
            parent.transform.SetParent(transform);

            LevelGenUtils.ScatterObjects(
                Vector3.zero, new Vector2(half, half), containerCount,
                pos =>
                {
                    float rot = Mathf.Round((float)rng.NextDouble() * 4f) * 90f;
                    return LevelGenUtils.SpawnContainer(
                        pos, rot, _matContainer, _matContainerCap,
                        "Container", parent.transform);
                }, rng);
        }

        private void GenerateBollards(Random rng)
        {
            float half  = worldSize * 0.5f * 0.9f;
            var parent = new GameObject("Bollards");
            parent.transform.SetParent(transform);

            LevelGenUtils.ScatterObjects(
                Vector3.zero, new Vector2(half, half), bollardCount,
                pos => LevelGenUtils.SpawnBollard(pos, _matBollard, "Bollard", parent.transform),
                rng);
        }

        private void GeneratePerimeterFence()
        {
            float half   = worldSize * 0.5f;
            float margin = 2f;
            float h      = half - margin;

            var parent = new GameObject("PerimeterFence");
            parent.transform.SetParent(transform);

            // Four sides
            LevelGenUtils.SpawnFenceSegment(
                new Vector3(-h, 0f, -h), new Vector3( h, 0f, -h),
                _matFencePost, _matFenceRail, "Fence_S", parent.transform);
            LevelGenUtils.SpawnFenceSegment(
                new Vector3( h, 0f, -h), new Vector3( h, 0f,  h),
                _matFencePost, _matFenceRail, "Fence_E", parent.transform);
            LevelGenUtils.SpawnFenceSegment(
                new Vector3( h, 0f,  h), new Vector3(-h, 0f,  h),
                _matFencePost, _matFenceRail, "Fence_N", parent.transform);
            LevelGenUtils.SpawnFenceSegment(
                new Vector3(-h, 0f,  h), new Vector3(-h, 0f, -h),
                _matFencePost, _matFenceRail, "Fence_W", parent.transform);
        }

        private void SpawnDroneAndCamera()
        {
            // Build drone
            var drone = DroneBuilder.Build(droneSpawnOffset);
            drone.transform.SetParent(transform);

            // Chase camera
            LevelGenUtils.CreateChaseCamera(drone.transform, cameraOffset, "DroneCamera");
        }

        // ─────────────────────────────────────────────────────────────────────
        // Material palette
        // ─────────────────────────────────────────────────────────────────────

        private void CreateMaterials()
        {
            _matGround        = LevelGenUtils.CreateMaterial(new Color(0.25f, 0.30f, 0.22f), "Mat_Ground");
            _matRoad          = LevelGenUtils.CreateMaterial(new Color(0.22f, 0.22f, 0.22f), "Mat_Road");
            _matWallA         = LevelGenUtils.CreateMaterial(new Color(0.76f, 0.72f, 0.65f), "Mat_WallA");
            _matWallB         = LevelGenUtils.CreateMaterial(new Color(0.55f, 0.62f, 0.70f), "Mat_WallB");
            _matWallC         = LevelGenUtils.CreateMaterial(new Color(0.80f, 0.55f, 0.40f), "Mat_WallC");
            _matRoof          = LevelGenUtils.CreateMaterial(new Color(0.35f, 0.35f, 0.35f), "Mat_Roof");
            _matWarehouse     = LevelGenUtils.CreateMaterial(new Color(0.65f, 0.58f, 0.45f), "Mat_Warehouse");
            _matWarehouseRoof = LevelGenUtils.CreateMaterial(new Color(0.40f, 0.55f, 0.40f), "Mat_WarehouseRoof");
            _matCrate         = LevelGenUtils.CreateMaterial(new Color(0.70f, 0.55f, 0.25f), "Mat_Crate");
            _matContainer     = LevelGenUtils.CreateMaterial(new Color(0.20f, 0.50f, 0.25f), "Mat_Container");
            _matContainerCap  = LevelGenUtils.CreateMaterial(new Color(0.15f, 0.15f, 0.15f), "Mat_ContainerCap");
            _matFencePost     = LevelGenUtils.CreateMaterial(new Color(0.60f, 0.60f, 0.60f), "Mat_FencePost");
            _matFenceRail     = LevelGenUtils.CreateMaterial(new Color(0.70f, 0.70f, 0.70f), "Mat_FenceRail");
            _matBollard       = LevelGenUtils.CreateMaterial(new Color(0.90f, 0.80f, 0.10f), "Mat_Bollard");
        }

        // ─────────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────────

        private void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyImmediate(transform.GetChild(i).gameObject);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static T PickRandom<T>(Random rng, params T[] items)
        {
            return items[rng.Next(items.Length)];
        }
    }
}
