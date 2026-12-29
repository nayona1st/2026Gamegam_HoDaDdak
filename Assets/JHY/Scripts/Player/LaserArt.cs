using UnityEngine;

namespace JHY
{
    /// <summary>에네르기파의 그림. 모이는 구슬, 뒤로 쓸린 가시가 돋은 굵은 빛줄기, 먼지를 픽셀 판에 그린다.</summary>
    public partial class PixelEffects
    {
        private static readonly Color32 LaserNavy = new Color32(14, 40, 150, 255), LaserBlue = new Color32(20, 92, 240, 255), LaserAzure = new Color32(40, 160, 255, 255);
        private static readonly Color32 LaserSky = new Color32(120, 232, 255, 255), LaserViolet = new Color32(160, 150, 215, 255), LaserGold = new Color32(255, 214, 84, 255);
        private static readonly Color32 LaserDust = new Color32(176, 205, 222, 255), LaserDustShade = new Color32(92, 120, 150, 255), LaserSpeed = new Color32(6, 8, 22, 255);
        private static readonly Color32 GuideColor = new Color32(255, 255, 255, 140);
        private static readonly Color32[] Rocks = { new Color32(82, 54, 32, 255), new Color32(117, 80, 47, 255), new Color32(191, 156, 103, 255), new Color32(250, 231, 186, 255) };

        /// <summary>구슬의 반지름(유닛).</summary>
        internal static float OrbRadius(float power) => 0.1f + 0.54f * Mathf.Pow(power, 0.85f);

        // ---------- 모으는 구슬 ----------

        private static readonly float[] OrbSizes = { 1.9f, 1.6f, 1.3f, 1.08f };
        private static readonly Color32[] OrbColors = { LaserNavy, LaserBlue, LaserAzure, LaserSky };

        private static void DrawOrb(PixelCanvas back, PixelCanvas front, Item e, float t)
        {
            var frame = (int)(t / FrameSeconds);
            var full = e.Power >= 1f;
            if (e.Mine) DrawGuide(back, e, t);
            DrawPebbles(back, e, t);

            // 바깥에서 구슬로 빨려 드는 빛
            var count = (int)(6f + 22f * e.Power);
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(e.Seed * 57 + i);
                var phase = t / random.Range(0.3f, 0.5f) + random.Next();
                var u = phase - (int)phase;
                random = new PixelRandom(e.Seed * 57 + i + (int)phase * 977);
                var way = random.Direction();
                var far = (1.7f + 2.4f * e.Power) * random.Range(0.7f, 1.2f) * (1f - u * u) + 0.2f;
                front.Dash(e.At + way * far, -way, 4 + (int)(14f * u * (0.4f + e.Power)), 1, i % 3 == 0 ? White : i % 3 == 1 ? LaserSky : LaserAzure);
            }

            // 바늘처럼 튀는 빛을 어두운 색부터 겹친다.
            var center = front.ToCell(e.At, 1);
            var size = OrbRadius(e.Power) * PixelCanvas.CellsPerUnit;
            var needles = size < 8f ? 9 : 14;
            for (var layer = 0; layer < OrbSizes.Length; layer++)
            {
                var reach = size * OrbSizes[layer];
                var random = new PixelRandom(frame * 31 + layer * 101 + e.Seed);
                for (var i = 0; i < needles; i++)
                {
                    var angle = (i + random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / needles;
                    var length = reach * random.Range(0.8f, full ? 1.6f : 1.25f);
                    var half = needles == 14 ? 0.3f : 0.4f;
                    front.Triangle(center + Turn(angle - half) * (reach * 0.62f), center + Turn(angle) * length, center + Turn(angle + half) * (reach * 0.62f), 1, OrbColors[layer]);
                }
                front.Disc(center, reach * 0.72f, 1, OrbColors[layer]);
            }
            front.Disc(center, size * (frame % 2 == 0 ? 0.78f : 0.83f), 1, White);
            if (e.Power > 0.66f) DrawArcs(front, e, frame, full ? 5 : 2);
        }

