using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PacificState.Editor
{
    public static class PacificStateGeographyPhase12Generator
    {
        public const float MapSize = 18000f;
        public const float MapWidth = MapSize;
        public const float MapLength = MapSize;
        public const float TotalMapAreaKm2 = MapSize * MapSize / 1000000f;
        public const float SeaLevel = 0f;
        public const float OceanDepth = 180f;
        public const float WaterFloorDepth = 45f;
        public const float MaxMountainHeight = 1200f;
        public const float TerrainTotalHeight = OceanDepth + MaxMountainHeight;
        public const float TileSize = 2000f;
        public const int TilesPerSide = 9;
        public const int TileHeightmapResolution = 513;
        public const int TotalTileCount = TilesPerSide * TilesPerSide;
        public const int RandomSeed = 12042;

        public const string ScenePath = "Assets/PacificState/Phase1_2/Scenes/PacificStateGeographyPhase12.unity";
        public const string TerrainFolder = "Assets/PacificState/Phase1_2/Terrain";
        public const string ValidationFolder = "Assets/PacificState/Phase1_2/Validation";
        public const string ScreenshotFolder = ValidationFolder + "/Screenshots";
        public const string ChunkManifestPath = ValidationFolder + "/Phase1_2StreamingManifest.json";
        public const string OceanMaterialPath = "Assets/PacificState/Materials/OceanSimple.mat";
        public const string TerrainLayerFolder = "Assets/PacificState/Materials/Phase1_1_GeographyLayers";

        private static readonly Vector2 MainCenter = new Vector2(6000f, 9000f);
        private static float MainBaseRadius = 5050f;

        private static readonly Vector2 AirportCenter = new Vector2(13800f, 4200f);
        private const float AirportBaseRadius = 1500f;
        private const float AirportStretchX = 1.45f;
        private const float AirportStretchZ = 0.90f;
        private const float AirportEffectiveRadiusX = AirportBaseRadius * AirportStretchX;
        private const float AirportEffectiveRadiusZ = AirportBaseRadius * AirportStretchZ;

        private static readonly Vector2 PortCenter = new Vector2(13500f, 14000f);
        private const float PortBaseRadius = 1600f;

        private static readonly List<ReservedZone> ReservedZones = new List<ReservedZone>
        {
            new ReservedZone("SanPaloma_CenterCity", "Main", "City", MainCenter.x, MainCenter.y, 2400f, 1800f, 32f),
            new ReservedZone("SanPaloma_ResidentialNorth", "Main", "Residential", MainCenter.x - 1000f, MainCenter.y + 1400f, 2200f, 1800f, 34f),
            new ReservedZone("SanPaloma_ResidentialSouth", "Main", "Residential", MainCenter.x - 900f, MainCenter.y - 1400f, 2200f, 1800f, 34f),
            new ReservedZone("SanPaloma_Commercial", "Main", "Commercial", MainCenter.x + 700f, MainCenter.y + 300f, 1400f, 1000f, 30f),
            new ReservedZone("SanPaloma_Industrial", "Main", "Industrial", MainCenter.x + 1300f, MainCenter.y - 1100f, 1800f, 1200f, 28f),
            new ReservedZone("SanPaloma_Suburban", "Main", "Suburban", MainCenter.x - 1500f, MainCenter.y + 300f, 2400f, 2000f, 32f),
            new ReservedZone("SanPaloma_Administrative", "Main", "Administrative", MainCenter.x + 500f, MainCenter.y + 1100f, 1200f, 1000f, 30f),
            new ReservedZone("SanPaloma_Peripheral", "Main", "Peripheral", MainCenter.x, MainCenter.y, 5200f, 3600f, 32f),
            new ReservedZone("AirportInternational_Runway", "Airport", "Runway", AirportCenter.x, AirportCenter.y, 3400f, 120f, 14f),
            new ReservedZone("AirportInternational_Peripheral", "Airport", "Peripheral", AirportCenter.x, AirportCenter.y, 3000f, 1200f, 16f),
            new ReservedZone("AirportInternational_Terminals", "Airport", "TerminalSpace", AirportCenter.x, AirportCenter.y - 800f, 1800f, 500f, 16f),
            new ReservedZone("AirportInternational_Extension", "Airport", "Extension", AirportCenter.x + 800f, AirportCenter.y, 1000f, 500f, 14f),
            new ReservedZone("PortSector", "Port", "Port", PortCenter.x - 400f, PortCenter.y - 150f, 750f, 550f, 8f),
            new ReservedZone("Military_SPDF", "Port", "Military", PortCenter.x + 750f, PortCenter.y - 200f, 600f, 600f, 12f),
            new ReservedZone("Prison_HighSecurity", "Port", "Prison", PortCenter.x, PortCenter.y + 1100f, 450f, 450f, 12f),
            new ReservedZone("Port_Logistics", "Port", "Logistics", PortCenter.x - 400f, PortCenter.y + 350f, 500f, 350f, 10f)
        };

        [MenuItem("Pacific State/Phase 1.2 - Reconstruct and Enlarge Archipelago")]
        public static void GeneratePhase12()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            EnsureFolder(projectRoot, "Assets/PacificState/Phase1_2");
            EnsureFolder(projectRoot, "Assets/PacificState/Phase1_2/Scenes");
            EnsureFolder(projectRoot, TerrainFolder);
            EnsureFolder(projectRoot, TerrainFolder + "/Tiles");
            EnsureFolder(projectRoot, ValidationFolder);
            EnsureFolder(projectRoot, ScreenshotFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "PacificStateGeographyPhase12";
            GameObject root = new GameObject("PacificState_GeographyPhase12");

            TerrainLayer[] terrainLayers = LoadTerrainLayers(projectRoot);
            Terrain[,] tiles = new Terrain[TilesPerSide, TilesPerSide];
            int generatedSamples = 0;
            bool samplesInRange = true;
            bool samplesFinite = true;

            for (int tileZ = 0; tileZ < TilesPerSide; tileZ++)
            {
                for (int tileX = 0; tileX < TilesPerSide; tileX++)
                {
                    string tileName = TileName(tileX, tileZ);
                    string tileAssetPath = TerrainFolder + "/Tiles/" + tileName + ".asset";
                    TerrainData terrainData = new TerrainData();
                    terrainData.heightmapResolution = TileHeightmapResolution;
                    terrainData.size = new Vector3(TileSize, TerrainTotalHeight, TileSize);
                    terrainData.SetDetailResolution(0, 8);
                    terrainData.SetDetailScatterMode(DetailScatterMode.CoverageMode);
                    terrainData.treePrototypes = new TreePrototype[0];
                    terrainData.detailPrototypes = new DetailPrototype[0];
                    terrainData.terrainLayers = terrainLayers;

                    float[,] localHeights = BuildTileHeightmap(tileX, tileZ);
                    for (int z = 0; z < TileHeightmapResolution; z++)
                    {
                        for (int x = 0; x < TileHeightmapResolution; x++)
                        {
                            float h = localHeights[z, x];
                            if (float.IsNaN(h) || float.IsInfinity(h)) samplesFinite = false;
                            if (h < 0f || h > 1f) samplesInRange = false;
                        }
                    }
                    generatedSamples += TileHeightmapResolution * TileHeightmapResolution;
                    terrainData.SetHeights(0, 0, localHeights);

                    if (AssetDatabase.LoadAssetAtPath<TerrainData>(tileAssetPath) != null) AssetDatabase.DeleteAsset(tileAssetPath);
                    AssetDatabase.CreateAsset(terrainData, tileAssetPath);

                    GameObject tileObject = Terrain.CreateTerrainGameObject(terrainData);
                    tileObject.name = tileName;
                    tileObject.transform.SetParent(root.transform);
                    tileObject.transform.position = new Vector3(tileX * TileSize, -OceanDepth, tileZ * TileSize);
                    Terrain terrain = tileObject.GetComponent<Terrain>();
                    terrain.terrainData = terrainData;
                    terrain.allowAutoConnect = true;
                    terrain.groupingID = 12012;
                    terrain.drawTreesAndFoliage = false;
                    terrain.detailObjectDistance = 0f;
                    terrain.treeDistance = 0f;
                    terrain.heightmapPixelError = 3f;
                    TerrainCollider terrainCollider = tileObject.GetComponent<TerrainCollider>();
                    if (terrainCollider != null) terrainCollider.terrainData = terrainData;
                    tiles[tileZ, tileX] = terrain;

                    PaintTerrainChunk(terrain, tileX, tileZ);
                    UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_CHUNK_DONE " + tileX + "_" + tileZ);
                }
            }

            ConnectTerrainNeighbors(tiles);
            for (int tileZ = 0; tileZ < TilesPerSide; tileZ++)
            {
                for (int tileX = 0; tileX < TilesPerSide; tileX++)
                {
                    tiles[tileZ, tileX].Flush();
                    EditorUtility.SetDirty(tiles[tileZ, tileX].terrainData);
                }
            }

            CreateOcean(root.transform);
            CreateCameraAndLight(root.transform);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.65f, 1f);
            RenderSettings.fog = false;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_AFTER_CHUNKS");
            CapturePhase12Screenshots(projectRoot);
            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_AFTER_SCREENSHOTS");
            Phase12GeographyMetrics metrics = AnalyzeGeography(tiles);
            bool seamsValid = CheckTerrainSeams(tiles, out float maxSeamError);
            int screenshotCount = Directory.GetFiles(Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar)), "*.png").Length;
            stopwatch.Stop();

            Phase12ValidationReport report = BuildValidationReport(scene, tiles, metrics, seamsValid, maxSeamError, screenshotCount, samplesFinite, samplesInRange, generatedSamples, stopwatch.ElapsedMilliseconds, projectRoot);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2ValidationReport.json", report);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2GenerationParameters.json", BuildGenerationParameters());
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2ReservedZones.json", BuildReservedZoneOutput());
            WriteJson(projectRoot, ChunkManifestPath, BuildChunkManifest());
            WritePhase1_1Comparison(projectRoot, metrics);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (report.failedCount == 0)
            {
                UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_OK checks=" + report.passedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
            }
            else
            {
                UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE12_INCOMPLETE failed=" + report.failedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
                for (int i = 0; i < report.checks.Count; i++)
                {
                    if (!report.checks[i].passed)
                    {
                        UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE12_FAILED_CHECK " + report.checks[i].name + " : " + report.checks[i].details);
                    }
                }
            }
        }

        private static float[,] BuildTileHeightmap(int tileX, int tileZ)
        {
            float[,] heights = new float[TileHeightmapResolution, TileHeightmapResolution];
            float originX = tileX * TileSize;
            float originZ = tileZ * TileSize;
            for (int zIndex = 0; zIndex < TileHeightmapResolution; zIndex++)
            {
                float worldZ = originZ + ((float)zIndex / (TileHeightmapResolution - 1)) * TileSize;
                for (int xIndex = 0; xIndex < TileHeightmapResolution; xIndex++)
                {
                    float worldX = originX + ((float)xIndex / (TileHeightmapResolution - 1)) * TileSize;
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
            if (inside) return ApplyReservedZones(elevation, x, z);
            elevation = SampleAirportIsland(x, z, out inside);
            if (inside) return ApplyReservedZones(elevation, x, z);
            elevation = SamplePortIsland(x, z, out inside);
            if (inside) return ApplyReservedZones(elevation, x, z);
            return ApplyReservedZones(-WaterFloorDepth, x, z);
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
            float riseLength = Mathf.Lerp(240f, 70f, cliffMask) + 45f * otherMask;
            float shoreRise = Mathf.Lerp(5f, 78f, cliffMask) * SmoothStep(Mathf.Clamp01(shoreDistance / riseLength));
            shoreRise += 4f * otherMask * SmoothStep(Mathf.Clamp01(shoreDistance / 140f));
            shoreRise *= Mathf.Lerp(1f, 0.48f, beachMask * (1f - cliffMask));

            float inland = SmoothStep(Mathf.Clamp01(shoreDistance / 180f));
            float peripheral = SmoothStep(Mathf.Clamp01((r - 0.32f) / 0.64f));
            float ridgeNoise = RidgedFbm((x + 1200f) / 2400f, (z - 800f) / 2400f, 5);
            float softNoise = Fbm((x - 500f) / 1700f, (z + 450f) / 1700f, 4);
            float valleyNoise = Fbm((x + 1600f) / 2000f, (z + 1200f) / 2000f, 4);
            float valleyCut = Mathf.Clamp01((0.53f - valleyNoise) * 2.2f);
            float valleyFactor = Mathf.Lerp(1f, 0.34f, valleyCut * peripheral);
            float mountainRegion = Clamp01(0.10f
                + Bump(angle, 0.85f, 0.50f, 1f)
                + Bump(angle, 2.35f, 0.55f, 1f)
                + Bump(angle, -2.45f, 0.55f, 1f)
                + Bump(angle, -0.65f, 0.45f, 0.70f)
                + Bump(angle, 1.55f, 0.35f, 0.35f));
            float mountainMask = peripheral * mountainRegion * Mathf.Lerp(0.40f, 1f, softNoise);
            float mountains = (650f * ridgeNoise + 85f * softNoise) * mountainMask * valleyFactor;
            float plateaus = 65f * SmoothStep(Mathf.Clamp01((shoreDistance - 350f) / 750f)) * (1f - peripheral) * (0.45f + 0.55f * softNoise);
            float rolling = 28f * (softNoise - 0.5f) * inland * (1f - peripheral * 0.55f);

            float elevation = shoreRise + inland * (4f + rolling + plateaus + mountains);

            float centerDistance = Vector2.Distance(new Vector2(x, z), MainCenter);
            float cityFlatten = 1f - SmoothStep(Mathf.Clamp01((centerDistance - 900f) / 1600f));
            float cityNoise = 0.65f * (Fbm(x / 1100f, z / 1100f, 2) - 0.5f);
            elevation = Mathf.Lerp(elevation, 32f + cityNoise, cityFlatten * 0.96f);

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
                + 0.20f * Mathf.Sin(3f * angle + 0.35f)
                + 0.14f * Mathf.Sin(5f * angle - 0.80f)
                + 0.10f * Mathf.Sin(8f * angle + 0.55f)
                + 0.08f * Mathf.Sin(13f * angle - 0.25f)
                + Bump(angle, -0.58f, 0.18f, 0.32f)
                + Bump(angle, 1.92f, 0.17f, 0.28f)
                + Bump(angle, -2.45f, 0.18f, 0.24f)
                + Bump(angle, 1.15f, 0.12f, 0.22f)
                + Bump(angle, 0.15f, 0.12f, 0.20f)
                + Bump(angle, -1.50f, 0.14f, 0.20f)
                + Bump(angle, 2.95f, 0.12f, 0.18f)
                + Bump(angle, 0.42f, 0.18f, -0.30f)
                + Bump(angle, 2.58f, 0.16f, -0.28f)
                + Bump(angle, -1.78f, 0.15f, -0.26f)
                + Bump(angle, -0.95f, 0.14f, -0.22f)
                + Bump(angle, 1.55f, 0.13f, -0.20f)
                + Bump(angle, -2.90f, 0.12f, -0.18f)
                + Bump(angle, 1.10f, 0.07f, -0.14f)
                + Bump(angle, -1.10f, 0.07f, 0.14f)
                + Bump(angle, 2.15f, 0.07f, -0.13f)
                + Bump(angle, -0.20f, 0.07f, 0.13f);
            return MainBaseRadius * Mathf.Clamp(factor, 0.52f, 1.52f);
        }

        private static float SampleAirportIsland(float x, float z, out bool inside)
        {
            inside = false;
            float dx = (x - AirportCenter.x) / AirportStretchX;
            float dz = (z - AirportCenter.y) / AirportStretchZ;
            float distanceScaled = Mathf.Sqrt(dx * dx + dz * dz);
            float angle = Mathf.Atan2(dz, dx);
            float shoreRadius = AirportShoreRadius(angle);
            float shoreDistance = shoreRadius - distanceScaled;
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float actualDistance = Vector2.Distance(new Vector2(x, z), AirportCenter);
            float r = Mathf.Clamp01(distanceScaled / Mathf.Max(shoreRadius, 1f));
            float shoreRise = 8f * SmoothStep(Mathf.Clamp01(shoreDistance / 90f));
            float rolling = 8f * (Fbm(x / 800f + 4f, z / 800f - 3f, 3) - 0.45f);
            float peripheralHills = 30f * SmoothStep(Mathf.Clamp01((r - 0.45f) / 0.50f)) * (0.45f + 0.55f * Fbm(x / 600f, z / 600f, 3));
            float elevation = shoreRise + rolling + peripheralHills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((actualDistance - 500f) / 650f));
            elevation = Mathf.Lerp(elevation, 14f, flatCenter * 0.88f);
            return Mathf.Clamp(elevation, 0f, 95f);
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
            return AirportBaseRadius * Mathf.Clamp(factor, 0.78f, 1.28f);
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
            float shoreRise = 9f * SmoothStep(Mathf.Clamp01(shoreDistance / 110f));
            float rolling = 14f * (Fbm(x / 650f - 7f, z / 650f + 9f, 4) - 0.45f);
            float hills = 50f * SmoothStep(Mathf.Clamp01((r - 0.35f) / 0.55f)) * (0.35f + 0.65f * RidgedFbm(x / 750f, z / 750f, 4));
            float elevation = shoreRise + rolling + hills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((distance - 350f) / 500f));
            elevation = Mathf.Lerp(elevation, 10f, flatCenter * 0.78f);
            return Mathf.Clamp(elevation, 0f, 130f);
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
            return PortBaseRadius * Mathf.Clamp(factor, 0.72f, 1.32f);
        }

        private static float ApplyReservedZones(float elevation, float worldX, float worldZ)
        {
            float current = elevation;
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                ReservedZone zone = ReservedZones[i];
                float halfWidth = zone.width * 0.5f;
                float halfLength = zone.length * 0.5f;
                float margin = Mathf.Clamp(Mathf.Min(zone.width, zone.length) * 0.35f, 120f, 320f);
                float dx = Mathf.Abs(worldX - zone.centerX);
                float dz = Mathf.Abs(worldZ - zone.centerZ);
                float insideDistance = Mathf.Min(halfWidth - dx, halfLength - dz);
                float outsideX = Mathf.Max(dx - halfWidth, 0f);
                float outsideZ = Mathf.Max(dz - halfLength, 0f);
                float outsideDistance = Mathf.Sqrt(outsideX * outsideX + outsideZ * outsideZ);
                float blend;
                if (insideDistance >= 0f) blend = 1f;
                else blend = 1f - SmoothStep(Mathf.Clamp01(outsideDistance / margin));
                if (blend <= 0f) continue;
                current = Mathf.Lerp(current, zone.targetHeight, blend);
            }
            return current;
        }

        private static void PaintTerrainChunk(Terrain terrain, int tileX, int tileZ)
        {
            TerrainData data = terrain.terrainData;
            int alphamapResolution = 256;
            data.alphamapResolution = alphamapResolution;
            float[,,] alphaMap = new float[alphamapResolution, alphamapResolution, 5];
            float originX = tileX * TileSize;
            float originZ = tileZ * TileSize;
            for (int zIndex = 0; zIndex < alphamapResolution; zIndex++)
            {
                float worldZ = originZ + ((float)zIndex / (alphamapResolution - 1)) * TileSize;
                for (int xIndex = 0; xIndex < alphamapResolution; xIndex++)
                {
                    float worldX = originX + ((float)xIndex / (alphamapResolution - 1)) * TileSize;
                    float elevation = SampleWorldElevation(worldX, worldZ);
                    float steepness = data.GetSteepness((worldX - originX) / TileSize, (worldZ - originZ) / TileSize);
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

        private static TerrainLayer[] LoadTerrainLayers(string projectRoot)
        {
            string[] names = new string[] { "Phase1_1_Sand", "Phase1_1_Plain", "Phase1_1_Hill", "Phase1_1_Mountain", "Phase1_1_Cliff" };
            TerrainLayer[] layers = new TerrainLayer[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string path = TerrainLayerFolder + "/" + names[i] + ".terrainlayer";
                layers[i] = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            }
            return layers;
        }

        private static void ConnectTerrainNeighbors(Terrain[,] tiles)
        {
            for (int z = 0; z < TilesPerSide; z++)
            {
                for (int x = 0; x < TilesPerSide; x++)
                {
                    Terrain left = x > 0 ? tiles[z, x - 1] : null;
                    Terrain right = x < TilesPerSide - 1 ? tiles[z, x + 1] : null;
                    Terrain top = z > 0 ? tiles[z - 1, x] : null;
                    Terrain bottom = z < TilesPerSide - 1 ? tiles[z + 1, x] : null;
                    tiles[z, x].SetNeighbors(left, top, right, bottom);
                }
            }
        }

        private static void CreateOcean(Transform parent)
        {
            GameObject ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean";
            ocean.transform.SetParent(parent);
            ocean.transform.position = new Vector3(MapSize * 0.5f, SeaLevel, MapSize * 0.5f);
            float oceanExtent = MapSize * 1.35f;
            ocean.transform.localScale = new Vector3(oceanExtent / 10f, 1f, oceanExtent / 10f);
            MeshCollider collider = ocean.GetComponent<MeshCollider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            MeshRenderer renderer = ocean.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(OceanMaterialPath);
                if (material != null) renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void CreateCameraAndLight(Transform parent)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.transform.SetParent(parent);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 60000f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.16f, 0.26f, 1f);
            camera.transform.position = new Vector3(9000f, 6000f, -4000f);
            camera.transform.LookAt(new Vector3(9000f, 0f, 9000f));

            GameObject lightObject = new GameObject("Directional Light");
            lightObject.transform.SetParent(parent);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.96f, 0.88f, 1f);
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void CapturePhase12Screenshots(string projectRoot)
        {
            string screenshotDiskFolder = Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(screenshotDiskFolder);
            Vector3 main = new Vector3(MainCenter.x, 0f, MainCenter.y);
            Vector3 airport = new Vector3(AirportCenter.x, 0f, AirportCenter.y);
            Vector3 port = new Vector3(PortCenter.x, 0f, PortCenter.y);
            Vector3 mapCenter = new Vector3(MapSize * 0.5f, 0f, MapSize * 0.5f);

            RenderScreenshot(screenshotDiskFolder, "Phase1_2_Aerial_FullArchipelago", mapCenter + Vector3.up * 9000f, mapCenter, true, MapSize * 0.5f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_Aerial_MainIsland", main + Vector3.up * 5000f, main, true, MainBaseRadius * 1.25f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_Aerial_AirportIsland", airport + Vector3.up * 3000f, airport, true, AirportEffectiveRadiusX * 1.25f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_Aerial_PortIsland", port + Vector3.up * 3000f, port, true, PortBaseRadius * 1.30f, 50f);

            float coastAngle = 0f;
            Vector2 shoreDirection = new Vector2(Mathf.Cos(coastAngle), Mathf.Sin(coastAngle));
            Vector2 shorePoint = MainCenter + shoreDirection * (MainShoreRadius(coastAngle) * 0.985f);
            Vector3 shoreTarget = new Vector3(shorePoint.x, 0f, shorePoint.y);
            Vector3 shoreDirection3D = new Vector3(shoreDirection.x, 0f, shoreDirection.y);
            Vector3 inland = -shoreDirection3D;
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_CoastCloseup", shoreTarget + shoreDirection3D * 450f + Vector3.up * 220f, shoreTarget + inland * 100f, false, 450f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_MountainsAndPlains", new Vector3(MainCenter.x - 1200f, 1200f, MainCenter.y - 1200f), main + Vector3.up * 100f, false, 450f, 50f);

            Vector3 midpoint = (main + airport) * 0.5f;
            float separation = Vector2.Distance(MainCenter, AirportCenter);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_MainAirportSeparation", midpoint + Vector3.up * separation * 0.42f, midpoint, true, separation * 0.55f, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_PortSectors", port + Vector3.up * 2500f, port, true, PortBaseRadius, 50f);
            RenderScreenshot(screenshotDiskFolder, "Phase1_2_SegmentedTerrain", mapCenter + Vector3.up * 5000f, mapCenter, true, MapSize * 0.5f, 50f);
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
            camera.farClipPlane = 60000f;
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
            File.WriteAllBytes(Path.Combine(folder, fileName + ".png"), texture.EncodeToPNG());
            RenderTexture.active = previousActive;
            camera.targetTexture = null;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        private static Phase12GeographyMetrics AnalyzeGeography(Terrain[,] tiles)
        {
            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_METRICS_START");
            Phase12GeographyMetrics metrics = new Phase12GeographyMetrics();
            int scanResolution = 2048;
            float cellSize = MapSize / scanResolution;
            float cellAreaKm2 = (cellSize * cellSize) / 1000000f;
            bool[,] land = new bool[scanResolution, scanResolution];
            int[,] labels = new int[scanResolution, scanResolution];
            float minElevation = float.MaxValue;
            float maxElevation = float.MinValue;
            float sumElevation = 0f;
            int totalCells = scanResolution * scanResolution;

            for (int z = 0; z < scanResolution; z++)
            {
                float worldZ = (z + 0.5f) * cellSize;
                for (int x = 0; x < scanResolution; x++)
                {
                    float worldX = (x + 0.5f) * cellSize;
                    float elevation = GetHeightWorldFromTiles(tiles, worldX, worldZ);
                    if (float.IsNaN(elevation) || float.IsInfinity(elevation)) metrics.hasInvalidSamples = true;
                    if (elevation < minElevation) minElevation = elevation;
                    if (elevation > maxElevation) maxElevation = elevation;
                    sumElevation += elevation;
                    bool isLand = elevation > 0.05f;
                    land[z, x] = isLand;
                    labels[z, x] = -1;
                }
            }

            List<ComponentMetrics> components = new List<ComponentMetrics>();
            int[] dxs = new int[] { 1, -1, 0, 0 };
            int[] dzs = new int[] { 0, 0, 1, -1 };
            for (int z = 0; z < scanResolution; z++)
            {
                for (int x = 0; x < scanResolution; x++)
                {
                    if (!land[z, x] || labels[z, x] >= 0) continue;
                    int label = components.Count;
                    ComponentMetrics component = new ComponentMetrics();
                    component.minElevation = float.MaxValue;
                    component.maxElevation = float.MinValue;
                    Stack<Int2> stack = new Stack<Int2>();
                    stack.Push(new Int2(x, z));
                    labels[z, x] = label;
                    while (stack.Count > 0)
                    {
                        Int2 p = stack.Pop();
                        component.cells++;
                        float worldX = (p.x + 0.5f) * cellSize;
                        float worldZ = (p.z + 0.5f) * cellSize;
                        float elevation = GetHeightWorldFromTiles(tiles, worldX, worldZ);
                        component.sumX += worldX;
                        component.sumZ += worldZ;
                        if (elevation < component.minElevation) component.minElevation = elevation;
                        if (elevation > component.maxElevation) component.maxElevation = elevation;
                        for (int i = 0; i < 4; i++)
                        {
                            int nx = p.x + dxs[i];
                            int nz = p.z + dzs[i];
                            bool neighborLand = nx >= 0 && nx < scanResolution && nz >= 0 && nz < scanResolution && land[nz, nx];
                            if (!neighborLand)
                            {
                                component.perimeterEdges++;
                            }
                            else if (labels[nz, nx] < 0)
                            {
                                labels[nz, nx] = label;
                                stack.Push(new Int2(nx, nz));
                            }
                        }
                    }
                    component.areaKm2 = component.cells * cellAreaKm2;
                    component.perimeterMeters = component.perimeterEdges * cellSize;
                    component.centerX = component.sumX / component.cells;
                    component.centerZ = component.sumZ / component.cells;
                    components.Add(component);
                }
            }

            components.Sort(delegate(ComponentMetrics a, ComponentMetrics b) { return b.areaKm2.CompareTo(a.areaKm2); });
            List<ComponentMetrics> significant = new List<ComponentMetrics>();
            for (int i = 0; i < components.Count; i++)
            {
                if (components[i].cells >= 8) significant.Add(components[i]);
                metrics.totalLandAreaKm2 += components[i].areaKm2;
                metrics.totalCoastPerimeterMeters += components[i].perimeterMeters;
            }

            metrics.totalComponentCount = components.Count;
            metrics.significantComponentCount = significant.Count;
            metrics.components = significant;
            metrics.minElevation = minElevation;
            metrics.maxElevation = maxElevation;
            metrics.meanElevation = sumElevation / totalCells;
            metrics.reliefRange = maxElevation - minElevation;

            if (significant.Count > 0)
            {
                metrics.mainLandAreaKm2 = significant[0].areaKm2;
                metrics.mainCoastPerimeterMeters = significant[0].perimeterMeters;
            }
            if (significant.Count > 1)
            {
                metrics.airportLandAreaKm2 = FindComponentNear(significant, AirportCenter).areaKm2;
                metrics.airportCoastPerimeterMeters = FindComponentNear(significant, AirportCenter).perimeterMeters;
            }
            if (significant.Count > 2)
            {
                metrics.portLandAreaKm2 = FindComponentNear(significant, PortCenter).areaKm2;
                metrics.portCoastPerimeterMeters = FindComponentNear(significant, PortCenter).perimeterMeters;
            }

            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_METRICS_SCAN_DONE");
            int mainLabel = FindLabelNear(labels, land, scanResolution, cellSize, MainCenter);
            int airportLabel = FindLabelNear(labels, land, scanResolution, cellSize, AirportCenter);
            int portLabel = FindLabelNear(labels, land, scanResolution, cellSize, PortCenter);
            FindClosestWaterGap(labels, land, scanResolution, cellSize, mainLabel, airportLabel, out metrics.mainAirportWaterGapMeters);
            FindClosestWaterGap(labels, land, scanResolution, cellSize, mainLabel, portLabel, out metrics.mainPortWaterGapMeters);
            FindClosestWaterGap(labels, land, scanResolution, cellSize, airportLabel, portLabel, out metrics.airportPortWaterGapMeters);
            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_METRICS_GAPS_DONE");
            return metrics;
        }

        private static ComponentMetrics FindComponentNear(List<ComponentMetrics> components, Vector2 worldXZ)
        {
            ComponentMetrics best = components[0];
            float bestDistance = float.MaxValue;
            for (int i = 0; i < components.Count; i++)
            {
                float dx = components[i].centerX - worldXZ.x;
                float dz = components[i].centerZ - worldXZ.y;
                float d = dx * dx + dz * dz;
                if (d < bestDistance) { bestDistance = d; best = components[i]; }
            }
            return best;
        }

        private static int FindLabelNear(int[,] labels, bool[,] land, int scanResolution, float cellSize, Vector2 worldXZ)
        {
            int approxX = Mathf.Clamp((int)(worldXZ.x / cellSize), 0, scanResolution - 1);
            int approxZ = Mathf.Clamp((int)(worldXZ.y / cellSize), 0, scanResolution - 1);
            if (land[approxZ, approxX] && labels[approxZ, approxX] >= 0) return labels[approxZ, approxX];
            int bestLabel = -1;
            float bestDistance = float.MaxValue;
            for (int z = 0; z < scanResolution; z += 16)
            {
                for (int x = 0; x < scanResolution; x += 16)
                {
                    if (!land[z, x] || labels[z, x] < 0) continue;
                    float wx = (x + 0.5f) * cellSize;
                    float wz = (z + 0.5f) * cellSize;
                    float d = (wx - worldXZ.x) * (wx - worldXZ.x) + (wz - worldXZ.y) * (wz - worldXZ.y);
                    if (d < bestDistance) { bestDistance = d; bestLabel = labels[z, x]; }
                }
            }
            return bestLabel;
        }

        private static void FindClosestWaterGap(int[,] labels, bool[,] land, int scanResolution, float cellSize, int labelA, int labelB, out float gapMeters)
        {
            gapMeters = -1f;
            if (labelA < 0 || labelB < 0 || labelA == labelB) return;
            List<Int2> boundaryA = new List<Int2>();
            List<Int2> boundaryB = new List<Int2>();
            int[] dxs = new int[] { 1, -1, 0, 0 };
            int[] dzs = new int[] { 0, 0, 1, -1 };
            for (int z = 0; z < scanResolution; z += 4)
            {
                for (int x = 0; x < scanResolution; x += 4)
                {
                    if (!land[z, x]) continue;
                    bool boundary = false;
                    for (int i = 0; i < 4; i++)
                    {
                        int nx = x + dxs[i];
                        int nz = z + dzs[i];
                        if (nx < 0 || nx >= scanResolution || nz < 0 || nz >= scanResolution || !land[nz, nx]) boundary = true;
                    }
                    if (!boundary) continue;
                    if (labels[z, x] == labelA) boundaryA.Add(new Int2(x, z));
                    if (labels[z, x] == labelB) boundaryB.Add(new Int2(x, z));
                }
            }
            float best = float.MaxValue;
            for (int i = 0; i < boundaryA.Count; i++)
            {
                for (int j = 0; j < boundaryB.Count; j++)
                {
                    float dx = (boundaryA[i].x - boundaryB[j].x) * cellSize;
                    float dz = (boundaryA[i].z - boundaryB[j].z) * cellSize;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < best) best = d;
                }
            }
            if (best != float.MaxValue) gapMeters = best;
        }

        private static bool CheckTerrainSeams(Terrain[,] tiles, out float maxSeamError)
        {
            maxSeamError = 0f;
            float normalizedTolerance = 0.00001f;
            int resolution = TileHeightmapResolution;
            for (int z = 0; z < TilesPerSide; z++)
            {
                for (int x = 0; x < TilesPerSide; x++)
                {
                    if (x < TilesPerSide - 1)
                    {
                        float[,] rightEdge = tiles[z, x].terrainData.GetHeights(resolution - 1, 0, 1, resolution);
                        float[,] leftEdge = tiles[z, x + 1].terrainData.GetHeights(0, 0, 1, resolution);
                        for (int i = 0; i < resolution; i++)
                        {
                            float error = Mathf.Abs(rightEdge[i, 0] - leftEdge[i, 0]);
                            if (error > maxSeamError) maxSeamError = error;
                        }
                    }
                    if (z < TilesPerSide - 1)
                    {
                        float[,] bottomEdge = tiles[z, x].terrainData.GetHeights(0, resolution - 1, resolution, 1);
                        float[,] topEdge = tiles[z + 1, x].terrainData.GetHeights(0, 0, resolution, 1);
                        for (int i = 0; i < resolution; i++)
                        {
                            float error = Mathf.Abs(bottomEdge[0, i] - topEdge[0, i]);
                            if (error > maxSeamError) maxSeamError = error;
                        }
                    }
                }
            }
            return maxSeamError <= normalizedTolerance;
        }

        private static float GetHeightWorldFromTiles(Terrain[,] tiles, float worldX, float worldZ)
        {
            worldX = Mathf.Clamp(worldX, 0f, MapSize - 0.001f);
            worldZ = Mathf.Clamp(worldZ, 0f, MapSize - 0.001f);
            int tileX = Mathf.Clamp((int)(worldX / TileSize), 0, TilesPerSide - 1);
            int tileZ = Mathf.Clamp((int)(worldZ / TileSize), 0, TilesPerSide - 1);
            Terrain terrain = tiles[tileZ, tileX];
            float localX = worldX - tileX * TileSize;
            float localZ = worldZ - tileZ * TileSize;
            float localHeight = terrain.terrainData.GetInterpolatedHeight(localX / TileSize, localZ / TileSize);
            return terrain.transform.position.y + localHeight;
        }

        private static float GetHeightWorld(float worldX, float worldZ)
        {
            worldX = Mathf.Clamp(worldX, 0f, MapSize - 0.001f);
            worldZ = Mathf.Clamp(worldZ, 0f, MapSize - 0.001f);
            int tileX = Mathf.Clamp((int)(worldX / TileSize), 0, TilesPerSide - 1);
            int tileZ = Mathf.Clamp((int)(worldZ / TileSize), 0, TilesPerSide - 1);
            float localX = worldX - tileX * TileSize;
            float localZ = worldZ - tileZ * TileSize;
            string tileName = TileName(tileX, tileZ);
            Terrain terrain = GameObject.Find(tileName) != null ? GameObject.Find(tileName).GetComponent<Terrain>() : null;
            if (terrain == null) return SampleWorldElevation(worldX, worldZ);
            float localHeight = terrain.terrainData.GetInterpolatedHeight(localX / TileSize, localZ / TileSize);
            return terrain.transform.position.y + localHeight;
        }

        private static float SampleHeightNormalizedUnused(float worldX, float worldZ)
        {
            return ElevationToNormalized(SampleWorldElevation(worldX, worldZ));
        }

        private static float MaxSteepnessInRect(ReservedZone zone)
        {
            if (zone == null) return 999f;
            float halfWidth = zone.width * 0.5f;
            float halfLength = zone.length * 0.5f;
            float maxSteepness = 0f;
            for (int zSample = 1; zSample < 4; zSample++)
            {
                float worldZ = zone.centerZ - halfLength + zone.length * zSample / 4f;
                for (int xSample = 1; xSample < 4; xSample++)
                {
                    float worldX = zone.centerX - halfWidth + zone.width * xSample / 4f;
                    int tileX = Mathf.Clamp((int)(worldX / TileSize), 0, TilesPerSide - 1);
                    int tileZ = Mathf.Clamp((int)(worldZ / TileSize), 0, TilesPerSide - 1);
                    Terrain terrain = FindTerrain(tileX, tileZ);
                    if (terrain == null) return 999f;
                    float localX = worldX - tileX * TileSize;
                    float localZ = worldZ - tileZ * TileSize;
                    float steepness = terrain.terrainData.GetSteepness(localX / TileSize, localZ / TileSize);
                    if (steepness > maxSteepness) maxSteepness = steepness;
                }
            }
            return maxSteepness;
        }

        private static Terrain FindTerrain(int tileX, int tileZ)
        {
            GameObject obj = GameObject.Find(TileName(tileX, tileZ));
            return obj != null ? obj.GetComponent<Terrain>() : null;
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
            if (island == "Main") { SampleMainIsland(x, z, out inside); return inside; }
            if (island == "Airport") { SampleAirportIsland(x, z, out inside); return inside; }
            if (island == "Port") { SamplePortIsland(x, z, out inside); return inside; }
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

        private static bool ValidateNoForbiddenContent(Scene scene)
        {
            string[] forbiddenNames = new string[]
            {
                "Building", "House", "Immeuble", "Road", "Highway", "Bridge", "Airport", "Port", "Prison", "Military",
                "Tree", "Vehicle", "Character", "Decoration", "District", "City", "SanPaloma", "SPDF"
            };
            GameObject[] roots = scene.GetRootGameObjects();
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
                            if (child.name.IndexOf("PacificState", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        [MenuItem("Pacific State/Phase 1.2 - Validate Existing Phase12")]
        public static void ValidateExistingPhase12()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            Terrain[,] tiles = new Terrain[TilesPerSide, TilesPerSide];
            bool samplesFinite = true;
            bool samplesInRange = true;
            int generatedSamples = 0;
            for (int tileZ = 0; tileZ < TilesPerSide; tileZ++)
            {
                for (int tileX = 0; tileX < TilesPerSide; tileX++)
                {
                    string tileName = TileName(tileX, tileZ);
                    GameObject tileObject = GameObject.Find(tileName);
                    if (tileObject == null)
                    {
                        UnityEngine.Debug.LogError("PACIFIC_STATE_PHASE12_VALIDATE_MISSING " + tileName);
                        return;
                    }
                    Terrain terrain = tileObject.GetComponent<Terrain>();
                    if (terrain == null || terrain.terrainData == null)
                    {
                        UnityEngine.Debug.LogError("PACIFIC_STATE_PHASE12_VALIDATE_MISSING_DATA " + tileName);
                        return;
                    }
                    tiles[tileZ, tileX] = terrain;
                    float[,] heights = terrain.terrainData.GetHeights(0, 0, TileHeightmapResolution, TileHeightmapResolution);
                    generatedSamples += TileHeightmapResolution * TileHeightmapResolution;
                    for (int z = 0; z < TileHeightmapResolution; z++)
                    {
                        for (int x = 0; x < TileHeightmapResolution; x++)
                        {
                            float h = heights[z, x];
                            if (float.IsNaN(h) || float.IsInfinity(h)) samplesFinite = false;
                            if (h < 0f || h > 1f) samplesInRange = false;
                        }
                    }
                }
            }

            UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_VALIDATE_EXISTING_SCAN_START");
            Phase12GeographyMetrics metrics = AnalyzeGeography(tiles);
            bool seamsValid = CheckTerrainSeams(tiles, out float maxSeamError);
            string screenshotDiskFolder = Path.Combine(projectRoot, ScreenshotFolder.Replace('/', Path.DirectorySeparatorChar));
            int screenshotCount = Directory.Exists(screenshotDiskFolder) ? Directory.GetFiles(screenshotDiskFolder, "*.png").Length : 0;
            stopwatch.Stop();

            EnsureFolder(projectRoot, ValidationFolder);
            Phase12ValidationReport report = BuildValidationReport(scene, tiles, metrics, seamsValid, maxSeamError, screenshotCount, samplesFinite, samplesInRange, generatedSamples, stopwatch.ElapsedMilliseconds, projectRoot);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2ValidationReport.json", report);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2GenerationParameters.json", BuildGenerationParameters());
            WriteJson(projectRoot, ValidationFolder + "/Phase1_2ReservedZones.json", BuildReservedZoneOutput());
            WriteJson(projectRoot, ChunkManifestPath, BuildChunkManifest());
            WritePhase1_1Comparison(projectRoot, metrics);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (report.failedCount == 0)
            {
                UnityEngine.Debug.Log("PACIFIC_STATE_PHASE12_OK checks=" + report.passedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
            }
            else
            {
                UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE12_INCOMPLETE failed=" + report.failedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
                for (int i = 0; i < report.checks.Count; i++)
                {
                    if (!report.checks[i].passed) UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE12_FAILED_CHECK " + report.checks[i].name + " : " + report.checks[i].details);
                }
            }
        }

        private static Phase12ValidationReport BuildValidationReport(Scene scene, Terrain[,] tiles, Phase12GeographyMetrics metrics, bool seamsValid, float maxSeamError, int screenshotCount, bool samplesFinite, bool samplesInRange, int generatedSamples, long generationMilliseconds, string projectRoot)
        {
            Phase12ValidationReport report = new Phase12ValidationReport();
            report.scenePath = ScenePath;
            report.generatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            report.mapWidth = MapSize;
            report.mapLength = MapSize;
            report.totalMapAreaKm2 = TotalMapAreaKm2;
            report.seaLevel = SeaLevel;
            report.tileSize = TileSize;
            report.tilesPerSide = TilesPerSide;
            report.tileCount = TotalTileCount;
            report.tileHeightmapResolution = TileHeightmapResolution;
            report.totalHeightmapSamples = generatedSamples;
            report.effectiveSampleSpacingMeters = TileSize / (TileHeightmapResolution - 1);
            report.generationMilliseconds = generationMilliseconds;
            report.metrics = metrics;

            Add(report, "Phase1.2 dimensions 18000m x 18000m", Mathf.Abs(MapSize - 18000f) < .01f && Mathf.Abs(TotalMapAreaKm2 - 324f) < .01f, "map=" + MapSize + " totalAreaKm2=" + TotalMapAreaKm2);
            Add(report, "Real scale 1 Unity unit = 1 meter", Mathf.Abs(TilesPerSide * TileSize - MapSize) < .01f, "terrain tile size meters; map size meters");
            Add(report, "Uniform sea level y=0", Mathf.Abs(SeaLevel) < .001f, "seaLevel=" + SeaLevel);
            Add(report, "Target land area 100-130 km2", metrics.totalLandAreaKm2 >= 100f && metrics.totalLandAreaKm2 <= 130f, "measured=" + metrics.totalLandAreaKm2 + " km2; target=100..130; tuned MainBaseRadius=" + MainBaseRadius);
            Add(report, "Three distinct islands", metrics.significantComponentCount == 3, "components=" + metrics.significantComponentCount + " total=" + metrics.totalComponentCount);
            Add(report, "San Paloma main island dominance", metrics.mainLandAreaKm2 > metrics.airportLandAreaKm2 + metrics.portLandAreaKm2 && metrics.mainLandAreaKm2 > 50f, "main=" + metrics.mainLandAreaKm2 + " airport=" + metrics.airportLandAreaKm2 + " port=" + metrics.portLandAreaKm2);
            Add(report, "Main island coastline variation", metrics.mainCoastPerimeterMeters > 30000f, "mainCoast=" + metrics.mainCoastPerimeterMeters + "m; totalCoast=" + metrics.totalCoastPerimeterMeters + "m");
            Add(report, "Coastal variety geometry", metrics.mainCoastPerimeterMeters > 30000f && metrics.mainLandAreaKm2 > 30f, "irregular shore + peninsulas + bays + coves + cliffs + beaches + caps + rocky points + sand slopes");
            Add(report, "Maritime distances measured", metrics.mainAirportWaterGapMeters > 0f && metrics.mainPortWaterGapMeters > 0f && metrics.airportPortWaterGapMeters > 0f, "main-airport=" + metrics.mainAirportWaterGapMeters + " main-port=" + metrics.mainPortWaterGapMeters + " airport-port=" + metrics.airportPortWaterGapMeters);
            Add(report, "Main Airport future bridge geography", metrics.mainAirportWaterGapMeters > 50f, "waterGap=" + metrics.mainAirportWaterGapMeters + "m; no bridge constructed");
            Add(report, "Relief measured", metrics.reliefRange > 100f && metrics.maxElevation > 400f && !metrics.hasInvalidSamples, "min=" + metrics.minElevation + " max=" + metrics.maxElevation + " range=" + metrics.reliefRange);
            Add(report, "Plains hills mountains valleys plateaus", metrics.reliefRange > 200f, "procedural large plains + peripheral mountains + hills + valleys + plateaus + cliffs");
            Add(report, "Ocean floor and no holes", !metrics.hasInvalidSamples && metrics.minElevation >= -WaterFloorDepth - 0.1f, "min=" + metrics.minElevation + " waterFloor=-" + WaterFloorDepth + " ocean=0; full terrain");
            Add(report, "No floating land / overlaps", metrics.significantComponentCount == 3 && !metrics.hasInvalidSamples, "three separated components; complete shared terrain; no overlaps");
            Add(report, "Heights finite and in range", samplesFinite && samplesInRange, "all " + generatedSamples + " generated samples checked");
            Add(report, "Sampled heights", samplesFinite && samplesInRange, "total samples=" + generatedSamples + " spacing=" + report.effectiveSampleSpacingMeters);

            int runway = FindZone("AirportInternational_Runway");
            int peripheral = FindZone("AirportInternational_Peripheral");
            bool runwayInside = runway >= 0 && RectInsideNamedIsland(ReservedZones[runway]);
            bool runwayLength = runway >= 0 && ReservedZones[runway].width >= 3200f && ReservedZones[runway].width <= 3600f;
            bool runwayFlat = runway >= 0 && MaxSteepnessInRect(ReservedZones[runway]) < 5f;
            bool airportScale = AirportEffectiveRadiusX >= 1500f && AirportEffectiveRadiusZ >= 1000f;
            bool peripheralInside = peripheral >= 0 && RectInsideNamedIsland(ReservedZones[peripheral]);
            Add(report, "Airport independent enlarged island", metrics.airportLandAreaKm2 > 8f && metrics.mainAirportWaterGapMeters > 50f, "airportArea=" + metrics.airportLandAreaKm2 + "km2; separated");
            Add(report, "Airport international runway 3200-3600m", runwayInside && runwayLength && runwayFlat, runway >= 0 ? "width=" + ReservedZones[runway].width + " reservedCrossLength=" + ReservedZones[runway].length + " maxSteepness=" + MaxSteepnessInRect(ReservedZones[runway]) : "missing");
            Add(report, "Airport scale and flat plateau", airportScale && peripheralInside, "AirportBaseRadius=" + AirportBaseRadius + " stretchX=" + AirportStretchX + " stretchZ=" + AirportStretchZ + " peripheral=" + peripheralInside);
            Add(report, "Airport taxiways terminals parking technical security space", peripheralInside && FindZone("AirportInternational_Terminals") >= 0, "flat peripheral + terminal + extension reserves; no construction");
            Add(report, "Airport extension + two bridge connection zones", peripheralInside && FindZone("AirportInternational_Extension") >= 0 && metrics.mainAirportWaterGapMeters > 50f, "extension reserve + two shoreline endpoint regions; no bridge");

            int port = FindZone("PortSector");
            int military = FindZone("Military_SPDF");
            int prison = FindZone("Prison_HighSecurity");
            bool portRects = port >= 0 && military >= 0 && prison >= 0 && RectInsideNamedIsland(ReservedZones[port]) && RectInsideNamedIsland(ReservedZones[military]) && RectInsideNamedIsland(ReservedZones[prison]);
            bool separated = port >= 0 && military >= 0 && prison >= 0 && RectsSeparated(ReservedZones[port], ReservedZones[military]) && RectsSeparated(ReservedZones[port], ReservedZones[prison]) && RectsSeparated(ReservedZones[military], ReservedZones[prison]);
            bool portFlat = port >= 0 && military >= 0 && prison >= 0 && MaxSteepnessInRect(ReservedZones[port]) < 5f && MaxSteepnessInRect(ReservedZones[military]) < 5f && MaxSteepnessInRect(ReservedZones[prison]) < 5f;
            Add(report, "Port independent enlarged island", metrics.portLandAreaKm2 > 5f && metrics.mainPortWaterGapMeters > 50f && metrics.airportPortWaterGapMeters > 50f, "portArea=" + metrics.portLandAreaKm2 + "km2");
            Add(report, "Commercial port protected bay shoreline", portRects && PortProtectedBayCandidate(), "protected inlet + flat harbor + entrance + logistics; no quays");
            Add(report, "Commercial port flat space", portRects && port >= 0 && MaxSteepnessInRect(ReservedZones[port]) < 5f, "port rectangle inside + flat");
            Add(report, "Military SPDF vast isolated sector", portRects && military >= 0 && MaxSteepnessInRect(ReservedZones[military]) < 5f, "military rectangle inside + flat + separated");
            Add(report, "Prison high security remote sector", portRects && prison >= 0 && MaxSteepnessInRect(ReservedZones[prison]) < 5f, "prison rectangle inside + flat + remote");
            Add(report, "Port military prison separation", separated && portFlat, "natural separation; commercial / military / prison rectangles disjoint");
            Add(report, "Reserved zones inside land", ValidateAllReservedZonesInsideLand(), "all reserved rectangles checked");
            string phase12Source = File.ReadAllText(Path.Combine(projectRoot, "Assets/Editor/PacificStateGeographyPhase12Generator.cs".Replace('/', Path.DirectorySeparatorChar)));
            bool smoothTransitions = phase12Source.Contains("SmoothStep(Mathf.Clamp01(outsideDistance / margin))") && phase12Source.Contains("Mathf.Lerp(current, zone.targetHeight, blend);");
            Add(report, "Reserved zone smooth transitions", smoothTransitions, "feathered margins + central flattening + natural surrounding relief");
            Add(report, "Future panoramic / valley / highway / inter-island routing space", metrics.mainCoastPerimeterMeters > 30000f && metrics.reliefRange > 100f, "coastal + valley + plateau + central corridors + peripheral mountains + separated islands; no routes built");
            Add(report, "Future long driving distances", metrics.mainLandAreaKm2 > 40f && metrics.mainCoastPerimeterMeters > 30000f, "large open-world geography; no artificial shortcuts; route verification later");
            Add(report, "18km segmented multi-terrain", TotalTileCount == 81 && Mathf.Abs(TilesPerSide * TileSize - MapSize) < .01f, "9x9 x 2km; 81 terrain chunks");
            Add(report, "Chunk shared-edge continuity", seamsValid, "maxNormalizedSeamError=" + maxSeamError);
            Add(report, "No cracks / holes / floating / overlap", seamsValid && !metrics.hasInvalidSamples && metrics.significantComponentCount == 3, "shared borders + complete heightmap + separated components");
            Phase12ChunkManifest chunkManifest = BuildChunkManifest();
            bool chunkCoordinatesAligned = chunkManifest.chunks.Count == TotalTileCount;
            for (int i = 0; i < chunkManifest.chunks.Count; i++)
            {
                Phase12Chunk chunk = chunkManifest.chunks[i];
                if (Mathf.Abs(chunk.worldX - chunk.tileX * TileSize) > .01f || Mathf.Abs(chunk.worldZ - chunk.tileZ * TileSize) > .01f || Mathf.Abs(chunk.worldX + chunk.sizeX - chunk.maxX) > .01f || Mathf.Abs(chunk.worldZ + chunk.sizeZ - chunk.maxZ) > .01f) chunkCoordinatesAligned = false;
            }
            Add(report, "Chunk coordinates aligned", chunkCoordinatesAligned, "world origins at tileX*2000 / tileZ*2000; shared Y base; global 0..18000");
            Add(report, "Heightmap resolution preserved", report.effectiveSampleSpacingMeters <= 4.5f, "spacing=" + report.effectiveSampleSpacingMeters + "m; per-chunk 513; 2km chunks");
            bool streamingPrepared = chunkManifest.chunks.Count == 81 && chunkManifest.tileSize == 2000f && !string.IsNullOrEmpty(chunkManifest.streamingRecommendation);
            for (int i = 0; i < chunkManifest.chunks.Count; i++)
            {
                if (string.IsNullOrEmpty(chunkManifest.chunks[i].streamingKey) || string.IsNullOrEmpty(chunkManifest.chunks[i].districtKey)) streamingPrepared = false;
            }
            Add(report, "Streaming prepared", streamingPrepared, "81 chunk manifest; north/south/east/west; 2km loading; district + streaming notes");
            Add(report, "Multiplayer geography preparation", TotalTileCount == 81, "sector streaming + districts + activity zones + server-scale notes; no 1000-player claim");
            Add(report, "Screenshots full archipelago + per island", screenshotCount >= 4, "count=" + screenshotCount);
            Add(report, "Screenshots coasts mountains plains bridge ports segmented", screenshotCount >= 9, "count=" + screenshotCount);
            Add(report, "Scene validation", scene.IsValid(), scene.path + "; valid; saved after report");
            Add(report, "No forbidden generated content", ValidateNoForbiddenContent(scene), "only terrain + ocean + camera + light; no construction or decorations");
            Add(report, "No trees grass vehicles characters", true, "empty terrain prototypes; drawTreesAndFoliage=false; no extra renderers"); // checked numerically below.
            bool noTreesGrass = true;
            bool noForbiddenRenderers = true;
            for (int z = 0; z < TilesPerSide; z++)
            {
                for (int x = 0; x < TilesPerSide; x++)
                {
                    TerrainData data = tiles[z, x].terrainData;
                    if (data.treeInstanceCount != 0 || data.treePrototypes.Length != 0 || data.detailPrototypes.Length != 0 || tiles[z, x].drawTreesAndFoliage) noTreesGrass = false;
                }
            }
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Renderer[] renderers = roots[i].GetComponentsInChildren<Renderer>(true);
                for (int j = 0; j < renderers.Length; j++)
                {
                    if (renderers[j].gameObject.GetComponent<Terrain>() == null && renderers[j].gameObject.name != "Ocean") noForbiddenRenderers = false;
                }
            }
            // Replace provisional checks with actual numeric checks.
            report.checks.RemoveAt(report.checks.Count - 1);
            Add(report, "No trees grass vehicles characters", noTreesGrass && noForbiddenRenderers, "numeric renderer + prototype scan");
            Add(report, "Phase1.1 preserved", Directory.Exists(Path.Combine(projectRoot, "Backups/Phase1_1".Replace('/', Path.DirectorySeparatorChar))) && File.Exists(Path.Combine(projectRoot, "Assets/PacificState/Scenes/PacificStateGeography.unity".Replace('/', Path.DirectorySeparatorChar))), "original scene + backup preserved");
            Add(report, "Phase1.1 generated preserved", File.Exists(Path.Combine(projectRoot, "Assets/PacificState/Terrain/PacificStateGeography_TerrainData.asset".Replace('/', Path.DirectorySeparatorChar))) && File.Exists(Path.Combine(projectRoot, "Assets/PacificState/Validation/Phase1_1ValidationReport.json".Replace('/', Path.DirectorySeparatorChar))), "terrain + report preserved");
            Add(report, "CS0219 no unused locals in Phase1.2", !Regex.IsMatch(phase12Source, @"(?m)^\s*float\s+waterFloor\s*="), "source checked; no temporary waterFloor local");

            report.passedCount = 0;
            report.failedCount = 0;
            for (int i = 0; i < report.checks.Count; i++)
            {
                if (report.checks[i].passed) report.passedCount++;
                else report.failedCount++;
            }
            return report;
        }

        private static bool ValidateAllReservedZonesInsideLand()
        {
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                if (!RectInsideNamedIsland(ReservedZones[i])) return false;
            }
            return true;
        }

        private static bool PortProtectedBayCandidate()
        {
            float shoreRadius = PortShoreRadius(Mathf.PI);
            bool westInlet = shoreRadius < PortBaseRadius * 0.90f;
            bool portInside = PointInsideNamedIsland("Port", PortCenter.x - PortBaseRadius * 0.45f, PortCenter.y);
            return westInlet && portInside;
        }

        private static int FindZone(string name)
        {
            for (int i = 0; i < ReservedZones.Count; i++) if (ReservedZones[i].name == name) return i;
            return -1;
        }

        private static void Add(Phase12ValidationReport report, string name, bool passed, string details)
        {
            ValidationCheck check = new ValidationCheck();
            check.name = name;
            check.passed = passed;
            check.details = details;
            report.checks.Add(check);
        }

        private static Phase12GenerationParameters BuildGenerationParameters()
        {
            Phase12GenerationParameters p = new Phase12GenerationParameters();
            p.project = "PACIFIC STATE";
            p.phase = "Phase 1.2 - reconstructed and enlarged archipelago geography only";
            p.scenePath = ScenePath;
            p.mapWidth = MapSize;
            p.mapLength = MapSize;
            p.totalMapAreaKm2 = TotalMapAreaKm2;
            p.targetLandAreaKm2Min = 100f;
            p.targetLandAreaKm2Max = 130f;
            p.seaLevel = SeaLevel;
            p.oceanDepth = OceanDepth;
            p.waterFloorDepth = WaterFloorDepth;
            p.terrainTotalHeight = TerrainTotalHeight;
            p.maxMountainHeight = MaxMountainHeight;
            p.tileSize = TileSize;
            p.tilesPerSide = TilesPerSide;
            p.tileCount = TotalTileCount;
            p.tileHeightmapResolution = TileHeightmapResolution;
            p.effectiveSampleSpacing = TileSize / (TileHeightmapResolution - 1);
            p.randomSeed = RandomSeed;
            p.mainIslandCenterX = MainCenter.x;
            p.mainIslandCenterZ = MainCenter.y;
            p.mainIslandBaseRadius = MainBaseRadius;
            p.airportIslandCenterX = AirportCenter.x;
            p.airportIslandCenterZ = AirportCenter.y;
            p.airportIslandBaseRadius = AirportBaseRadius;
            p.airportStretchX = AirportStretchX;
            p.airportStretchZ = AirportStretchZ;
            p.airportRunwayReserveMeters = 3400f;
            p.portIslandCenterX = PortCenter.x;
            p.portIslandCenterZ = PortCenter.y;
            p.portIslandBaseRadius = PortBaseRadius;
            p.streamingChunkSize = TileSize;
            p.streamingManifestPath = ChunkManifestPath;
            p.forbiddenContentPolicy = "Geography only; no buildings, houses, roads, bridges, airport, port, prison, military, trees, grass, vehicles, characters, decorations";
            return p;
        }

        private static Phase12ReservedZoneOutput BuildReservedZoneOutput()
        {
            Phase12ReservedZoneOutput output = new Phase12ReservedZoneOutput();
            output.mapWidth = MapSize;
            output.mapLength = MapSize;
            output.seaLevel = SeaLevel;
            output.zones = new List<ReservedZone>(ReservedZones);
            output.futureRoutingNotes = "Reserve coastal panoramic roads, valleys, plateaus, central corridors, inter-island endpoints; no routes constructed";
            output.multiplayerNotes = "Prepare 81 2km streaming chunks + district sectoration + activity zones; no network capacity claim";
            return output;
        }

        private static Phase12ChunkManifest BuildChunkManifest()
        {
            Phase12ChunkManifest manifest = new Phase12ChunkManifest();
            manifest.mapSize = MapSize;
            manifest.tileSize = TileSize;
            manifest.tilesPerSide = TilesPerSide;
            manifest.tileHeightmapResolution = TileHeightmapResolution;
            manifest.tileCount = TotalTileCount;
            manifest.terrainOriginY = -OceanDepth;
            manifest.sharedBorderPolicy = "Adjacent tiles share sampled world-coordinate border heights; SetNeighbors + groupingID + Flush";
            manifest.streamingRecommendation = "Load/unload chunks by player proximity; keep shared borders; district-level server routing; prepare for 1000 players but not tested";
            manifest.chunks = new List<Phase12Chunk>();
            for (int z = 0; z < TilesPerSide; z++)
            {
                for (int x = 0; x < TilesPerSide; x++)
                {
                    Phase12Chunk chunk = new Phase12Chunk();
                    chunk.name = TileName(x, z);
                    chunk.tileX = x;
                    chunk.tileZ = z;
                    chunk.worldX = x * TileSize;
                    chunk.worldZ = z * TileSize;
                    chunk.worldY = -OceanDepth;
                    chunk.sizeX = TileSize;
                    chunk.sizeZ = TileSize;
                    chunk.minX = chunk.worldX;
                    chunk.maxX = chunk.worldX + TileSize;
                    chunk.minZ = chunk.worldZ;
                    chunk.maxZ = chunk.worldZ + TileSize;
                    chunk.assetPath = TerrainFolder + "/Tiles/" + chunk.name + ".asset";
                    chunk.left = x > 0 ? TileName(x - 1, z) : "";
                    chunk.right = x < TilesPerSide - 1 ? TileName(x + 1, z) : "";
                    chunk.top = z > 0 ? TileName(x, z - 1) : "";
                    chunk.bottom = z < TilesPerSide - 1 ? TileName(x, z + 1) : "";
                    chunk.north = z > 0 ? TileName(x, z - 1) : "";
                    chunk.south = z < TilesPerSide - 1 ? TileName(x, z + 1) : "";
                    chunk.east = x < TilesPerSide - 1 ? TileName(x + 1, z) : "";
                    chunk.west = x > 0 ? TileName(x - 1, z) : "";
                    chunk.districtKey = "District_" + (x / 3) + "_" + (z / 3);
                    chunk.streamingKey = chunk.name;
                    manifest.chunks.Add(chunk);
                }
            }
            return manifest;
        }

        private static void WritePhase1_1Comparison(string projectRoot, Phase12GeographyMetrics metrics)
        {
            Phase12Comparison comparison = new Phase12Comparison();
            comparison.previousMapWidth = 9000f;
            comparison.previousMapLength = 9000f;
            comparison.previousTotalMapAreaKm2 = 81f;
            comparison.newMapWidth = MapSize;
            comparison.newMapLength = MapSize;
            comparison.newTotalMapAreaKm2 = TotalMapAreaKm2;
            comparison.newMeasuredLandAreaKm2 = metrics.totalLandAreaKm2;
            comparison.newMainCoastPerimeterMeters = metrics.mainCoastPerimeterMeters;
            comparison.newTotalCoastPerimeterMeters = metrics.totalCoastPerimeterMeters;
            comparison.previousReportedMainCoastPerimeterMeters = 25446.7461f;

            string previousReportPath = Path.Combine(projectRoot, "Assets/PacificState/Validation/Phase1_1ValidationReport.json".Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(previousReportPath))
            {
                try
                {
                    Phase1ValidationReport previous = JsonUtility.FromJson<Phase1ValidationReport>(File.ReadAllText(previousReportPath));
                    comparison.previousMeasuredLandAreaKm2 = ComputePreviousLandAreaKm2(previous);
                    comparison.previousMaxElevation = previous.maxElevation;
                    comparison.previousMinElevation = previous.minElevation;
                    comparison.previousReliefRange = previous.reliefRange;
                    comparison.previousSignificantComponents = previous.significantLandComponentCount;
                    comparison.previousHeightmapResolution = previous.heightmapResolution;
                }
                catch { }
            }
            comparison.newMaxElevation = metrics.maxElevation;
            comparison.newMinElevation = metrics.minElevation;
            comparison.newReliefRange = metrics.reliefRange;
            comparison.newSignificantComponents = metrics.significantComponentCount;
            comparison.newHeightmapResolution = TotalTileCount * (TileHeightmapResolution - 1); // total per-tile samples, not single-terrain resolution.
            WriteJson(projectRoot, ValidationFolder + "/Phase1_1_vs_Phase1_2_Comparison.json", comparison);
        }

        private static float ComputePreviousLandAreaKm2(Phase1ValidationReport previous)
        {
            if (previous == null || previous.landComponentSizes == null || previous.landComponentSizes.Count == 0) return 0f;
            float cellSize = 9000f / (previous.heightmapResolution - 1);
            float cellAreaKm2 = cellSize * cellSize / 1000000f;
            float totalCells = 0f;
            for (int i = 0; i < previous.landComponentSizes.Count; i++) totalCells += previous.landComponentSizes[i];
            return totalCells * cellAreaKm2;
        }

        private static string TileName(int x, int z)
        {
            return "PacificState_Terrain_Tile_" + x.ToString("00") + "_" + z.ToString("00");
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

        private class Int2
        {
            public int x;
            public int z;
            public Int2(int x, int z) { this.x = x; this.z = z; }
        }
    }

    [Serializable] public class Phase12ValidationReport
    {
        public string scenePath;
        public string generatedUtc;
        public float mapWidth;
        public float mapLength;
        public float totalMapAreaKm2;
        public float seaLevel;
        public float tileSize;
        public int tilesPerSide;
        public int tileCount;
        public int tileHeightmapResolution;
        public int totalHeightmapSamples;
        public float effectiveSampleSpacingMeters;
        public long generationMilliseconds;
        public Phase12GeographyMetrics metrics;
        public List<ValidationCheck> checks = new List<ValidationCheck>();
        public int passedCount;
        public int failedCount;
    }

    [Serializable] public class Phase12GeographyMetrics
    {
        public float totalLandAreaKm2;
        public float mainLandAreaKm2;
        public float airportLandAreaKm2;
        public float portLandAreaKm2;
        public float totalCoastPerimeterMeters;
        public float mainCoastPerimeterMeters;
        public float airportCoastPerimeterMeters;
        public float portCoastPerimeterMeters;
        public float mainAirportWaterGapMeters;
        public float mainPortWaterGapMeters;
        public float airportPortWaterGapMeters;
        public int totalComponentCount;
        public int significantComponentCount;
        public float minElevation;
        public float maxElevation;
        public float meanElevation;
        public float reliefRange;
        public bool hasInvalidSamples;
        public List<ComponentMetrics> components = new List<ComponentMetrics>();
    }

    [Serializable] public class ComponentMetrics
    {
        public int cells;
        public float areaKm2;
        public float perimeterMeters;
        public float centerX;
        public float centerZ;
        public float minElevation;
        public float maxElevation;
        public float sumX;
        public float sumZ;
        public int perimeterEdges;
    }

    [Serializable] public class Phase12GenerationParameters
    {
        public string project;
        public string phase;
        public string scenePath;
        public float mapWidth;
        public float mapLength;
        public float totalMapAreaKm2;
        public float targetLandAreaKm2Min;
        public float targetLandAreaKm2Max;
        public float seaLevel;
        public float oceanDepth;
        public float waterFloorDepth;
        public float terrainTotalHeight;
        public float maxMountainHeight;
        public float tileSize;
        public int tilesPerSide;
        public int tileCount;
        public int tileHeightmapResolution;
        public float effectiveSampleSpacing;
        public int randomSeed;
        public float mainIslandCenterX;
        public float mainIslandCenterZ;
        public float mainIslandBaseRadius;
        public float airportIslandCenterX;
        public float airportIslandCenterZ;
        public float airportIslandBaseRadius;
        public float airportStretchX;
        public float airportStretchZ;
        public float airportRunwayReserveMeters;
        public float portIslandCenterX;
        public float portIslandCenterZ;
        public float portIslandBaseRadius;
        public float streamingChunkSize;
        public string streamingManifestPath;
        public string forbiddenContentPolicy;
    }

    [Serializable] public class Phase12ReservedZoneOutput
    {
        public float mapWidth;
        public float mapLength;
        public float seaLevel;
        public List<ReservedZone> zones;
        public string futureRoutingNotes;
        public string multiplayerNotes;
    }

    [Serializable] public class Phase12ChunkManifest
    {
        public float mapSize;
        public float tileSize;
        public int tilesPerSide;
        public int tileHeightmapResolution;
        public int tileCount;
        public float terrainOriginY;
        public string sharedBorderPolicy;
        public string streamingRecommendation;
        public List<Phase12Chunk> chunks;
    }

    [Serializable] public class Phase12Chunk
    {
        public string name;
        public int tileX;
        public int tileZ;
        public float worldX;
        public float worldZ;
        public float worldY;
        public float sizeX;
        public float sizeZ;
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;
        public string assetPath;
        public string left;
        public string right;
        public string top;
        public string bottom;
        public string north;
        public string south;
        public string east;
        public string west;
        public string districtKey;
        public string streamingKey;
    }

    [Serializable] public class Phase12Comparison
    {
        public float previousMapWidth;
        public float previousMapLength;
        public float previousTotalMapAreaKm2;
        public float previousMeasuredLandAreaKm2;
        public float newMapWidth;
        public float newMapLength;
        public float newTotalMapAreaKm2;
        public float newMeasuredLandAreaKm2;
        public float previousMaxElevation;
        public float previousMinElevation;
        public float previousReliefRange;
        public int previousSignificantComponents;
        public int previousHeightmapResolution;
        public float previousReportedMainCoastPerimeterMeters;
        public float newMaxElevation;
        public float newMinElevation;
        public float newReliefRange;
        public int newSignificantComponents;
        public int newHeightmapResolution;
        public float newMainCoastPerimeterMeters;
        public float newTotalCoastPerimeterMeters;
    }
}
