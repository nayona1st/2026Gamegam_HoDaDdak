using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 픽셀 글자의 테두리. 여덟 방향으로 둘러서 모서리가 비지 않는다. 아래에 그림자를 붙일 수도 있다.
    /// 두께는 언제나 글자의 픽셀 한 칸이다. 획보다 두꺼우면 복사본 사이가 벌어져 글자 뒤에 격자무늬가 보인다.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class PixelOutline : BaseMeshEffect
    {
        private static readonly List<UIVertex> source = new List<UIVertex>(), result = new List<UIVertex>();

        private Text text;

        public Color32 Color { get; set; } = PickColors.Ink;
        /// <summary>테두리째로 이만큼 아래에 어두운 그림자를 붙인다. 0이면 없다.</summary>
        public float Shadow { get; set; }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            if (text == null) text = GetComponent<Text>();
            var size = (float)text.fontSize / PixelFont.Unit;
            source.Clear();
            result.Clear();
            mesh.GetUIVertexStream(source);
            // 뒤에 있는 것부터 그린다. 글자끼리 붙어 있어도 테두리가 옆 글자를 덮지 않는다.
            if (Shadow > 0f) Ring(size, -Shadow, PickColors.Ink);
            Ring(size, 0f, Color);
            result.AddRange(source);
            mesh.Clear();
            mesh.AddUIVertexTriangleStream(result);
        }

        private void Ring(float size, float down, Color32 color)
        {
            for (var y = -1; y <= 1; y++)
                for (var x = -1; x <= 1; x++)
                {
                    if (x == 0 && y == 0) continue;
                    foreach (var point in source)
                    {
                        var copy = point;
                        copy.position += new Vector3(x * size, y * size + down);
                        copy.color = new Color32(color.r, color.g, color.b, point.color.a);
                        result.Add(copy);
                    }
                }
        }
    }
}
