using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LuluInBeat.MouseMode.ChartSystem
{
    // A single continuous, feathered UGUI strip. The chart's existing
    // rounded centerline and distance-based timing remain authoritative.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RuruWheelRibbonGraphic : MaskableGraphic
    {
        private const int Bands = 9;
        private IReadOnlyList<Vector2> points;
        private float[] distances;
        private Vector2[] normals;
        private float total, halfWidth, border, progress, flash;
        private int rowCount;

        public void SetPath(IReadOnlyList<Vector2> path, float gap, float thickness, Color tint)
        {
            points = path;
            color = tint;
            halfWidth = Mathf.Max(2f, gap * .5f + thickness * .5f);
            border = Mathf.Clamp(thickness * .72f, 1.25f, halfWidth * .4f);
            progress = flash = total = 0f;
            int count = path == null ? 0 : path.Count;
            distances = new float[count];
            normals = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                if (i > 0) total += Vector2.Distance(path[i - 1], path[i]);
                distances[i] = total;
                if (count < 2) continue;
                Vector2 before = path[i] - path[Mathf.Max(0, i - 1)];
                Vector2 after = path[Mathf.Min(count - 1, i + 1)] - path[i];
                Vector2 tangent = before.normalized + after.normalized;
                if (tangent.sqrMagnitude < .0001f)
                    tangent = after.sqrMagnitude > .0001f ? after : before;
                if (tangent.sqrMagnitude < .0001f) tangent = Vector2.right;
                tangent.Normalize();
                normals[i] = new Vector2(-tangent.y, tangent.x);
            }
            SetVerticesDirty();
        }

        public void SetProgress(float value, float inputFlash)
        {
            value = Mathf.Clamp01(value);
            inputFlash = Mathf.Clamp01(inputFlash);
            if (Mathf.Abs(progress - value) < .0001f &&
                Mathf.Abs(flash - inputFlash) < .005f) return;
            progress = value;
            flash = inputFlash;
            SetVerticesDirty();
        }

        // One common envelope for fill, edge, and AA fringe.
        // Passed geometry cannot persist as empty parallel outlines.
        public static float TrailVisibility(float distance, float head, float fadeDistance)
        {
            if (head <= 0f || distance >= head) return 1f;
            return Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((distance - head + Mathf.Max(.01f, fadeDistance)) /
                    Mathf.Max(.01f, fadeDistance)));
        }

        public static float ReadablePathOpacity(float alpha)
        {
            return Mathf.Clamp01(alpha * 1.35f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            rowCount = 0;
            if (points == null || points.Count < 2 || total < .01f) return;
            float head = progress * total;
            float fade = Mathf.Max(12f, halfWidth * 1.35f);
            float trim = Mathf.Max(0f, head - fade);
            float aa = Mathf.Clamp(1.25f / Mathf.Max(.1f, canvas == null ? 1f : canvas.scaleFactor),
                .45f, 3f);
            int segment = 1;
            while (segment < distances.Length - 1 && distances[segment] <= trim) segment++;
            AddSample(vh, segment, trim, head, fade, aa);
            bool headAdded = Mathf.Abs(trim - head) < .001f;
            for (int i = segment; i < points.Count; i++)
            {
                if (!headAdded && head < distances[i] - .001f)
                {
                    AddSample(vh, i, head, head, fade, aa);
                    headAdded = true;
                }
                if (distances[i] <= trim + .001f) continue;
                AddRow(vh, points[i], normals[i], distances[i], head, fade, aa);
                if (distances[i] >= head - .001f) headAdded = true;
            }
        }

        private void AddSample(VertexHelper vh, int end, float distance, float head, float fade, float aa)
        {
            int start = end - 1;
            float t = Mathf.Clamp01((distance - distances[start]) /
                Mathf.Max(.0001f, distances[end] - distances[start]));
            Vector2 normal = Vector2.Lerp(normals[start], normals[end], t);
            if (normal.sqrMagnitude < .0001f) normal = normals[end];
            AddRow(vh, Vector2.Lerp(points[start], points[end], t),
                normal.normalized, distance, head, fade, aa);
        }

        private void AddRow(VertexHelper vh, Vector2 center, Vector2 normal,
            float distance, float head, float fade, float aa)
        {
            float visible = TrailVisibility(distance, head, fade);
            float hit = flash * (1f - Mathf.Clamp01(Mathf.Abs(distance - head) /
                Mathf.Max(1f, halfWidth * 3.4f)));
            Color ink = Color.Lerp(color, new Color(.10f, .08f, .14f), .88f);
            Color edge = Color.Lerp(color, new Color(1f, .95f, .80f), .25f + hit * .48f);
            Color fill = Color.Lerp(color, new Color(.19f, .15f, .23f), .30f);
            Color middle = Color.Lerp(color, Color.white, .11f + hit * .24f);
            int index = vh.currentVertCount;
            for (int band = 0; band < Bands; band++)
            {
                int mirror = Mathf.Min(band, Bands - 1 - band);
                float distanceFromCenter;
                Color tone;
                float opacity;
                switch (mirror)
                {
                    case 0: distanceFromCenter=halfWidth+aa; tone=ink; opacity=0f; break;
                    case 1: distanceFromCenter=halfWidth; tone=ink; opacity=1f; break;
                    case 2: distanceFromCenter=halfWidth-border; tone=edge; opacity=.98f; break;
                    case 3: distanceFromCenter=halfWidth*.50f; tone=fill; opacity=.74f; break;
                    default: distanceFromCenter=0f; tone=middle; opacity=.78f+hit*.22f; break;
                }
                if (band < Bands / 2) distanceFromCenter = -distanceFromCenter;
                tone.a = ReadablePathOpacity(color.a) * opacity * visible;
                vh.AddVert(center + normal * distanceFromCenter, tone, Vector2.zero);
            }
            if (rowCount > 0)
            {
                int previous = index - Bands;
                for (int i = 0; i < Bands - 1; i++)
                {
                    vh.AddTriangle(previous+i, index+i, previous+i+1);
                    vh.AddTriangle(previous+i+1, index+i, index+i+1);
                }
            }
            rowCount++;
        }
    }
}
