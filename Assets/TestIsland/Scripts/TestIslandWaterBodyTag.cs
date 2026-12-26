using UnityEngine;

namespace Game.TestIsland
{
    public enum TestIslandWaterKind
    {
        River,
        Swamp,
        Pond,
        Stream
    }

    /// <summary>
    /// Marks a water surface mesh so TestIslandWaterInteraction and TestIslandAudioManager can
    /// discover additional ponds / streams automatically (interactive ripples, wading, splashes, ambience).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TestIslandWaterBodyTag : MonoBehaviour
    {
        public TestIslandWaterKind kind = TestIslandWaterKind.Pond;
        public float waterY;
        public Material overlayMaterial;

        [Header("Pond footprint (world XZ ellipse)")]
        [Tooltip("Pond only: centre of the water surface snapshot in world XZ.")]
        public Vector2 footprintCenter;
        [Tooltip("Pond only: half-axes of the water surface in world metres.")]
        public Vector2 footprintRadii = new Vector2(10f, 7f);

        [Header("Stream flow line (world space, ordered downstream)")]
        [Tooltip("Stream only: points (x, water surface Y, z) along the stream centre.")]
        public Vector3[] flowLine;
        [Tooltip("Stream only: half-width of the water ribbon at each flow line point (metres).")]
        public float[] flowHalfWidths;
        [Tooltip("Stream only: fallback half-width when flowHalfWidths is missing or shorter.")]
        public float defaultHalfWidth = 1.25f;

        /// <summary>
        /// Checks whether world XZ falls onto this tagged water surface and returns its local water level.
        /// Rivers and swamps rely on their renderer bounds instead.
        /// </summary>
        public bool TryGetSurface(float x, float z, out float surfaceY, out float halfWidth)
        {
            surfaceY = waterY;
            halfWidth = 0f;
            if (kind == TestIslandWaterKind.Stream) return TryGetStreamSurface(x, z, out surfaceY, out halfWidth);
            if (kind == TestIslandWaterKind.Pond)
            {
                float rx = Mathf.Max(0.1f, footprintRadii.x);
                float rz = Mathf.Max(0.1f, footprintRadii.y);
                float dx = (x - footprintCenter.x) / rx;
                float dz = (z - footprintCenter.y) / rz;
                return dx * dx + dz * dz <= 1.06f;
            }
            return false;
        }

        private bool TryGetStreamSurface(float x, float z, out float surfaceY, out float halfWidth)
        {
            surfaceY = waterY;
            halfWidth = 0f;
            if (flowLine == null || flowLine.Length < 2) return false;

            float bestSq = float.MaxValue;
            float bestY = waterY;
            float bestWidth = defaultHalfWidth;
            for (int i = 0; i < flowLine.Length - 1; i++)
            {
                Vector3 a = flowLine[i];
                Vector3 b = flowLine[i + 1];
                float abx = b.x - a.x;
                float abz = b.z - a.z;
                float lenSq = abx * abx + abz * abz;
                float u = lenSq > 0.0001f
                    ? Mathf.Clamp01(((x - a.x) * abx + (z - a.z) * abz) / lenSq)
                    : 0f;
                float px = a.x + abx * u;
                float pz = a.z + abz * u;
                float dx = x - px;
                float dz = z - pz;
                float dsq = dx * dx + dz * dz;
                if (dsq >= bestSq) continue;

                bestSq = dsq;
                bestY = Mathf.Lerp(a.y, b.y, u);
                float wa = HalfWidthAt(i);
                float wb = HalfWidthAt(i + 1);
                bestWidth = Mathf.Lerp(wa, wb, u);
            }

            float reach = Mathf.Max(0.25f, bestWidth) + 0.08f;
            if (bestSq > reach * reach) return false;

            surfaceY = bestY;
            halfWidth = bestWidth;
            return true;
        }

        private float HalfWidthAt(int index)
        {
            if (flowHalfWidths != null && index >= 0 && index < flowHalfWidths.Length)
                return Mathf.Max(0.15f, flowHalfWidths[index]);
            return Mathf.Max(0.15f, defaultHalfWidth);
        }

        private void OnDrawGizmosSelected()
        {
            if (kind == TestIslandWaterKind.Pond)
            {
                Gizmos.color = new Color(0.3f, 0.75f, 1f, 0.8f);
                int steps = 48;
                Vector3 prev = Vector3.zero;
                for (int i = 0; i <= steps; i++)
                {
                    float a = i / (float)steps * Mathf.PI * 2f;
                    Vector3 p = new Vector3(
                        footprintCenter.x + Mathf.Cos(a) * footprintRadii.x,
                        waterY,
                        footprintCenter.y + Mathf.Sin(a) * footprintRadii.y);
                    if (i > 0) Gizmos.DrawLine(prev, p);
                    prev = p;
                }
            }
            else if (kind == TestIslandWaterKind.Stream && flowLine != null)
            {
                Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
                for (int i = 0; i < flowLine.Length - 1; i++)
                    Gizmos.DrawLine(flowLine[i], flowLine[i + 1]);
            }
        }
    }
}
