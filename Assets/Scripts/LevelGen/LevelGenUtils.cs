using System.Collections.Generic;
using UnityEngine;

namespace OpenDroneSimulator.LevelGen
{
    /// <summary>
    /// Reusable level-generation utility functions.
    ///
    /// These helpers are intentionally stateless and static so that any
    /// current or future level generator can use them without inheritance.
    ///
    /// Contents
    /// --------
    ///   Materials   : CreateMaterial
    ///   Primitives  : SpawnBox, SpawnCylinder, SpawnSphere
    ///   Composites  : SpawnBuilding, SpawnCrate, SpawnContainer,
    ///                 SpawnFence, SpawnBarrierPole
    ///   Scatter     : ScatterObjects, GridObjects
    ///   Environment : CreateGround, SetupDirectionalLight
    /// </summary>
    public static class LevelGenUtils
    {
        // ─────────────────────────────────────────────────────────────────────
        // Materials
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Creates a new Standard opaque material with the given albedo colour.
        /// Falls back to "Diffuse" if "Standard" is unavailable (e.g. URP project
        /// with no fallback — caller may replace with URP/Lit shader).
        /// </summary>
        public static Material CreateMaterial(Color color, string matName = "")
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            var mat = new Material(shader);
            mat.color = color;
            if (!string.IsNullOrEmpty(matName)) mat.name = matName;
            return mat;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Primitive spawners
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Creates a cube with the given world position and scale.</summary>
        public static GameObject SpawnBox(
            Vector3 position, Vector3 size, Material material,
            string goName = "Box", Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = goName;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = size;
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// Creates a Y-axis-aligned cylinder.
        /// Unity's cylinder primitive has radius = localScale.x and height = 2 * localScale.y.
        /// </summary>
        public static GameObject SpawnCylinder(
            Vector3 position, float radius, float height, Material material,
            string goName = "Cylinder", Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = goName;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Creates a sphere with the given radius.</summary>
        public static GameObject SpawnSphere(
            Vector3 position, float radius, Material material,
            string goName = "Sphere", Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = goName;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * radius * 2f;
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Composite structures
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Spawns a multi-storey building made from a solid box with a flat roof cap.
        /// </summary>
        /// <param name="basePosition">World position of the building's base centre.</param>
        /// <param name="footprint">Width (X) and depth (Z) in metres.</param>
        /// <param name="floors">Number of floors.</param>
        /// <param name="floorHeight">Height per floor in metres.</param>
        public static GameObject SpawnBuilding(
            Vector3 basePosition, Vector2 footprint, int floors, float floorHeight,
            Material wallMaterial, Material roofMaterial,
            string goName = "Building", Transform parent = null)
        {
            var root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.position = Vector3.zero;

            float totalHeight = floors * floorHeight;

            // Main structural block
            var body = SpawnBox(
                basePosition + Vector3.up * (totalHeight * 0.5f),
                new Vector3(footprint.x, totalHeight, footprint.y),
                wallMaterial, "Body", root.transform);
            body.transform.SetParent(root.transform, true);

            // Flat roof cap (slightly overhangs walls)
            float roofThick = 0.3f;
            var roof = SpawnBox(
                basePosition + Vector3.up * (totalHeight + roofThick * 0.5f),
                new Vector3(footprint.x + 0.2f, roofThick, footprint.y + 0.2f),
                roofMaterial, "Roof", root.transform);
            roof.transform.SetParent(root.transform, true);

            return root;
        }

        /// <summary>
        /// Spawns a cubic crate sitting on the ground at the given position.
        /// </summary>
        public static GameObject SpawnCrate(
            Vector3 groundPosition, float size, Material material,
            float yRotation = 0f, string goName = "Crate", Transform parent = null)
        {
            var go = SpawnBox(
                groundPosition + Vector3.up * size * 0.5f,
                Vector3.one * size,
                material, goName, parent);
            go.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);
            return go;
        }

        /// <summary>
        /// Spawns a shipping container — an elongated box with a slightly darker cap.
        /// Standard container: 6 m long, 2.4 m wide, 2.6 m tall.
        /// </summary>
        public static GameObject SpawnContainer(
            Vector3 groundPosition, float yRotation,
            Material bodyMaterial, Material capMaterial,
            string goName = "Container", Transform parent = null)
        {
            const float len = 6f;
            const float wid = 2.4f;
            const float ht  = 2.6f;

            var root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.position = groundPosition;
            root.transform.rotation = Quaternion.Euler(0f, yRotation, 0f);

            // Body
            SpawnBox(
                groundPosition + Vector3.up * (ht * 0.5f),
                new Vector3(wid, ht, len),
                bodyMaterial, "Body", root.transform);

            // End caps (door end)
            SpawnBox(
                groundPosition + Vector3.up * (ht * 0.5f) + root.transform.forward * (len * 0.5f + 0.05f),
                new Vector3(wid, ht, 0.1f),
                capMaterial, "DoorCap", root.transform);

            return root;
        }

        /// <summary>
        /// Spawns a straight fence segment composed of posts and horizontal rails.
        /// </summary>
        /// <param name="start">World start position (on ground).</param>
        /// <param name="end">World end position (on ground).</param>
        /// <param name="postMat">Material for vertical posts.</param>
        /// <param name="railMat">Material for horizontal rails.</param>
        public static GameObject SpawnFenceSegment(
            Vector3 start, Vector3 end,
            Material postMat, Material railMat,
            string goName = "Fence", Transform parent = null)
        {
            var root = new GameObject(goName);
            root.transform.SetParent(parent, false);

            Vector3 dir    = end - start;
            float   length = dir.magnitude;
            int     posts  = Mathf.Max(2, Mathf.RoundToInt(length / 2f) + 1);

            // Posts
            for (int i = 0; i < posts; i++)
            {
                float t = posts > 1 ? (float)i / (posts - 1) : 0f;
                Vector3 pos = Vector3.Lerp(start, end, t) + Vector3.up * 0.75f;
                SpawnBox(pos, new Vector3(0.1f, 1.5f, 0.1f), postMat,
                         "Post_" + i, root.transform);
            }

            // Two horizontal rails
            Vector3 mid = (start + end) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            foreach (float railY in new[] { 0.5f, 1.1f })
            {
                var rail = SpawnBox(
                    mid + Vector3.up * railY,
                    new Vector3(0.08f, 0.08f, length),
                    railMat, "Rail", root.transform);
                rail.transform.rotation = rot;
            }

            return root;
        }

        /// <summary>
        /// Spawns a single vertical barrier pole / bollard.
        /// </summary>
        public static GameObject SpawnBollard(
            Vector3 groundPosition, Material material,
            string goName = "Bollard", Transform parent = null)
        {
            return SpawnCylinder(
                groundPosition + Vector3.up * 0.5f,
                0.1f, 1.0f, material, goName, parent);
        }

        // ─────────────────────────────────────────────────────────────────────
        // Scatter helpers
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Spawns <paramref name="count"/> copies of prefab-like objects by calling
        /// <paramref name="spawnFunc"/> at random positions within a rectangular area.
        /// </summary>
        /// <param name="areaCenter">XZ centre of the scatter area.</param>
        /// <param name="areaSize">XZ half-extents of the scatter area.</param>
        /// <param name="count">Number of objects to spawn.</param>
        /// <param name="spawnFunc">
        ///   Delegate that spawns one object given a world position and returns
        ///   the created GameObject.
        /// </param>
        /// <param name="rng">Random instance for reproducible results.</param>
        public static List<GameObject> ScatterObjects(
            Vector3 areaCenter, Vector2 areaSize, int count,
            System.Func<Vector3, GameObject> spawnFunc,
            System.Random rng = null)
        {
            rng = rng ?? new System.Random();
            var results = new List<GameObject>(count);
            for (int i = 0; i < count; i++)
            {
                float x = areaCenter.x + (float)(rng.NextDouble() * 2.0 - 1.0) * areaSize.x;
                float z = areaCenter.z + (float)(rng.NextDouble() * 2.0 - 1.0) * areaSize.y;
                results.Add(spawnFunc(new Vector3(x, areaCenter.y, z)));
            }
            return results;
        }

        /// <summary>
        /// Spawns objects on a regular grid, optionally with random position jitter.
        /// </summary>
        public static List<GameObject> GridObjects(
            Vector3 origin, int countX, int countZ,
            float spacingX, float spacingZ,
            System.Func<Vector3, int, int, GameObject> spawnFunc,
            float jitter = 0f, System.Random rng = null)
        {
            rng = rng ?? new System.Random();
            var results = new List<GameObject>(countX * countZ);
            for (int ix = 0; ix < countX; ix++)
            {
                for (int iz = 0; iz < countZ; iz++)
                {
                    float jx = jitter > 0f ? (float)(rng.NextDouble() * 2.0 - 1.0) * jitter : 0f;
                    float jz = jitter > 0f ? (float)(rng.NextDouble() * 2.0 - 1.0) * jitter : 0f;
                    Vector3 pos = origin
                        + new Vector3(ix * spacingX + jx, 0f, iz * spacingZ + jz);
                    var go = spawnFunc(pos, ix, iz);
                    if (go != null) results.Add(go);
                }
            }
            return results;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Environment helpers
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>Creates a large flat ground plane centred at the origin.</summary>
        public static GameObject CreateGround(float size, Material material,
                                              string goName = "Ground")
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = goName;
            // Plane primitive is 10 x 10 units by default
            go.transform.localScale = Vector3.one * (size / 10f);
            go.transform.position   = Vector3.zero;
            if (material != null)
                go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// Creates (or updates) the scene's directional light with the given settings.
        /// </summary>
        public static Light SetupDirectionalLight(
            Color color, float intensity = 1f,
            Vector3? eulerAngles = null)
        {
            var go = new GameObject("DirectionalLight");
            go.transform.eulerAngles = eulerAngles ?? new Vector3(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type      = LightType.Directional;
            light.color     = color;
            light.intensity = intensity;
            light.shadows   = LightShadows.Soft;
            return light;
        }

        /// <summary>
        /// Sets the scene ambient colour and fog.
        /// </summary>
        public static void SetupAmbient(Color skyColor, Color fogColor,
                                        float fogDensity = 0.01f)
        {
            RenderSettings.ambientMode    = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight   = skyColor;
            RenderSettings.fog            = true;
            RenderSettings.fogColor       = fogColor;
            RenderSettings.fogMode        = FogMode.ExponentialSquared;
            RenderSettings.fogDensity     = fogDensity;
        }

        // ─────────────────────────────────────────────────────────────────────
        // Camera helper
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Creates a camera that follows the given target transform (simple chase cam).
        /// Attach <see cref="ChaseCameraController"/> for runtime follow behaviour.
        /// </summary>
        public static Camera CreateChaseCamera(Transform target,
                                               Vector3 offset,
                                               string goName = "DroneCamera")
        {
            var go  = new GameObject(goName);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.1f;

            var follow = go.AddComponent<ChaseCameraController>();
            follow.Target = target;
            follow.Offset = offset;

            return cam;
        }
    }
}
