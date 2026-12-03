using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Only the selected song's rank image uses the paired RankSticker material.
// The duplicate triangles carry a black vertex marker; the shader converts
// those to white using the original sprite alpha, not its RGB.
[DisallowMultipleComponent]
[RequireComponent(typeof(Image))]
public sealed class RuruRankStickerOutline : BaseMeshEffect
{
    [SerializeField, Range(1f, 12f)] private float radius = 6f;
    private const int Directions = 24;
    private readonly List<UIVertex> source = new List<UIVertex>();
    private readonly List<UIVertex> output = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        if (graphic == null || graphic.material == null ||
            graphic.material.shader.name != "Ruru/UI/RankSticker") return;

        source.Clear();
        output.Clear();
        vh.GetUIVertexStream(source);
        float r = Mathf.Clamp(radius, 1f, 12f);
        for (int i = 0; i < Directions; i++)
        {
            float angle = i * Mathf.PI * 2f / Directions;
            Vector3 offset = new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0f);
            for (int j = 0; j < source.Count; j++)
            {
                UIVertex v = source[j];
                v.position += offset;
                v.color = new Color32(0, 0, 0, v.color.a);
                output.Add(v);
            }
        }

        // Preserve the actual rank artwork in the final, foreground triangles.
        for (int j = 0; j < source.Count; j++)
        {
            UIVertex v = source[j];
            v.color = new Color32(255, 255, 255, v.color.a);
            output.Add(v);
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(output);
    }
}
