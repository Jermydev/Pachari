using UnityEngine;
using UnityEngine.UIElements;

namespace Pachari.UI
{
    /// <summary>
    /// The ends of two logs at the camp fire, the ones at the back or the ones in front, drawn once more over the companions that stand behind them,
    /// so the log hides their feet. It is the same picture at the same place under the same shades: where nobody stands behind it, nothing of it can be seen.
    /// </summary>
    internal sealed class CampLogs : VisualElement
    {
        // In texels of the camp picture: along the upper edge of the bark and around the cut end, and a point low inside the log.
        private static readonly Vector2[] Left =
        {
            new(155f, 176.5f), new(160.5f, 178.8f), new(164f, 179.8f), new(165.5f, 181.3f), new(169.5f, 182.3f), new(174f, 184f), new(176.5f, 185.8f), new(179f, 186f),
            new(182f, 187.3f), new(185f, 188.3f), new(187.5f, 189.5f), new(190f, 190.9f), new(191.8f, 191.3f), new(193f, 192.5f), new(195f, 194f), new(196f, 195.3f),
            new(196.3f, 196.5f), new(197.8f, 198.3f), new(198.5f, 201.5f), new(199f, 204f), new(199.1f, 208f), new(198.5f, 211f),
        };
        private static readonly Vector2[] Right =
        {
            new(327f, 173.8f), new(323.8f, 175.8f), new(317f, 177.8f), new(314.5f, 178.5f), new(308f, 181f), new(302.8f, 183.3f), new(298f, 184.5f), new(293f, 186.3f),
            new(287.5f, 188.5f), new(282f, 190.6f), new(280f, 191.3f), new(277.5f, 193.3f), new(276.3f, 194.8f), new(275.6f, 196.8f), new(274.3f, 198.5f), new(273.8f, 200.8f),
            new(273.3f, 203.3f), new(273.1f, 208f), new(273.8f, 211.5f),
        };
        private static readonly Vector2[] BackLeft =
        {
            new(172f, 106.8f), new(167f, 108.5f), new(162f, 109.2f), new(157f, 110.8f), new(153.5f, 111.5f), new(148f, 113.2f), new(144f, 113.2f), new(140f, 114.2f),
            new(136f, 115.2f), new(132.2f, 115.8f), new(128.5f, 116.8f), new(126.5f, 118.1f), new(125.1f, 119.8f), new(123.5f, 121f), new(122.6f, 123.5f), new(121.8f, 125.5f),
            new(121.5f, 128f), new(121.8f, 131.5f),
        };
        private static readonly Vector2[] BackRight =
        {
            new(312f, 106.2f), new(318f, 107.8f), new(323f, 109.2f), new(328.5f, 110.2f), new(333f, 111.8f), new(336.5f, 113f), new(340f, 113.2f), new(346f, 114.8f),
            new(349f, 115.8f), new(352f, 116.8f), new(356f, 118f), new(359.5f, 119f), new(362.2f, 119.8f), new(364.5f, 121.5f), new(366.2f, 123.8f), new(367.4f, 126.5f),
            new(367.6f, 130f), new(367.5f, 132.5f),
        };
        private static readonly Vector2 InLeft = new(172f, 212f), InRight = new(300f, 212f), InBackLeft = new(146f, 133f), InBackRight = new(342f, 135f);
        private const float Soft = .3f; // the edge fades out over this many texels

        private readonly Cover[] shades;
        private readonly float[] shown;

        /// <param name="front">The two logs in front of the fire, else those at the back.</param>
        /// <param name="ground">The picture of the camp.</param>
        /// <param name="shades">What lies over it (see CampLight).</param>
        /// <param name="size">The size of the picture in texels.</param>
        public CampLogs(bool front, Texture2D ground, Texture2D[] shades, Vector2 size)
        {
            name = front ? "camp-logs-front" : "camp-logs-back";
            pickingMode = PickingMode.Ignore;
            this.StretchToParentSize();
            Add(new Cover(front, ground, size));
            this.shades = new Cover[shades.Length];
            shown = new float[shades.Length];
            for (int i = 0; i < shades.Length; i++) { Add(this.shades[i] = new Cover(front, shades[i], size)); shown[i] = -1f; }
        }

        public void Shade(int index, float opacity) => FireLitFigure.SetOpacity(shades[index], ref shown[index], opacity);

        /// <summary>How far down the upper edge of the log of a seat is at this place, in texels.</summary>
        internal static float EdgeAt(float x, int seat)
        {
            var edge = seat switch { 0 => BackLeft, 1 => BackRight, 2 => Left, _ => Right };
            bool falling = edge[0].x > edge[^1].x;
            for (int i = 1; i < edge.Length; i++)
                if (falling ? x >= edge[i].x : x <= edge[i].x) return Mathf.Lerp(edge[i - 1].y, edge[i].y, (x - edge[i - 1].x) / (edge[i].x - edge[i - 1].x));
            return float.PositiveInfinity; // beside the cut end there is only ground
        }

        /// <summary>One picture as large as the camp, of which only the two ends of the logs are drawn.</summary>
        private sealed class Cover : VisualElement
        {
            private readonly bool front;
            private readonly Texture2D picture;
            private readonly Vector2 size;

            public Cover(bool front, Texture2D picture, Vector2 size)
            {
                (this.front, this.picture, this.size) = (front, picture, size);
                pickingMode = PickingMode.Ignore;
                this.StretchToParentSize();
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext context)
            {
                if (picture == null || contentRect.width <= 0f) return;
                DrawEnd(context, front ? Left : BackLeft, front ? InLeft : InBackLeft, front);
                DrawEnd(context, front ? Right : BackRight, front ? InRight : InBackRight, !front);
            }

            // A fan from inside the log to its edge, and a thin strip around it that fades out.
            private void DrawEnd(MeshGenerationContext context, Vector2[] edge, Vector2 inside, bool clockwise)
            {
                int n = edge.Length;
                var mesh = context.Allocate(1 + n * 2, (n - 1) * 9, picture);
                Put(inside, 255);
                foreach (var point in edge) Put(point, 255);
                foreach (var point in edge) Put(point + (point - inside).normalized * Soft, 0);
                for (int i = 1; i < n; i++)
                {
                    Corner(0, i, i + 1);
                    Corner(i, i + n, i + n + 1);
                    Corner(i, i + n + 1, i + 1);
                }

                void Put(Vector2 at, byte alpha)
                {
                    var part = new Vector2(at.x / size.x, at.y / size.y);
                    mesh.SetNextVertex(new Vertex { position = new Vector3(part.x * contentRect.width, part.y * contentRect.height, Vertex.nearZ), uv = new Vector2(part.x, 1f - part.y), tint = new Color32(255, 255, 255, alpha) });
                }

                void Corner(int a, int b, int c)
                {
                    mesh.SetNextIndex((ushort)a);
                    mesh.SetNextIndex((ushort)(clockwise ? b : c));
                    mesh.SetNextIndex((ushort)(clockwise ? c : b));
                }
            }
        }
    }
}
