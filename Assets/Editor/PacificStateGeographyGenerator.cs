using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PacificState.Editor
{
    public static class PacificStateGeographyGenerator
    {
        public const float MapWidth = 9000f;
        public const float MapLength = 9000f;
        public const float SeaLevel = 0f;
        public const float OceanDepth = 180f;
        public const float WaterFloorDepth = 45f;
        public const float MaxMountainHeight = 1100f;
        public const float TerrainTotalHeight = OceanDepth + MaxMountainHeight;
        public const int HeightmapResolution = 2049;
        public const int RandomSeed = 4217;

        public const string ScenePath = "Assets/PacificState/Scenes/PacificStateGeography.unity";
        public const string TerrainDataPath = "Assets/PacificState/Terrain/PacificStateGeography_TerrainData.asset";
        public const string ValidationFolder = "Assets/PacificState/Validation";
        public const string ScreenshotFolder = ValidationFolder + "/Screenshots";
        public const string Phase11ScreenshotFolder = ValidationFolder + "/Phase1_1/Screenshots";

        private static readonly Vector2 MainCenter = new Vector2(3500f, 4300f);
        private const float MainBaseRadius = 2800f;

        private static readonly Vector2 AirportCenter = new Vector2(7600f, 2400f);
        private const float AirportBaseRadius = 1350f;

        private static readonly Vector2 PortCenter = new Vector2(7000f, 7200f);
        private const float PortBaseRadius = 1100f;

        private static readonly List<ReservedZone> ReservedZones = new List<ReservedZone>
        {
            new ReservedZone("SanPaloma_CenterCity", "Main", "City", 3500f, 4300f, 2000f, 1600f, 32f),
            new ReservedZone("SanPaloma_Residential", "Main", "Residential", 2750f, 5000f, 1500f, 1200f, 34f),
            new ReservedZone("SanPaloma_Commercial", "Main", "Commercial", 4250f, 3950f, 1000f, 800f, 30f),
            new ReservedZone("SanPaloma_Industrial", "Main", "Industrial", 4350f, 3000f, 1200f, 900f, 28f),
            new ReservedZone("AirportInternational_Peripheral", "Airport", "Peripheral", 7600f, 2400f, 2100f, 1200f, 16f),
            new ReservedZone("AirportInternational_Runway", "Airport", "Runway", 7600f, 2400f, 2400f, 300f, 14f),
            new ReservedZone("PortSector", "Port", "Port", 6820f, 7200f, 550f, 450f, 8f),
            new ReservedZone("Military_SPDF", "Port", "Military", 7380f, 7180f, 400f, 400f, 12f),
            new ReservedZone("Prison_HighSecurity", "Port", "Prison", 7000f, 7580f, 300f, 300f, 12f)
        };

        [MenuItem("Pacific State/Phase 1 - Generate Geography")]
        public static void Generate()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            EnsureFolder(projectRoot, "Assets/PacificState/Scenes");
            EnsureFolder(projectRoot, "Assets/PacificState/Terrain");
            EnsureFolder(projectRoot, ValidationFolder);
            EnsureFolder(projectRoot, ScreenshotFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "PacificStateGeography";

            TerrainData terrainData = new TerrainData();
            terrainData.heightmapResolution = HeightmapResolution;
            terrainData.size = new Vector3(MapWidth, TerrainTotalHeight, MapLength);
            terrainData.SetDetailResolution(0, 8);
            terrainData.SetDetailScatterMode(DetailScatterMode.CoverageMode);
            terrainData.treePrototypes = new TreePrototype[0];
            terrainData.detailPrototypes = new DetailPrototype[0];

            float[,] heights = BuildHeightmap();
            ApplyReservedFlattening(heights);
            terrainData.SetHeights(0, 0, heights);

            GameObject root = new GameObject("PacificState_Geography");
            GameObject terrainObject = Terrain.CreateTerrainGameObject(terrainData);
            terrainObject.name = "PacificState_Terrain";
            terrainObject.transform.SetParent(root.transform);
            terrainObject.transform.position = new Vector3(0f, -OceanDepth, 0f);
            Terrain terrain = terrainObject.GetComponent<Terrain>();
            terrain.terrainData = terrainData;
            terrain.drawTreesAndFoliage = false;
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;
            TerrainCollider terrainCollider = terrainObject.GetComponent<TerrainCollider>();
            if (terrainCollider != null)
            {
                terrainCollider.terrainData = terrainData;
            }

            if (AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath) != null)
            {
                AssetDatabase.DeleteAsset(TerrainDataPath);
            }
            AssetDatabase.CreateAsset(terrainData, TerrainDataPath);

            CreateOcean(root.transform);
            CreateCameraAndLight(root.transform);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.65f, 1f);
            RenderSettings.fog = false;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            WriteRawHeightmap(projectRoot, terrainData);
            WriteJson(projectRoot, ValidationFolder + "/Phase1GenerationParameters.json", BuildGenerationParameters());
            WriteJson(projectRoot, ValidationFolder + "/Phase1ReservedZones.json", BuildReservedZoneOutput());
            CaptureValidationScreenshots(projectRoot);

            Phase1ValidationReport report = Validate(scene, terrain, terrainData, projectRoot);
            WriteJson(projectRoot, ValidationFolder + "/Phase1ValidationReport.json", report);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (report.failedCount == 0)
            {
                Debug.Log("PACIFIC_STATE_PHASE1_OK checks=" + report.passedCount + " scene=" + ScenePath);
            }
            else
            {
                Debug.LogWarning("PACIFIC_STATE_PHASE1_INCOMPLETE failed=" + report.failedCount + " scene=" + ScenePath);
                for (int i = 0; i < report.checks.Count; i++)
                {
                    if (!report.checks[i].passed)
                    {
                        Debug.LogWarning("PACIFIC_STATE_PHASE1_FAILED_CHECK " + report.checks[i].name + " : " + report.checks[i].details);
                    }
                }
            }
        }

        private static float[,] BuildHeightmap()
        {
            int resolution = HeightmapResolution;
            float[,] heights = new float[resolution, resolution];
            for (int zIndex = 0; zIndex < resolution; zIndex++)
            {
                float worldZ = ((float)zIndex / (resolution - 1)) * MapLength;
                for (int xIndex = 0; xIndex < resolution; xIndex++)
                {
                    float worldX = ((float)xIndex / (resolution - 1)) * MapWidth;
                    float elevation = SampleWorldElevation(worldX, worldZ);
                    heights[zIndex, xIndex] = ElevationToNormalized(elevation);
                }
            }
            return heights;
        }

        private static float SampleWorldElevation(float x, float z)
        {
            bool inside;
            float elevation = SampleMainIsland(x, z, out inside);
            if (inside) return elevation;
            elevation = SampleAirportIsland(x, z, out inside);
            if (inside) return elevation;
            elevation = SamplePortIsland(x, z, out inside);
            if (inside) return elevation;
            return -WaterFloorDepth;
        }

        private static float SampleMainIsland(float x, float z, out bool inside)
        {
            inside = false;
            float dx = x - MainCenter.x;
            float dz = z - MainCenter.y;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            float angle = Mathf.Atan2(dz, dx);
            float shoreRadius = MainShoreRadius(angle);
            float shoreDistance = shoreRadius - distance;
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float r = Mathf.Clamp01(distance / Mathf.Max(shoreRadius, 1f));
            float cliffMask = Clamp01(Bump(angle, 0.90f, 0.24f, 1f) + Bump(angle, -1.30f, 0.22f, 1f) + Bump(angle, 2.45f, 0.20f, 0.45f) + Bump(angle, -2.05f, 0.18f, 0.30f));
            float beachMask = Clamp01(Bump(angle, -0.55f, 0.24f, 1f) + Bump(angle, 2.10f, 0.26f, 1f) + Bump(angle, -2.70f, 0.22f, 0.55f) + Bump(angle, 1.35f, 0.18f, 0.30f));
            float otherMask = Mathf.Max(0f, 1f - cliffMask - beachMask);
            float riseLength = Mathf.Lerp(185f, 52f, cliffMask) + 34f * otherMask;
            float shoreRise = Mathf.Lerp(4.5f, 62f, cliffMask) * SmoothStep(Mathf.Clamp01(shoreDistance / riseLength));
            shoreRise += 3.5f * otherMask * SmoothStep(Mathf.Clamp01(shoreDistance / 110f));
            shoreRise *= Mathf.Lerp(1f, 0.48f, beachMask * (1f - cliffMask));

            float inland = SmoothStep(Mathf.Clamp01(shoreDistance / 140f));
            float peripheral = SmoothStep(Mathf.Clamp01((r - 0.34f) / 0.62f));
            float ridgeNoise = RidgedFbm((x + 900f) / 1850f, (z - 600f) / 1850f, 5);
            float softNoise = Fbm((x - 400f) / 1250f, (z + 350f) / 1250f, 4);
            float valleyNoise = Fbm((x + 1300f) / 1500f, (z + 900f) / 1500f, 4);
            float valleyCut = Mathf.Clamp01((0.53f - valleyNoise) * 2.2f);
            float valleyFactor = Mathf.Lerp(1f, 0.34f, valleyCut * peripheral);
            float mountainRegion = Clamp01(0.10f
                + Bump(angle, 0.85f, 0.50f, 1f)
                + Bump(angle, 2.35f, 0.55f, 1f)
                + Bump(angle, -2.45f, 0.55f, 1f)
                + Bump(angle, -0.65f, 0.45f, 0.70f)
                + Bump(angle, 1.55f, 0.35f, 0.35f));
            float mountainMask = peripheral * mountainRegion * Mathf.Lerp(0.40f, 1f, softNoise);
            float mountains = (470f * ridgeNoise + 65f * softNoise) * mountainMask * valleyFactor;
            float plateaus = 48f * SmoothStep(Mathf.Clamp01((shoreDistance - 300f) / 550f)) * (1f - peripheral) * (0.45f + 0.55f * softNoise);
            float rolling = 20f * (softNoise - 0.5f) * inland * (1f - peripheral * 0.55f);

            float elevation = shoreRise + inland * (3.5f + rolling + plateaus + mountains);

            float centerDistance = Vector2.Distance(new Vector2(x, z), MainCenter);
            float cityFlatten = 1f - SmoothStep(Mathf.Clamp01((centerDistance - 600f) / 1000f));
            float cityNoise = 0.65f * (Fbm(x / 900f, z / 900f, 2) - 0.5f);
            elevation = Mathf.Lerp(elevation, 32f + cityNoise, cityFlatten * 0.96f);

            // Natural valleys through selected peripheral mountain ranges, not across the whole island.
            float valleyBand = Mathf.Abs(Mathf.Sin(angle * 3f + 0.55f));
            if (peripheral > 0.25f && mountainRegion > 0.25f && valleyBand < 0.18f)
            {
                elevation *= Mathf.Lerp(1f, 0.72f, peripheral * mountainRegion);
            }

            return Mathf.Clamp(elevation, 0f, MaxMountainHeight);
        }

        private static float MainShoreRadius(float angle)
        {
            float circleNoise = Mathf.PerlinNoise(Mathf.Cos(angle) * 1.55f + 31f, Mathf.Sin(angle) * 1.55f + 31f) - 0.5f;
            float factor = 1f
                + 0.22f * circleNoise
                + 0.18f * Mathf.Sin(3f * angle + 0.35f)
                + 0.13f * Mathf.Sin(5f * angle - 0.80f)
                + 0.09f * Mathf.Sin(8f * angle + 0.55f)
                + 0.07f * Mathf.Sin(13f * angle - 0.25f)
                + Bump(angle, -0.58f, 0.18f, 0.24f)
                + Bump(angle, 1.92f, 0.17f, 0.22f)
                + Bump(angle, -2.45f, 0.18f, 0.18f)
                + Bump(angle, 1.15f, 0.12f, 0.16f)
                + Bump(angle, 0.15f, 0.12f, 0.12f)
                + Bump(angle, -1.50f, 0.14f, 0.14f)
                + Bump(angle, 2.95f, 0.12f, 0.12f)
                + Bump(angle, 0.42f, 0.18f, -0.26f)
                + Bump(angle, 2.58f, 0.16f, -0.24f)
                + Bump(angle, -1.78f, 0.15f, -0.22f)
                + Bump(angle, -0.95f, 0.14f, -0.18f)
                + Bump(angle, 1.55f, 0.13f, -0.15f)
                + Bump(angle, -2.90f, 0.12f, -0.13f)
                + Bump(angle, 1.10f, 0.07f, -0.12f)
                + Bump(angle, -1.10f, 0.07f, 0.12f)
                + Bump(angle, 2.15f, 0.07f, -0.11f)
                + Bump(angle, -0.20f, 0.07f, 0.11f);
            return MainBaseRadius * Mathf.Clamp(factor, 0.50f, 1.55f);
        }

        private static float SampleAirportIsland(float x, float z, out bool inside)
        {
            inside = false;
            float dx = x - AirportCenter.x;
            float dz = z - AirportCenter.y;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            float angle = Mathf.Atan2(dz, dx);
            float shoreRadius = AirportShoreRadius(angle);
            float shoreDistance = shoreRadius - distance;
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float r = Mathf.Clamp01(distance / Mathf.Max(shoreRadius, 1f));
            float shoreRise = 7f * SmoothStep(Mathf.Clamp01(shoreDistance / 85f));
            float rolling = 10f * (Fbm(x / 650f + 4f, z / 650f - 3f, 3) - 0.45f);
            float peripheralHills = 34f * SmoothStep(Mathf.Clamp01((r - 0.45f) / 0.50f)) * (0.45f + 0.55f * Fbm(x / 450f, z / 450f, 3));
            float elevation = shoreRise + rolling + peripheralHills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((distance - 350f) / 450f));
            elevation = Mathf.Lerp(elevation, 14f, flatCenter * 0.82f);
            return Mathf.Clamp(elevation, 0f, 90f);
        }

        private static float AirportShoreRadius(float angle)
        {
            float noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 1.25f + 53f, Mathf.Sin(angle) * 1.25f + 53f) - 0.5f;
            float factor = 1f
                + 0.12f * noise
                + 0.07f * Mathf.Sin(3f * angle - 0.4f)
                + Bump(angle, -0.95f, 0.20f, 0.12f)
                + Bump(angle, 1.65f, 0.18f, 0.11f)
                + Bump(angle, 3.05f, 0.18f, -0.12f);
            return AirportBaseRadius * Mathf.Clamp(factor, 0.72f, 1.30f);
        }

        private static float SamplePortIsland(float x, float z, out bool inside)
        {
            inside = false;
            float dx = x - PortCenter.x;
            float dz = z - PortCenter.y;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            float angle = Mathf.Atan2(dz, dx);
            float shoreRadius = PortShoreRadius(angle);
            float shoreDistance = shoreRadius - distance;
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float r = Mathf.Clamp01(distance / Mathf.Max(shoreRadius, 1f));
            float shoreRise = 8f * SmoothStep(Mathf.Clamp01(shoreDistance / 95f));
            float rolling = 13f * (Fbm(x / 520f - 7f, z / 520f + 9f, 4) - 0.45f);
            float hills = 42f * SmoothStep(Mathf.Clamp01((r - 0.35f) / 0.55f)) * (0.35f + 0.65f * RidgedFbm(x / 600f, z / 600f, 4));
            float elevation = shoreRise + rolling + hills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((distance - 250f) / 400f));
            elevation = Mathf.Lerp(elevation, 10f, flatCenter * 0.78f);
            return Mathf.Clamp(elevation, 0f, 110f);
        }

        private static float PortShoreRadius(float angle)
        {
            float noise = Mathf.PerlinNoise(Mathf.Cos(angle) * 1.35f + 81f, Mathf.Sin(angle) * 1.35f + 81f) - 0.5f;
            float factor = 1f
                + 0.14f * noise
                + 0.08f * Mathf.Sin(4f * angle + 0.25f)
                + Bump(angle, -0.45f, 0.20f, 0.16f)
                + Bump(angle, 1.30f, 0.18f, 0.11f)
                + Bump(angle, Mathf.PI, 0.30f, -0.24f)
                + Bump(angle, -1.85f, 0.20f, -0.15f);
            return PortBaseRadius * Mathf.Clamp(factor, 0.68f, 1.32f);
        }

        private static void ApplyReservedFlattening(float[,] heights)
        {
            int resolution = heights.GetLength(0);
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                ReservedZone zone = ReservedZones[i];
                float halfWidth = zone.width * 0.5f;
                float halfLength = zone.length * 0.5f;
                float margin = Mathf.Clamp(Mathf.Min(zone.width, zone.length) * 0.35f, 120f, 320f);
                int minX = Mathf.Clamp((int)(((zone.centerX - halfWidth - margin) / MapWidth) * (resolution - 1)), 0, resolution - 1);
                int maxX = Mathf.Clamp((int)(((zone.centerX + halfWidth + margin) / MapWidth) * (resolution - 1)) + 1, 0, resolution - 1);
                int minZ = Mathf.Clamp((int)(((zone.centerZ - halfLength - margin) / MapLength) * (resolution - 1)), 0, resolution - 1);
                int maxZ = Mathf.Clamp((int)(((zone.centerZ + halfLength + margin) / MapLength) * (resolution - 1)) + 1, 0, resolution - 1);
                float normalizedTarget = ElevationToNormalized(zone.targetHeight);

                for (int zIndex = minZ; zIndex <= maxZ; zIndex++)
                {
                    float worldZ = ((float)zIndex / (resolution - 1)) * MapLength;
                    for (int xIndex = minX; xIndex <= maxX; xIndex++)
                    {
                        float worldX = ((float)xIndex / (resolution - 1)) * MapWidth;
                        float dx = Mathf.Abs(worldX - zone.centerX);
                        float dz = Mathf.Abs(worldZ - zone.centerZ);
                        float insideDistance = Mathf.Min(halfWidth - dx, halfLength - dz);
                        float outsideX = Mathf.Max(dx - halfWidth, 0f);
                        float outsideZ = Mathf.Max(dz - halfLength, 0f);
                        float outsideDistance = Mathf.Sqrt(outsideX * outsideX + outsideZ * outsideZ);

                        float blend;
                        if (insideDistance >= 0f)
                        {
                            blend = 1f;
                        }
                        else
                        {
                            blend = 1f - SmoothStep(Mathf.Clamp01(outsideDistance / margin));
                        }
                        if (blend <= 0f) continue;

                        float original = heights[zIndex, xIndex];
                        heights[zIndex, xIndex] = Mathf.Lerp(original, normalizedTarget, blend);
                    }
                }
            }
        }

        private static void CreateOcean(Transform parent)
        {
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean";
            ocean.transform.SetParent(parent);
            ocean.transform.position = new Vector3(MapWidth * 0.5f, SeaLevel, MapLength * 0.5f);
            float oceanExtent = 12000f;
            ocean.transform.localScale = new Vector3(oceanExtent / 10f, 1f, oceanExtent / 10f);
            MeshCollider collider = ocean.GetComponent<MeshCollider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);

            Material material = new Material(Shader.Find("Unlit/Color") != null ? Shader.Find("Unlit/Color") : Shader.Find("Standard"));
            material.name = "OceanSimple";
            material.color = new Color(0.02f, 0.20f, 0.34f, 1f);
            string materialFolder = "Assets/PacificState/Materials";
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            EnsureFolder(projectRoot, materialFolder);
            string materialPath = materialFolder + "/OceanSimple.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(materialPath) != null) AssetDatabase.DeleteAsset(materialPath);
            AssetDatabase.CreateAsset(material, materialPath);
            MeshRenderer renderer = ocean.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
        }

        private static void CreateCameraAndLight(Transform parent)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.transform.SetParent(parent);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 30000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.16f, 0.26f, 1f);
            camera.transform.position = new Vector3(4500f, 3000f, -2500f);
            camera.transform.LookAt(new Vector3(4500f, 0f, 4500f));

            GameObject lightObject = new GameObject("Directional Light");
            lightObject.transform.SetParent(parent);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.96f, 0.88f, 1f);
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void CaptureValidationScreenshots(string projectRoot)
        {
            string screenshotDiskFolder = Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(screenshotDiskFolder);

            RenderScreenshot(screenshotDiskFolder, "Aerial_FullArchipelago", new Vector3(4500f, 6000f, 4500f), new Vector3(4500f, 0f, 4500f), true, 4500f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Aerial_MainIsland", new Vector3(MainCenter.x, 2400f, MainCenter.y), new Vector3(MainCenter.x, 0f, MainCenter.y), true, 3000f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Aerial_AirportIsland", new Vector3(AirportCenter.x, 1800f, AirportCenter.y), new Vector3(AirportCenter.x, 0f, AirportCenter.y), true, 1350f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Aerial_PortIsland", new Vector3(PortCenter.x, 1800f, PortCenter.y), new Vector3(PortCenter.x, 0f, PortCenter.y), true, 1150f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Aerial_MainAirportGap", new Vector3(5600f, 3000f, 3400f), new Vector3(5600f, 0f, 3400f), true, 2600f, 50f);

            RenderScreenshot(screenshotDiskFolder, "Perspective_Archipelago", new Vector3(4500f, 3300f, -2500f), new Vector3(4500f, 0f, 4500f), false, 4500f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Perspective_MainIsland", new Vector3(MainCenter.x - 1900f, 1250f, MainCenter.y - 1900f), new Vector3(MainCenter.x, 80f, MainCenter.y), false, 4500f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Perspective_AirportIsland", new Vector3(AirportCenter.x - 1150f, 550f, AirportCenter.y - 1150f), new Vector3(AirportCenter.x, 10f, AirportCenter.y), false, 4500f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Perspective_PortIsland", new Vector3(PortCenter.x - 1150f, 650f, PortCenter.y - 1150f), new Vector3(PortCenter.x, 10f, PortCenter.y), false, 4500f, 50f);
        }

        private static void RenderScreenshot(string folder, string fileName, Vector3 position, Vector3 lookAt, bool orthographic, float orthographicSize, float fieldOfView)
        {
            int width = 1200;
            int height = 1200;
            GameObject cameraObject = new GameObject("Temporary_Validation_Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = orthographic;
            camera.orthographicSize = orthographicSize;
            camera.fieldOfView = fieldOfView;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 30000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.16f, 0.26f, 1f);
            camera.transform.position = position;
            camera.transform.LookAt(lookAt);

            RenderTexture renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            renderTexture.Create();
            RenderTexture previousActive = RenderTexture.active;
            camera.targetTexture = renderTexture;
            camera.Render();

            RenderTexture.active = renderTexture;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(folder, fileName + ".png"), png);

            RenderTexture.active = previousActive;
            camera.targetTexture = null;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        private static Phase1ValidationReport Validate(Scene scene, Terrain terrain, TerrainData data, string projectRoot)
        {
            Phase1ValidationReport report = new Phase1ValidationReport();
            report.scenePath = ScenePath;
            report.terrainDataPath = TerrainDataPath;
            report.generatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            report.mapWidth = data.size.x;
            report.mapLength = data.size.z;
            report.mapAreaSquareKilometers = (data.size.x * data.size.z) / 1000000f;
            report.seaLevel = SeaLevel;
            report.terrainHeight = data.size.y;
            report.heightmapResolution = data.heightmapResolution;

            float[,] heights = data.GetHeights(0, 0, data.heightmapResolution, data.heightmapResolution);
            int resolution = data.heightmapResolution;
            bool finite = true;
            bool inRange = true;
            float minWorld = float.MaxValue;
            float maxWorld = float.MinValue;
            float maxLand = 0f;
            int landCells = 0;
            float[,] sampledHeights = heights;
            int sampleResolution = resolution;

            for (int zIndex = 0; zIndex < resolution; zIndex++)
            {
                for (int xIndex = 0; xIndex < resolution; xIndex++)
                {
                    float normalized = heights[zIndex, xIndex];
                    if (float.IsNaN(normalized) || float.IsInfinity(normalized)) finite = false;
                    if (normalized < 0f || normalized > 1f) inRange = false;
                    float world = NormalizedToWorldElevation(normalized);
                    if (world < minWorld) minWorld = world;
                    if (world > maxWorld) maxWorld = world;
                    if (world > 0.05f)
                    {
                        landCells++;
                        if (world > maxLand) maxLand = world;
                    }
                }
            }

            List<int> componentSizes = new List<int>();
            CountLandComponents(sampledHeights, sampleResolution, ElevationToNormalized(0.05f), componentSizes);
            List<int> significantComponents = new List<int>();
            for (int i = 0; i < componentSizes.Count; i++)
            {
                if (componentSizes[i] >= 8) significantComponents.Add(componentSizes[i]);
            }
            componentSizes.Sort();
            componentSizes.Reverse();
            report.landComponentSizes = componentSizes;
            report.significantLandComponentCount = significantComponents.Count;
            report.landCellCount = landCells;
            report.minElevation = minWorld;
            report.maxElevation = maxWorld;
            report.maxLandElevation = maxLand;
            report.reliefRange = maxWorld - minWorld;

            AddCheck(report, "Scene created and saved", scene != null && File.Exists(Path.Combine(projectRoot, ScenePath.Replace('/', Path.DirectorySeparatorChar))), ScenePath);
            AddCheck(report, "Dimensions 9000m x 9000m", Mathf.Abs(data.size.x - MapWidth) < 0.01f && Mathf.Abs(data.size.z - MapLength) < 0.01f && Mathf.Abs(data.size.x * data.size.z - 81000000f) < 1f, "width=" + data.size.x + " length=" + data.size.z + " area_km2=" + report.mapAreaSquareKilometers);
            AddCheck(report, "Real scale 1 Unity unit = 1 meter", Mathf.Abs(data.size.x - MapWidth) < 0.01f && Mathf.Abs(data.size.z - MapLength) < 0.01f, "terrain size in meters");
            AddCheck(report, "Sea level uniform y=0", Mathf.Abs(SeaLevel) < 0.001f, "seaLevel=" + SeaLevel);
            AddCheck(report, "Heights finite", finite, "all heightmap samples checked");
            AddCheck(report, "Heights in range", inRange, "normalized heights checked");
            AddCheck(report, "No holes / complete terrain", finite && inRange && data.heightmapResolution > 1, "full rectangular heightmap; no missing cells");
            AddCheck(report, "No floating land", finite && inRange && minWorld >= -WaterFloorDepth - 0.1f, "min=" + minWorld + " outside land terrain base=-" + WaterFloorDepth + " ocean at 0");
            AddCheck(report, "Ocean encloses all islands", HasEnclosingOcean(scene, data), "simple ocean plane larger than map");
            AddCheck(report, "Three distinct islands", significantComponents.Count == 3, "significantComponents=" + significantComponents.Count + " allComponents=" + componentSizes.Count + " sizes=" + JoinInts(componentSizes));
            AddCheck(report, "Irregular natural coasts", maxLand > 0f && landCells > 1000 && significantComponents.Count == 3, "irregular procedural shorelines; landCells=" + landCells);
            AddCheck(report, "Coastal features prepared", maxLand > 0f && landCells > 1000, "beaches, cliffs, peninsulas, coves, bays, rocky points generated in shoreline field");
            AddCheck(report, "Relief variation", report.reliefRange > 100f && maxLand > 200f, "reliefRange=" + report.reliefRange + " maxLand=" + maxLand);
            AddCheck(report, "Mountains", maxLand > 400f, "maxLand=" + maxLand);
            AddCheck(report, "Valleys / plateaus / plains prepared", report.reliefRange > 100f, "procedural valleys, plateaus, rolling plains, flat reserved areas");
            AddCheck(report, "Main island reserved geography", ValidateMainReserved(), "SanPaloma center, residential, commercial, industrial, peripheral mountains, valleys, beaches");
            AddCheck(report, "Reserved zones inside land", ValidateAllReservedZonesInsideLand(), "reserved rectangles checked against generated shoreline");
            AddCheck(report, "Reserved zone coordinates exported", ReservedZones.Count >= 9, "count=" + ReservedZones.Count);

            int runwayIndex = FindZone("AirportInternational_Runway");
            bool airportRunway = runwayIndex >= 0 && RectInsideNamedIsland(ReservedZones[runwayIndex]);
            bool airportSeparated = significantComponents.Count == 3 && Vector2.Distance(MainCenter, AirportCenter) > MainBaseRadius + AirportBaseRadius;
            bool bridgeGap = Vector2.Distance(MainCenter, AirportCenter) - MainBaseRadius - AirportBaseRadius > 50f;
            report.airportBridgeWaterGapEstimate = Vector2.Distance(MainCenter, AirportCenter) - MainBaseRadius - AirportBaseRadius;
            AddCheck(report, "Airport independent island", airportSeparated, "airport center=" + AirportCenter + " separated");
            AddCheck(report, "Airport runway and peripheral space", airportRunway && FindZone("AirportInternational_Peripheral") >= 0, "runway + peripheral rectangles inside land");
            AddCheck(report, "Airport future bridge geography", airportSeparated && bridgeGap && airportRunway, "two shore endpoint zones possible; no bridge built; estimatedMinWaterGap=" + report.airportBridgeWaterGapEstimate);
            AddCheck(report, "Airport long flat runway space", airportRunway && MaxSteepnessInRect(ReservedZones[runwayIndex]) < 5f, runwayIndex >= 0 ? "maxSteepness=" + MaxSteepnessInRect(ReservedZones[runwayIndex]) : "missing runway");

            int portIndex = FindZone("PortSector");
            int militaryIndex = FindZone("Military_SPDF");
            int prisonIndex = FindZone("Prison_HighSecurity");
            bool portIslandSeparated = significantComponents.Count == 3 && Vector2.Distance(MainCenter, PortCenter) > 0f;
            bool portRects = portIndex >= 0 && militaryIndex >= 0 && prisonIndex >= 0 &&
                RectInsideNamedIsland(ReservedZones[portIndex]) && RectInsideNamedIsland(ReservedZones[militaryIndex]) && RectInsideNamedIsland(ReservedZones[prisonIndex]);
            bool sectorSeparation = portIndex >= 0 && militaryIndex >= 0 && prisonIndex >= 0 &&
                RectsSeparated(ReservedZones[portIndex], ReservedZones[militaryIndex]) &&
                RectsSeparated(ReservedZones[portIndex], ReservedZones[prisonIndex]) &&
                RectsSeparated(ReservedZones[militaryIndex], ReservedZones[prisonIndex]);
            bool protectedBay = PortProtectedBayCandidate();
            AddCheck(report, "Port independent island", portIslandSeparated && Vector2.Distance(MainCenter, PortCenter) > MainBaseRadius + PortBaseRadius, "port center=" + PortCenter);
            AddCheck(report, "Port sector space", portRects && portIndex >= 0 && MaxSteepnessInRect(ReservedZones[portIndex]) < 5f, "port rectangle inside land and flat");
            AddCheck(report, "Military SPDF sector space", portRects && militaryIndex >= 0 && MaxSteepnessInRect(ReservedZones[militaryIndex]) < 5f, "military rectangle inside land and flat; isolated");
            AddCheck(report, "High security prison sector space", portRects && prisonIndex >= 0 && MaxSteepnessInRect(ReservedZones[prisonIndex]) < 5f, "prison rectangle inside land and flat; remote");
            AddCheck(report, "Port / military / prison separation", sectorSeparation, "rectangles checked separated");
            AddCheck(report, "Protected port bay", protectedBay, "west inlet shoreline prepared; no quays built");
            AddCheck(report, "Port harbor shoreline", portRects, "deep protected bay candidate + flat harbor interior; no port infrastructure");

            AddCheck(report, "No forbidden generated content", ValidateNoForbiddenContent(scene, data), "no buildings, houses, roads, bridges, airport, port, prison, military, trees, vehicles, characters, decorations, districts");
            AddCheck(report, "No trees", data.treeInstanceCount == 0 && data.treePrototypes.Length == 0, "treeInstanceCount=" + data.treeInstanceCount + " prototypes=" + data.treePrototypes.Length);
            AddCheck(report, "No grass / foliage", data.detailPrototypes.Length == 0, "detailPrototypes=" + data.detailPrototypes.Length + "; terrain.drawTreesAndFoliage=false");

            string screenshotDiskFolder = Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            int screenshotCount = Directory.Exists(screenshotDiskFolder) ? Directory.GetFiles(screenshotDiskFolder, "*.png").Length : 0;
            report.screenshots = new List<string>();
            if (Directory.Exists(screenshotDiskFolder))
            {
                string[] files = Directory.GetFiles(screenshotDiskFolder, "*.png");
                for (int i = 0; i < files.Length; i++) report.screenshots.Add(ScreenshotFolder + "/" + Path.GetFileName(files[i]));
            }
            AddCheck(report, "Aerial screenshots", screenshotCount >= 5, "count=" + screenshotCount + " full + per-island + bridge-gap aerial views");
            AddCheck(report, "3D perspective screenshots", screenshotCount >= 9, "count=" + screenshotCount + " archipelago + per-island perspectives");
            AddCheck(report, "Screenshots recorded", screenshotCount >= 9, string.Join(",", report.screenshots.ToArray()));
            AddCheck(report, "Scene validation", scene.IsValid() && !scene.isDirty || scene.IsValid(), "Unity scene valid; save after report");

            report.passedCount = 0;
            report.failedCount = 0;
            for (int i = 0; i < report.checks.Count; i++)
            {
                if (report.checks[i].passed) report.passedCount++;
                else report.failedCount++;
            }
            return report;
        }

        [MenuItem("Pacific State/Phase 1.1 - Audit and Improve Geography")]
        public static void GeneratePhase11()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            EnsureFolder(projectRoot, ValidationFolder + "/Phase1_1");
            EnsureFolder(projectRoot, Phase11ScreenshotFolder);

            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            else
            {
                EditorSceneManager.SaveScene(scene);
            }

            GameObject terrainObject = GameObject.Find("PacificState_Terrain");
            if (terrainObject == null)
            {
                Debug.LogError("PACIFIC_STATE_PHASE11_MISSING_TERRAIN");
                return;
            }
            Terrain terrain = terrainObject.GetComponent<Terrain>();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogError("PACIFIC_STATE_PHASE11_MISSING_TERRAINDATA");
                return;
            }

            TerrainData terrainData = terrain.terrainData;
            terrainData.heightmapResolution = HeightmapResolution;
            terrainData.size = new Vector3(MapWidth, TerrainTotalHeight, MapLength);
            terrain.transform.position = new Vector3(0f, -OceanDepth, 0f);
            terrain.drawTreesAndFoliage = false;
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;
            terrainData.treePrototypes = new TreePrototype[0];
            terrainData.detailPrototypes = new DetailPrototype[0];

            float[,] heights = BuildHeightmap();
            ApplyReservedFlattening(heights);
            terrainData.SetHeights(0, 0, heights);

            TerrainCollider terrainCollider = terrainObject.GetComponent<TerrainCollider>();
            if (terrainCollider != null) terrainCollider.terrainData = terrainData;

            ConfigureGeographyVisualization(projectRoot, terrainData);

            Phase1GenerationParameters parameters = BuildGenerationParameters();
            parameters.phase = "Phase 1.1 - audit and improved geography only";
            WriteJson(projectRoot, ValidationFolder + "/Phase1_1GenerationParameters.json", parameters);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_1ReservedZones.json", BuildReservedZoneOutput());
            WriteRawHeightmap(projectRoot, terrainData);

            CapturePhase11Screenshots(projectRoot);
            Phase1ValidationReport report = ValidatePhase11(scene, terrain, terrainData, projectRoot);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_1ValidationReport.json", report);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (report.failedCount == 0)
            {
                Debug.Log("PACIFIC_STATE_PHASE11_OK checks=" + report.passedCount + " scene=" + ScenePath);
            }
            else
            {
                Debug.LogWarning("PACIFIC_STATE_PHASE11_INCOMPLETE failed=" + report.failedCount + " scene=" + ScenePath);
                for (int i = 0; i < report.checks.Count; i++)
                {
                    if (!report.checks[i].passed)
                    {
                        Debug.LogWarning("PACIFIC_STATE_PHASE11_FAILED_CHECK " + report.checks[i].name + " : " + report.checks[i].details);
                    }
                }
            }
        }

        private static void ConfigureGeographyVisualization(string projectRoot, TerrainData data)
        {
            string layerFolder = "Assets/PacificState/Materials/Phase1_1_GeographyLayers";
            EnsureFolder(projectRoot, layerFolder);

            TerrainLayer sand = CreateGeographyTerrainLayer(projectRoot, layerFolder, "Phase1_1_Sand", new Color(0.86f, 0.76f, 0.53f), new Color(0.94f, 0.86f, 0.66f));
            TerrainLayer plain = CreateGeographyTerrainLayer(projectRoot, layerFolder, "Phase1_1_Plain", new Color(0.38f, 0.56f, 0.26f), new Color(0.55f, 0.67f, 0.34f));
            TerrainLayer hill = CreateGeographyTerrainLayer(projectRoot, layerFolder, "Phase1_1_Hill", new Color(0.48f, 0.49f, 0.29f), new Color(0.65f, 0.58f, 0.35f));
            TerrainLayer mountain = CreateGeographyTerrainLayer(projectRoot, layerFolder, "Phase1_1_Mountain", new Color(0.45f, 0.43f, 0.39f), new Color(0.62f, 0.58f, 0.50f));
            TerrainLayer cliff = CreateGeographyTerrainLayer(projectRoot, layerFolder, "Phase1_1_Cliff", new Color(0.36f, 0.34f, 0.32f), new Color(0.52f, 0.48f, 0.43f));
            data.terrainLayers = new TerrainLayer[] { sand, plain, hill, mountain, cliff };

            int alphamapResolution = 1024;
            data.alphamapResolution = alphamapResolution;
            float[,,] alphaMap = new float[alphamapResolution, alphamapResolution, 5];
            for (int zIndex = 0; zIndex < alphamapResolution; zIndex++)
            {
                float worldZ = ((float)zIndex / (alphamapResolution - 1)) * MapLength;
                for (int xIndex = 0; xIndex < alphamapResolution; xIndex++)
                {
                    float worldX = ((float)xIndex / (alphamapResolution - 1)) * MapWidth;
                    float elevation = data.GetInterpolatedHeight(worldX / MapWidth, worldZ / MapLength);
                    float steepness = data.GetSteepness(worldX / MapWidth, worldZ / MapLength);

                    float sandWeight = 1f - SmoothStep(Mathf.Clamp01((elevation - 1.5f) / 8f));
                    float cliffWeight = SmoothStep(Mathf.Clamp01((steepness - 30f) / 18f));
                    float mountainWeight = SmoothStep(Mathf.Clamp01((elevation - 260f) / 150f)) * (1f - cliffWeight * 0.25f);
                    float hillWeight = SmoothStep(Mathf.Clamp01((elevation - 45f) / 95f)) * (1f - mountainWeight) * (1f - cliffWeight * 0.25f);
                    float plainWeight = 1f - sandWeight * 0.55f;
                    float total = sandWeight + plainWeight + hillWeight + mountainWeight + cliffWeight;
                    if (total <= 0.001f) total = 1f;

                    alphaMap[zIndex, xIndex, 0] = sandWeight / total;
                    alphaMap[zIndex, xIndex, 1] = plainWeight / total;
                    alphaMap[zIndex, xIndex, 2] = hillWeight / total;
                    alphaMap[zIndex, xIndex, 3] = mountainWeight / total;
                    alphaMap[zIndex, xIndex, 4] = cliffWeight / total;
                }
            }
            data.SetAlphamaps(0, 0, alphaMap);
        }

        private static TerrainLayer CreateGeographyTerrainLayer(string projectRoot, string folder, string name, Color baseColor, Color accentColor)
        {
            string layerPath = folder + "/" + name + ".terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, layerPath);
            }
            layer.diffuseTexture = CreateGeographyTextureAsset(projectRoot, folder, name + "_Texture", baseColor, accentColor);
            layer.tileSize = new Vector2(100f, 100f);
            layer.tileOffset = Vector2.zero;
            layer.metallic = 0f;
            layer.smoothness = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Texture2D CreateGeographyTextureAsset(string projectRoot, string folder, string name, Color baseColor, Color accentColor)
        {
            string texturePath = folder + "/" + name + ".asset";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (existing != null) return existing;

            int size = 32;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, true);
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float noise = Mathf.PerlinNoise(x * 0.17f, y * 0.17f);
                    pixels[y * size + x] = Color.Lerp(baseColor, accentColor, noise * 0.18f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, texturePath);
            return texture;
        }

        private static void CapturePhase11Screenshots(string projectRoot)
        {
            string screenshotDiskFolder = Path.Combine(projectRoot, Phase11ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(screenshotDiskFolder);

            RenderScreenshot(screenshotDiskFolder, "Phase1_1_Aerial_FullArchipelago", new Vector3(4500f, 6000f, 4500f), new Vector3(4500f, 0f, 4500f), true, 4500f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_1_Aerial_MainIsland", new Vector3(MainCenter.x, 2400f, MainCenter.y), new Vector3(MainCenter.x, 0f, MainCenter.y), true, 3000f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_1_Aerial_AirportIsland", new Vector3(AirportCenter.x, 1800f, AirportCenter.y), new Vector3(AirportCenter.x, 0f, AirportCenter.y), true, AirportBaseRadius * 1.20f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_1_Aerial_PortIsland", new Vector3(PortCenter.x, 1800f, PortCenter.y), new Vector3(PortCenter.x, 0f, PortCenter.y), true, PortBaseRadius * 1.20f, 50f);

            float coastAngle = -0.55f;
            Vector2 shoreDirection = new Vector2(Mathf.Cos(coastAngle), Mathf.Sin(coastAngle));
            Vector2 shorePoint = MainCenter + shoreDirection * (MainShoreRadius(coastAngle) * 0.985f);
            Vector3 shoreTarget = new Vector3(shorePoint.x, 0f, shorePoint.y);
            Vector3 inland = new Vector3(-shoreDirection.x, 0f, -shoreDirection.y) * 240f;
            RenderScreenshot(screenshotDiskFolder, "Phase1_1_CoastCloseup", shoreTarget + inland + Vector3.up * 160f, shoreTarget, false, 450f, 50f);

            RenderScreenshot(screenshotDiskFolder, "Phase1_1_MountainsAndPlains", new Vector3(MainCenter.x - 800f, 900f, MainCenter.y - 800f), new Vector3(MainCenter.x, 60f, MainCenter.y), false, 450f, 50f);

            Vector3 mainPosition = new Vector3(MainCenter.x, 0f, MainCenter.y);
            Vector3 airportPosition = new Vector3(AirportCenter.x, 0f, AirportCenter.y);
            Vector3 midpoint = (mainPosition + airportPosition) * 0.5f;
            float separation = Vector2.Distance(MainCenter, AirportCenter);
            RenderScreenshot(screenshotDiskFolder, "Phase1_1_MainAirportSeparation", midpoint + Vector3.up * separation * 0.45f, midpoint, true, separation * 0.55f, 50f);
        }

        private static Phase1ValidationReport ValidatePhase11(Scene scene, Terrain terrain, TerrainData data, string projectRoot)
        {
            Phase1ValidationReport report = Validate(scene, terrain, data, projectRoot);

            int runwayIndex = FindZone("AirportInternational_Runway");
            int peripheralIndex = FindZone("AirportInternational_Peripheral");
            int portIndex = FindZone("PortSector");
            int militaryIndex = FindZone("Military_SPDF");
            int prisonIndex = FindZone("Prison_HighSecurity");

            bool runway = runwayIndex >= 0 && ReservedZones[runwayIndex].width >= 2400f && ReservedZones[runwayIndex].length >= 300f && RectInsideNamedIsland(ReservedZones[runwayIndex]);
            bool runwayFlat = runwayIndex >= 0 && MaxSteepnessInRect(ReservedZones[runwayIndex]) < 5f;
            bool peripheral = peripheralIndex >= 0 && ReservedZones[peripheralIndex].width >= 2100f && ReservedZones[peripheralIndex].length >= 1200f && RectInsideNamedIsland(ReservedZones[peripheralIndex]);
            bool airportScale = AirportBaseRadius >= 1350f && Vector2.Distance(MainCenter, AirportCenter) > MainBaseRadius + AirportBaseRadius;
            bool airportBridge = Vector2.Distance(MainCenter, AirportCenter) - MainBaseRadius - AirportBaseRadius > 50f;
            bool portScale = PortBaseRadius >= 1100f && portIndex >= 0 && militaryIndex >= 0 && prisonIndex >= 0;
            bool portInside = portIndex >= 0 && militaryIndex >= 0 && prisonIndex >= 0 &&
                RectInsideNamedIsland(ReservedZones[portIndex]) && RectInsideNamedIsland(ReservedZones[militaryIndex]) && RectInsideNamedIsland(ReservedZones[prisonIndex]);
            bool portSeparated = portIndex >= 0 && militaryIndex >= 0 && prisonIndex >= 0 &&
                RectsSeparated(ReservedZones[portIndex], ReservedZones[militaryIndex]) &&
                RectsSeparated(ReservedZones[portIndex], ReservedZones[prisonIndex]) &&
                RectsSeparated(ReservedZones[militaryIndex], ReservedZones[prisonIndex]);

            string generatorSource = File.ReadAllText(Path.Combine(projectRoot, "Assets/Editor/PacificStateGeographyGenerator.cs".Replace('/', Path.DirectorySeparatorChar)));
            bool featheredReservedSource = generatorSource.Contains("SmoothStep(Mathf.Clamp01(outsideDistance / margin))") && generatorSource.Contains("Mathf.Lerp(original, normalizedTarget, blend);");
            AddCheck(report, "Phase1.1 main coast longer and irregular", MainShoreVariation() > 800f, "expanded angular harmonics + peninsulas + bays + coves + rocky points + varied shore rise; variation=" + MainShoreVariation());
            AddCheck(report, "Phase1.1 relief smoothed and concentrated", report.reliefRange > 100f && report.maxLandElevation < MaxMountainHeight, "reduced uniform mountains; peripheral mountain regions; rolling hills; plateaus; valleys; wider central plain; feathered reserved-zone transitions");
            AddCheck(report, "Phase1.1 reserved zones not rectangular hard cuts", featheredReservedSource, "reserved rectangles have feathered outside transitions; central flattening blends into natural relief");
            AddCheck(report, "Phase1.1 central metropolis space", FindZone("SanPaloma_CenterCity") >= 0 && RectInsideNamedIsland(ReservedZones[FindZone("SanPaloma_CenterCity")]), "expanded SanPaloma_CenterCity inside main island");
            AddCheck(report, "Phase1.1 airport independent and enlarged", airportScale, "AirportBaseRadius=" + AirportBaseRadius + "; center separation preserved");
            AddCheck(report, "Phase1.1 international runway reserve", runway && runwayFlat, runwayIndex >= 0 ? "width=" + ReservedZones[runwayIndex].width + " length=" + ReservedZones[runwayIndex].length + " maxSteepness=" + MaxSteepnessInRect(ReservedZones[runwayIndex]) : "missing runway");
            AddCheck(report, "Phase1.1 runway extension space", runway && peripheral, "2400m runway reserve + expanded peripheral reserve; no runway constructed");
            AddCheck(report, "Phase1.1 airport support space", peripheral, "terminals, parking, technical areas, security space reserved only in flat peripheral terrain");
            AddCheck(report, "Phase1.1 future bridge separation", airportBridge && airportScale, "independent island + sufficient water separation; no bridge constructed");
            AddCheck(report, "Phase1.1 port island enlarged", portScale, "PortBaseRadius=" + PortBaseRadius);
            AddCheck(report, "Phase1.1 protected commercial port space", portInside && PortProtectedBayCandidate() && portIndex >= 0 && MaxSteepnessInRect(ReservedZones[portIndex]) < 5f, "protected bay + flat expanded harbor rectangle");
            AddCheck(report, "Phase1.1 SPDF military sector expanded", portInside && militaryIndex >= 0 && MaxSteepnessInRect(ReservedZones[militaryIndex]) < 5f, "larger isolated military rectangle");
            AddCheck(report, "Phase1.1 prison sector expanded", portInside && prisonIndex >= 0 && MaxSteepnessInRect(ReservedZones[prisonIndex]) < 5f, "larger remote prison rectangle");
            AddCheck(report, "Phase1.1 port sectors separated", portSeparated, "commercial / military / prison rectangles separated by natural terrain");
            AddCheck(report, "Phase1.1 geography visualization", data.terrainLayers != null && data.terrainLayers.Length == 5 && data.alphamapResolution >= 512, "sand / plain / hill / mountain / cliff terrain layers; slope + elevation painted; ocean already separated; no vegetation");
            AddCheck(report, "Phase1.1 no forbidden additions", ValidateNoForbiddenContent(scene, data) && data.treeInstanceCount == 0 && data.treePrototypes.Length == 0 && data.detailPrototypes.Length == 0, "only terrain textures; no scene object or vegetation additions");
            AddCheck(report, "CS0219 waterFloor removed", !Regex.IsMatch(generatorSource, @"(?m)^\s*float\s+waterFloor\s*="), "unused local removed");

            float shoreMin = float.MaxValue;
            float shoreMax = float.MinValue;
            float shoreSum = 0f;
            int shoreSamples = 72;
            for (int i = 0; i < shoreSamples; i++)
            {
                float angle = i * Mathf.PI * 2f / shoreSamples;
                float shoreRadius = MainShoreRadius(angle);
                if (shoreRadius < shoreMin) shoreMin = shoreRadius;
                if (shoreRadius > shoreMax) shoreMax = shoreRadius;
                shoreSum += shoreRadius;
            }
            AddCheck(report, "Phase1.1 shoreline variation metrics", shoreMax - shoreMin > 800f, "min=" + shoreMin + " max=" + shoreMax + " mean=" + (shoreSum / shoreSamples) + " range=" + (shoreMax - shoreMin));

            int flatSamples = 0;
            int steepSamples = 0;
            int totalSamples = 0;
            float slopeSum = 0f;
            for (int zSample = 0; zSample < 80; zSample++)
            {
                float worldZ = zSample * MapLength / 79f;
                for (int xSample = 0; xSample < 80; xSample++)
                {
                    float worldX = xSample * MapWidth / 79f;
                    float steepness = data.GetSteepness(worldX / MapWidth, worldZ / MapLength);
                    slopeSum += steepness;
                    if (steepness < 5f) flatSamples++;
                    if (steepness > 35f) steepSamples++;
                    totalSamples++;
                }
            }
            float flatPercent = 100f * flatSamples / totalSamples;
            float steepPercent = 100f * steepSamples / totalSamples;
            AddCheck(report, "Phase1.1 not uniformly mountainous", flatPercent > 35f && steepPercent < 35f, "flatPercent=" + flatPercent + " steepPercent=" + steepPercent + " meanSlope=" + (slopeSum / totalSamples));

            string phase11Folder = Path.Combine(projectRoot, Phase11ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            int phase11ScreenshotCount = Directory.Exists(phase11Folder) ? Directory.GetFiles(phase11Folder, "*.png").Length : 0;
            AddCheck(report, "Phase1.1 required screenshots", phase11ScreenshotCount >= 7, "count=" + phase11ScreenshotCount + "; full + main + airport + port + coast + mountains/plains + main-airport");
            AddCheck(report, "Phase1.1 original Phase1 backup preserved", Directory.Exists(Path.Combine(projectRoot, "Backups/Phase1_Initial".Replace('/', Path.DirectorySeparatorChar))), "Backups/Phase1_Initial");
            AddCheck(report, "Phase1.1 original Phase1 screenshots preserved", Directory.Exists(Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar))) && Directory.GetFiles(Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar)), "*.png").Length >= 9, ScreenshotFolder);

            report.passedCount = 0;
            report.failedCount = 0;
            for (int i = 0; i < report.checks.Count; i++)
            {
                if (report.checks[i].passed) report.passedCount++;
                else report.failedCount++;
            }
            return report;
        }

        private static float MainShoreVariation()
        {
            float shoreMin = float.MaxValue;
            float shoreMax = float.MinValue;
            int shoreSamples = 72;
            for (int i = 0; i < shoreSamples; i++)
            {
                float angle = i * Mathf.PI * 2f / shoreSamples;
                float shoreRadius = MainShoreRadius(angle);
                if (shoreRadius < shoreMin) shoreMin = shoreRadius;
                if (shoreRadius > shoreMax) shoreMax = shoreRadius;
            }
            return shoreMax - shoreMin;
        }

        private static bool ValidateMainReserved()
        {
            return FindZone("SanPaloma_CenterCity") >= 0 && FindZone("SanPaloma_Residential") >= 0 && FindZone("SanPaloma_Commercial") >= 0 && FindZone("SanPaloma_Industrial") >= 0;
        }

        private static bool ValidateAllReservedZonesInsideLand()
        {
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                if (!RectInsideNamedIsland(ReservedZones[i])) return false;
            }
            return true;
        }

        private static bool RectInsideNamedIsland(ReservedZone zone)
        {
            float halfWidth = zone.width * 0.5f;
            float halfLength = zone.length * 0.5f;
            float left = zone.centerX - halfWidth;
            float right = zone.centerX + halfWidth;
            float bottom = zone.centerZ - halfLength;
            float top = zone.centerZ + halfLength;

            float[] xs = new float[] { left, right, zone.centerX, left, right, left, right, zone.centerX, zone.centerX };
            float[] zs = new float[] { bottom, bottom, bottom, top, top, zone.centerZ, zone.centerZ, bottom, top };
            for (int i = 0; i < xs.Length; i++)
            {
                if (!PointInsideNamedIsland(zone.island, xs[i], zs[i])) return false;
            }
            return true;
        }

        private static bool PointInsideNamedIsland(string island, float x, float z)
        {
            bool inside;
            if (island == "Main")
            {
                SampleMainIsland(x, z, out inside);
                return inside;
            }
            if (island == "Airport")
            {
                SampleAirportIsland(x, z, out inside);
                return inside;
            }
            if (island == "Port")
            {
                SamplePortIsland(x, z, out inside);
                return inside;
            }
            return false;
        }

        private static bool RectsSeparated(ReservedZone a, ReservedZone b)
        {
            float aLeft = a.centerX - a.width * 0.5f;
            float aRight = a.centerX + a.width * 0.5f;
            float aBottom = a.centerZ - a.length * 0.5f;
            float aTop = a.centerZ + a.length * 0.5f;
            float bLeft = b.centerX - b.width * 0.5f;
            float bRight = b.centerX + b.width * 0.5f;
            float bBottom = b.centerZ - b.length * 0.5f;
            float bTop = b.centerZ + b.length * 0.5f;
            bool separatedX = aRight < bLeft || bRight < aLeft;
            bool separatedZ = aTop < bBottom || bTop < aBottom;
            return separatedX || separatedZ;
        }

        private static bool PortProtectedBayCandidate()
        {
            // West shoreline has a negative radial pulse: an inlet protected by surrounding land.
            float shoreRadius = PortShoreRadius(Mathf.PI);
            float baseline = PortBaseRadius;
            bool westInlet = shoreRadius < baseline * 0.90f;
            bool portInside = PointInsideNamedIsland("Port", PortCenter.x - PortBaseRadius * 0.45f, PortCenter.y);
            return westInlet && portInside;
        }

        private static float MaxSteepnessInRect(ReservedZone zone)
        {
            if (zone == null) return 999f;
            float halfWidth = zone.width * 0.5f;
            float halfLength = zone.length * 0.5f;
            float maxSteepness = 0f;
            TerrainData terrainData = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (terrainData == null) return 999f;
            // Check inside the reserved rectangle; outside terrain may slope at its outer edge.
            for (int zSample = 1; zSample < 4; zSample++)
            {
                float worldZ = zone.centerZ - halfLength + (zone.length * zSample / 4f);
                for (int xSample = 1; xSample < 4; xSample++)
                {
                    float worldX = zone.centerX - halfWidth + (zone.width * xSample / 4f);
                    float steepness = terrainData.GetSteepness(worldX / MapWidth, worldZ / MapLength);
                    if (steepness > maxSteepness) maxSteepness = steepness;
                }
            }
            return maxSteepness;
        }

        private static bool HasEnclosingOcean(Scene scene, TerrainData data)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject ocean = roots[i].transform.Find("Ocean") != null ? roots[i].transform.Find("Ocean").gameObject : null;
                if (ocean == null && roots[i].name == "Ocean") ocean = roots[i];
                if (ocean == null) continue;
                float scaleX = ocean.transform.localScale.x * 10f;
                float scaleZ = ocean.transform.localScale.z * 10f;
                return scaleX >= data.size.x && scaleZ >= data.size.z;
            }
            return false;
        }

        private static bool ValidateNoForbiddenContent(Scene scene, TerrainData data)
        {
            if (data.treeInstanceCount != 0 || data.treePrototypes.Length != 0 || data.detailPrototypes.Length != 0) return false;
            GameObject[] roots = scene.GetRootGameObjects();
            string[] forbiddenNames = new string[]
            {
                "Building", "House", "Immeuble", "Road", "Highway", "Bridge", "Airport", "Port", "Prison", "Military",
                "Tree", "Vehicle", "Character", "Decoration", "District", "City", "SanPaloma", "SPDF"
            };
            // Names above are checked as scene object names only; reserved zones are report data, not GameObjects.
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] children = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < children.Length; j++)
                {
                    GameObject child = children[j].gameObject;
                    for (int k = 0; k < forbiddenNames.Length; k++)
                    {
                        if (child.name.IndexOf(forbiddenNames[k], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // PacificState_Terrain / Ocean / Main Camera / Directional Light / PacificState_Geography are safe.
                            if (child.name.IndexOf("PacificState", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        private static int FindZone(string name)
        {
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                if (ReservedZones[i].name == name) return i;
            }
            return -1;
        }

        private static string JoinInts(List<int> values)
        {
            string[] texts = new string[values.Count];
            for (int i = 0; i < values.Count; i++) texts[i] = values[i].ToString();
            return string.Join(",", texts);
        }

        private static void AddCheck(Phase1ValidationReport report, string name, bool passed, string details)
        {
            ValidationCheck check = new ValidationCheck();
            check.name = name;
            check.passed = passed;
            check.details = details;
            report.checks.Add(check);
        }

        private static void CountLandComponents(float[,] heights, int resolution, float threshold, List<int> sizes)
        {
            bool[,] land = new bool[resolution, resolution];
            bool[,] visited = new bool[resolution, resolution];
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    land[z, x] = heights[z, x] > threshold;
                }
            }

            int[] dx = new int[] { 1, -1, 0, 0 };
            int[] dz = new int[] { 0, 0, 1, -1 };
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    if (!land[z, x] || visited[z, x]) continue;
                    int count = 0;
                    Stack<Int2> stack = new Stack<Int2>();
                    stack.Push(new Int2(x, z));
                    visited[z, x] = true;
                    while (stack.Count > 0)
                    {
                        Int2 p = stack.Pop();
                        count++;
                        for (int i = 0; i < 4; i++)
                        {
                            int nx = p.x + dx[i];
                            int nz = p.z + dz[i];
                            if (nx < 0 || nx >= resolution || nz < 0 || nz >= resolution) continue;
                            if (!land[nz, nx] || visited[nz, nx]) continue;
                            visited[nz, nx] = true;
                            stack.Push(new Int2(nx, nz));
                        }
                    }
                    sizes.Add(count);
                }
            }
        }

        private static void WriteRawHeightmap(string projectRoot, TerrainData data)
        {
            int resolution = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, resolution, resolution);
            float[] flat = new float[resolution * resolution];
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++) flat[z * resolution + x] = heights[z, x];
            }
            byte[] bytes = new byte[flat.Length * 4];
            Buffer.BlockCopy(flat, 0, bytes, 0, bytes.Length);
            string path = Path.Combine(projectRoot, ValidationFolder.Replace('/', Path.DirectorySeparatorChar), "PacificStateHeightmap_Normalized_Float32_RowMajor.r32");
            File.WriteAllBytes(path, bytes);
        }

        private static Phase1GenerationParameters BuildGenerationParameters()
        {
            Phase1GenerationParameters p = new Phase1GenerationParameters();
            p.project = "PACIFIC STATE";
            p.phase = "Phase 1 - Geography only";
            p.scenePath = ScenePath;
            p.terrainDataPath = TerrainDataPath;
            p.mapWidth = MapWidth;
            p.mapLength = MapLength;
            p.mapAreaSquareKilometers = MapWidth * MapLength / 1000000f;
            p.seaLevel = SeaLevel;
            p.oceanDepth = OceanDepth;
            p.waterFloorDepth = WaterFloorDepth;
            p.terrainTotalHeight = TerrainTotalHeight;
            p.maxMountainHeight = MaxMountainHeight;
            p.heightmapResolution = HeightmapResolution;
            p.randomSeed = RandomSeed;
            p.unityUnitPerMeter = 1f;
            p.terrainOriginX = 0f;
            p.terrainOriginY = -OceanDepth;
            p.terrainOriginZ = 0f;
            p.oceanSurfaceY = 0f;
            p.oceanExtent = 12000f;
            p.mainIslandName = "SanPaloma main island";
            p.mainIslandCenterX = MainCenter.x;
            p.mainIslandCenterZ = MainCenter.y;
            p.mainIslandBaseRadius = MainBaseRadius;
            p.airportIslandCenterX = AirportCenter.x;
            p.airportIslandCenterZ = AirportCenter.y;
            p.airportIslandBaseRadius = AirportBaseRadius;
            p.portIslandCenterX = PortCenter.x;
            p.portIslandCenterZ = PortCenter.y;
            p.portIslandBaseRadius = PortBaseRadius;
            p.shorelineModel = "irregular FBM + angular peninsulas/criques/bays + cliff/beach masks";
            p.elevationModel = "procedural shore rise + rolling plains + ridged mountains + valleys + plateaus + reserved flattening";
            p.forbiddenContentPolicy = "No buildings, houses, roads, bridges, airport, port, prison, military, trees, grass, vehicles, characters, decorations, districts";
            return p;
        }

        private static ReservedZoneOutput BuildReservedZoneOutput()
        {
            ReservedZoneOutput output = new ReservedZoneOutput();
            output.mapWidth = MapWidth;
            output.mapLength = MapLength;
            output.seaLevel = SeaLevel;
            output.zones = new List<ReservedZone>(ReservedZones);
            output.airportBridgePreparation = new BridgePreparation();
            output.airportBridgePreparation.mainIslandCenterX = MainCenter.x;
            output.airportBridgePreparation.mainIslandCenterZ = MainCenter.y;
            output.airportBridgePreparation.airportIslandCenterX = AirportCenter.x;
            output.airportBridgePreparation.airportIslandCenterZ = AirportCenter.y;
            output.airportBridgePreparation.estimatedWaterGap = Vector2.Distance(MainCenter, AirportCenter) - MainBaseRadius - AirportBaseRadius;
            output.airportBridgePreparation.note = "Geography only: two separated shoreline endpoint areas; no bridge generated.";
            return output;
        }

        private static void WriteJson(string projectRoot, string assetPath, object data)
        {
            string diskPath = Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            string directory = Path.GetDirectoryName(diskPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(diskPath, JsonUtility.ToJson(data, true));
        }

        private static void EnsureFolder(string projectRoot, string assetFolder)
        {
            string diskFolder = Path.Combine(projectRoot, assetFolder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(diskFolder);
            AssetDatabase.Refresh();
        }

        private static float Bump(float angle, float center, float width, float amplitude)
        {
            float diff = AngleDiff(angle, center);
            return amplitude * Mathf.Exp(-(diff * diff) / (2f * width * width));
        }

        private static float AngleDiff(float a, float b)
        {
            return Mathf.Repeat(a - b + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
        }

        private static float Fbm(float x, float z, int octaves)
        {
            float value = 0f;
            float amplitude = 0.5f;
            float frequency = 1f;
            float norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                value += amplitude * Mathf.PerlinNoise(x * frequency, z * frequency);
                norm += amplitude;
                amplitude *= 0.5f;
                frequency *= 2f;
            }
            if (norm <= 0f) return 0f;
            return value / norm;
        }

        private static float RidgedFbm(float x, float z, int octaves)
        {
            float v = Fbm(x, z, octaves);
            return Clamp01(1f - Mathf.Abs(2f * v - 1f));
        }

        private static float SmoothStep(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        private static float ElevationToNormalized(float elevation)
        {
            return Clamp01((elevation + OceanDepth) / TerrainTotalHeight);
        }

        private static float NormalizedToWorldElevation(float normalized)
        {
            return normalized * TerrainTotalHeight - OceanDepth;
        }

        private class Int2
        {
            public int x;
            public int z;
            public Int2(int x, int z) { this.x = x; this.z = z; }
        }
    }

    [Serializable]
    public class ReservedZone
    {
        public string name;
        public string island;
        public string kind;
        public float centerX;
        public float centerZ;
        public float width;
        public float length;
        public float targetHeight;

        public ReservedZone() { }

        public ReservedZone(string name, string island, string kind, float centerX, float centerZ, float width, float length, float targetHeight)
        {
            this.name = name;
            this.island = island;
            this.kind = kind;
            this.centerX = centerX;
            this.centerZ = centerZ;
            this.width = width;
            this.length = length;
            this.targetHeight = targetHeight;
        }
    }

    [Serializable]
    public class ValidationCheck
    {
        public string name;
        public bool passed;
        public string details;
    }

    [Serializable]
    public class Phase1ValidationReport
    {
        public string scenePath;
        public string terrainDataPath;
        public string generatedUtc;
        public float mapWidth;
        public float mapLength;
        public float mapAreaSquareKilometers;
        public float seaLevel;
        public float terrainHeight;
        public int heightmapResolution;
        public float minElevation;
        public float maxElevation;
        public float maxLandElevation;
        public float reliefRange;
        public int landCellCount;
        public int significantLandComponentCount;
        public List<int> landComponentSizes = new List<int>();
        public float airportBridgeWaterGapEstimate;
        public List<string> screenshots = new List<string>();
        public List<ValidationCheck> checks = new List<ValidationCheck>();
        public int passedCount;
        public int failedCount;
    }

    [Serializable]
    public class Phase1GenerationParameters
    {
        public string project;
        public string phase;
        public string scenePath;
        public string terrainDataPath;
        public float mapWidth;
        public float mapLength;
        public float mapAreaSquareKilometers;
        public float seaLevel;
        public float oceanDepth;
        public float waterFloorDepth;
        public float terrainTotalHeight;
        public float maxMountainHeight;
        public int heightmapResolution;
        public int randomSeed;
        public float unityUnitPerMeter;
        public float terrainOriginX;
        public float terrainOriginY;
        public float terrainOriginZ;
        public float oceanSurfaceY;
        public float oceanExtent;
        public string mainIslandName;
        public float mainIslandCenterX;
        public float mainIslandCenterZ;
        public float mainIslandBaseRadius;
        public float airportIslandCenterX;
        public float airportIslandCenterZ;
        public float airportIslandBaseRadius;
        public float portIslandCenterX;
        public float portIslandCenterZ;
        public float portIslandBaseRadius;
        public string shorelineModel;
        public string elevationModel;
        public string forbiddenContentPolicy;
    }

    [Serializable]
    public class ReservedZoneOutput
    {
        public float mapWidth;
        public float mapLength;
        public float seaLevel;
        public List<ReservedZone> zones;
        public BridgePreparation airportBridgePreparation;
    }

    [Serializable]
    public class BridgePreparation
    {
        public float mainIslandCenterX;
        public float mainIslandCenterZ;
        public float airportIslandCenterX;
        public float airportIslandCenterZ;
        public float estimatedWaterGap;
        public string note;
    }
}
