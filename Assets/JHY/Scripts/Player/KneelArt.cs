using UnityEngine;

namespace JHY
{
    /// <summary>'추진력을 얻기 위함'의 그림. 클릭을 누르고 힘을 모으는 동안 몸을 감싸는 불꽃과, 떼는 순간 뒤로 뿜는 불길을 픽셀 판에 그린다.</summary>
    public partial class PixelEffects
    {
        private static readonly Color32 HeatDeep = new Color32(176, 52, 20, 255), HeatOrange = new Color32(255, 128, 36, 255), HeatYellow = new Color32(255, 214, 70, 255), HeatWhite = new Color32(255, 250, 220, 255);

        // 바깥 불꽃부터: 색, 크기의 비율
        private static readonly Color32[] HeatColors = { HeatDeep, HeatOrange, HeatYellow };
        private static readonly float[] HeatSizes = { 1f, 0.76f, 0.46f };

        private static void DrawKneel(PixelCanvas back, PixelCanvas front, Item e, float t)
        {
            var frame = (int)(t / FrameSeconds);
            var full = e.Power >= 1f;
            const int s = 1;
            var cells = (float)PixelCanvas.CellsPerUnit;

            // 몸을 둥글게 감싸고 위로 일렁이는 불꽃. 모일수록 커지고, 장면마다 모양이 바뀐다.
            var middle = back.ToCell(e.At + Vector2.down * 0.22f, s);
            var round = (0.5f + 0.2f * e.Power) * cells;
            var tall = (0.35f + 1.15f * e.Power) * cells;
            for (var layer = 0; layer < HeatColors.Length; layer++)
            {
                var random = new PixelRandom(frame * 31 + e.Seed);
                var size = HeatSizes[layer];
                const int tongues = 11;
                for (var i = 0; i < tongues; i++)
                {
                    // 오른쪽 아래에서 위를 지나 왼쪽 아래까지 혀를 두른다. 가운데일수록 길다.
                    var turn = Mathf.Lerp(-0.45f, Mathf.PI + 0.45f, i / (tongues - 1f));
                    var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                    var root = middle + way * (round * size * 0.8f);
                    var high = Mathf.Max(0f, way.y);
                    var tip = root + new Vector2(way.x * round * 0.5f, 0f) + Vector2.up * (tall * size * (0.4f + 0.6f * high * high) * random.Range(0.55f, 1.15f)) + Vector2.right * random.Range(-2.5f, 2.5f);
                    var half = new Vector2(-way.y, way.x) * (round * size * 0.36f);
                    back.Triangle(root - half, tip, root + half, s, HeatColors[layer]);
                }
                back.Disc(middle, round * size, s, HeatColors[layer]);
            }

            // 바깥에서 몸으로 빨려 드는 굵은 빛
            var count = 6 + (int)(12f * e.Power);
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(e.Seed * 57 + i);
                var phase = t / random.Range(0.22f, 0.36f) + random.Next();
                var u = phase - (int)phase;
                random = new PixelRandom(e.Seed * 57 + i + (int)phase * 977);
                var way = random.Direction();
                var far = (1.5f + 1.2f * e.Power) * random.Range(0.8f, 1.2f) * (1f - u * u) + 0.55f;
                front.Dash(e.At + way * far, -way, 3 + (int)((3f + 5f * e.Power) * u), 2, i % 3 == 0 ? HeatWhite : full ? HeatOrange : HeatYellow);
            }

            e.From = e.At + Vector2.down * 0.5f;
            DrawPebbles(back, e, t);
            // 꽉 찬 동안에는 고리가 계속 퍼져서 이제 떼도 된다는 것을 알려 준다.
            if (full) Ring(front, e.At, 0.8f + t % 0.35f * 4.5f, t % 0.35f < 0.12f ? HeatWhite : HeatOrange);
        }

        private static void DrawKneelFull(PixelCanvas canvas, Item e, float t, int frame)
        {
            Ring(canvas, e.At, 0.7f + t * 9f, t < 0.13f ? HeatWhite : HeatYellow);
            if (frame > 1) return;
            canvas.Star(e.At, 24f, 5f, 4, 0f, 2, HeatOrange);
            canvas.Star(e.At, 15f, 3.5f, 4, 0f, 2, HeatWhite);
        }

        // 튀어 나가는 순간 뒤로 뿜는 불길과, 뚫고 나간 자리의 고리
        private static void DrawThrust(PixelCanvas back, PixelCanvas front, Item e, float t)
        {
            var frame = (int)(t / FrameSeconds);
            var left = 1f - t / e.Life;
            var angle = Mathf.Atan2(e.Direction.y, e.Direction.x);
            const int s = 2;
            var cells = (float)PixelCanvas.CellsPerUnit / s;
            var start = back.ToCell(e.At, s);
            var side = new Vector2(-e.Direction.y, e.Direction.x);
            var length = (1.6f + 3.2f * e.Power) * cells * Mathf.Sqrt(left);
            var half = (0.32f + 0.4f * e.Power) * cells * left;
            for (var layer = 0; layer < HeatColors.Length; layer++)
            {
                var random = new PixelRandom(frame * 17 + layer * 7 + e.Seed);
                var size = HeatSizes[layer];
                for (var i = -2; i <= 2; i++)
                {
                    var tip = start - e.Direction * (length * size * (1f - 0.16f * Mathf.Abs(i)) * random.Range(0.8f, 1.1f)) + side * (i * half * 0.95f);
                    var root = start + side * (i * half * 0.42f);
                    back.Triangle(root + side * (half * 0.5f * size), tip, root - side * (half * 0.5f * size), s, HeatColors[layer]);
                }
            }

            var open = 1f - left * left;
            for (var i = 0; i < 2; i++)
            {
                var own = open - i * 0.18f;
                if (own <= 0f || left < 0.12f) continue;
                SlantRing(front, e.At + e.Direction * (own * (0.5f + 0.9f * i)), (0.9f + 1.3f * e.Power) * (0.3f + 0.7f * own) * (1f - 0.3f * i), angle, i == 0 ? HeatWhite : HeatYellow, left > 0.55f ? 2 : 1);
            }
            Sparks(front, e, t, 8 + (int)(14f * e.Power), 0.5f, -26f, -8f, 0.4f, 6, 2, HeatYellow, HeatWhite, HeatOrange);
            Puffs(back, e, t, 5 + (int)(5f * e.Power), 0.2f + 0.14f * e.Power, 0.5f, 2, Dust, DustShade, (e, r, i) => -e.Direction * r.Range(2f, 9f) + r.Direction() * 1.6f);
        }
    }
}
