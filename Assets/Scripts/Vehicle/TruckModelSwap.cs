using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Shows the stock (low poly) or the detailed truck model to match the graphics setting, live.
    /// Each switchable part is a child container named <see cref="StockName"/> or <see cref="DetailedName"/>
    /// under the truck body and under each wheel; physics is shared, so only the look changes.
    /// </summary>
    public class TruckModelSwap : MonoBehaviour
    {
        public const string StockName = "Visual Stock";
        public const string DetailedName = "Visual Detailed";

        [Tooltip("Objects whose direct children include the Visual Stock / Visual Detailed containers (body and wheels).")]
        public Transform[] roots;

        void OnEnable()
        {
            GraphicsQuality.Changed += Apply;
            Apply();
        }

        void OnDisable() => GraphicsQuality.Changed -= Apply;

        void Apply()
        {
            if (roots == null) return;
            foreach (var r in roots) ApplyTo(r);
        }

        /// <summary>Toggles the containers directly under root. Without a detailed model the stock one always shows.</summary>
        public static void ApplyTo(Transform root)
        {
            if (root == null) return;
            Transform stock = null, detailed = null;
            foreach (Transform c in root)
            {
                if (c.name == StockName) stock = c;
                else if (c.name == DetailedName) detailed = c;
            }
            bool hd = GraphicsQuality.DetailedTruck && detailed != null;
            if (stock != null) stock.gameObject.SetActive(!hd);
            if (detailed != null) detailed.gameObject.SetActive(hd);
        }
    }
}