        private static Vector2 Turn(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        // 구슬에서 튀는 전기
        private static void DrawArcs(PixelCanvas canvas, Item e, int frame, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(frame * 17 + i + e.Seed);
                var angle = random.Range(0f, Mathf.PI * 2f);
                var at = e.At + Turn(angle) * (OrbRadius(e.Power) * 1.2f);
                for (var k = 0; k < 4; k++)
                {
                    angle += random.Range(-0.9f, 0.9f);
                    var length = random.Range(0.2f, 0.4f);
                    var next = at + Turn(angle) * length;
                    canvas.Dash(at, -Turn(angle), Mathf.CeilToInt(length * PixelCanvas.CellsPerUnit), 1, i % 2 == 0 ? LaserSky : White);
                    at = next;
                }
            }
        }

        // 쏘면 빛줄기가 지나갈 자리. 쏘는 사람에게만 보인다.
        private static void DrawGuide(PixelCanvas canvas, Item e, float t)
        {
            var side = new Vector2(-e.Direction.y, e.Direction.x) * TestArena.LaserHalf;
            for (var i = 0; i < 90; i++)
            {
                var along = 1.6f + i * 0.34f - t * 1.1f % 0.34f;
                canvas.Dash(e.At + e.Direction * along + side, e.Direction, 3, 1, GuideColor);
                canvas.Dash(e.At + e.Direction * along - side, e.Direction, 3, 1, GuideColor);
            }
        }

        // 발밑에서 떠오르는 부스러기
        private static void DrawPebbles(PixelCanvas canvas, Item e, float t)
        {
            if (e.Power < 0.3f) return;
            var count = (int)(4f + 12f * e.Power);
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(e.Seed * 77 + i);
                var phase = t / random.Range(0.7f, 1.2f) + random.Next();
                var u = phase - (int)phase;
                var at = canvas.ToCell(e.From + new Vector2(random.Range(-1.3f, 1.3f), u * random.Range(0.5f, 1.9f) * e.Power), 1);
                var size = random.Next() < 0.5f ? 2 : 3;
                if (u < 0.85f) canvas.Box((int)at.x, (int)at.y, size, size, 1, Rocks[i % Rocks.Length]);
            }
        }

        private static void DrawLaserStage(PixelCanvas canvas, Item e, float t, int frame)
        {
            var full = e.Power >= 1f;
            var size = full ? 1f : 0.45f;
            Ring(canvas, e.At, OrbRadius(size) + 0.2f + t * (full ? 13f : 7f), t < 0.2f ? e.Color : LaserSky);
            if (frame > 1) return;
            canvas.Star(e.At, 38f * size, 7f * size, 4, 0f, 2, e.Color);
            canvas.Star(e.At, 25f * size, 5f * size, 4, 0f, 2, White);
        }

        // ---------- 빛줄기 ----------

        private const int LaserCell = 2;
        // 흰색부터 남색까지, 줄기의 반너비에 대한 비율
        private const float WhiteEdge = 0.76f, SkyEdge = 0.84f, AzureEdge = 0.93f, BlueEdge = 1.04f, NavyEdge = 1.13f;
        private static readonly float[] beamWidths = new float[96];

        /// <summary>빛줄기의 한 순간. 길이는 모두 묶음 칸.</summary>
        private struct Beam
        {
            public Vector2 Start, Way;
            public float Half, Burst, Reach;

            public Vector2 At(float along, float side) => Start + new Vector2(Way.x * along - Way.y * side, Way.y * along + Way.x * side);

            /// <summary>쏘는 자리에서는 둥글게 터지고, 멀어지면 고른 굵기로 이어진다.</summary>
            public float Width(float along)
            {
                if (along <= 0f) return 0f;
                var at = along * (beamWidths.Length - 1) / (Burst * 3.6f);
                if (at >= beamWidths.Length - 1) return Half;
                return Mathf.Lerp(beamWidths[(int)at], beamWidths[(int)at + 1], at - (int)at);
            }

