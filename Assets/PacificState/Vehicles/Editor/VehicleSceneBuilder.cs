using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PacificState.Vehicles.EditorTools
{
    /// <summary>
    /// Builds the vehicle proving ground used to validate driving, doors and
    /// paint customisation. All eight prepared cars are laid out next to a
    /// drivable hero vehicle.
    /// </summary>
    public static class VehicleSceneBuilder
    {
        private const string ScenePath = "Assets/PacificState/Vehicles/Scenes/VehicleProvingGround.unity";
        private const string MaterialRoot = "Assets/PacificState/Vehicles/Materials";

        private static readonly string[] PrefabPaths =
        {
            "Assets/PacificState/Vehicles/Prefabs/VELA_Trailbreaker.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Sovereign.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Horizon.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Vanta.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Corsa.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Fang.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Meridian.prefab",
            "Assets/PacificState/Vehicles/Prefabs/VELA_Overland.prefab",
        };

        [MenuItem("Pacific State/Vehicles/Build Proving Ground")]
        public static void Build()
        {
            EnsureFolder("Assets/PacificState/Vehicles/Scenes");
            EnsureFolder(MaterialRoot);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material asphalt = GetOrCreateMaterial("VELA_Asphalt", new Color(0.18f, 0.19f, 0.21f), 0f, 0.18f);
            Material road = GetOrCreateMaterial("VELA_Road", new Color(0.06f, 0.065f, 0.07f), 0f, 0.3f);
            Material line = GetOrCreateMaterial("VELA_Line", new Color(0.85f, 0.85f, 0.82f), 0f, 0.35f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(200f, 1f, 200f);
            ground.GetComponent<Renderer>().sharedMaterial = asphalt;
            GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);

            GameObject lane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lane.name = "Runway";
            lane.transform.position = new Vector3(0f, 0.01f, -100f);
            lane.transform.localScale = new Vector3(0.8f, 1f, 80f);
            lane.GetComponent<Renderer>().sharedMaterial = road;
            GameObjectUtility.SetStaticEditorFlags(lane, StaticEditorFlags.BatchingStatic);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = side < 0 ? "Line_Left" : "Line_Right";
                stripe.transform.position = new Vector3(side * 3.6f, 0.02f, -100f);
                stripe.transform.localScale = new Vector3(0.14f, 0.01f, 790f);
                stripe.GetComponent<Renderer>().sharedMaterial = line;
                GameObjectUtility.SetStaticEditorFlags(stripe, StaticEditorFlags.BatchingStatic);
            }

            GameObject lightObject = new GameObject("Sun");
            Light sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(52f, -34f, 0f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 58f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 600f;
            cameraObject.AddComponent<AudioListener>();

            GameObject probeObject = new GameObject("Reflection Probe");
            ReflectionProbe probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 128;
            probe.size = new Vector3(90f, 30f, 140f);
            probe.center = new Vector3(0f, 6f, -25f);

            Transform hero = null;
            for (int i = 0; i < PrefabPaths.Length; i++)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPaths[i]);
                if (prefab == null)
                {
                    Debug.LogWarning("[VELA] Scene builder could not find " + PrefabPaths[i]);
                    continue;
                }

                GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                car.name = prefab.name;
                if (i == 0)
                {
                    car.transform.position = new Vector3(0f, 0.02f, 0f);
                    car.transform.rotation = Quaternion.identity;
                    hero = car.transform;
                }
                else
                {
                    car.transform.position = new Vector3(9f, 0.02f, 4f - i * 11.5f);
                    car.transform.rotation = Quaternion.identity;

                    Rigidbody rb = car.GetComponent<Rigidbody>();
                    if (rb != null)
                        rb.isKinematic = true;
                    VehicleController controller = car.GetComponent<VehicleController>();
                    if (controller != null)
                    {
                        controller.playerControlled = false;
                        controller.enabled = false;
                    }
                    VehicleInteraction interaction = car.GetComponent<VehicleInteraction>();
                    if (interaction != null)
                        interaction.enabled = false;
                }
            }

            if (hero != null)
            {
                VehicleChaseCamera chase = cameraObject.AddComponent<VehicleChaseCamera>();
                chase.target = hero;
                chase.offset = new Vector3(0f, 3.4f, 10f);
                chase.lookHeight = 1.2f;
                chase.Snap();
            }
            else
            {
                cameraObject.transform.position = new Vector3(0f, 4f, -10f);
                cameraObject.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.70f, 0.78f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 480f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.36f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.14f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[VELA] Saved " + ScenePath);
        }

        private static Material GetOrCreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = System.IO.Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent))
                return;
            parent = parent.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
