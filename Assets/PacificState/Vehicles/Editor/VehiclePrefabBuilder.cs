using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PacificState.Vehicles.EditorTools
{
    /// <summary>
    /// Builds game-ready vehicle prefabs from the prepared GLBs:
    /// Standard materials, wheel/steer hierarchy, WheelColliders, doors and
    /// the runtime controllers.
    /// </summary>
    public static class VehiclePrefabBuilder
    {
        private const string SourceRoot = "Assets/PacificState/Vehicles/Source";
        private const string PrefabRoot = "Assets/PacificState/Vehicles/Prefabs";
        private const string MaterialRoot = "Assets/PacificState/Vehicles/Materials";

        private sealed class VehicleSpec
        {
            public string File;
            public string Prefab;
            public string Display;
            public float Mass;
        }

        private static readonly VehicleSpec[] Vehicles =
        {
            new VehicleSpec { File = "trailbreaker_vela.glb", Prefab = "VELA_Trailbreaker", Display = "VELA Trailbreaker", Mass = 1650f },
            new VehicleSpec { File = "sovereign_vela.glb", Prefab = "VELA_Sovereign", Display = "VELA Sovereign", Mass = 3200f },
            new VehicleSpec { File = "horizon_vela.glb", Prefab = "VELA_Horizon", Display = "VELA Horizon", Mass = 1750f },
            new VehicleSpec { File = "vanta_vela.glb", Prefab = "VELA_Vanta", Display = "VELA Vanta", Mass = 1450f },
            new VehicleSpec { File = "corsa_vela.glb", Prefab = "VELA_Corsa", Display = "VELA Corsa", Mass = 1250f },
            new VehicleSpec { File = "fang_vela.glb", Prefab = "VELA_Fang", Display = "VELA Fang", Mass = 1750f },
            new VehicleSpec { File = "meridian_vela.glb", Prefab = "VELA_Meridian", Display = "VELA Meridian", Mass = 1550f },
            new VehicleSpec { File = "overland_vela.glb", Prefab = "VELA_Overland", Display = "VELA Overland", Mass = 2300f },
        };

        private static readonly string[] WheelIds = { "FL", "FR", "RL", "RR", "ML", "MR" };

        [MenuItem("Pacific State/Vehicles/Build Vehicle Prefabs")]
        public static void BuildAll()
        {
            EnsureFolder(PrefabRoot);
            EnsureFolder(MaterialRoot);

            Scene previousScene = SceneManager.GetActiveScene();
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(tempScene);
            try
            {
                for (int i = 0; i < Vehicles.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("VELA vehicles", Vehicles[i].Display, (float)i / Vehicles.Length);
                    BuildOne(Vehicles[i], tempScene);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(tempScene, true);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log("[VELA] Vehicle prefabs rebuilt: " + Vehicles.Length);
        }

        private static void BuildOne(VehicleSpec spec, Scene scene)
        {
            string glbPath = SourceRoot + "/" + spec.File;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (source == null)
            {
                Debug.LogError("[VELA] Missing GLB: " + glbPath);
                return;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = spec.Display;
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            string materialFolder = MaterialRoot + "/" + spec.Prefab;
            EnsureFolder(materialFolder);
            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            ConvertMaterials(go, materialFolder, cache);

            SetupWheels(go, out List<WheelCollider> all, out List<WheelCollider> steer,
                out List<WheelCollider> drive, out List<Transform> steerVisuals, out List<Transform> spinVisuals);

            SetupDoors(go);

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = spec.Mass;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.maxAngularVelocity = 8f;

            // Position vehicle on ground (Y=0 at bottom of tires)
            Bounds bounds = ComputeBounds(go);
            Vector3 boundsCenter = bounds.center;
            Vector3 boundsSize = bounds.size;

            // Center mass at vehicle center of gravity (rough estimate: slightly forward of center, at hip level)
            rb.centerOfMass = new Vector3(0f, 0.35f, 0f);

            // BoxCollider: floor at bottom of tires, height includes body + wheels
            float wheelRadius = 0.4f; // average wheel radius
            float bodyHeight = boundsSize.y;
            float totalHeight = bodyHeight + wheelRadius * 2; // body + 2 wheels (top and bottom)

            BoxCollider box = go.AddComponent<BoxCollider>();
            // Center: at half height, sitting on ground so bottom of wheels at Y=0
            box.center = new Vector3(0f, (totalHeight / 2f) - wheelRadius, 0f);
            box.size = new Vector3(boundsSize.x * 0.95f, totalHeight, boundsSize.z * 0.96f);

            VehicleController controller = go.AddComponent<VehicleController>();
            controller.allWheels = all.ToArray();
            controller.steerWheels = steer.ToArray();
            controller.driveWheels = drive.ToArray();
            controller.steerVisuals = steerVisuals.ToArray();
            controller.spinVisuals = spinVisuals.ToArray();
            controller.maxMotorTorque = Mathf.Max(1600f, spec.Mass * 1.35f);
            controller.maxReverseTorque = controller.maxMotorTorque * 0.55f;
            controller.topSpeed = 42f;

            go.AddComponent<VehicleCustomization>();
            go.AddComponent<VehicleInteraction>();

            string prefabPath = PrefabRoot + "/" + spec.Prefab + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            Debug.Log("[VELA] Built " + prefabPath);
        }

        private static void SetupWheels(GameObject root,
            out List<WheelCollider> all, out List<WheelCollider> steer, out List<WheelCollider> drive,
            out List<Transform> steerVisuals, out List<Transform> spinVisuals)
        {
            all = new List<WheelCollider>();
            steer = new List<WheelCollider>();
            drive = new List<WheelCollider>();
            steerVisuals = new List<Transform>();
            spinVisuals = new List<Transform>();

            for (int i = 0; i < WheelIds.Length; i++)
            {
                string id = WheelIds[i];
                Transform wheel = root.transform.Find("Wheel_" + id);
                if (wheel == null)
                    continue;

                float radius = ComputeWheelRadius(wheel);
                Vector3 localPosition = wheel.localPosition;

                GameObject steerObject = new GameObject("Steer_" + id);
                Transform steerTransform = steerObject.transform;
                steerTransform.SetParent(root.transform, false);
                steerTransform.localPosition = localPosition;
                steerTransform.localRotation = Quaternion.identity;
                steerTransform.localScale = Vector3.one;

                wheel.SetParent(steerTransform, true);
                wheel.localPosition = Vector3.zero;
                wheel.localRotation = Quaternion.identity;
                wheel.localScale = Vector3.one;

                GameObject colliderObject = new GameObject("WC_" + id);
                Transform colliderTransform = colliderObject.transform;
                colliderTransform.SetParent(root.transform, false);
                colliderTransform.localPosition = localPosition;
                colliderTransform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                WheelCollider wc = colliderObject.AddComponent<WheelCollider>();
                wc.mass = 24f;
                wc.radius = Mathf.Max(0.2f, radius);
                wc.suspensionDistance = 0.2f; // slightly higher for better ground contact
                wc.forceAppPointDistance = 0.1f;
                wc.wheelDampingRate = 0.3f;

                // Tuned suspension for open-world mobility over varied terrain
                JointSpring spring = wc.suspensionSpring;
                spring.spring = 35000f; // reduced for softer suspension
                spring.damper = 3500f;   // reduced for less rebound
                spring.targetPosition = 0.5f;
                wc.suspensionSpring = spring;

                all.Add(wc);
                steerVisuals.Add(steerTransform);
                spinVisuals.Add(wheel);

                if (id == "FL" || id == "FR")
                    steer.Add(wc);
                else
                    drive.Add(wc);
            }
        }

        private static float ComputeWheelRadius(Transform wheel)
        {
            // Use the wheel mesh extents to determine radius (Y-up, so extents.y is height/2)
            Bounds b = new Bounds(wheel.position, Vector3.zero);
            bool has = false;
            Renderer[] renderers = wheel.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!has)
                {
                    b = renderers[i].bounds;
                    has = true;
                }
                else
                {
                    b.Encapsulate(renderers[i].bounds);
                }
            }
            // Radius is the horizontal extent (z or x, whichever is larger) for a tire
            // The visual wheel should have extents.y as height and extents.z as width/radius
            return has ? Mathf.Max(b.extents.z, b.extents.x) : 0.35f;
        }

        private static void SetupDoors(GameObject root)
        {
            string[] ids = { "FL", "FR", "RL", "RR" };
            for (int i = 0; i < ids.Length; i++)
            {
                Transform door = root.transform.Find("Door_" + ids[i]);
                if (door == null)
                    continue;

                // Add VehicleDoor script for door rotation
                VehicleDoor doorComponent = door.gameObject.AddComponent<VehicleDoor>();
                bool left = ids[i].EndsWith("L");
                doorComponent.openAngle = left ? 68f : -68f;

                // Add trigger collider for player enter/exit detection
                // Position at door bottom, size to cover door area
                BoxCollider doorCollider = door.gameObject.AddComponent<BoxCollider>();
                doorCollider.isTrigger = true;
                var doorRenderer = door.GetComponentInChildren<Renderer>();
                if (doorRenderer != null)
                {
                    var bounds = doorRenderer.bounds;
                    // Extend slightly beyond the door mesh for better detection
                    doorCollider.size = new Vector3(bounds.size.x + 1f, bounds.size.y + 1f, bounds.size.z + 1f);
                    doorCollider.center = bounds.center;
                }
                else
                {
                    // Default size if no renderer
                    doorCollider.size = new Vector3(2f, 4f, 2f);
                    doorCollider.center = new Vector3(0f, 0f, 0f);
                }
            }
        }

        private static void ConvertMaterials(GameObject root, string materialFolder, Dictionary<string, Material> cache)
        {
            Shader standard = Shader.Find("Standard");
            if (standard == null)
            {
                Debug.LogError("[VELA] Standard shader not found (project is not Built-in RP).");
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] materials = renderers[r].sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    Material source = materials[m];
                    if (source == null)
                        continue;

                    if (source.shader != null && source.shader.name == "Standard")
                    {
                        materials[m] = source;
                        continue;
                    }

                    if (!cache.TryGetValue(source.name, out Material converted))
                    {
                        converted = ConvertMaterial(source, standard, materialFolder);
                        if (converted != null)
                            cache[source.name] = converted;
                    }

                    materials[m] = converted;
                }
                renderers[r].sharedMaterials = materials;
            }
        }

        private static Material ConvertMaterial(Material source, Shader standard, string folder)
        {
            string path = folder + "/" + Sanitize(source.name) + ".mat";
            Material target = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (target == null)
            {
                target = new Material(standard);
                AssetDatabase.CreateAsset(target, path);
            }

            Color color = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : Color.white;
            float metallic = source.HasProperty("metallicFactor") ? source.GetFloat("metallicFactor") : 0f;
            float roughness = source.HasProperty("roughnessFactor") ? source.GetFloat("roughnessFactor") : 0.5f;
            Texture texture = source.HasProperty("baseColorTexture") ? source.GetTexture("baseColorTexture") : null;

            target.SetColor("_Color", texture != null ? Color.white : color);
            target.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            target.SetFloat("_Glossiness", Mathf.Clamp01(1f - roughness));
            target.SetTexture("_MainTex", texture);

            if (source.HasProperty("emissiveFactor"))
            {
                Color emission = source.GetColor("emissiveFactor");
                if (emission.maxColorComponent > 0.01f)
                {
                    target.EnableKeyword("_EMISSION");
                    target.SetColor("_EmissionColor", emission);
                    target.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    target.DisableKeyword("_EMISSION");
                    target.SetColor("_EmissionColor", Color.black);
                }
            }

            if (color.a < 0.98f)
                SetTransparent(target, color);
            else
                SetOpaque(target);

            EditorUtility.SetDirty(target);
            return target;
        }

        private static void SetOpaque(Material mat)
        {
            mat.SetFloat("_Mode", 0f);
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = -1;
        }

        private static void SetTransparent(Material mat, Color color)
        {
            Color c = color;
            c.a = Mathf.Clamp(color.a, 0.2f, 0.65f);
            mat.SetColor("_Color", c);
            mat.SetFloat("_Mode", 3f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
        }

        private static Bounds ComputeBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(go.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static string Sanitize(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
                name = name.Replace(invalid[i], '_');
            return string.IsNullOrEmpty(name) ? "VELA_Material" : name;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent))
                return;
            parent = parent.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
