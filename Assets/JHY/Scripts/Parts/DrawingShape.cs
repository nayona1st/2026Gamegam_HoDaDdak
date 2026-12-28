using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 그림을 전투 수치로 바꾼다. 충격대전 프로토타입의 comp()와 같은 계산이다.
    /// 좌표는 프로토타입과 같은 픽셀 단위이며 곤충 중심이 (0,0), 아래쪽이 +y이다.
    /// </summary>
    public class DrawingShape
    {
        public const float BodyRadius = 26f;
        private const int MaxPoints = 150;

        public readonly List<Vector2> Points = new List<Vector2>();
        public float Length;
        public float Reach;
        public int Spikes;

        /// <summary>뾰족할수록 아프다.</summary>
        public float Damage => 5f + Spikes * 0.85f;

        private DrawingShape() { }

        /// <summary>'나 똥쌋다고…!'로 뒤에도 달리는 뿔. 위력은 앞의 뿔과 같다.</summary>
        public DrawingShape Mirrored()
        {
            var shape = new DrawingShape { Length = Length, Reach = Reach, Spikes = Spikes };
            foreach (var p in Points) shape.Points.Add(new Vector2(-p.x, p.y));
            return shape;
        }

        public DrawingShape(PartDrawing drawing)
        {
            Length = drawing.Length;
            foreach (var stroke in drawing.Strokes)
            {
                var p = new List<Vector2>();
                for (var i = 0; i < stroke.Xy.Count; i += 2) p.Add(PartDrawing.ToLocal(stroke.Xy[i], stroke.Xy[i + 1]));
                if (p.Count > 1) Spikes++;

                var last = -9;
                for (var i = 0; i < p.Count; i++)
                {
                    Points.Add(p[i]);
                    Reach = Mathf.Max(Reach, p[i].magnitude - BodyRadius);

                    if (i >= 2 && i + 2 < p.Count && i - last > 2)
                    {
                        Vector2 before = p[i] - p[i - 2], after = p[i + 2] - p[i];
                        var m = before.magnitude * after.magnitude;
                        if (m > 0f && Vector2.Dot(before, after) / m < 0.35f)
                        {
                            Spikes++;
                            last = i;
                        }
                    }

                    if (i + 1 >= p.Count) continue;
                    var fill = Mathf.Min(12, Mathf.FloorToInt(Vector2.Distance(p[i], p[i + 1]) / 7f));
                    for (var k = 1; k <= fill && Points.Count < MaxPoints; k++)
                        Points.Add(Vector2.Lerp(p[i], p[i + 1], k / (fill + 1f)));
                }
            }
            Spikes = Mathf.Min(9, Spikes);
        }
    }
}
