using System;
using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 픽셀 이펙트를 그리는 판. 칸이 맵에 고정되어 있어서 모든 이펙트의 픽셀 칸이 저절로 맞는다.
    /// 한 칸은 사마귀 그림 픽셀의 두 배이고, 큰 이펙트는 여러 칸을 묶어 더 굵게 그린다.
    /// </summary>
    public class PixelCanvas
    {
        public const int CellsPerUnit = 30;
        // 두 칸, 세 칸씩 묶어 그려도 어긋나지 않도록 판은 이 간격으로만 옮긴다.
        private const int Snap = 6;

        public readonly int Width, Height;
        public readonly Color32[] Pixels;
        /// <summary>무엇이든 그려져 있는지.</summary>
        public bool HasContent { get; private set; }
        /// <summary>판의 왼쪽 아래(월드 좌표).</summary>
        public Vector2 Origin { get; private set; }

        private readonly List<Vector3> blobs = new List<Vector3>();
        private readonly Vector2[] corners = new Vector2[32];
        private readonly float[] crossings = new float[32];
        // 연기가 덮은 칸. 덩어리마다 전체를 훑지 않으려고 먼저 여기에 표시한다.
        private bool[] covered = Array.Empty<bool>();
        /// <summary>판을 나눈 조각 한 변의 칸 수. 그려진 조각만 지우고, 그래픽카드로 보낸다.</summary>
        public const int TileSize = 1 << TileShift;
        private const int TileShift = 7;
        /// <summary>가로와 세로의 조각 수.</summary>
        public readonly int Columns, Rows;
        private readonly bool[] touched;

        /// <summary>이 조각에 그려진 것이 있는지.</summary>
        public bool HasTile(int column, int row) => touched[row * Columns + column];

        /// <summary>조각 하나를 TileSize x TileSize 크기의 배열에 옮긴다. 판의 크기가 조각의 배수일 때만 쓴다.</summary>
        public void CopyTile(int column, int row, Color32[] to)
        {
            var from = (row * Width + column) << TileShift;
            for (var y = 0; y < TileSize; y++) Array.Copy(Pixels, from + y * Width, to, y << TileShift, TileSize);
        }

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new Color32[width * height];
            Columns = (width + TileSize - 1) >> TileShift;
            Rows = (height + TileSize - 1) >> TileShift;
            touched = new bool[Columns * Rows];
        }

        public void Clear()
        {
            if (!HasContent) return;
            HasContent = false;
            for (var i = 0; i < touched.Length; i++)
            {
                if (!touched[i]) continue;
                touched[i] = false;
                int left = i % Columns << TileShift, bottom = i / Columns << TileShift;
                var width = Mathf.Min(TileSize, Width - left);
                for (int y = bottom, top = Mathf.Min(Height, bottom + TileSize); y < top; y++) Array.Clear(Pixels, y * Width + left, width);
            }
        }

        public void CenterOn(Vector2 world)
        {
            Origin = new Vector2(SnapDown(world.x * CellsPerUnit - Width * 0.5f), SnapDown(world.y * CellsPerUnit - Height * 0.5f)) / CellsPerUnit;
        }

        private static float SnapDown(float cell) => Mathf.Floor(cell / Snap) * Snap;

        /// <summary>월드 좌표를 s칸씩 묶은 좌표로 바꾼다.</summary>
        public Vector2 ToCell(Vector2 world, int s) => (world - Origin) * ((float)CellsPerUnit / s);

        /// <summary>묶음 한 칸을 칠한다.</summary>
        public void Dot(int x, int y, int s, Color32 color)
        {
            int left = x * s, bottom = y * s;
            if (left < 0 || bottom < 0 || left + s > Width || bottom + s > Height) return;
            HasContent = true;
            touched[(bottom >> TileShift) * Columns + (left >> TileShift)] = true;
            // 세 칸 이상을 묶으면 조각의 경계에 걸칠 수 있다.
            if (s > 2)
            {
                int right = left + s - 1 >> TileShift, above = (bottom + s - 1 >> TileShift) * Columns;
                touched[above + right] = touched[above + (left >> TileShift)] = touched[(bottom >> TileShift) * Columns + right] = true;
            }
            var pixels = Pixels;
            for (var j = 0; j < s; j++)
            {
                var at = (bottom + j) * Width + left;
                for (var i = 0; i < s; i++) pixels[at + i] = color;
            }
        }

        public void Box(int x, int y, int w, int h, int s, Color32 color)
        {
            for (var j = 0; j < h; j++)
                for (var i = 0; i < w; i++) Dot(x + i, y + j, s, color);
        }

        /// <summary>머리에서 뒤로 뻗은 짧은 선.</summary>
        public void Dash(Vector2 head, Vector2 direction, int length, int s, Color32 color)
        {
            var at = ToCell(head, s);
            for (var i = 0; i < length; i++) Dot(Round(at.x - direction.x * i), Round(at.y - direction.y * i), s, color);
        }

        /// <summary>세모. 꼭짓점은 묶음 칸 좌표다.</summary>
        public void Triangle(Vector2 a, Vector2 b, Vector2 c, int s, Color32 color)
        {
            int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), top = Mathf.Min(Height / s - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (var y = bottom; y <= top; y++)
            {
                if (!Slice(a, b, c, y + 0.5f, out var from, out var to)) continue;
                for (int x = Mathf.Max(0, Mathf.FloorToInt(from + 0.5f)), last = Mathf.Min(Width / s - 1, Mathf.FloorToInt(to)); x <= last; x++) Dot(x, y, s, color);
            }
        }

        /// <summary>세모를 y 높이에서 자른 왼쪽과 오른쪽 끝. 지나지 않으면 false.</summary>
        public static bool Slice(Vector2 a, Vector2 b, Vector2 c, float y, out float from, out float to)
        {
            from = float.MaxValue;
            to = float.MinValue;
            Cut(a, b, y, ref from, ref to);
            Cut(b, c, y, ref from, ref to);
            Cut(c, a, y, ref from, ref to);
            return from <= to;
        }

        private static void Cut(Vector2 a, Vector2 b, float y, ref float from, ref float to)
        {
            if (a.y > y == b.y > y) return;
            var x = a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y);
            from = Mathf.Min(from, x);
            to = Mathf.Max(to, x);
        }

        /// <summary>속이 찬 원. 가운데는 묶음 칸 좌표다.</summary>
        public void Disc(Vector2 center, float radius, int s, Color32 color)
        {
            int bottom = Mathf.Max(0, Mathf.FloorToInt(center.y - radius)), top = Mathf.Min(Height / s - 1, Mathf.FloorToInt(center.y + radius));
            for (var y = bottom; y <= top; y++)
            {
                var dy = y + 0.5f - center.y;
                var half = radius * radius - dy * dy;
                if (half <= 0f) continue;
                half = Mathf.Sqrt(half);
                for (int x = Mathf.Max(0, Mathf.FloorToInt(center.x - half + 0.5f)), last = Mathf.Min(Width / s - 1, Mathf.FloorToInt(center.x + half - 0.5f)); x <= last; x++) Dot(x, y, s, color);
            }
        }

        /// <summary>뾰족한 별. 반지름은 칸 수.</summary>
        public void Star(Vector2 center, float outer, float inner, int points, float angle, int s, Color32 color)
        {
            var c = ToCell(center, s);
            var count = points * 2;
            for (var i = 0; i < count; i++)
            {
                var a = angle + i * Mathf.PI / points;
                var r = i % 2 == 0 ? outer : inner;
                corners[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }
            // 판을 벗어난 칸은 처음부터 보지 않는다.
            int left = Mathf.Max(0, Mathf.FloorToInt(c.x - outer)), top = Height / s - 1, right = Width / s - 1;
            for (var y = Mathf.Max(0, Mathf.FloorToInt(c.y - outer)); y <= c.y + outer && y <= top; y++)
            {
                var found = Cross(y + 0.5f, count);
                if (found == 0) continue;
                for (var x = left; x <= c.x + outer && x <= right; x++)
                {
                    var inside = false;
                    for (var i = 0; i < found; i++)
                        if (x + 0.5f < crossings[i]) inside = !inside;
                    if (inside) Dot(x, y, s, color);
                }
            }
        }

        // 별의 변이 이 높이를 지나는 자리를 모은다. 오른쪽에 있는 변이 홀수 개면 안쪽이다.
        private int Cross(float y, int count)
        {
            var found = 0;
            for (int i = 0, k = count - 1; i < count; k = i++)
            {
                Vector2 a = corners[i], b = corners[k];
                if (a.y > y != b.y > y) crossings[found++] = (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x;
            }
            return found;
        }

        /// <summary>연기에 덩어리 하나를 더한다. 원 몇 개를 겹쳐서 울퉁불퉁하게 만든다.</summary>
        public void AddPuff(Vector2 world, float radius, int seed, int s)
        {
            if (radius < 0.6f) return;
            var c = ToCell(world, s);
            if (radius < 2.5f)
            {
                blobs.Add(new Vector3(c.x, c.y, radius));
                return;
            }
            var random = new PixelRandom(seed);
            blobs.Add(new Vector3(c.x, c.y, radius * 0.74f));
            for (var i = 0; i < 3; i++)
            {
                var a = random.Range(0f, 6.283f);
                blobs.Add(new Vector3(c.x + Mathf.Cos(a) * radius * 0.42f, c.y + Mathf.Sin(a) * radius * 0.34f, radius * random.Range(0.5f, 0.68f)));
            }
        }

        /// <summary>모아 둔 덩어리를 한꺼번에 칠한다. 아래쪽 가장자리에만 그늘이 진다.</summary>
        public void FillPuffs(int s, Color32 light, Color32 shade)
        {
            if (blobs.Count == 0) return;
            float left = float.MaxValue, bottom = float.MaxValue, right = float.MinValue, top = float.MinValue, biggest = 0f;
            foreach (var b in blobs)
            {
                left = Mathf.Min(left, b.x - b.z);
                right = Mathf.Max(right, b.x + b.z);
                bottom = Mathf.Min(bottom, b.y - b.z);
                top = Mathf.Max(top, b.y + b.z);
                biggest = Mathf.Max(biggest, b.z);
            }
            var depth = Mathf.Max(1, (int)(biggest * 0.45f));
            // 판 안의 칸만 본다. 그늘은 depth만큼 아래를 보고 정하므로 아래로는 그만큼 더 표시해 둔다.
            int x0 = Mathf.Max(0, Mathf.FloorToInt(left)), x1 = Mathf.Min(Width / s - 1, Mathf.FloorToInt(right));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(bottom)), y1 = Mathf.Min(Height / s - 1, Mathf.FloorToInt(top));
            if (x0 <= x1 && y0 <= y1)
            {
                int w = x1 - x0 + 1, low = y0 - depth, size = w * (y1 - low + 1);
                if (covered.Length < size) covered = new bool[Mathf.NextPowerOfTwo(size)];
                else Array.Clear(covered, 0, size);
                foreach (var b in blobs) Cover(b, x0, x1, low, y1);
                for (var y = y0; y <= y1; y++)
                {
                    int row = (y - low) * w - x0, below = row - depth * w;
                    for (var x = x0; x <= x1; x++)
                        if (covered[row + x]) Dot(x, y, s, covered[below + x] ? light : shade);
                }
            }
            blobs.Clear();
        }

        // 원 하나가 덮는 칸을 표시한다. 줄마다 양 끝을 찾고 그 사이를 채운다.
        private void Cover(Vector3 b, int x0, int x1, int y0, int y1)
        {
            var w = x1 - x0 + 1;
            var limit = b.z * b.z;
            int first = Mathf.Max(x0, Mathf.FloorToInt(b.x - b.z)), last = Mathf.Min(x1, Mathf.CeilToInt(b.x + b.z)), end = Mathf.Min(y1, Mathf.CeilToInt(b.y + b.z));
            for (var y = Mathf.Max(y0, Mathf.FloorToInt(b.y - b.z)); y <= end; y++)
            {
                var dy = y + 0.5f - b.y;
                dy *= dy;
                int from = first, to = last;
                while (from <= to && Square(from + 0.5f - b.x) + dy > limit) from++;
                while (to >= from && Square(to + 0.5f - b.x) + dy > limit) to--;
                for (int i = (y - y0) * w - x0 + from, stop = i + to - from; i <= stop; i++) covered[i] = true;
            }
        }

        private static float Square(float value) => value * value;

        private static int Round(float value) => Mathf.FloorToInt(value + 0.5f);
    }

    /// <summary>씨앗이 같으면 항상 같은 값을 내는 난수. 같은 이펙트가 장면마다 다른 모양으로 튀지 않게 한다.</summary>
    public struct PixelRandom
    {
        private uint state;

        public PixelRandom(int seed) => state = (uint)seed * 2654435761u ^ 0x9E3779B9u;

        public float Next()
        {
            state += 0x6D2B79F5u;
            var t = (state ^ state >> 15) * (1u | state);
            t = t + (t ^ t >> 7) * (61u | t) ^ t;
            return ((t ^ t >> 14) >> 8) / 16777216f;
        }

        public float Range(float from, float to) => from + (to - from) * Next();

        public Vector2 Direction()
        {
            var a = Range(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
    }
}