            public void Prepare()
            {
                var end = 0.8f * Burst;
                for (var i = 0; i < beamWidths.Length; i++)
                {
                    var along = i * Burst * 3.6f / (beamWidths.Length - 1);
                    beamWidths[i] = along < end ? Burst * Mathf.Sqrt(Mathf.Max(0f, 1f - (1f - along / end) * (1f - along / end)))
                        : Half + (Burst - Half) * Mathf.Exp(-Mathf.Pow((along - end) / (0.95f * Burst), 1.4f));
                }
            }
        }

        private static void DrawLaser(PixelCanvas canvas, Item e, float t)
        {
            var frame = (int)(t / FrameSeconds);
            var left = Mathf.Clamp01((e.Life - t) / (e.Life * 0.38f));
            var cells = (float)PixelCanvas.CellsPerUnit / LaserCell;
            var beam = new Beam { Start = canvas.ToCell(e.At, LaserCell), Way = e.Direction };
            beam.Half = TestArena.LaserHalf * cells * Mathf.Pow(left, 1.2f) * (t < 0.08f ? 1.15f : 1f + 0.04f * Mathf.Sin(t * 60f));
            if (beam.Half < 0.8f) return;
            beam.Burst = beam.Half * TestArena.LaserBurst + 2f;
            beam.Reach = (1.5f + Mathf.Min(1f, t / 0.12f) * 32f) * cells;
            beam.Prepare();

            // 쏘는 몸 뒤로 뻗는 어두운 속도선
            var side = new Vector2(-e.Direction.y, e.Direction.x);
            var random = new PixelRandom(frame * 3 + e.Seed);
            for (var i = 0; i < (int)(16f * left); i++)
                canvas.Dash(e.At - e.Direction * random.Range(1.1f, 1.8f) + side * random.Range(-0.6f, 0.6f), e.Direction, (int)(random.Range(18f, 60f) * left), 1, LaserSpeed);

            LaserSpikes(canvas, beam, 1.13f, LaserNavy, 1, t, frame, 18, 26, 1.25f, 1.5f, 0f);
            LaserSpikes(canvas, beam, 1.08f, LaserBlue, 2, t, frame, 18, 26, 1.1f, 1.1f, 0f);
            // 터지는 쪽과 곧은 쪽을 나눠서, 넓은 쪽 때문에 화면 전체를 살피지 않게 한다.
            var middle = beam.Burst * 3f;
            Body(canvas, beam, frame, 0f, middle, beam.Burst * NavyEdge);
            Body(canvas, beam, frame, middle, beam.Reach, beam.Half * NavyEdge * 1.15f);
            LaserSpikes(canvas, beam, AzureEdge, LaserAzure, 3, t, frame, 16, 24, 1f, 0.8f, AzureEdge);
            LaserSpikes(canvas, beam, 0.86f, LaserSky, 4, t, frame, 16, 22, 0.95f, 0.6f, SkyEdge);
            LaserSpikes(canvas, beam, WhiteEdge, White, 5, t, frame, 16, 20, 0.95f, 0.55f, WhiteEdge);
            SpeedLines(canvas, beam, frame);
            Streaks(canvas, beam, t, (int)(64f * left));

            if (t > 0.3f) return;
            Ring(canvas, e.At + e.Direction * (beam.Burst / cells * 0.6f), beam.Burst / cells + t * 16f, White);
        }

