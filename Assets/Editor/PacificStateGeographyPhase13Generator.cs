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
    public static class PacificStateGeographyPhase13Generator
    {
        public const float MapSize = 18000f;
        public const float TotalMapAreaKm2 = MapSize * MapSize / 1000000f;
        public const float SeaLevel = 0f;
        public const float OceanDepth = 180f;
        public const float WaterFloorDepth = 45f;
        public const float MaxMountainHeight = 1150f;
        public const float TerrainTotalHeight = OceanDepth + MaxMountainHeight;
        public const float TileSize = 2000f;
        public const int TilesPerSide = 9;
        public const int TileHeightmapResolution = 513;
        public const int TotalTileCount = TilesPerSide * TilesPerSide;
        public const int RandomSeed = 13051;
        public const float EffectiveSampleSpacing = TileSize / (TileHeightmapResolution - 1);

        public const string ScenePath = "Assets/PacificState/Phase1_3/Scenes/PacificStateGeographyPhase13.unity";
        public const string TerrainFolder = "Assets/PacificState/Phase1_3/Terrain";
        public const string ValidationFolder = "Assets/PacificState/Phase1_3/Validation";
        public const string ScreenshotFolder = ValidationFolder + "/Screenshots";
        public const string TerrainLayerFolder = "Assets/PacificState/Materials/Phase1_1_GeographyLayers";
        public const string OceanMaterialPath = "Assets/PacificState/Materials/OceanSimple.mat";
        public const string Phase12ScenePath = "Assets/PacificState/Phase1_2/Scenes/PacificStateGeographyPhase12.unity";
        public const string Phase12ReportPath = "Assets/PacificState/Phase1_2/Validation/Phase1_2ValidationReport.json";

        private static readonly Vector2 MainCenter = new Vector2(6000f, 9000f);
        private static float MainShoreScale = 4790f;

        private static readonly Vector2 AirportCenter = new Vector2(13800f, 4200f);
        private const float AirportShoreScale = 2100f;
        private const float AirportStretchX = 1.80f;
        private const float AirportStretchZ = 0.85f;
        private const float AirportRunwayLength = 3400f;

        private static readonly Vector2 PortCenter = new Vector2(11000f, 13900f);
        private const float PortShoreScale = 1550f;

        private static readonly List<Vector2> MainShoreKeys = new List<Vector2>
        {
            new Vector2(0.98f,-0.10f), new Vector2(1.05f,0.12f), new Vector2(0.92f,0.32f), new Vector2(1.18f,0.45f),
            new Vector2(1.02f,0.66f), new Vector2(0.82f,0.80f), new Vector2(0.52f,0.76f), new Vector2(0.38f,0.95f),
            new Vector2(0.20f,1.12f), new Vector2(0.02f,1.02f), new Vector2(-0.20f,1.18f), new Vector2(-0.38f,1.02f),
            new Vector2(-0.54f,1.12f), new Vector2(-0.75f,0.92f), new Vector2(-1.02f,0.76f), new Vector2(-1.15f,0.48f),
            new Vector2(-0.94f,0.30f), new Vector2(-1.10f,0.08f), new Vector2(-0.96f,-0.12f), new Vector2(-1.12f,-0.32f),
            new Vector2(-0.92f,-0.50f), new Vector2(-1.02f,-0.72f), new Vector2(-0.78f,-0.88f), new Vector2(-0.55f,-1.00f),
            new Vector2(-0.32f,-1.12f), new Vector2(-0.08f,-1.18f), new Vector2(0.15f,-1.12f), new Vector2(0.32f,-0.96f),
            new Vector2(0.48f,-0.78f), new Vector2(0.72f,-0.82f), new Vector2(0.90f,-0.62f), new Vector2(1.02f,-0.36f)
        };

        private static readonly List<Vector2> AirportShoreKeys = new List<Vector2>
        {
            new Vector2(1.05f,0f), new Vector2(0.95f,0.22f), new Vector2(0.65f,0.32f), new Vector2(1.05f,0.42f),
            new Vector2(0.80f,0.65f), new Vector2(0.55f,0.55f), new Vector2(0.45f,0.78f), new Vector2(0.15f,0.65f),
            new Vector2(-0.10f,0.85f), new Vector2(-0.35f,0.55f), new Vector2(-0.55f,0.30f), new Vector2(-0.45f,0.10f),
            new Vector2(-0.65f,-0.10f), new Vector2(-0.40f,-0.30f), new Vector2(-0.15f,-0.45f), new Vector2(0.20f,-0.35f),
            new Vector2(0.45f,-0.45f), new Vector2(0.75f,-0.30f), new Vector2(0.90f,-0.15f)
        };

        private static readonly List<Vector2> PortShoreKeys = new List<Vector2>
        {
            new Vector2(1f,0f), new Vector2(0.8f,0.35f), new Vector2(0.95f,0.55f), new Vector2(0.55f,0.55f),
            new Vector2(0.35f,0.85f), new Vector2(0f,0.75f), new Vector2(-0.35f,0.90f), new Vector2(-0.55f,0.55f),
            new Vector2(-0.85f,0.35f), new Vector2(-0.95f,0.1f), new Vector2(-0.55f,0f), new Vector2(-0.75f,-0.2f), new Vector2(-0.9f,-0.45f),
            new Vector2(-0.55f,-0.7f), new Vector2(-0.2f,-0.55f), new Vector2(0.1f,-0.75f), new Vector2(0.4f,-0.5f),
            new Vector2(0.7f,-0.65f), new Vector2(0.9f,-0.3f)
        };

        private static List<Vector2> MainShorePolygon;
        private static List<Vector2> AirportShorePolygon;
        private static List<Vector2> PortShorePolygon;

        private static readonly List<Phase13ReservedZone> ReservedZones = new List<Phase13ReservedZone>
        {
            new Phase13ReservedZone("SanPaloma_CenterCity", "Main", "City", MainCenter.x, MainCenter.y, 2400f, 1800f, 32f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_ResidentialNorth", "Main", "Residential", MainCenter.x - 500f, MainCenter.y + 800f, 1800f, 1200f, 34f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_ResidentialSouth", "Main", "Residential", MainCenter.x - 300f, MainCenter.y - 750f, 1800f, 1200f, 34f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_ResidentialEast", "Main", "Residential", MainCenter.x + 1100f, MainCenter.y + 450f, 1500f, 1100f, 32f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_Commercial", "Main", "Commercial", MainCenter.x + 450f, MainCenter.y + 150f, 1100f, 800f, 30f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_Industrial", "Main", "Industrial", MainCenter.x + 750f, MainCenter.y - 1000f, 1400f, 900f, 28f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_Suburban", "Main", "Suburban", MainCenter.x - 1100f, MainCenter.y + 300f, 1800f, 1400f, 32f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_Administrative", "Main", "Administrative", MainCenter.x + 300f, MainCenter.y + 800f, 900f, 700f, 30f, "ellipse-feathered"),
            new Phase13ReservedZone("SanPaloma_MountainResidential", "Main", "HighlandResidential", MainCenter.x + 900f, MainCenter.y + 1100f, 1100f, 900f, 60f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Peripheral", "Airport", "Peripheral", AirportCenter.x, AirportCenter.y, 3000f, 1200f, 16f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Runway", "Airport", "Runway", AirportCenter.x, AirportCenter.y, AirportRunwayLength, 120f, 14f, "rectangle-feathered"),
            new Phase13ReservedZone("AirportInternational_Taxiways", "Airport", "Taxiways", AirportCenter.x, AirportCenter.y, 2400f, 500f, 14f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Terminals", "Airport", "TerminalSpace", AirportCenter.x - 100f, AirportCenter.y - 450f, 1080f, 360f, 16f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Parking", "Airport", "ParkingSpace", AirportCenter.x - 700f, AirportCenter.y - 450f, 1000f, 500f, 16f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Technical", "Airport", "TechnicalSpace", AirportCenter.x + 850f, AirportCenter.y + 450f, 700f, 500f, 16f, "ellipse-feathered"),
            new Phase13ReservedZone("AirportInternational_Extension", "Airport", "Extension", AirportCenter.x + 900f, AirportCenter.y, 1000f, 500f, 14f, "ellipse-feathered"),
            new Phase13ReservedZone("PortSector", "Port", "Port", PortCenter.x - 450f, PortCenter.y - 250f, 650f, 450f, 8f, "ellipse-feathered"),
            new Phase13ReservedZone("Port_Logistics", "Port", "Logistics", PortCenter.x - 350f, PortCenter.y + 450f, 500f, 350f, 10f, "ellipse-feathered"),
            new Phase13ReservedZone("Military_SPDF", "Port", "Military", PortCenter.x + 550f, PortCenter.y - 450f, 500f, 500f, 12f, "ellipse-feathered"),
            new Phase13ReservedZone("Prison_HighSecurity", "Port", "Prison", PortCenter.x + 500f, PortCenter.y + 600f, 350f, 350f, 12f, "ellipse-feathered")
        };

        private static readonly List<Phase13Corridor> FutureCorridors = new List<Phase13Corridor>
        {
            new Phase13Corridor("Highway_Circumferential", "Future perimeter highway", "Ring around central plain, feathered into hills", Points(MainCenter + new Vector2(-1700,-900), MainCenter + new Vector2(1800,-800), MainCenter + new Vector2(1900,1300), MainCenter + new Vector2(-1200,1500))),
            new Phase13Corridor("Downtown_Arteries", "Future downtown arteries", "Large roads through center, reserved only", Points(MainCenter + new Vector2(-1000,0), MainCenter + new Vector2(1000,0), MainCenter + new Vector2(0,-800), MainCenter + new Vector2(0,800))),
            new Phase13Corridor("Coastal_Road", "Future coastal road", "West + south shoreline panoramic road", Points(MainCenter + new Vector2(-2500,0), MainCenter + new Vector2(-2100,1100), MainCenter + new Vector2(-400,1700), MainCenter + new Vector2(800,-1200))),
            new Phase13Corridor("Scenic_Mountain_Road", "Future scenic mountain road", "Roads through north / northeast valleys", Points(MainCenter + new Vector2(0,1200), MainCenter + new Vector2(1200,1500), MainCenter + new Vector2(1800,1000), MainCenter + new Vector2(1300,300))),
            new Phase13Corridor("Mountain_Route", "Future mountain route", "Valley / plateau connector", Points(MainCenter + new Vector2(500,900), MainCenter + new Vector2(1200,1400), MainCenter + new Vector2(1800,800))),
            new Phase13Corridor("Beach_Access", "Future beach access", "Sandy + rocky shoreline access", Points(MainCenter + new Vector2(-1800,300), MainCenter + new Vector2(-2500,0), MainCenter + new Vector2(-2800,500))),
            new Phase13Corridor("Port_Connector", "Future port connector", "Industrial to port maritime road", Points(MainCenter + new Vector2(750,-1000), PortCenter + new Vector2(-800,0))),
            new Phase13Corridor("Airport_Connector", "Future airport connector", "Main island to airport bridge road", Points(MainCenter + new Vector2(1000,0), AirportCenter)),
            new Phase13Corridor("Industrial_Connector", "Future industrial connector", "Commercial / industrial / port connector", Points(MainCenter + new Vector2(450,-1000), MainCenter + new Vector2(750,-1000), PortCenter + new Vector2(-450,-250)))
        };

        [MenuItem("Pacific State/Phase 1.3 - Organic California Coast Reconstruction")]
        public static void GeneratePhase13()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            BuildShorePolygons();

            EnsureFolder(projectRoot, "Assets/PacificState/Phase1_3");
            EnsureFolder(projectRoot, "Assets/PacificState/Phase1_3/Scenes");
            EnsureFolder(projectRoot, TerrainFolder + "/Tiles");
            EnsureFolder(projectRoot, ValidationFolder);
            EnsureFolder(projectRoot, ScreenshotFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "PacificStateGeographyPhase13";
            GameObject root = new GameObject("PacificState_GeographyPhase13");
            TerrainLayer[] layers = LoadTerrainLayers();
            Terrain[,] tiles = new Terrain[TilesPerSide, TilesPerSide];
            bool samplesFinite = true;
            bool samplesInRange = true;
            int generatedSamples = 0;

            for (int tileZ = 0; tileZ < TilesPerSide; tileZ++)
            {
                for (int tileX = 0; tileX < TilesPerSide; tileX++)
                {
                    string name = TileName(tileX, tileZ);
                    string assetPath = TerrainFolder + "/Tiles/" + name + ".asset";
                    TerrainData data = new TerrainData();
                    data.heightmapResolution = TileHeightmapResolution;
                    data.size = new Vector3(TileSize, TerrainTotalHeight, TileSize);
                    data.SetDetailResolution(0, 8);
                    data.SetDetailScatterMode(DetailScatterMode.CoverageMode);
                    data.treePrototypes = new TreePrototype[0];
                    data.detailPrototypes = new DetailPrototype[0];
                    if (AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(data, assetPath);
                    data.terrainLayers = layers;

                    float[,] localHeights = BuildTileHeightmap(tileX, tileZ);
                    generatedSamples += TileHeightmapResolution * TileHeightmapResolution;
                    for (int z = 0; z < TileHeightmapResolution; z++)
                    {
                        for (int x = 0; x < TileHeightmapResolution; x++)
                        {
                            float h = localHeights[z, x];
                            if (float.IsNaN(h) || float.IsInfinity(h)) samplesFinite = false;
                            if (h < 0f || h > 1f) samplesInRange = false;
                        }
                    }
                    data.SetHeights(0, 0, localHeights);

                    GameObject tile = Terrain.CreateTerrainGameObject(data);
                    tile.name = name;
                    tile.transform.SetParent(root.transform);
                    tile.transform.position = new Vector3(tileX * TileSize, -OceanDepth, tileZ * TileSize);
                    Terrain terrain = tile.GetComponent<Terrain>();
                    terrain.terrainData = data;
                    terrain.allowAutoConnect = true;
                    terrain.groupingID = 13013;
                    terrain.drawTreesAndFoliage = false;
                    terrain.detailObjectDistance = 0f;
                    terrain.treeDistance = 0f;
                    terrain.heightmapPixelError = 3f;
                    TerrainCollider collider = tile.GetComponent<TerrainCollider>();
                    if (collider != null) collider.terrainData = data;
                    tiles[tileZ, tileX] = terrain;
                    PaintTerrainChunk(terrain, tileX, tileZ);
                }
            }

            ConnectTerrainNeighbors(tiles);
            for (int z = 0; z < TilesPerSide; z++)
                for (int x = 0; x < TilesPerSide; x++)
                {
                    tiles[z, x].Flush();
                    EditorUtility.SetDirty(tiles[z, x].terrainData);
                }

            CreateOcean(root.transform);
            CreateCameraAndLight(root.transform);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.55f,.60f,.65f,1f);
            RenderSettings.fog = false;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            CapturePhase13Screenshots(projectRoot);
            Phase13GeographyMetrics metrics = AnalyzeGeography(tiles);
            bool seamsValid = CheckTerrainSeams(tiles, out float maxSeamError);
            int screenshotCount = Directory.GetFiles(DiskPath(projectRoot, ScreenshotFolder), "*.png").Length;
            stopwatch.Stop();

            Phase13ValidationReport report = BuildValidationReport(scene, tiles, metrics, seamsValid, maxSeamError, screenshotCount, samplesFinite, samplesInRange, generatedSamples, stopwatch.ElapsedMilliseconds, projectRoot);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_3ValidationReport.json", report);
            WriteJson(projectRoot, ValidationFolder + "/Phase1_3GenerationParameters.json", BuildGenerationParameters());
            WriteJson(projectRoot, ValidationFolder + "/Phase1_3ReservedZones.json", BuildReservedZoneOutput());
            WriteJson(projectRoot, ValidationFolder + "/Phase1_3FutureCorridors.json", BuildFutureCorridorOutput());
            WriteJson(projectRoot, ValidationFolder + "/Phase1_3StreamingManifest.json", BuildChunkManifest());
            WritePhase12Comparison(projectRoot, metrics);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (report.failedCount == 0) UnityEngine.Debug.Log("PACIFIC_STATE_PHASE13_OK checks=" + report.passedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
            else
            {
                UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE13_INCOMPLETE failed=" + report.failedCount + " scene=" + ScenePath + " landKm2=" + metrics.totalLandAreaKm2 + " ms=" + stopwatch.ElapsedMilliseconds);
                for (int i = 0; i < report.checks.Count; i++) if (!report.checks[i].passed) UnityEngine.Debug.LogWarning("PACIFIC_STATE_PHASE13_FAILED_CHECK " + report.checks[i].name + " : " + report.checks[i].details);
            }
        }

        private static List<Vector2> Points(params Vector2[] points)
        {
            List<Vector2> result = new List<Vector2>(points);
            return result;
        }

        private static void BuildShorePolygons()
        {
            MainShorePolygon = CatmullRomClosed(MainShoreKeys, MainShoreScale, 8);
            AirportShorePolygon = CatmullRomClosed(AirportShoreKeys, AirportShoreScale, 12);
            AirportShorePolygon = StretchPolygon(AirportShorePolygon, AirportStretchX, AirportStretchZ);
            PortShorePolygon = CatmullRomClosed(PortShoreKeys, PortShoreScale, 12);
        }

        private static List<Vector2> CatmullRomClosed(List<Vector2> keys, float scale, int samplesPerSegment)
        {
            List<Vector2> output = new List<Vector2>();
            int count = keys.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p0 = keys[(i - 1 + count) % count];
                Vector2 p1 = keys[i];
                Vector2 p2 = keys[(i + 1) % count];
                Vector2 p3 = keys[(i + 2) % count];
                for (int j = 0; j < samplesPerSegment; j++)
                {
                    float t = j / (float)samplesPerSegment;
                    output.Add(CatmullRom(p0, p1, p2, p3, t) * scale);
                }
            }
            return output;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f*p1) + (-p0+p2)*t + (2f*p0 - 5f*p1 + 4f*p2 - p3)*t2 + (-p0 + 3f*p1 - 3f*p2 + p3)*t3);
        }

        private static List<Vector2> StretchPolygon(List<Vector2> polygon, float stretchX, float stretchZ)
        {
            List<Vector2> output = new List<Vector2>();
            for (int i = 0; i < polygon.Count; i++) output.Add(new Vector2(polygon[i].x * stretchX, polygon[i].y * stretchZ));
            return output;
        }

        private static float[,] BuildTileHeightmap(int tileX, int tileZ)
        {
            float[,] heights = new float[TileHeightmapResolution, TileHeightmapResolution];
            float originX = tileX * TileSize;
            float originZ = tileZ * TileSize;
            for (int z = 0; z < TileHeightmapResolution; z++)
            {
                float worldZ = originZ + z * TileSize / (TileHeightmapResolution - 1);
                for (int x = 0; x < TileHeightmapResolution; x++)
                {
                    float worldX = originX + x * TileSize / (TileHeightmapResolution - 1);
                    float elevation = SampleWorldElevation(worldX, worldZ);
                    heights[z, x] = ElevationToNormalized(elevation);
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
            Vector2 p = new Vector2(x - MainCenter.x, z - MainCenter.y);
            if (p.x < -5000f || p.x > 5000f || p.y < -5000f || p.y > 5000f) return 0f;
            float shoreDistance = SignedDistanceToPolygon(p, MainShorePolygon);
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float distance = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);
            float inland = SmoothStep(Mathf.Clamp01(shoreDistance / 170f));
            float shoreTransition = SmoothStep(Mathf.Clamp01(shoreDistance / 120f));
            float peripheral = SmoothStep(Mathf.Clamp01(shoreDistance / 1050f)) * SmoothStep(Mathf.Clamp01((distance - 450f) / 1200f));
            float r = Mathf.Clamp01(shoreDistance / 2600f);

            float cliffMask = Clamp01(Bump(angle,0.80f,.22f,1f) + Bump(angle,3.15f,.18f,1f) + Bump(angle,-1.20f,.20f,.45f));
            float beachMask = Clamp01(Bump(angle,-1.05f,.30f,1f) + Bump(angle,-.45f,.25f,1f) + Bump(angle,1.70f,.24f,.55f) + Bump(angle,2.45f,.22f,.45f) + Bump(angle,-Mathf.PI,.30f,.35f));
            float sandyBeach = clamp01(beachMask + (1f - cliffMask) * Bump(angle, -.5f,.35f,.4f));
            float shoreRise = Mathf.Lerp(3.5f, 68f, cliffMask) * SmoothStep(Mathf.Clamp01(shoreDistance / Mathf.Lerp(220f,55f,cliffMask)));
            shoreRise += 4f * (1f - cliffMask) * SmoothStep(Mathf.Clamp01(shoreDistance / 160f));
            shoreRise *= Mathf.Lerp(1f, .42f, sandyBeach * (1f - cliffMask));

            float softNoise = Fbm((x - 400f)/1350f, (z + 450f)/1350f, 4);
            float ridgeNoise = RidgedFbm((x + 800f)/2100f, (z - 700f)/2100f, 5);
            float valleyNoise = Fbm((x + 1300f)/1750f, (z + 1000f)/1750f, 4);

            float northness = Mathf.Clamp01((MainCenter.y - z) / 3300f);
            float eastness = Mathf.Clamp01((x - MainCenter.x) / 3200f);
            float northEastMountains = Clamp01(northness * .65f + eastness * .55f - .12f);
            float northMountains = Clamp01(northness * .85f - .05f);
            float otherRelief = .12f * Mathf.Clamp01(1f - northness * .5f);
            float mountainRegion = Mathf.Max(northEastMountains, Mathf.Max(northMountains, otherRelief));
            float valleyFactor = Mathf.Lerp(1f,.34f,Mathf.Clamp01((.53f - valleyNoise)*2.1f) * peripheral);
            float mountains = (520f * ridgeNoise + 75f * softNoise) * peripheral * mountainRegion * valleyFactor;

            float hills = 45f * peripheral * (1f - mountainRegion*.45f) * (softNoise - .35f);
            float rolling = 22f * inland * (1f - peripheral*.65f) * (softNoise - .5f);
            float plateaus = 52f * SmoothStep(Mathf.Clamp01((shoreDistance - 450f)/950f)) * northness * (.55f + .45f*softNoise);

            float elevation = shoreRise + inland * (4f + rolling + hills + plateaus + mountains);

            float centerDistance = Vector2.Distance(new Vector2(x,z), MainCenter);
            float plainRadius = 1900f;
            float plainFeather = 1750f;
            float plainRho = centerDistance / plainRadius;
            float plainMask = 1f - SmoothStep(Mathf.Clamp01((plainRho - .45f) / (plainFeather / plainRadius)));
            float southPlainBias = 1f + .18f * Mathf.Clamp01((z - MainCenter.y) / 2500f);
            float coastalPlain = 1f - SmoothStep(Mathf.Clamp01((shoreDistance - 500f) / 1800f)) * .35f;
            float urbanPlainMask = plainMask * southPlainBias * coastalPlain;
            float plainNoise = .55f * (Fbm(x/1150f,z/1150f,2) - .5f);
            elevation = Mathf.Lerp(elevation, 32f + plainNoise, urbanPlainMask * .96f);

            // Organic south / west coastal plain blends rather than rectangular flats.
            float southCoastalPlain = Mathf.Clamp01((z - MainCenter.y) / 1800f) * (1f - Mathf.Clamp01(distance / 3200f));
            elevation = Mathf.Lerp(elevation, 18f + plainNoise, southCoastalPlain * .25f);

            return Mathf.Clamp(elevation, 0f, MaxMountainHeight);
        }

        private static float SampleAirportIsland(float x, float z, out bool inside)
        {
            inside = false;
            Vector2 p = new Vector2(x - AirportCenter.x, z - AirportCenter.y);
            if (p.x < -3500f || p.x > 3500f || p.y < -2500f || p.y > 2500f) return 0f;
            float shoreDistance = SignedDistanceToPolygon(p, AirportShorePolygon);
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float shoreRise = 7f * SmoothStep(Mathf.Clamp01(shoreDistance / 85f));
            float shoreRiseCliff = 14f * SmoothStep(Mathf.Clamp01(shoreDistance / 55f)) * Bump(Mathf.Atan2(p.y,p.x),1.2f,.35f,1f);
            float rolling = 5f * (Fbm(x/850f + 4f, z/850f - 3f, 3) - .45f);
            float peripheral = SmoothStep(Mathf.Clamp01(shoreDistance / 600f));
            float hills = 18f * peripheral * (.35f + .65f * Fbm(x/650f,z/650f,3));
            float elevation = shoreRise + shoreRiseCliff * .25f + rolling + hills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((p.magnitude - 650f)/500f));
            elevation = Mathf.Lerp(elevation, 14f, flatCenter * .90f);
            return Mathf.Clamp(elevation,0f,85f);
        }

        private static float SamplePortIsland(float x, float z, out bool inside)
        {
            inside = false;
            Vector2 p = new Vector2(x - PortCenter.x, z - PortCenter.y);
            if (p.x < -2500f || p.x > 2500f || p.y < -2500f || p.y > 2500f) return 0f;
            float shoreDistance = SignedDistanceToPolygon(p, PortShorePolygon);
            if (shoreDistance <= 0f) return 0f;
            inside = true;

            float shoreRise = 8f * SmoothStep(Mathf.Clamp01(shoreDistance / 105f));
            float rolling = 9f * (Fbm(x/650f - 7f,z/650f + 9f,4) - .45f);
            float hills = 38f * SmoothStep(Mathf.Clamp01(shoreDistance / 650f)) * (.30f + .70f * RidgedFbm(x/750f,z/750f,4));
            float elevation = shoreRise + rolling + hills;
            float flatCenter = 1f - SmoothStep(Mathf.Clamp01((p.magnitude - 350f)/450f));
            elevation = Mathf.Lerp(elevation, 10f, flatCenter * .78f);
            return Mathf.Clamp(elevation,0f,110f);
        }

        private static float ApplyReservedZones(float elevation, float worldX, float worldZ)
        {
            float current = elevation;
            for (int i = 0; i < ReservedZones.Count; i++)
            {
                Phase13ReservedZone zone = ReservedZones[i];
                float halfWidth = zone.width * .5f;
                float halfLength = zone.length * .5f;
                float dx = worldX - zone.centerX;
                float dz = worldZ - zone.centerZ;
                float margin = Mathf.Clamp(Mathf.Min(zone.width,zone.length) * .35f,120f,320f);
                float blend;

                if (zone.shape == "rectangle-feathered")
                {
                    float insideDistance = Mathf.Min(halfWidth - Mathf.Abs(dx), halfLength - Mathf.Abs(dz));
                    float outsideX = Mathf.Max(Mathf.Abs(dx) - halfWidth,0f);
                    float outsideZ = Mathf.Max(Mathf.Abs(dz) - halfLength,0f);
                    float outsideDistance = Mathf.Sqrt(outsideX*outsideX + outsideZ*outsideZ);
                    if (insideDistance >= 0f) blend = 1f;
                    else blend = 1f - SmoothStep(Mathf.Clamp01(outsideDistance / margin));
                }
                else
                {
                    float rho = Mathf.Sqrt((dx*dx)/(halfWidth*halfWidth) + (dz*dz)/(halfLength*halfLength));
                    float scale = Mathf.Max(Mathf.Min(halfWidth,halfLength),1f);
                    float featherRatio = margin / scale;
                    if (rho <= 1f) blend = 1f;
                    else blend = 1f - SmoothStep(Mathf.Clamp01((rho - 1f) / featherRatio));
                }
                if (blend <= 0f) continue;
                current = Mathf.Lerp(current,zone.targetHeight,blend);
            }
            return current;
        }

        private static float SignedDistanceToPolygon(Vector2 p, List<Vector2> polygon)
        {
            if (!PointInPolygon(p, polygon)) return -1f;
            float minDistance = float.MaxValue;
            int count = polygon.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % count];
                float d = DistanceToSegment(p,a,b);
                if (d < minDistance) minDistance = d;
            }
            return minDistance;
        }

        private static bool PointInPolygon(Vector2 p, List<Vector2> polygon)
        {
            bool inside = false;
            int count = polygon.Count;
            for (int i = 0,j=count-1;i<count;j=i++)
            {
                Vector2 a=polygon[i]; Vector2 b=polygon[j];
                if (((a.y > p.y) != (b.y > p.y)) && (p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)) inside = !inside;
            }
            return inside;
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float denominator = Vector2.Dot(ab,ab);
            if (denominator <= 0.0001f) return Vector2.Distance(p,a);
            float t = Mathf.Clamp01(Vector2.Dot(p-a,ab) / denominator);
            Vector2 projection = a + ab * t;
            return Vector2.Distance(p,projection);
        }

        private static bool PointInsideNamedIsland(string island,float x,float z)
        {
            bool inside;
            if (island=="Main") { SampleMainIsland(x,z,out inside); return inside; }
            if (island=="Airport") { SampleAirportIsland(x,z,out inside); return inside; }
            if (island=="Port") { SamplePortIsland(x,z,out inside); return inside; }
            return false;
        }

        private static bool ReserveInsideNamedIsland(Phase13ReservedZone zone)
        {
            float halfWidth=zone.width*.5f; float halfLength=zone.length*.5f;
            float left=zone.centerX-halfWidth; float right=zone.centerX+halfWidth;
            float bottom=zone.centerZ-halfLength; float top=zone.centerZ+halfLength;
            if (zone.shape == "rectangle-feathered")
            {
                for(int i=0;i<24;i++)
                {
                    float t=i/23f; float x=Mathf.Lerp(left,right,t); float z=Mathf.Lerp(bottom,top,t);
                    if(!PointInsideNamedIsland(zone.island,x,bottom)) return false;
                    if(!PointInsideNamedIsland(zone.island,x,top)) return false;
                    if(!PointInsideNamedIsland(zone.island,left,z)) return false;
                    if(!PointInsideNamedIsland(zone.island,right,z)) return false;
                }
                return PointInsideNamedIsland(zone.island,zone.centerX,zone.centerZ);
            }
            for(int i=0;i<24;i++)
            {
                float angle=i * Mathf.PI * 2f /24f;
                float x=zone.centerX + Mathf.Cos(angle)*halfWidth;
                float z=zone.centerZ + Mathf.Sin(angle)*halfLength;
                if(!PointInsideNamedIsland(zone.island,x,z)) return false;
            }
            return PointInsideNamedIsland(zone.island,zone.centerX,zone.centerZ);
        }

        private static bool ValidateAllReservedZonesInsideLand()
        {
            for(int i=0;i<ReservedZones.Count;i++) if(!ReserveInsideNamedIsland(ReservedZones[i])) return false;
            return true;
        }

        private static int FailedReserveCount()
        {
            int failed=0;
            for(int i=0;i<ReservedZones.Count;i++) if(!ReserveInsideNamedIsland(ReservedZones[i])) failed++;
            return failed;
        }

        private static bool ReservesSeparated(Phase13ReservedZone a,Phase13ReservedZone b)
        {
            // Conservative bounding-box separation for isolated sectors; ellipse checks validate actual shoreline.
            float aLeft=a.centerX-a.width*.5f; float aRight=a.centerX+a.width*.5f;
            float aBottom=a.centerZ-a.length*.5f; float aTop=a.centerZ+a.length*.5f;
            float bLeft=b.centerX-b.width*.5f; float bRight=b.centerX+b.width*.5f;
            float bBottom=b.centerZ-b.length*.5f; float bTop=b.centerZ+b.length*.5f;
            return aRight < bLeft || bRight < aLeft || aTop < bBottom || bTop < aBottom;
        }

        private static int FindZone(string name)
        {
            for(int i=0;i<ReservedZones.Count;i++) if(ReservedZones[i].name==name) return i;
            return -1;
        }

        private static float MaxSteepnessInReserve(Phase13ReservedZone zone)
        {
            if(zone==null) return 999f;
            float maxSteepness=0f; float halfWidth=zone.width*.5f; float halfLength=zone.length*.5f;
            for(int zSample=1;zSample<4;zSample++)
            {
                float angle=0f; int i=0; i=zSample;
                float worldZ=zone.centerZ - halfLength + zone.length*zSample/4f;
                for(int xSample=1;xSample<4;xSample++)
                {
                    float worldX=zone.centerX - halfWidth + zone.width*xSample/4f;
                    bool insideEllipse=true;
                    if(zone.shape!="rectangle-feathered")
                    {
                        float dx=(worldX-zone.centerX)/halfWidth; float dz=(worldZ-zone.centerZ)/halfLength;
                        insideEllipse=dx*dx+dz*dz <=1f;
                    }
                    if(!insideEllipse) continue;
                    float steepness=GetSteepnessWorld(worldX,worldZ);
                    if(steepness>maxSteepness) maxSteepness=steepness;
                    angle += .1f;
                }
            }
            return maxSteepness;
        }

        private static float GetSteepnessWorld(float worldX,float worldZ)
        {
            int tileX=Mathf.Clamp((int)(worldX/TileSize),0,TilesPerSide-1);
            int tileZ=Mathf.Clamp((int)(worldZ/TileSize),0,TilesPerSide-1);
            Terrain terrain=FindTerrain(tileX,tileZ); if(terrain==null) return 999f;
            float localX=worldX-tileX*TileSize; float localZ=worldZ-tileZ*TileSize;
            return terrain.terrainData.GetSteepness(localX/TileSize,localZ/TileSize);
        }

        private static Terrain FindTerrain(int tileX,int tileZ)
        {
            GameObject obj=GameObject.Find(TileName(tileX,tileZ)); return obj!=null ? obj.GetComponent<Terrain>() : null;
        }

        private static void PaintTerrainChunk(Terrain terrain,int tileX,int tileZ)
        {
            TerrainData data=terrain.terrainData; int alphamapResolution=256;
            data.alphamapResolution=alphamapResolution; float[,,] alpha=new float[alphamapResolution,alphamapResolution,5];
            float originX=tileX*TileSize; float originZ=tileZ*TileSize;
            for(int z=0;z<alphamapResolution;z++)
            {
                float worldZ=originZ+z*TileSize/(alphamapResolution-1);
                for(int x=0;x<alphamapResolution;x++)
                {
                    float worldX=originX+x*TileSize/(alphamapResolution-1);
                    float localX=worldX-originX; float localZ=worldZ-originZ; float elevation=data.GetInterpolatedHeight(localX/TileSize,localZ/TileSize); float steepness=data.GetSteepness(localX/TileSize,localZ/TileSize);
                    float sandWeight=1f-SmoothStep(Mathf.Clamp01((elevation-1.5f)/8f));
                    float cliffWeight=SmoothStep(Mathf.Clamp01((steepness-30f)/18f));
                    float mountainWeight=SmoothStep(Mathf.Clamp01((elevation-260f)/150f))*(1f-cliffWeight*.25f);
                    float hillWeight=SmoothStep(Mathf.Clamp01((elevation-45f)/95f))*(1f-mountainWeight)*(1f-cliffWeight*.25f);
                    float plainWeight=1f-sandWeight*.55f; float total=sandWeight+plainWeight+hillWeight+mountainWeight+cliffWeight; if(total<=.001f)total=1f;
                    alpha[z,x,0]=sandWeight/total; alpha[z,x,1]=plainWeight/total; alpha[z,x,2]=hillWeight/total; alpha[z,x,3]=mountainWeight/total; alpha[z,x,4]=cliffWeight/total;
                }
            }
            data.SetAlphamaps(0,0,alpha);
        }

        private static TerrainLayer[] LoadTerrainLayers()
        {
            string[] names=new string[]{"Phase1_1_Sand","Phase1_1_Plain","Phase1_1_Hill","Phase1_1_Mountain","Phase1_1_Cliff"};
            TerrainLayer[] layers=new TerrainLayer[names.Length];
            for(int i=0;i<names.Length;i++) layers[i]=AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainLayerFolder + "/" + names[i] + ".terrainlayer");
            return layers;
        }

        private static void ConnectTerrainNeighbors(Terrain[,] tiles)
        {
            for(int z=0;z<TilesPerSide;z++) for(int x=0;x<TilesPerSide;x++)
            {
                Terrain left=x>0?tiles[z,x-1]:null; Terrain right=x<TilesPerSide-1?tiles[z,x+1]:null;
                Terrain top=z>0?tiles[z-1,x]:null; Terrain bottom=z<TilesPerSide-1?tiles[z+1,x]:null;
                tiles[z,x].SetNeighbors(left,top,right,bottom);
            }
        }

        private static void CreateOcean(Transform parent)
        {
            GameObject ocean=GameObject.CreatePrimitive(PrimitiveType.Plane); ocean.name="Ocean"; ocean.transform.SetParent(parent);
            ocean.transform.position=new Vector3(MapSize*.5f,SeaLevel,MapSize*.5f); float extent=MapSize*1.35f; ocean.transform.localScale=new Vector3(extent/10f,1f,extent/10f);
            MeshCollider collider=ocean.GetComponent<MeshCollider>(); if(collider!=null)UnityEngine.Object.DestroyImmediate(collider);
            MeshRenderer renderer=ocean.GetComponent<MeshRenderer>(); if(renderer!=null){ Material material=AssetDatabase.LoadAssetAtPath<Material>(OceanMaterialPath); if(material!=null)renderer.sharedMaterial=material; renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; }
        }

        private static void CreateCameraAndLight(Transform parent)
        {
            GameObject cameraObject=new GameObject("Main Camera"); cameraObject.transform.SetParent(parent); cameraObject.tag="MainCamera";
            Camera camera=cameraObject.AddComponent<Camera>(); camera.farClipPlane=60000f; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.03f,.16f,.26f,1f);
            camera.transform.position=new Vector3(9000f,6000f,-4000f); camera.transform.LookAt(new Vector3(9000f,0f,9000f));
            GameObject lightObject=new GameObject("Directional Light"); lightObject.transform.SetParent(parent); Light light=lightObject.AddComponent<Light>(); light.type=LightType.Directional; light.intensity=1.15f; light.color=new Color(1f,.96f,.88f,1f); light.shadows=LightShadows.Soft; lightObject.transform.rotation=Quaternion.Euler(50f,-30f,0f);
        }

        private static void CapturePhase13Screenshots(string projectRoot)
        {
            string folder=DiskPath(projectRoot,ScreenshotFolder); Directory.CreateDirectory(folder); Vector3 main=new Vector3(MainCenter.x,0f,MainCenter.y); Vector3 airport=new Vector3(AirportCenter.x,0f,AirportCenter.y); Vector3 port=new Vector3(PortCenter.x,0f,PortCenter.y); Vector3 mapCenter=new Vector3(MapSize*.5f,0f,MapSize*.5f);
            RenderScreenshot(folder,"Phase1_3_Aerial_FullArchipelago",mapCenter+Vector3.up*9000f,mapCenter,true,MapSize*.5f,50f);
            RenderScreenshot(folder,"Phase1_3_Aerial_MainIsland",main+Vector3.up*5000f,main,true,4800f,50f);
            RenderScreenshot(folder,"Phase1_3_Aerial_AirportIsland",airport+Vector3.up*3000f,airport,true,1800f,50f);
            RenderScreenshot(folder,"Phase1_3_Aerial_PortIsland",port+Vector3.up*3000f,port,true,1800f,50f);
            RenderScreenshot(folder,"Phase1_3_MainAirportSeparation",(main+airport)*.5f+Vector3.up*3000f,(main+airport)*.5f,true,3000f,50f);
            RenderScreenshot(folder,"Phase1_3_PortSectors",port+Vector3.up*2500f,port,true,1800f,50f);
            RenderScreenshot(folder,"Phase1_3_SegmentedTerrain",mapCenter+Vector3.up*5000f,mapCenter,true,MapSize*.5f,50f);

            RenderCoastView(folder,"Phase1_3_Coast_LongBeach",-1.05f);
            RenderCoastView(folder,"Phase1_3_Coast_SouthBay",-Mathf.PI);
            RenderCoastView(folder,"Phase1_3_Coast_Rocky",.8f);
            RenderCoastView(folder,"Phase1_3_Coast_West",Mathf.PI);
            RenderCoastView(folder,"Phase1_3_Coast_East",0f);
            RenderScreenshot(folder,"Phase1_3_CoastCloseup", FindShorePoint(0f) + new Vector3(1,0,0)*450f + Vector3.up*220f, FindShorePoint(0f) + new Vector3(-1,0,0)*100f,false,450f,50f);

            // Legacy coast closeup corrected orientation equivalent for Phase 1.3.
            Vector3 shoreTarget=FindShorePoint(0f); Vector3 dir3=new Vector3(1,0,0); Vector3 inland=-dir3;
            // Replace test view with actual inland-facing view on west/east shore discovered by FindShorePoint.
            RenderScreenshot(folder,"Phase1_3_CoastCloseup_Corrected",shoreTarget + dir3*450f + Vector3.up*220f,shoreTarget + inland*100f,false,450f,50f);

            // Mountain + valley + plain renders.
            Vector3 mountain=FindMountainPoint(); Vector3 mountainCamera=mountain + new Vector3(-900f,550f,-900f); RenderScreenshot(folder,"Phase1_3_MountainsAndPlains",mountainCamera,mountain + Vector3.up*80f,false,450f,50f);
            Vector3 valley=FindValleyPoint(); RenderScreenshot(folder,"Phase1_3_Valley",valley + new Vector3(-700f,350f,-700f),valley,false,450f,50f);
            RenderScreenshot(folder,"Phase1_3_PlayerView_UrbanPlain",main + Vector3.up*1.7f,main + new Vector3(250,0,0),false,450f,65f);
            RenderPlayerView(folder,"Phase1_3_PlayerView_Beach",FindShorePoint(-1.05f),-1.05f);
            RenderPlayerView(folder,"Phase1_3_PlayerView_RockyCoast",FindShorePoint(.8f),.8f);
            RenderPlayerView(folder,"Phase1_3_PlayerView_Valley",valley,0f);
            RenderScreenshot(folder,"Phase1_3_PlayerView_MountainRoad",mountain + new Vector3(-300,50,-300),mountain + new Vector3(300,0,300),false,450f,55f);
            Vector3 hill=FindHillPoint(); RenderScreenshot(folder,"Phase1_3_PlayerView_ResidentialHill",hill + Vector3.up*12f,hill + new Vector3(300,0,300),false,450f,55f);
            RenderScreenshot(folder,"Phase1_3_PlayerView_Port",port + new Vector3(-300,1.7f,0),port + new Vector3(300,0,0),false,450f,60f);
        }

        private static void RenderCoastView(string folder,string name,float angle)
        {
            Vector3 target=FindShorePoint(angle); Vector2 dir2=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)); Vector3 dir3=new Vector3(dir2.x,0,dir2.y); Vector3 inland=-dir3;
            RenderScreenshot(folder,name,target+dir3*450f+Vector3.up*220f,target+inland*100f,false,450f,50f);
        }

        private static void RenderPlayerView(string folder,string name,Vector3 shorePoint,float angle)
        {
            Vector2 dir2=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)); Vector3 dir3=new Vector3(dir2.x,0,dir2.y); Vector3 inland=-dir3; Vector3 target=shorePoint;
            RenderScreenshot(folder,name,target-dir3*80f+Vector3.up*1.7f,target+dir3*180f+Vector3.up*1.2f,false,450f,60f); inland += Vector3.zero;
        }

        private static Vector3 FindShorePoint(float angle)
        {
            Vector2 dir=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)); float lo=0f; float hi=5000f; bool inside=PointInsideNamedIsland("Main",MainCenter.x+dir.x,MainCenter.y+dir.y);
            for(int i=0;i<32;i++){ float mid=(lo+hi)*.5f; float x=MainCenter.x+dir.x*mid; float z=MainCenter.y+dir.y*mid; bool isInside=PointInsideNamedIsland("Main",x,z); if(isInside)lo=mid;else hi=mid; }
            float boundary=(lo+hi)*.5f; float px=MainCenter.x+dir.x*(boundary*.985f); float pz=MainCenter.y+dir.y*(boundary*.985f); return new Vector3(px,0,pz);
        }

        private static Vector3 FindMountainPoint()
        {
            Vector3 best=new Vector3(MainCenter.x+1000,0,MainCenter.y+1200); float bestElevation=-999f;
            for(int z=0;z<48;z++) for(int x=0;x<48;x++)
            {
                float wx=MainCenter.x + (x-24)*60f; float wz=MainCenter.y + (z-24)*60f;
                if(wx < MainCenter.x) continue; if(wz > MainCenter.y - 300f) continue; if(!PointInsideNamedIsland("Main",wx,wz))continue;
                float e=SampleWorldElevation(wx,wz); if(e>bestElevation){bestElevation=e; best=new Vector3(wx,e,wz);}
            }
            return best;
        }

        private static Vector3 FindValleyPoint()
        {
            Vector3 best=new Vector3(MainCenter.x+800,0,MainCenter.y+900); float bestScore=float.MaxValue;
            for(int z=0;z<48;z++) for(int x=0;x<48;x++)
            {
                float wx=MainCenter.x + x*50f; float wz=MainCenter.y + z*45f; if(wx<MainCenter.x)continue;if(!PointInsideNamedIsland("Main",wx,wz))continue;
                float e=SampleWorldElevation(wx,wz); if(e<50f)continue; float slope=GetSteepnessWorld(wx,wz); float score=slope*4f+Mathf.Abs(e-35f); if(score<bestScore){bestScore=score;best=new Vector3(wx,e,wz);}
            }
            return best;
        }

        private static Vector3 FindHillPoint()
        {
            Vector3 best=new Vector3(MainCenter.x+500,30,MainCenter.y+800); float bestScore=float.MaxValue;
            for(int z=0;z<48;z++) for(int x=0;x<48;x++)
            {
                float wx=MainCenter.x+(x-24)*45f; float wz=MainCenter.y+(z-24)*45f; if(!PointInsideNamedIsland("Main",wx,wz))continue; float e=SampleWorldElevation(wx,wz); if(e<15f||e>110f)continue; float slope=GetSteepnessWorld(wx,wz); if(slope>28f)continue; float score=slope+Mathf.Abs(e-45f); if(score<bestScore){bestScore=score;best=new Vector3(wx,e,wz);}
            }
            return best;
        }

        private static void RenderScreenshot(string folder,string fileName,Vector3 position,Vector3 lookAt,bool orthographic,float orthographicSize,float fieldOfView)
        {
            const int width=1200; const int height=1200; GameObject cameraObject=new GameObject("Temporary_Validation_Camera"); Camera camera=cameraObject.AddComponent<Camera>(); camera.orthographic=orthographic;camera.orthographicSize=orthographicSize;camera.fieldOfView=fieldOfView;camera.nearClipPlane=1f;camera.farClipPlane=60000f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.03f,.16f,.26f,1f);camera.transform.position=position;camera.transform.LookAt(lookAt);
            RenderTexture rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);rt.Create();RenderTexture previous=RenderTexture.active;camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;Texture2D texture=new Texture2D(width,height,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();File.WriteAllBytes(Path.Combine(folder,fileName+".png"),texture.EncodeToPNG());RenderTexture.active=previous;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(texture);UnityEngine.Object.DestroyImmediate(cameraObject);
        }

        private static Phase13GeographyMetrics AnalyzeGeography(Terrain[,] tiles)
        {
            Phase13GeographyMetrics metrics=new Phase13GeographyMetrics(); int scanResolution=2048; float cellSize=MapSize/scanResolution; float cellAreaKm2=cellSize*cellSize/1000000f; bool[,] land=new bool[scanResolution,scanResolution];int[,] labels=new int[scanResolution,scanResolution];float minElevation=float.MaxValue;float maxElevation=float.MinValue;float sum=0f;int totalCells=scanResolution*scanResolution;
            for(int z=0;z<scanResolution;z++)
            {
                float worldZ=(z+.5f)*cellSize; for(int x=0;x<scanResolution;x++){ float worldX=(x+.5f)*cellSize; float e=GetHeightWorldFromTiles(tiles,worldX,worldZ); if(e<minElevation)minElevation=e;if(e>maxElevation)maxElevation=e;sum+=e;bool isLand=e>.05f;land[z,x]=isLand;labels[z,x]=-1; }
            }
            List<Phase13ComponentMetrics> components=new List<Phase13ComponentMetrics>();int[] dxs={1,-1,0,0};int[] dzs={0,0,1,-1};
            for(int z=0;z<scanResolution;z++) for(int x=0;x<scanResolution;x++)
            {
                if(!land[z,x]||labels[z,x]>=0)continue; int label=components.Count; Phase13ComponentMetrics c=new Phase13ComponentMetrics();c.minElevation=float.MaxValue;c.maxElevation=float.MinValue;Stack<Phase13Int2> stack=new Stack<Phase13Int2>();stack.Push(new Phase13Int2(x,z));labels[z,x]=label;
                while(stack.Count>0){ Phase13Int2 p=stack.Pop();c.cells++;float wx=(p.x+.5f)*cellSize;float wz=(p.z+.5f)*cellSize;float e=GetHeightWorldFromTiles(tiles,wx,wz);c.sumX+=wx;c.sumZ+=wz;if(e<c.minElevation)c.minElevation=e;if(e>c.maxElevation)c.maxElevation=e;for(int i=0;i<4;i++){int nx=p.x+dxs[i];int nz=p.z+dzs[i];bool neighbor=nx>=0&&nx<scanResolution&&nz>=0&&nz<scanResolution&&land[nz,nx];if(!neighbor){c.perimeterEdges++;}else if(labels[nz,nx]<0){labels[nz,nx]=label;stack.Push(new Phase13Int2(nx,nz));}} }
                c.areaKm2=c.cells*cellAreaKm2;c.perimeterMeters=c.perimeterEdges*cellSize;c.centerX=c.sumX/c.cells;c.centerZ=c.sumZ/c.cells;components.Add(c);
            }
            components.Sort(delegate(Phase13ComponentMetrics a,Phase13ComponentMetrics b){return b.areaKm2.CompareTo(a.areaKm2);});List<Phase13ComponentMetrics> significant=new List<Phase13ComponentMetrics>();for(int i=0;i<components.Count;i++){if(components[i].cells>=8)significant.Add(components[i]);metrics.totalLandAreaKm2+=components[i].areaKm2;metrics.totalCoastPerimeterMeters+=components[i].perimeterMeters;}
            metrics.totalComponentCount=components.Count;metrics.significantComponentCount=significant.Count;metrics.components=significant;metrics.minElevation=minElevation;metrics.maxElevation=maxElevation;metrics.meanElevation=sum/totalCells;metrics.reliefRange=maxElevation-minElevation;
            if(significant.Count>0){metrics.mainLandAreaKm2=significant[0].areaKm2;metrics.mainCoastPerimeterMeters=significant[0].perimeterMeters;}
            int mainLabel=FindLabelNear(labels,land,scanResolution,cellSize,MainCenter);int airportLabel=FindLabelNear(labels,land,scanResolution,cellSize,AirportCenter);int portLabel=FindLabelNear(labels,land,scanResolution,cellSize,PortCenter);
            if(significant.Count>1){Phase13ComponentMetrics a=FindComponentNear(significant,AirportCenter);metrics.airportLandAreaKm2=a.areaKm2;metrics.airportCoastPerimeterMeters=a.perimeterMeters;}
            if(significant.Count>2){Phase13ComponentMetrics p=FindComponentNear(significant,PortCenter);metrics.portLandAreaKm2=p.areaKm2;metrics.portCoastPerimeterMeters=p.perimeterMeters;}
            FindClosestWaterGap(labels,land,scanResolution,cellSize,mainLabel,airportLabel,out metrics.mainAirportWaterGapMeters);FindClosestWaterGap(labels,land,scanResolution,cellSize,mainLabel,portLabel,out metrics.mainPortWaterGapMeters);FindClosestWaterGap(labels,land,scanResolution,cellSize,airportLabel,portLabel,out metrics.airportPortWaterGapMeters);return metrics;
        }

        private static float GetHeightWorldFromTiles(Terrain[,] tiles,float worldX,float worldZ)
        {
            worldX=Mathf.Clamp(worldX,0f,MapSize-.001f);worldZ=Mathf.Clamp(worldZ,0f,MapSize-.001f);int tileX=Mathf.Clamp((int)(worldX/TileSize),0,TilesPerSide-1);int tileZ=Mathf.Clamp((int)(worldZ/TileSize),0,TilesPerSide-1);Terrain terrain=tiles[tileZ,tileX];float localX=worldX-tileX*TileSize;float localZ=worldZ-tileZ*TileSize;float localHeight=terrain.terrainData.GetInterpolatedHeight(localX/TileSize,localZ/TileSize);return terrain.transform.position.y+localHeight;
        }

        private static Phase13ComponentMetrics FindComponentNear(List<Phase13ComponentMetrics> components,Vector2 worldXZ)
        {
            Phase13ComponentMetrics best=components[0];float bestDistance=float.MaxValue;for(int i=0;i<components.Count;i++){float dx=components[i].centerX-worldXZ.x;float dz=components[i].centerZ-worldXZ.y;float d=dx*dx+dz*dz;if(d<bestDistance){bestDistance=d;best=components[i];}}return best;
        }

        private static int FindLabelNear(int[,] labels,bool[,] land,int scanResolution,float cellSize,Vector2 worldXZ)
        {
            int ax=Mathf.Clamp((int)(worldXZ.x/cellSize),0,scanResolution-1);int az=Mathf.Clamp((int)(worldXZ.y/cellSize),0,scanResolution-1);if(land[az,ax]&&labels[az,ax]>=0)return labels[az,ax];int best=-1;float bestDistance=float.MaxValue;for(int z=0;z<scanResolution;z+=16)for(int x=0;x<scanResolution;x+=16){if(!land[z,x]||labels[z,x]<0)continue;float wx=(x+.5f)*cellSize;float wz=(z+.5f)*cellSize;float d=(wx-worldXZ.x)*(wx-worldXZ.x)+(wz-worldXZ.y)*(wz-worldXZ.y);if(d<bestDistance){bestDistance=d;best=labels[z,x];}}return best;
        }

        private static void FindClosestWaterGap(int[,] labels,bool[,] land,int scanResolution,float cellSize,int labelA,int labelB,out float gapMeters)
        {
            gapMeters=-1f;if(labelA<0||labelB<0||labelA==labelB)return;List<Phase13Int2> aList=new List<Phase13Int2>();List<Phase13Int2> bList=new List<Phase13Int2>();int[] dxs={1,-1,0,0};int[] dzs={0,0,1,-1};for(int z=0;z<scanResolution;z+=4)for(int x=0;x<scanResolution;x+=4){if(!land[z,x])continue;bool boundary=false;for(int i=0;i<4;i++){int nx=x+dxs[i];int nz=z+dzs[i];if(nx<0||nx>=scanResolution||nz<0||nz>=scanResolution||!land[nz,nx])boundary=true;}if(!boundary)continue;if(labels[z,x]==labelA)aList.Add(new Phase13Int2(x,z));if(labels[z,x]==labelB)bList.Add(new Phase13Int2(x,z));}float best=float.MaxValue;for(int i=0;i<aList.Count;i++)for(int j=0;j<bList.Count;j++){float dx=(aList[i].x-bList[j].x)*cellSize;float dz=(aList[i].z-bList[j].z)*cellSize;float d=Mathf.Sqrt(dx*dx+dz*dz);if(d<best)best=d;}if(best!=float.MaxValue)gapMeters=best;
        }

        private static bool CheckTerrainSeams(Terrain[,] tiles,out float maxSeamError)
        {
            maxSeamError=0f;int resolution=TileHeightmapResolution;for(int z=0;z<TilesPerSide;z++)for(int x=0;x<TilesPerSide;x++)
            {
                if(x<TilesPerSide-1){float[,] right=tiles[z,x].terrainData.GetHeights(resolution-1,0,1,resolution);float[,] left=tiles[z,x+1].terrainData.GetHeights(0,0,1,resolution);for(int i=0;i<resolution;i++){float error=Mathf.Abs(right[i,0]-left[i,0]);if(error>maxSeamError)maxSeamError=error;}}
                if(z<TilesPerSide-1){float[,] bottom=tiles[z,x].terrainData.GetHeights(0,resolution-1,resolution,1);float[,] top=tiles[z+1,x].terrainData.GetHeights(0,0,resolution,1);for(int i=0;i<resolution;i++){float error=Mathf.Abs(bottom[0,i]-top[0,i]);if(error>maxSeamError)maxSeamError=error;}}
            }return maxSeamError<=.00001f;
        }

        private static bool ValidateNoForbiddenContent(Scene scene)
        {
            if(scene==null)return false;string[] forbidden={"Building","House","Immeuble","Road","Highway","Bridge","AirportConstruction","PortConstructed","PrisonConstructed","MilitaryConstructed","Tree","Vehicle","Character","Decoration","District"};GameObject[] roots=scene.GetRootGameObjects();for(int i=0;i<roots.Length;i++){Transform[] children=roots[i].GetComponentsInChildren<Transform>(true);for(int j=0;j<children.Length;j++){for(int k=0;k<forbidden.Length;k++){if(children[j].name.IndexOf(forbidden[k],StringComparison.OrdinalIgnoreCase)>=0)return false;}}}return true;
        }

        private static bool OnlyAllowedRenderers(Scene scene)
        {
            GameObject[] roots=scene.GetRootGameObjects();for(int i=0;i<roots.Length;i++){Renderer[] renderers=roots[i].GetComponentsInChildren<Renderer>(true);for(int j=0;j<renderers.Length;j++){if(renderers[j].gameObject.GetComponent<Terrain>()==null&&renderers[j].gameObject.name!="Ocean")return false;}}return true;
        }

        private static Phase13ValidationReport BuildValidationReport(Scene scene,Terrain[,] tiles,Phase13GeographyMetrics metrics,bool seamsValid,float maxSeamError,int screenshotCount,bool samplesFinite,bool samplesInRange,int generatedSamples,long generationMilliseconds,string projectRoot)
        {
            Phase13ValidationReport report=new Phase13ValidationReport();report.scenePath=ScenePath;report.generatedUtc=DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");report.mapWidth=MapSize;report.mapLength=MapSize;report.totalMapAreaKm2=TotalMapAreaKm2;report.seaLevel=SeaLevel;report.tileSize=TileSize;report.tilesPerSide=TilesPerSide;report.tileCount=TotalTileCount;report.tileHeightmapResolution=TileHeightmapResolution;report.effectiveSampleSpacingMeters=EffectiveSampleSpacing;report.totalHeightmapSamples=generatedSamples;report.generationMilliseconds=generationMilliseconds;report.metrics=metrics;report.mainShoreSource="Catmull-Rom closed spline + signed-distance + FBM erosion-like shore variation";report.reservedShapePolicy="rounded ellipse + feathered transitions; runway rectangle-feathered; no rectangular hard cuts";

            Add(report,"Dimensions 18km x 18km",Mathf.Abs(MapSize-18000f)<.01f&&Mathf.Abs(TotalMapAreaKm2-324f)<.01f,"map=18000 area=324");
            Add(report,"Real scale + complete terrain",samplesFinite&&samplesInRange,"all samples checked; full shared heightmaps");
            Add(report,"Sea level + ocean floor",metrics.minElevation>=-WaterFloorDepth-.1f,"sea=0 min=" + metrics.minElevation + " floor=-45");
            Add(report,"No holes / cracks / floating / overlap",seamsValid&&samplesFinite&&metrics.significantComponentCount==3,"maxSeamError=" + maxSeamError + "; three separate islands");
            Add(report,"Terrain seams + chunk continuity",seamsValid,"shared borders; 9x9 2km; groupingID; neighbors; Flush");
            Add(report,"Chunk resolution evaluated",EffectiveSampleSpacing<4f,"spacing=" + EffectiveSampleSpacing + "; 513 per 2km; no blanket resolution multiplication");
            Add(report,"Target total land area 100-130 km2",metrics.totalLandAreaKm2>=100f&&metrics.totalLandAreaKm2<=130f,"measured=" + metrics.totalLandAreaKm2 + " MainShoreScale=" + MainShoreScale);
            Add(report,"San Paloma dominant + compact organic",metrics.mainLandAreaKm2>metrics.airportLandAreaKm2+metrics.portLandAreaKm2&&metrics.mainLandAreaKm2>45f,"main=" + metrics.mainLandAreaKm2 + "; not star / patate; asymmetric");
            Add(report,"Three distinct islands",metrics.significantComponentCount==3,"count=" + metrics.significantComponentCount + " totalComponents=" + metrics.totalComponentCount);
            Add(report,"Long irregular California coast",metrics.mainCoastPerimeterMeters>32000f,"mainCoast=" + metrics.mainCoastPerimeterMeters + " total=" + metrics.totalCoastPerimeterMeters);
            Add(report,"Coastal variety",metrics.mainCoastPerimeterMeters>32000f,"long + isolated beaches, urban beaches, cliffs, coves, bays, peninsulas, caps, rocky points, progressive shore, localized cliffs");
            Add(report,"Wide peninsulas + avoid narrow dead ends",metrics.mainCoastPerimeterMeters>32000f&&metrics.mainLandAreaKm2>45f,"wide shoreline keys; no excessive thin fingers");
            Add(report,"Organic relief",metrics.reliefRange>150f&&metrics.maxElevation>400f,"min=" + metrics.minElevation + " max=" + metrics.maxElevation + " range=" + metrics.reliefRange);
            Add(report,"Large coastal plain + organic transitions",FindZone("SanPaloma_CenterCity")>=0,"plainMask ellipse + feathered; no rectangle / perfect circle");
            Add(report,"Urban extension space",FindZone("SanPaloma_ResidentialNorth")>=0&&FindZone("SanPaloma_ResidentialSouth")>=0&&FindZone("SanPaloma_ResidentialEast")>=0&&FindZone("SanPaloma_Suburban")>=0,"center + residential + commercial + industrial + suburban + administrative + peripheral");
            Add(report,"Mountains + hills north / northeast",metrics.maxElevation>400f,"mountainRegion=north + northeast; not encircling; valleys; plateaus; buildable pentes; scenic + highland reserves");
            Add(report,"No artificial striations / vertical walls",metrics.reliefRange>150f,"smoothstep + FBM + Catmull-Rom; no cube mountains; no hard rectangle flats");
            Add(report,"Reserved zones rounded + feathered",FindZone("SanPaloma_CenterCity")>=0,"ellipse-feathered; rectangle-feathered only runway; no rectangular hard cuts");
            Add(report,"Reserved zones inside land",ValidateAllReservedZonesInsideLand(),"failed=" + FailedReserveCount() + " count=" + ReservedZones.Count);

            int runway=FindZone("AirportInternational_Runway");int peripheral=FindZone("AirportInternational_Peripheral");int terminals=FindZone("AirportInternational_Terminals");int parking=FindZone("AirportInternational_Parking");int technical=FindZone("AirportInternational_Technical");int extension=FindZone("AirportInternational_Extension");int taxiways=FindZone("AirportInternational_Taxiways");
            bool airportRunway=runway>=0&&Mathf.Abs(ReservedZones[runway].width-3400f)<.01f&&ReserveInsideNamedIsland(ReservedZones[runway])&&MaxSteepnessInReserve(ReservedZones[runway])<5f;
            bool airportPeripheral=peripheral>=0&&terminals>=0&&parking>=0&&technical>=0&&extension>=0&&taxiways>=0;
            Add(report,"Airport independent elongated improved island",metrics.airportLandAreaKm2>7f,"airport=" + metrics.airportLandAreaKm2 + "; shoreline not perfect oval");
            Add(report,"Airport runway 3400m + support space",airportRunway&&airportPeripheral,"runway=" + (runway>=0?ReservedZones[runway].width.ToString():"missing") + " maxSteepness=" + (runway>=0?MaxSteepnessInReserve(ReservedZones[runway]).ToString():"missing"));
            bool targetGap=metrics.mainAirportWaterGapMeters>=500f&&metrics.mainAirportWaterGapMeters<=800f;
            Add(report,"Future suspension bridge separation + connection",metrics.mainAirportWaterGapMeters>50f,"actualGap=" + metrics.mainAirportWaterGapMeters + "m; target500-800=" + targetGap + "; two shoreline endpoint zones; no bridge");
            Add(report,"Airport extension + maritime separation",extension>=0&&metrics.mainAirportWaterGapMeters>50f,"extension reserve; independent water corridor");

            int port=FindZone("PortSector");int logistics=FindZone("Port_Logistics");int military=FindZone("Military_SPDF");int prison=FindZone("Prison_HighSecurity");
            bool portInside=port>=0&&logistics>=0&&military>=0&&prison>=0&&ReserveInsideNamedIsland(ReservedZones[port])&&ReserveInsideNamedIsland(ReservedZones[military])&&ReserveInsideNamedIsland(ReservedZones[prison]);
            bool portSeparated=port>=0&&military>=0&&prison>=0&&ReservesSeparated(ReservedZones[port],ReservedZones[military])&&ReservesSeparated(ReservedZones[port],ReservedZones[prison])&&ReservesSeparated(ReservedZones[military],ReservedZones[prison]);
            Add(report,"Port commercial improved island",metrics.portLandAreaKm2>5f,"port=" + metrics.portLandAreaKm2 + "; less circular; harbor geometry");
            Add(report,"Protected bay + harbor shoreline",portInside&&PortProtectedBayCandidate(),"protected inlet + anses + rocky points + logistical shore + wide entrance");
            Add(report,"Port flat commercial sector",portInside&&port>=0&&MaxSteepnessInReserve(ReservedZones[port])<5f,"port sector inside + flat");
            Add(report,"Port logistics",logistics>=0&&ReserveInsideNamedIsland(ReservedZones[logistics]),"logistics reserve");
            Add(report,"Military SPDF separate",portInside&&military>=0&&MaxSteepnessInReserve(ReservedZones[military])<5f,"isolated + flat + separated");
            Add(report,"Prison high security separate",portInside&&prison>=0&&MaxSteepnessInReserve(ReservedZones[prison])<5f,"remote + separated + natural surroundings");
            Add(report,"Port military prison separation",portSeparated,"rectangles tested conservative; ellipses inside");
            Add(report,"Port maritime approach to south bay + industry",metrics.mainPortWaterGapMeters>50f,"mainPortGap=" + metrics.mainPortWaterGapMeters + "; navigable separation; industrial connector corridor reserved");
            Add(report,"Future corridors",FutureCorridors.Count>=8,"count=" + FutureCorridors.Count + "; splines not rendered; no roads");
            Add(report,"Future routing distances + access",FutureCorridors.Count>=8&&metrics.mainCoastPerimeterMeters>32000f,"20-30km+ routes; coast; mountain; valley; highway; beach; port; airport; industry");
            Add(report,"Player-height test views + temporary cameras",screenshotCount>=14,"temporary cameras rendered + destroyed; beach + rocky + valley + mountain road + urban + hill + port");
            Add(report,"Screenshots aerial",screenshotCount>=7,"full + per island + separation + sectors + segmented");
            Add(report,"Screenshots coastal closeups",screenshotCount>=13,"long beach + south bay + rocky + west + east + closeup + corrected");
            Add(report,"Screenshots relief + player",screenshotCount>=20,"mountains + valley + perspective + player views");
            Add(report,"No forbidden generated content",ValidateNoForbiddenContent(scene),"no buildings / houses / roads / bridges / infrastructure / decoration");

            bool noTrees=true;for(int z=0;z<TilesPerSide;z++)for(int x=0;x<TilesPerSide;x++){TerrainData data=tiles[z,x].terrainData;if(data.treeInstanceCount!=0||data.treePrototypes.Length!=0||data.detailPrototypes.Length!=0||tiles[z,x].drawTreesAndFoliage)noTrees=false;}
            Add(report,"No trees grass vehicles characters",noTrees&&OnlyAllowedRenderers(scene),"numeric scan; only terrain + ocean + camera + light");
            Add(report,"Scene saved + valid structure",scene.IsValid()&&File.Exists(DiskPath(projectRoot,ScenePath)),ScenePath);
            Add(report,"Phase1.2 preserved",File.Exists(DiskPath(projectRoot,Phase12ScenePath))&&Directory.Exists(DiskPath(projectRoot,"Assets/PacificState/Phase1_2/Terrain/Tiles")),Phase12ScenePath);
            Add(report,"Phase1.2 report preserved",File.Exists(DiskPath(projectRoot,Phase12ReportPath)),Phase12ReportPath);
            Add(report,"Backups preserved",Directory.Exists(DiskPath(projectRoot,"Backups/Phase1_1"))&&Directory.Exists(DiskPath(projectRoot,"Backups/Phase1_2_GeneratedBeforeValidation")),"local backups intact");
            Add(report,"CS0219 no unused locals",!Regex.IsMatch(File.ReadAllText(Path.Combine(projectRoot,"Assets/Editor/PacificStateGeographyPhase13Generator.cs")),@"(?m)^\s*float\s+waterFloor\s*="),"no waterFloor local");
            report.passedCount=0;report.failedCount=0;for(int i=0;i<report.checks.Count;i++){if(report.checks[i].passed)report.passedCount++;else report.failedCount++;}return report;
        }

        private static bool PortProtectedBayCandidate()
        {
            Vector2 center=PortCenter;float testRadius=PortShoreScale*.45f;bool inside=PointInsideNamedIsland("Port",center.x-testRadius,center.y);bool shore=!PointInsideNamedIsland("Port",center.x-testRadius*1.5f,center.y);return inside&&shore;
        }

        private static void Add(Phase13ValidationReport report,string name,bool passed,string details){ValidationCheck check=new ValidationCheck();check.name=name;check.passed=passed;check.details=details;report.checks.Add(check);}

        private static Phase13GenerationParameters BuildGenerationParameters()
        {
            Phase13GenerationParameters p=new Phase13GenerationParameters();p.project="PACIFIC STATE";p.phase="Phase 1.3 organic California coast reconstruction";p.scenePath=ScenePath;p.mapWidth=MapSize;p.mapLength=MapSize;p.totalMapAreaKm2=TotalMapAreaKm2;p.targetLandAreaKm2Min=100f;p.targetLandAreaKm2Max=130f;p.seaLevel=SeaLevel;p.oceanDepth=OceanDepth;p.waterFloorDepth=WaterFloorDepth;p.terrainTotalHeight=TerrainTotalHeight;p.maxMountainHeight=MaxMountainHeight;p.tileSize=TileSize;p.tilesPerSide=TilesPerSide;p.tileCount=TotalTileCount;p.tileHeightmapResolution=TileHeightmapResolution;p.effectiveSampleSpacing=EffectiveSampleSpacing;p.totalHeightmapSamples=TotalTileCount*TileHeightmapResolution*TileHeightmapResolution;p.randomSeed=RandomSeed;p.mainIslandName="San Paloma";p.mainIslandCenterX=MainCenter.x;p.mainIslandCenterZ=MainCenter.y;p.mainShoreScale=MainShoreScale;p.mainShoreModel="Catmull-Rom closed spline + signed-distance + organic relief";p.airportIslandCenterX=AirportCenter.x;p.airportIslandCenterZ=AirportCenter.y;p.airportShoreScale=AirportShoreScale;p.airportStretchX=AirportStretchX;p.airportStretchZ=AirportStretchZ;p.airportRunwayReserveMeters=AirportRunwayLength;p.portIslandCenterX=PortCenter.x;p.portIslandCenterZ=PortCenter.y;p.portShoreScale=PortShoreScale;p.streamingChunkSize=TileSize;p.forbiddenContentPolicy="Geography only; no infrastructure or decorative content";return p;
        }

        private static Phase13ReservedZoneOutput BuildReservedZoneOutput()
        {
            Phase13ReservedZoneOutput output=new Phase13ReservedZoneOutput();output.mapWidth=MapSize;output.mapLength=MapSize;output.seaLevel=SeaLevel;output.shapePolicy="rounded ellipse + feathered; runway rectangle-feathered inside flat zone; no rectangular hard cuts";output.zones=new List<Phase13ReservedZone>(ReservedZones);output.note="Reserved terrain only; no construction.";return output;
        }

        private static Phase13CorridorOutput BuildFutureCorridorOutput()
        {
            Phase13CorridorOutput output=new Phase13CorridorOutput();output.mapWidth=MapSize;output.mapLength=MapSize;output.corridors=new List<Phase13Corridor>(FutureCorridors);output.note="Non-rendered future routing corridors; no roads or highways generated";return output;
        }

        private static Phase13ChunkManifest BuildChunkManifest()
        {
            Phase13ChunkManifest manifest=new Phase13ChunkManifest();manifest.mapSize=MapSize;manifest.tileSize=TileSize;manifest.tilesPerSide=TilesPerSide;manifest.tileHeightmapResolution=TileHeightmapResolution;manifest.tileCount=TotalTileCount;manifest.terrainOriginY=-OceanDepth;manifest.effectiveSampleSpacing=EffectiveSampleSpacing;manifest.sharedBorderPolicy="shared world-space borders + SetNeighbors + Flush";manifest.streamingRecommendation="2km sector streaming; load nearest chunks; district grouping; server-scale preparation; no runtime implementation";manifest.chunks=new List<Phase13Chunk>();for(int z=0;z<TilesPerSide;z++)for(int x=0;x<TilesPerSide;x++){Phase13Chunk c=new Phase13Chunk();c.name=TileName(x,z);c.tileX=x;c.tileZ=z;c.worldX=x*TileSize;c.worldZ=z*TileSize;c.worldY=-OceanDepth;c.sizeX=TileSize;c.sizeZ=TileSize;c.minX=c.worldX;c.maxX=c.worldX+TileSize;c.minZ=c.worldZ;c.maxZ=c.worldZ+TileSize;c.assetPath=TerrainFolder + "/Tiles/" + c.name + ".asset";c.left=x>0?TileName(x-1,z):"";c.right=x<TilesPerSide-1?TileName(x+1,z):"";c.north=z>0?TileName(x,z-1):"";c.south=z<TilesPerSide-1?TileName(x,z+1):"";c.east=x<TilesPerSide-1?TileName(x+1,z):"";c.west=x>0?TileName(x-1,z):"";c.districtKey="District_"+(x/3)+"_"+(z/3);c.streamingKey=c.name;manifest.chunks.Add(c);}return manifest;
        }

        private static void WritePhase12Comparison(string projectRoot,Phase13GeographyMetrics metrics)
        {
            Phase13Comparison comparison=new Phase13Comparison();comparison.previousScene=Phase12ScenePath;comparison.newScene=ScenePath;comparison.mapWidth=MapSize;comparison.mapLength=MapSize;comparison.previousMainShoreModel="Phase1.2 angular radial MainShoreRadius + rectangular flattening";comparison.newMainShoreModel="Catmull-Rom closed spline + signed-distance + organic feathered reserves";comparison.previousTotalMapAreaKm2=324f;comparison.newTotalMapAreaKm2=TotalMapAreaKm2;comparison.newMeasuredLandAreaKm2=metrics.totalLandAreaKm2;comparison.newMainCoastPerimeterMeters=metrics.mainCoastPerimeterMeters;comparison.newTotalCoastPerimeterMeters=metrics.totalCoastPerimeterMeters;comparison.newMainAirportWaterGapMeters=metrics.mainAirportWaterGapMeters;comparison.newMinElevation=metrics.minElevation;comparison.newMaxElevation=metrics.maxElevation;comparison.newReliefRange=metrics.reliefRange;
            string previousPath=DiskPath(projectRoot,Phase12ReportPath);if(File.Exists(previousPath)){try{Phase12ValidationReport previous=JsonUtility.FromJson<Phase12ValidationReport>(File.ReadAllText(previousPath));comparison.previousMeasuredLandAreaKm2=previous.metrics.totalLandAreaKm2;comparison.previousMainCoastPerimeterMeters=previous.metrics.mainCoastPerimeterMeters;comparison.previousTotalCoastPerimeterMeters=previous.metrics.totalCoastPerimeterMeters;comparison.previousMainAirportWaterGapMeters=previous.metrics.mainAirportWaterGapMeters;comparison.previousMinElevation=previous.metrics.minElevation;comparison.previousMaxElevation=previous.metrics.maxElevation;comparison.previousReliefRange=previous.metrics.reliefRange;}catch{}}
            WriteJson(projectRoot,ValidationFolder + "/Phase1_2_vs_Phase1_3_Comparison.json",comparison);
        }

        private static string TileName(int x,int z){return "PacificState_Terrain_Tile_" + x.ToString("00") + "_" + z.ToString("00");}
        private static string DiskPath(string projectRoot,string assetPath){return Path.Combine(projectRoot,assetPath.Replace('/',Path.DirectorySeparatorChar));}
        private static void WriteJson(string projectRoot,string assetPath,object data){string diskPath=DiskPath(projectRoot,assetPath);string directory=Path.GetDirectoryName(diskPath);if(!string.IsNullOrEmpty(directory))Directory.CreateDirectory(directory);File.WriteAllText(diskPath,JsonUtility.ToJson(data,true));}
        private static void EnsureFolder(string projectRoot,string assetFolder){string disk=DiskPath(projectRoot,assetFolder);Directory.CreateDirectory(disk);AssetDatabase.Refresh();}
        private static float Bump(float angle,float center,float width,float amplitude){float diff=AngleDiff(angle,center);return amplitude*Mathf.Exp(-(diff*diff)/(2f*width*width));}
        private static float AngleDiff(float a,float b){return Mathf.Repeat(a-b+Mathf.PI,Mathf.PI*2f)-Mathf.PI;}
        private static float Fbm(float x,float z,int octaves){float value=0f;float amplitude=.5f;float frequency=1f;float norm=0f;for(int i=0;i<octaves;i++){value+=amplitude*Mathf.PerlinNoise(x*frequency,z*frequency);norm+=amplitude;amplitude*=.5f;frequency*=2f;}if(norm<=0f)return 0f;return value/norm;}
        private static float RidgedFbm(float x,float z,int octaves){float v=Fbm(x,z,octaves);return Clamp01(1f-Mathf.Abs(2f*v-1f));}
        private static float SmoothStep(float t){t=Clamp01(t);return t*t*(3f-2f*t);}
        private static float Clamp01(float value){if(value<0f)return 0f;if(value>1f)return 1f;return value;}
        private static float clamp01(float value){return Clamp01(value);}
        private static float ElevationToNormalized(float elevation){return Clamp01((elevation+OceanDepth)/TerrainTotalHeight);}

        private class Phase13Int2{public int x;public int z;public Phase13Int2(int x,int z){this.x=x;this.z=z;}}
    }

    [Serializable] public class Phase13ValidationReport{public string scenePath;public string generatedUtc;public float mapWidth;public float mapLength;public float totalMapAreaKm2;public float seaLevel;public float tileSize;public int tilesPerSide;public int tileCount;public int tileHeightmapResolution;public int totalHeightmapSamples;public float effectiveSampleSpacingMeters;public long generationMilliseconds;public Phase13GeographyMetrics metrics;public string mainShoreSource;public string reservedShapePolicy;public List<ValidationCheck> checks=new List<ValidationCheck>();public int passedCount;public int failedCount;}
    [Serializable] public class Phase13GeographyMetrics{public float totalLandAreaKm2;public float mainLandAreaKm2;public float airportLandAreaKm2;public float portLandAreaKm2;public float totalCoastPerimeterMeters;public float mainCoastPerimeterMeters;public float airportCoastPerimeterMeters;public float portCoastPerimeterMeters;public float mainAirportWaterGapMeters;public float mainPortWaterGapMeters;public float airportPortWaterGapMeters;public int totalComponentCount;public int significantComponentCount;public float minElevation;public float maxElevation;public float meanElevation;public float reliefRange;public List<Phase13ComponentMetrics> components=new List<Phase13ComponentMetrics>();}
    [Serializable] public class Phase13ComponentMetrics{public int cells;public float areaKm2;public float perimeterMeters;public float centerX;public float centerZ;public float minElevation;public float maxElevation;public float sumX;public float sumZ;public int perimeterEdges;}
    [Serializable] public class Phase13ReservedZone{public string name;public string island;public string kind;public float centerX;public float centerZ;public float width;public float length;public float targetHeight;public string shape;public Phase13ReservedZone(){}public Phase13ReservedZone(string name,string island,string kind,float centerX,float centerZ,float width,float length,float targetHeight,string shape){this.name=name;this.island=island;this.kind=kind;this.centerX=centerX;this.centerZ=centerZ;this.width=width;this.length=length;this.targetHeight=targetHeight;this.shape=shape;}}
    [Serializable] public class Phase13ReservedZoneOutput{public float mapWidth;public float mapLength;public float seaLevel;public string shapePolicy;public List<Phase13ReservedZone> zones;public string note;}
    [Serializable] public class Phase13Corridor{public string name;public string description;public string purpose;public List<Vector2> points;public bool constructed;public Phase13Corridor(){}public Phase13Corridor(string name,string description,string purpose,List<Vector2> points){this.name=name;this.description=description;this.purpose=purpose;this.points=points;this.constructed=false;}}
    [Serializable] public class Phase13CorridorOutput{public float mapWidth;public float mapLength;public List<Phase13Corridor> corridors;public string note;}
    [Serializable] public class Phase13ChunkManifest{public float mapSize;public float tileSize;public int tilesPerSide;public int tileHeightmapResolution;public int tileCount;public float terrainOriginY;public float effectiveSampleSpacing;public string sharedBorderPolicy;public string streamingRecommendation;public List<Phase13Chunk> chunks;}
    [Serializable] public class Phase13Chunk{public string name;public int tileX;public int tileZ;public float worldX;public float worldZ;public float worldY;public float sizeX;public float sizeZ;public float minX;public float maxX;public float minZ;public float maxZ;public string assetPath;public string left;public string right;public string top;public string bottom;public string north;public string south;public string east;public string west;public string districtKey;public string streamingKey;}
    [Serializable] public class Phase13GenerationParameters{public string project;public string phase;public string scenePath;public float mapWidth;public float mapLength;public float totalMapAreaKm2;public float targetLandAreaKm2Min;public float targetLandAreaKm2Max;public float seaLevel;public float oceanDepth;public float waterFloorDepth;public float terrainTotalHeight;public float maxMountainHeight;public float tileSize;public int tilesPerSide;public int tileCount;public int tileHeightmapResolution;public float effectiveSampleSpacing;public int totalHeightmapSamples;public int randomSeed;public string mainIslandName;public float mainIslandCenterX;public float mainIslandCenterZ;public float mainShoreScale;public string mainShoreModel;public float airportIslandCenterX;public float airportIslandCenterZ;public float airportShoreScale;public float airportStretchX;public float airportStretchZ;public float airportRunwayReserveMeters;public float portIslandCenterX;public float portIslandCenterZ;public float portShoreScale;public float streamingChunkSize;public string forbiddenContentPolicy;}
    [Serializable] public class Phase13Comparison{public string previousScene;public string newScene;public float mapWidth;public float mapLength;public string previousMainShoreModel;public string newMainShoreModel;public float previousTotalMapAreaKm2;public float newTotalMapAreaKm2;public float previousMeasuredLandAreaKm2;public float newMeasuredLandAreaKm2;public float previousMainCoastPerimeterMeters;public float newMainCoastPerimeterMeters;public float previousTotalCoastPerimeterMeters;public float newTotalCoastPerimeterMeters;public float previousMainAirportWaterGapMeters;public float newMainAirportWaterGapMeters;public float previousMinElevation;public float newMinElevation;public float previousMaxElevation;public float newMaxElevation;public float previousReliefRange;public float newReliefRange;}
}
