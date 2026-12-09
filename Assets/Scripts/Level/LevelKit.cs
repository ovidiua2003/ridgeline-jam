using System.Collections.Generic;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>The building blocks the level loader uses at runtime: materials, physics materials and prefabs.</summary>
    [CreateAssetMenu(menuName = "Ridgeline/Level Kit")]
    public class LevelKit : ScriptableObject
    {
        [Header("Ground")]
        public Material grassTop;
        public Material road;
        public Material mudRoad;
        public Material cliff;
        public PhysicsMaterial2D groundPhysics;
        public PhysicsMaterial2D mudPhysics;
        [Tooltip("Ground reaches from the front edge (camera side) back to here, so scenery has something to stand on.")]
        public float groundFrontZ = -3f;
        public float groundBackZ = 26f;
        public float roadWidth = 3.6f;

        [Header("Themes (one per ThemeId; Forest is the fallback)")]
        public LevelTheme[] themes;

        [Header("Textured variants (used from Graphics: Medium up)")]
        public Material[] flatMaterials;
        public Material[] hdMaterials;

        [System.NonSerialized] Dictionary<Material, Material> hdMap;

        /// <summary>The textured version of a ground material, or the material itself if there is none.</summary>
        public Material Hd(Material m)
        {
            if (m == null) return null;
            if (hdMap == null)
            {
                hdMap = new Dictionary<Material, Material>();
                if (flatMaterials != null && hdMaterials != null)
                    for (int i = 0; i < flatMaterials.Length && i < hdMaterials.Length; i++)
                        if (flatMaterials[i] != null && hdMaterials[i] != null) hdMap[flatMaterials[i]] = hdMaterials[i];
            }
            return hdMap.TryGetValue(m, out var h) ? h : m;
        }

        [Header("Extra things to warm up at boot (truck, effects)")]
        public GameObject[] warmupObjects;
        public Material[] warmupMaterials;

        [Header("Gameplay prefabs")]
        public GameObject logPrefab;
        public GameObject checkpointPrefab;
        public GameObject finishPrefab;

        [Header("Scenery prefabs")]
        public GameObject[] trees;
        public GameObject[] rocksBig;
        public GameObject[] rocksTall;
        public GameObject[] bushes;
        public GameObject[] smallProps;
        public GameObject[] lowProps;
        public GameObject logStack;
    }
}