        private static void Body(PixelCanvas canvas, Beam beam, int frame, float from, float to, float widest)
        {
            if (to <= from) return;
            Vector2 a = beam.At(from, 0f), b = beam.At(to, 0f);
            int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - widest)), top = Mathf.Min(canvas.Height / LaserCell - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + widest));
            int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - widest)), right = Mathf.Min(canvas.Width / LaserCell - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + widest));
            var way = beam.Way;
            for (var y = bottom; y <= top; y++)
            {
                var dy = y + 0.5f - beam.Start.y;
                int x = left, last = right;
                Narrow(beam.Start.x, dy, way, widest, ref x, ref last);
                for (; x <= last; x++)
                {
                    var dx = x + 0.5f - beam.Start.x;
                    var along = dx * way.x + dy * way.y;
                    if (along < from || along >= to) continue;
                    var ratio = Mathf.Abs(dy * way.x - dx * way.y) / Mathf.Max(0.01f, beam.Width(along));
                    if (ratio >= NavyEdge) continue;
                    var color = ratio < WhiteEdge ? White : ratio < SkyEdge ? LaserSky : ratio < AzureEdge ? LaserAzure : ratio < BlueEdge ? LaserBlue : LaserNavy;
                    // 파란 띠 안에서 반짝이는 알갱이
                    if (ratio >= AzureEdge && ratio < BlueEdge)
                    {
                        var spot = (uint)(x * 73856093 ^ y * 19349663 ^ frame * 83492791) % 64u;
                        if (spot < 4u) color = LaserAzure;
                        else if (spot == 4u) color = LaserSky;
                    }
                    canvas.Dot(x, y, LaserCell, color);
                }
            }
        }

        // 가장자리에서 앞으로 쓸린 가시. inside보다 안쪽은 이미 칠한 몸통이라 덮지 않는다.
        private static void LaserSpikes(PixelCanvas canvas, Beam beam, float edge, Color32 color, int seed, float t, int frame, int bursts, int flows, float size, float open, float inside)
        {
            for (var i = 0; i < bursts; i++)
            {
                // 절반씩 번갈아 모양을 바꿔서 활활 타는 것처럼 보인다.
                var random = new PixelRandom(seed * 1000 + i * 17 + (frame + i) / 2 * 131);
                var side = i % 2 == 0 ? -1f : 1f;
                var u = (i / 2 + random.Next()) / (bursts / 2);
                var along = beam.Burst * (0.12f + 1.15f * u);
                var width = beam.Burst * random.Range(0.16f, 0.3f);
                var length = beam.Burst * random.Range(0.5f, 1.15f) * size;
                var swell = beam.Burst * random.Range(0.02f, 0.3f) * open * (1.1f - 0.6f * u);
                if (along + length > beam.Reach + beam.Burst) continue;
                var y = beam.Width(along) * edge;
                Spike(canvas, beam, beam.At(along - width, side * beam.Width(along - width) * edge * 0.92f), beam.At(along + length, side * (y + swell)), beam.At(along + width * 0.9f, side * y * 0.72f), color, inside);
            }
            var span = 28f * PixelCanvas.CellsPerUnit / LaserCell;
            for (var i = 0; i < flows; i++)
            {
                var random = new PixelRandom(seed * 2000 + i * 13);
                var speed = random.Range(20f, 34f) * PixelCanvas.CellsPerUnit / LaserCell;
                var along = beam.Burst * 1.2f + (random.Range(0f, span) + t * speed) % span;
                if (along > beam.Reach) continue;
                var side = i % 2 == 0 ? -1f : 1f;
                var length = random.Range(12f, 34f) * size;
                var swell = beam.Half * random.Range(0.03f, 0.3f) * open;
                var width = random.Range(4f, 10f);
                var y = beam.Width(along) * edge;
                Spike(canvas, beam, beam.At(along - width, side * y * 0.9f), beam.At(along + length, side * (y + swell)), beam.At(along + width, side * y * 0.8f), color, inside);
            }
        }

        private static void Spike(PixelCanvas canvas, Beam beam, Vector2 a, Vector2 b, Vector2 c, Color32 color, float inside)
        {
            int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), top = Mathf.Min(canvas.Height / LaserCell - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (var y = bottom; y <= top; y++)
            {
                if (!PixelCanvas.Slice(a, b, c, y + 0.5f, out var from, out var to)) continue;
                int first = Mathf.Max(0, Mathf.FloorToInt(from + 0.5f)), last = Mathf.Min(canvas.Width / LaserCell - 1, Mathf.FloorToInt(to));
                for (var x = first; x <= last; x++)
                {
                    if (inside > 0f)
                    {
                        float dx = x + 0.5f - beam.Start.x, dy = y + 0.5f - beam.Start.y;
                        if (Mathf.Abs(dy * beam.Way.x - dx * beam.Way.y) < beam.Width(dx * beam.Way.x + dy * beam.Way.y) * inside) continue;
                    }
                    canvas.Dot(x, y, LaserCell, color);
                }
            }
        }

        // 하얀 줄기 안을 스치는 속도선 묶음
        private static void SpeedLines(PixelCanvas canvas, Beam beam, int frame)
        {
            for (var i = 0; i < 10; i++)
            {
                var random = new PixelRandom(i * 91 + (frame + i) / 3 * 7);
                var along = beam.Burst * 0.5f + random.Range(0f, Mathf.Min(320f, beam.Reach));
                var side = random.Range(-0.5f, 0.5f) * beam.Width(along);
                var color = random.Next() < 0.3f ? LaserViolet : random.Next() < 0.35f ? LaserAzure : LaserSky;
                for (var k = 0; k < 3; k++)
                {
                    var from = along + random.Range(-6f, 6f);
                    var length = (int)random.Range(6f, 22f);
                    var off = side + k * 2f;
                    if (Mathf.Abs(off) > beam.Width(from) * 0.66f) continue;
                    var head = beam.At(from + length, off);
                    for (var n = 0; n < length; n++) canvas.Dot(Mathf.FloorToInt(head.x - beam.Way.x * n), Mathf.FloorToInt(head.y - beam.Way.y * n), LaserCell, color);
                }
            }
        }

        // 줄기 둘레를 같이 날아가는 빛 조각
        private static void Streaks(PixelCanvas canvas, Beam beam, float t, int count)
        {
            var span = 29f * PixelCanvas.CellsPerUnit / LaserCell;
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(i * 7 + 5);
                var along = (random.Range(0f, span) + t * random.Range(24f, 40f) * PixelCanvas.CellsPerUnit / LaserCell) % span;
                if (along > beam.Reach) continue;
                var off = beam.Width(Mathf.Max(1f, along)) * 1.1f + Mathf.Pow(random.Range(1.6f, 7.5f), 1.5f) + along * 0.03f;
                var head = beam.At(along, i % 2 == 0 ? off : -off);
                var length = 2 + (int)(random.Next() * 6f);
                for (var n = 0; n < length; n++) canvas.Dot(Mathf.FloorToInt(head.x - beam.Way.x * n), Mathf.FloorToInt(head.y - beam.Way.y * n), LaserCell, i % 3 == 0 ? LaserSky : White);
            }
        }

        // 쏘는 힘에 밀려 발밑에서 뒤로 이는 먼지와 돌
        private static void DrawLaserDust(PixelCanvas canvas, Item e, float t)
        {
            Puffs(canvas, e, t, 9, 0.34f, 0.8f, 2, LaserDust, LaserDustShade, (e, r, i) => new Vector2(e.Direction.x * r.Range(2f, 14f), r.Range(0.3f, 3.5f)));
            for (var i = 0; i < 8; i++)
            {
                var random = new PixelRandom(e.Seed * 59 + i);
                var at = canvas.ToCell(e.At + new Vector2(e.Direction.x * random.Range(1f, 5.5f) * t + random.Range(-0.7f, 0.7f), random.Range(2.5f, 5.5f) * t - 6.4f * t * t), 1);
                var size = random.Next() < 0.5f ? 3 : 5;
                if (t < 0.8f) canvas.Box((int)at.x, (int)at.y, size, size - 1, 1, Rocks[i % 3]);
            }
        }
    }
}
