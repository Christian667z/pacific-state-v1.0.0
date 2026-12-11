using System.Collections.Generic;
using UnityEngine;

namespace PacificState.Vehicles
{
    /// <summary>
    /// Runtime paint / rim customisation. Only the paint and rim material
    /// slots are cloned, so a single car can change colour without leaking
    /// one material instance per renderer or affecting other vehicles.
    /// </summary>
    public class VehicleCustomization : MonoBehaviour
    {
        public Color[] paintPresets =
        {
            new Color(0.015f, 0.018f, 0.025f), // Midnight
            new Color(0.86f, 0.86f, 0.84f),    // Pearl
            new Color(0.55f, 0.025f, 0.02f),   // Signal red
            new Color(0.05f, 0.16f, 0.07f),    // Forest green
            new Color(0.50f, 0.38f, 0.18f),    // Sand
            new Color(0.16f, 0.17f, 0.19f),    // Graphite
            new Color(0.70f, 0.25f, 0.04f),    // Sunset orange
        };

        public int currentPreset;

        private readonly List<Material> _paintMaterials = new List<Material>();
        private readonly List<Material> _rimMaterials = new List<Material>();
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            CacheMaterials();
        }

        private void CacheMaterials()
        {
            _paintMaterials.Clear();
            _rimMaterials.Clear();

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] materials = renderers[r].sharedMaterials;
                bool replaced = false;
                for (int m = 0; m < materials.Length; m++)
                {
                    Material mat = materials[m];
                    if (mat == null || string.IsNullOrEmpty(mat.name))
                        continue;

                    if (mat.name.StartsWith("VELA_Paint"))
                    {
                        Material clone = new Material(mat) { name = mat.name + " (Paint)" };
                        _paintMaterials.Add(clone);
                        materials[m] = clone;
                        replaced = true;
                    }
                    else if (mat.name.StartsWith("VELA_rim"))
                    {
                        Material clone = new Material(mat) { name = mat.name + " (Rim)" };
                        _rimMaterials.Add(clone);
                        materials[m] = clone;
                        replaced = true;
                    }
                }

                if (replaced)
                    renderers[r].sharedMaterials = materials;
            }
        }

        public void SetPaint(Color color)
        {
            ApplyColor(_paintMaterials, color);
        }

        public void SetRimColor(Color color)
        {
            ApplyColor(_rimMaterials, color);
        }

        public void SetPaintPreset(int index)
        {
            if (paintPresets == null || paintPresets.Length == 0)
                return;
            currentPreset = ((index % paintPresets.Length) + paintPresets.Length) % paintPresets.Length;
            SetPaint(paintPresets[currentPreset]);
        }

        public void NextPaintPreset()
        {
            SetPaintPreset(currentPreset + 1);
        }

        private static void ApplyColor(List<Material> materials, Color color)
        {
            for (int i = 0; i < materials.Count; i++)
            {
                Material mat = materials[i];
                if (mat == null)
                    continue;
                if (mat.HasProperty(ColorId))
                    mat.SetColor(ColorId, color);
                if (mat.HasProperty(BaseColorId))
                    mat.SetColor(BaseColorId, color);
            }
        }
    }
}
