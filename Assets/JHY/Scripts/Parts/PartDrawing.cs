using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 플레이어가 그린 그림. 이미지가 아니라 선의 좌표로 저장해서 전송량이 작다(최대 약 1.4KB).
    /// 좌표는 곤충이 가운데에 있는 그림판 전체를 0~255로 나눈 값이다.
    /// </summary>
    public class PartDrawing
    {
        public const int MaxPoints = 600;
        public const int MaxStrokes = 60;
        public const int MaxBytes = MaxPoints * 2 + MaxStrokes * 3;
        public const int TextureSize = 384;
        /// <summary>그림판 한 변이 게임 안에서 차지하는 길이.</summary>
        public const float WorldSize = 4f;

        /// <summary>그림판 한 변의 길이(프로토타입 픽셀).</summary>
        public const float LocalSize = 220f;
        /// <summary>무기를 그릴 때 쓸 수 있는 잉크. 그린 선의 길이만큼 줄어든다.</summary>
        public const float InkBudget = 240f;
        /// <summary>파츠 그림은 모양만 바꾸므로 넉넉하게 준다.</summary>
        public const float PartInkBudget = 1500f;

        /// <summary>저장된 0~255 좌표를 곤충 중심 기준 픽셀(아래쪽이 +y)로 바꾼다.</summary>
        public static Vector2 ToLocal(byte x, byte y) => new Vector2(x / 255f - 0.5f, 0.5f - y / 255f) * LocalSize;

        /// <summary>사용한 잉크. 선마다 기본 4가 더 든다.</summary>
        public float Length
        {
            get
            {
                var total = 0f;
                foreach (var stroke in Strokes)
                {
                    total += 4f;
                    for (var i = 2; i < stroke.Xy.Count; i += 2)
                        total += Vector2.Distance(ToLocal(stroke.Xy[i - 2], stroke.Xy[i - 1]), ToLocal(stroke.Xy[i], stroke.Xy[i + 1]));
                }
                return total;
            }
        }

        private const float OutlineRadius = 7.5f;
        private const float InkRadius = 4.3f;

        public static readonly Color32[] Palette =
        {
            new Color32(74, 53, 38, 255), new Color32(217, 47, 39, 255), new Color32(240, 134, 29, 255), new Color32(247, 210, 30, 255),
            new Color32(122, 184, 46, 255), new Color32(77, 180, 230, 255), new Color32(150, 90, 200, 255), new Color32(255, 250, 240, 255),
        };

        /// <summary>뿔 전용 색(빨강). 파츠에는 쓰지 않아서 공격하는 부분이 한눈에 구분된다.</summary>
        public const byte HornColor = 1;
        private const byte RedReplacement = 2;

        private static readonly Color32 Outline = new Color32(42, 26, 16, 255);
        private static Color32[] pixels;

        public class Stroke
        {
            public byte Color;
            public readonly List<byte> Xy = new List<byte>();
        }

        public readonly List<Stroke> Strokes = new List<Stroke>();

        public bool IsEmpty => Strokes.Count == 0;

        public int PointCount
        {
            get
            {
                var n = 0;
                foreach (var stroke in Strokes) n += stroke.Xy.Count / 2;
                return n;
            }
        }

        public byte[] Encode()
        {
            var data = new List<byte>();
            foreach (var stroke in Strokes)
            {
                var count = stroke.Xy.Count / 2;
                data.Add(stroke.Color);
                data.Add((byte)(count & 0xFF));
                data.Add((byte)(count >> 8));
                data.AddRange(stroke.Xy);
            }
            return data.ToArray();
        }

        /// <summary>잘못된 데이터가 와도 읽을 수 있는 부분까지만 복원한다.</summary>
        public static PartDrawing Decode(byte[] data)
        {
            var drawing = new PartDrawing();
            if (data == null) return drawing;

            var i = 0;
            var total = 0;
            while (i + 3 <= data.Length && drawing.Strokes.Count < MaxStrokes)
            {
                var stroke = new Stroke { Color = (byte)(data[i] % Palette.Length) };
                var count = data[i + 1] | (data[i + 2] << 8);
                i += 3;
                total += count;
                if (count == 0 || total > MaxPoints || i + count * 2 > data.Length) break;
                for (var k = 0; k < count * 2; k++) stroke.Xy.Add(data[i + k]);
                i += count * 2;
                drawing.Strokes.Add(stroke);
            }
            return drawing;
        }

        /// <summary>꺾은선 좌표(곤충 중심 기준 픽셀, 아래쪽이 +y)로 그림을 만든다.</summary>
        public static PartDrawing FromLines(byte color, params float[][] lines)
        {
            var drawing = new PartDrawing();
            foreach (var line in lines)
            {
                var stroke = new Stroke { Color = color };
                for (var i = 0; i < line.Length; i += 2)
                {
                    stroke.Xy.Add((byte)Mathf.Clamp(Mathf.Round((line[i] / LocalSize + 0.5f) * 255f), 0f, 255f));
                    stroke.Xy.Add((byte)Mathf.Clamp(Mathf.Round((0.5f - line[i + 1] / LocalSize) * 255f), 0f, 255f));
                }
                drawing.Strokes.Add(stroke);
            }
            return drawing;
        }

        /// <summary>텍스처에서 그림이 있는 부분.</summary>
        public Rect PixelBounds()
        {
            var min = new Vector2(TextureSize, TextureSize);
            var max = Vector2.zero;
            foreach (var stroke in Strokes)
                for (var i = 0; i < stroke.Xy.Count; i += 2)
                {
                    var p = ToPixel(stroke.Xy, i);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            var margin = Vector2.one * (OutlineRadius + 2f);
            min = Vector2.Max(Vector2.zero, min - margin);
            max = Vector2.Min(Vector2.one * TextureSize, max + margin);
            return new Rect(min, max - min);
        }

        /// <summary>뿔 그림을 읽는다. 어떤 색으로 그렸든 빨강이 된다.</summary>
        public static PartDrawing DecodeHorn(byte[] data)
        {
            var drawing = Decode(data);
            foreach (var stroke in drawing.Strokes) stroke.Color = HornColor;
            return drawing;
        }

        /// <summary>파츠 그림을 읽는다. 빨강은 주황으로 바꾼다.</summary>
        public static PartDrawing DecodePart(byte[] data)
        {
            var drawing = Decode(data);
            foreach (var stroke in drawing.Strokes)
                if (stroke.Color == HornColor) stroke.Color = RedReplacement;
            return drawing;
        }

        public static Texture2D CreateTexture()
        {
            return new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        }

        public void Render(Texture2D texture)
        {
            if (pixels == null) pixels = new Color32[TextureSize * TextureSize];
            System.Array.Clear(pixels, 0, pixels.Length);
            foreach (var stroke in Strokes) RenderStroke(stroke, OutlineRadius, Outline);
            foreach (var stroke in Strokes) RenderStroke(stroke, InkRadius, Palette[stroke.Color % Palette.Length]);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private static void RenderStroke(Stroke stroke, float radius, Color32 color)
        {
            var xy = stroke.Xy;
            if (xy.Count == 2) RenderSegment(ToPixel(xy, 0), ToPixel(xy, 0), radius, color);
            for (var i = 2; i < xy.Count; i += 2) RenderSegment(ToPixel(xy, i - 2), ToPixel(xy, i), radius, color);
        }

        private static Vector2 ToPixel(List<byte> xy, int i) => new Vector2(xy[i], xy[i + 1]) * ((TextureSize - 1) / 255f);

        private static void RenderSegment(Vector2 a, Vector2 b, float radius, Color32 color)
        {
            var x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 1f));
            var x1 = Mathf.Min(TextureSize - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 1f));
            var y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 1f));
            var y1 = Mathf.Min(TextureSize - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 1f));
            float dx = b.x - a.x, dy = b.y - a.y;
            var lengthSq = dx * dx + dy * dy;

            for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                float px = x - a.x, py = y - a.y;
                var t = lengthSq > 0f ? Mathf.Clamp01((px * dx + py * dy) / lengthSq) : 0f;
                float ex = px - dx * t, ey = py - dy * t;
                var alpha = Mathf.Clamp01(radius - Mathf.Sqrt(ex * ex + ey * ey) + 0.5f);
                if (alpha <= 0f) continue;

                var index = y * TextureSize + x;
                var under = pixels[index];
                var underAlpha = under.a / 255f * (1f - alpha);
                var outAlpha = alpha + underAlpha;
                pixels[index] = new Color32(
                    (byte)((color.r * alpha + under.r * underAlpha) / outAlpha),
                    (byte)((color.g * alpha + under.g * underAlpha) / outAlpha),
                    (byte)((color.b * alpha + under.b * underAlpha) / outAlpha),
                    (byte)(outAlpha * 255f));
            }
        }
    }
}
