using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 전투 이펙트를 픽셀 그림으로 보여 준다. 매끈하게 움직이지 않도록 1초에 15장으로 끊어서 다시 그린다.
    /// TestEffects가 실행 중에 붙인다.
    /// </summary>
    public partial class PixelEffects : MonoBehaviour
    {
        public enum Kind { Hit, Scratch, Dash, Jump, Land, Clash, Heal, Spray, Trail, Explode, KnockOut, Fall, Gas, Germ, Wave, Comet, Beam, Launch, Blow, LaserOrb, Laser, LaserStage, LaserReady, LaserDust, Kneel, KneelFull, Thrust }

        public class Item
        {
            public Kind Kind;
            public Vector2 At, Direction;
            /// <summary>에네르기파를 모으는 곤충의 발밑.</summary>
            public Vector2 From;
            /// <summary>내 것인지. 조준선은 나에게만 보인다.</summary>
            public bool Mine;
            public Color32 Color;
            /// <summary>세기(0~1). 이펙트마다 뜻이 조금씩 다르다.</summary>
            public float Power;
            public float Start, Life;
            public int Seed;
        }

        private const float FrameSeconds = 1f / 15f;
        // 부딪히는 순간의 이펙트는 다음 장면을 기다리지 않지만, 그래도 이보다 자주 그리지는 않는다.
        private const float ShortestFrame = 1f / 30f;
        private const int BackOrder = 3, FrontOrder = 24;
        // 가장 멀리서 볼 때(TestCamera.wideSize)의 화면보다 조금 크게 잡는다(유닛).
        private const float ViewHeight = 38f;
        // 조각 하나를 그래픽카드로 보내기 전에 담는 곳
        private static readonly Color32[] tilePixels = new Color32[PixelCanvas.TileSize * PixelCanvas.TileSize];

        private static readonly Color32 White = new Color32(255, 255, 255, 255), Yellow = new Color32(255, 222, 61, 255), Orange = new Color32(255, 128, 51, 255), Ember = new Color32(200, 70, 40, 255);
        private static readonly Color32 Smoke = new Color32(120, 96, 84, 255), SmokeShade = new Color32(78, 60, 54, 255);
        private static readonly Color32 Dust = new Color32(242, 230, 204, 255), DustShade = new Color32(196, 178, 146, 255);
        private static readonly Color32 Mist = new Color32(190, 246, 232, 255), MistShade = new Color32(120, 214, 204, 255), MistDark = new Color32(70, 160, 160, 255);
        private static readonly Color32 GasLight = new Color32(214, 206, 96, 255), GasShade = new Color32(160, 150, 58, 255), GasDark = new Color32(112, 100, 44, 255);
        private static readonly Color32 GermLight = new Color32(178, 222, 84, 255), GermShade = new Color32(108, 150, 52, 255);
        private static readonly Color32 Green = new Color32(150, 245, 150, 255);

        private static readonly float[] Lives = { 0.45f, 0.25f, 0.45f, 0.35f, 0.45f, 0.4f, 0.75f, 0.45f, 0.5f, 0.95f, 0.75f, 0.95f, 0.45f, 0.7f, 0.34f, 0.6f, 0.95f, 0.38f, 0.4f, float.MaxValue, TestArena.LaserShowSeconds, 0.35f, 0.35f, 0.95f, float.MaxValue, 0.32f, 0.5f };

        private static readonly System.Predicate<Item> IsOver = x => Time.time - x.Start >= x.Life;

        private readonly List<Item> items = new List<Item>();
        private PixelCanvas back, front;
        private SpriteRenderer[] backViews, frontViews;
        private Camera cam;
        private float nextFrame, lastFrame;
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private int seed;

        private void Awake()
        {
            cam = Camera.main;
            const int tile = PixelCanvas.TileSize;
            var height = Mathf.CeilToInt(ViewHeight * PixelCanvas.CellsPerUnit / tile) * tile;
            var width = Mathf.CeilToInt(height * Mathf.Max(16f / 9f, cam.aspect) / tile) * tile;
            back = new PixelCanvas(width, height);
            front = new PixelCanvas(width, height);
            backViews = CreateViews("PixelBack", BackOrder);
            frontViews = CreateViews("PixelFront", FrontOrder);
        }

        private void OnDestroy()
        {
            foreach (var views in new[] { backViews, frontViews })
                foreach (var view in views)
                {
                    if (view == null || view.sprite == null) continue;
                    Destroy(view.sprite.texture);
                    Destroy(view.sprite);
                }
        }

        private SpriteRenderer[] CreateViews(string label, int order)
        {
            var views = new SpriteRenderer[back.Columns * back.Rows];
            for (var i = 0; i < views.Length; i++) views[i] = CreateView(label, order);
            return views;
        }

        private SpriteRenderer CreateView(string label, int order)
        {
            var texture = new Texture2D(PixelCanvas.TileSize, PixelCanvas.TileSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = label };
            var view = new GameObject(label).AddComponent<SpriteRenderer>();
            view.transform.SetParent(transform, false);
            view.sprite = Sprite.Create(texture, new Rect(0, 0, PixelCanvas.TileSize, PixelCanvas.TileSize), Vector2.zero, PixelCanvas.CellsPerUnit, 0, SpriteMeshType.FullRect);
            view.sortingOrder = order;
            view.enabled = false;
            return view;
        }

        public void Play(Kind kind, Vector2 at, Vector2 direction, Color color, float power = 0f)
        {
            items.Add(new Item
            {
                Kind = kind, At = at, Direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right, Color = color, Power = Mathf.Clamp01(power),
                Start = Time.time, Life = Lives[(int)kind], Seed = ++seed,
            });
            // 먼지처럼 계속 생기는 것까지 바로 그리면 매 프레임 다시 그리게 되어 게임이 느려진다.
            // 날아가는 꼬리는 늦게 그리면 몸과 떨어져 보이므로 자주 그린다.
            if (IsImpact(kind)) nextFrame = Mathf.Min(nextFrame, lastFrame + ShortestFrame);
        }

        /// <summary>Drop으로 치울 때까지 계속 보이는 이펙트. 돌려준 것의 값을 바꾸면 다음 장면에 반영된다.</summary>
        public Item Hold(Kind kind)
        {
            Play(kind, Vector2.zero, Vector2.right, White);
            return items[items.Count - 1];
        }

        public void Drop(Item item) => items.Remove(item);

        private static bool IsImpact(Kind kind) =>
            kind == Kind.Laser || kind == Kind.LaserStage || kind == Kind.LaserReady || kind == Kind.KneelFull || kind == Kind.Thrust || kind == Kind.Hit || kind == Kind.Clash || kind == Kind.Explode || kind == Kind.KnockOut || kind == Kind.Fall || kind == Kind.Beam || kind == Kind.Wave || kind == Kind.Blow || kind == Kind.Launch || kind == Kind.Comet;

        // 카메라가 움직인 다음에 그린다.
        private void LateUpdate()
        {
            if (Time.time < nextFrame) return;
            nextFrame = Time.time + FrameSeconds;
            lastFrame = Time.time;
            items.RemoveAll(IsOver);
            if (items.Count == 0 && !back.HasContent && !front.HasContent) return;

            watch.Restart();
            Vector2 center = cam.transform.position;
            back.CenterOn(center);
            front.CenterOn(center);
            Draw(items, Time.time, back, front);
            Show(back, backViews);
            Show(front, frontViews);
            PerfMeter.AddEffects(watch.Elapsed.TotalMilliseconds);
        }

        private static void Show(PixelCanvas canvas, SpriteRenderer[] views)
        {
            for (var i = 0; i < views.Length; i++)
            {
                var view = views[i];
                int column = i % canvas.Columns, row = i / canvas.Columns;
                var visible = canvas.HasTile(column, row);
                if (view.enabled != visible) view.enabled = visible;
                if (!visible) continue;
                view.transform.position = canvas.Origin + new Vector2(column, row) * ((float)PixelCanvas.TileSize / PixelCanvas.CellsPerUnit);
                canvas.CopyTile(column, row, tilePixels);
                var texture = view.sprite.texture;
                texture.SetPixelData(tilePixels, 0);
                texture.Apply(false);
            }
        }

        // ---------- 그리기: 시각만으로 모양이 정해진다 ----------

        public static void Draw(List<Item> items, float now, PixelCanvas back, PixelCanvas front)
        {
            back.Clear();
            front.Clear();
            foreach (var item in items) DrawItem(item, now - item.Start + 0.001f, back, front);
            // 날아가는 꼬리의 하얀 속은 겉을 모두 칠한 다음에 그려야 구슬처럼 끊기지 않고 한 줄로 이어진다.
            foreach (var item in items)
                if (item.Kind == Kind.Launch && item.Power > 0.2f) TrailBand(back, item, (0.38f + 0.52f * item.Power) * (1f - (now - item.Start) / item.Life) - 0.3f, White, Yellow);
        }

        private static void DrawItem(Item e, float t, PixelCanvas back, PixelCanvas front)
        {
            var frame = (int)(t / FrameSeconds);
            var angle = Mathf.Atan2(e.Direction.y, e.Direction.x);
            switch (e.Kind)
            {
                case Kind.Hit:
                {
                    var size = 0.75f + 0.6f * e.Power;
                    var turn = angle + 0.4f;
                    if (frame == 0)
                    {
                        front.Star(e.At, 13f * size, 5f * size, 4, turn, 1, Yellow);
                        front.Star(e.At, 9f * size, 4f * size, 4, turn, 1, White);
                    }
                    else if (frame == 1)
                    {
                        front.Star(e.At, 17f * size, 4f * size, 4, turn, 1, Yellow);
                        front.Star(e.At, 11f * size, 3f * size, 4, turn, 1, White);
                    }
                    else if (frame == 2) front.Star(e.At, 15f * size, 2f * size, 4, turn, 1, Yellow);
                    Sparks(front, e, t, 5 + (int)(4f * e.Power), 0.7f, 6f, 10f + 6f * e.Power, 0.33f, 4, 1, White, Yellow, e.Color);
                    Puffs(back, e, t - 0.1f, 2, 0.13f, 0.3f, 1, Dust, DustShade, (e, r, i) => e.Direction * r.Range(0.5f, 2f) + r.Direction() * 0.8f);
                    break;
                }
                case Kind.Scratch:
                    Sparks(front, e, t, 2, 3.2f, 2.5f, 4f, 0.22f, 2, 1, e.Color, White, e.Color);
                    break;
                case Kind.Dash:
                {
                    Puffs(back, e, t, 4, 0.15f, 0.38f, 1, Dust, DustShade, (e, r, i) => -e.Direction * r.Range(1.2f, 3.5f) + r.Direction() * 0.8f);
                    if (t > 0.24f) break;
                    var side = new Vector2(-e.Direction.y, e.Direction.x);
                    for (var i = 0; i < 3; i++) front.Dash(e.At + e.Direction * (t * 9f - 0.2f * i) + side * (0.28f - 0.28f * i), e.Direction, 8 - 2 * i, 1, White);
                    break;
                }
                case Kind.Jump:
                    Puffs(back, e, t, 2, 0.1f, 0.3f, 1, Dust, DustShade, (e, r, i) => new Vector2((i % 2 == 0 ? 1f : -1f) * r.Range(0.8f, 1.8f), r.Range(0f, 0.5f)));
                    break;
                case Kind.Land:
                    Puffs(back, e, t, 4, 0.13f, 0.36f, 1, Dust, DustShade, (e, r, i) => new Vector2((i % 2 == 0 ? 1f : -1f) * r.Range(1.6f, 3.6f), r.Range(0.1f, 0.8f)));
                    break;
                case Kind.Clash:
                {
                    const float turn = Mathf.PI / 4f;
                    if (frame == 0) front.Star(e.At, 8f, 3f, 4, turn, 1, White);
                    else if (frame == 1)
                    {
                        front.Star(e.At, 12f, 3f, 4, turn, 1, Yellow);
                        front.Star(e.At, 8f, 2f, 4, turn, 1, White);
                    }
                    else if (frame == 2) front.Star(e.At, 9f, 1.5f, 4, turn, 1, Yellow);
                    Sparks(front, e, t, 7, 3.2f, 5f, 11f, 0.3f, 3, 1, Yellow, White, Yellow);
                    break;
                }
                case Kind.Heal:
                {
                    var random = new PixelRandom(e.Seed);
                    for (var i = 0; i < 5; i++)
                    {
                        var at = e.At + new Vector2(random.Range(-0.5f, 0.5f), random.Range(-0.4f, 0.2f));
                        var q = t - i * 0.05f;
                        if (q < 0f || q > 0.55f) continue;
                        var cell = front.ToCell(at + Vector2.up * (q * 1.3f), 1);
                        int x = (int)cell.x, y = (int)cell.y, arm = q < 0.4f ? 2 : 1;
                        front.Box(x - arm, y, arm * 2 + 1, 1, 1, Green);
                        front.Box(x, y - arm, 1, arm * 2 + 1, 1, Green);
                    }
                    break;
                }
                case Kind.Spray:
                    SprayMist(front, e, t, Mist, MistShade, MistDark);
                    break;
                case Kind.Gas:
                    SprayMist(front, e, t, GasLight, GasShade, GasDark);
                    break;
                case Kind.Germ:
                    Puffs(front, e, t, 6, 0.12f, 0.6f, 1, GermLight, GermShade, (e, r, i) => r.Direction() * r.Range(1f, 3f));
                    break;
                case Kind.Comet:
                    // 돌아올 수 없이 날아가는 곤충의 굵은 꼬리
                    // 아주 빨라서 한 번에 지나온 만큼을 이어서 채우고, 뒤로 갈수록 가늘어진다. 가운데는 하얗게 달아오른다.
                    CometBand(back, e, 1f - t / e.Life, e.Color, Darker(e.Color, 0.6f));
                    CometBand(back, e, 0.6f - t / e.Life, White, Yellow);
                    if (t < 0.3f) front.Dash(e.At + new Vector2(-e.Direction.y, e.Direction.x) * (e.Seed % 5 - 2) * 0.45f, e.Direction, 14, 2, e.Seed % 2 == 0 ? White : e.Color);
                    if (e.Seed % 3 == 0) Sparks(front, e, t, 3, 3.2f, 3f, 9f, 0.45f, 3, 2, Yellow, White, e.Color);
                    break;
                case Kind.Launch:
                {
                    // 맞고 날아가는 꼬리. 빠를수록 굵고 길며, 끝으로 갈수록 가늘어진다.
                    var left = 1f - t / e.Life;
                    TrailBand(back, e, (0.38f + 0.52f * e.Power) * left, e.Color, Darker(e.Color, 0.62f));
                    var side = new Vector2(-e.Direction.y, e.Direction.x);
                    // 옆을 스치는 바람
                    if (e.Seed % 2 == 0 && t < 0.2f) front.Dash(e.At + side * ((e.Seed / 2 % 3 - 1) * 0.55f), e.Direction, 5 + (int)(9f * e.Power), 1, White);
                    if (e.Seed % 4 == 1) Sparks(front, e, t, 2, 3.2f, 1.5f, 5f, 0.36f, 2, 1, Yellow, White, e.Color);
                    break;
                }
                case Kind.Blow:
                {
                    // 때린 자리에서 날아가는 쪽으로 뚫고 나가는 충격파
                    var q = t / e.Life;
                    var open = 1f - (1f - q) * (1f - q);
                    var reach = 0.6f + 1.5f * e.Power;
                    for (var i = 0; i < (e.Power > 0.45f ? 3 : 2); i++)
                    {
                        var own = open - i * 0.16f;
                        if (own <= 0f || q > 0.85f) continue;
                        SlantRing(front, e.At + e.Direction * (own * reach * (1.7f - 0.5f * i)), reach * (0.35f + 0.65f * own) * (1f - 0.22f * i), angle, i == 0 ? White : e.Color, q < 0.4f ? 2 : 1);
                    }
                    Sparks(front, e, t, 8 + (int)(14f * e.Power), 0.34f, 10f + 6f * e.Power, 22f + 22f * e.Power, 0.38f, 5 + (int)(5f * e.Power), e.Power > 0.5f ? 2 : 1, White, Yellow, e.Color);
                    Puffs(back, e, t, 5 + (int)(4f * e.Power), 0.16f + 0.16f * e.Power, 0.4f, e.Power > 0.5f ? 2 : 1, Dust, DustShade, (e, r, i) => -e.Direction * r.Range(1f, 4f) + r.Direction() * (1.5f + 2.5f * e.Power));
                    break;
                }
                case Kind.Beam:
                    LightBeam(front, e, t / e.Life);
                    Sparks(front, e, t, 34, 0.75f, 8f, 30f, 0.8f, 4, 3, Yellow, White, e.Color);
                    break;
                case Kind.Wave:
                    Ring(front, e.At, Mathf.Lerp(0.35f, (e.Power > 0f ? TestArena.BlastRadius : TestArena.WaveRadius) / 55f, 1f - (1f - t / e.Life) * (1f - t / e.Life)), frame < 3 ? White : e.Color);
                    break;
                case Kind.Trail:
                    Puffs(back, e, t, 1, 0.12f + 0.08f * e.Power, 0.42f, 1, e.Color, Darker(e.Color, 0.75f), (e, r, i) => r.Direction() * 0.4f);
                    break;
                case Kind.LaserOrb:
                    DrawOrb(back, front, e, t);
                    break;
                case Kind.Laser:
                    DrawLaser(back, e, t);
                    break;
                case Kind.LaserStage:
                    DrawLaserStage(front, e, t, frame);
                    break;
                case Kind.LaserReady:
                    Ring(front, e.At, 0.25f + t * 5f, t < 0.12f ? White : LaserSky);
                    if (frame < 2) front.Star(e.At, 20f, 4f, 4, 0f, 1, White);
                    break;
                case Kind.LaserDust:
                    DrawLaserDust(back, e, t);
                    break;
                case Kind.Kneel:
                    DrawKneel(back, front, e, t);
                    break;
                case Kind.KneelFull:
                    DrawKneelFull(front, e, t, frame);
                    break;
                case Kind.Thrust:
                    DrawThrust(back, front, e, t);
                    break;
                case Kind.Explode:
                    Explosion(front, e, frame);
                    Sparks(front, e, t, 12, 3.2f, 9f, 22f, 0.55f, 4, 2, Yellow, Orange, e.Color);
                    break;
                case Kind.KnockOut:
                    if (frame < 5)
                    {
                        float[] outer = { 14f, 30f, 36f, 30f, 18f }, inner = { 8f, 9f, 6f, 3f, 1f };
                        var size = 0.65f + 0.35f * e.Power;
                        front.Star(e.At, outer[frame] * size, inner[frame] * size, 6, 0.25f, 2, e.Color);
                        front.Star(e.At, outer[frame] * 0.8f * size, inner[frame] * 0.8f * size, 6, 0.25f, 2, Yellow);
                        if (frame < 4) front.Star(e.At, outer[frame] * 0.5f * size, inner[frame] * 0.7f * size, 6, 0.25f, 2, White);
                    }
                    Puffs(back, e, t - 0.1f, 6, 0.36f, 0.55f, 2, Dust, DustShade, (e, r, i) => r.Direction() * r.Range(3f, 7f));
                    Sparks(front, e, t, 10, 3.2f, 8f, 20f, 0.55f, 4, 2, Yellow, White, e.Color);
                    break;
                case Kind.Fall:
                    Flame(front, e, frame, angle);
                    FlameChunks(front, e, t, angle);
                    break;
            }
        }

        private static Color32 Darker(Color32 c, float k) => new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);

        // 저항을 받으며 날아가는 것의 위치
        private static Vector2 Fly(Vector2 from, Vector2 velocity, float t, float drag, float gravity)
        {
            return from + velocity * ((1f - Mathf.Exp(-drag * t)) / drag) + Vector2.down * (0.5f * gravity * t * t);
        }

        // 이펙트를 함께 넘겨받아야 그릴 때마다 쓰레기가 생기지 않는다.
        private delegate Vector2 PickVelocity(Item item, PixelRandom random, int index);

        private static void Puffs(PixelCanvas canvas, Item e, float t, int count, float size, float life, int s, Color32 light, Color32 shade, PickVelocity pick)
        {
            if (t < 0f) return;
            for (var i = 0; i < count; i++)
            {
                var random = new PixelRandom(e.Seed * 97 + i);
                var velocity = pick(e, random, i);
                var own = life * (0.8f + 0.3f * ((e.Seed + i * 7) % 5) / 5f);
                if (t >= own) continue;
                var u = t / own;
                // 잠깐 부풀었다가 쪼그라들며 사라진다. 투명해지지 않는다.
                var radius = size * 1.25f * PixelCanvas.CellsPerUnit / s * (u < 0.35f ? 0.75f + 0.5f * u : 1f - (u - 0.35f) / 0.65f);
                canvas.AddPuff(Fly(e.At, velocity, t, 4f, 0f), radius, e.Seed * 31 + i, s);
            }
            canvas.FillPuffs(s, light, shade);
        }

        private static void Sparks(PixelCanvas canvas, Item e, float t, int count, float spread, float slow, float fast, float life, int length, int s, Color32 a, Color32 b, Color32 c)
        {
            var random = new PixelRandom(e.Seed * 131 + 7);
            var angle = Mathf.Atan2(e.Direction.y, e.Direction.x);
            for (var i = 0; i < count; i++)
            {
                var way = angle + random.Range(-spread, spread);
                var speed = random.Range(slow, fast);
                var own = life * random.Range(0.7f, 1.2f);
                if (t >= own) continue;
                var direction = new Vector2(Mathf.Cos(way), Mathf.Sin(way));
                canvas.Dash(Fly(e.At, direction * speed, t, 3f, 5f), direction, (int)(length * (1f - t / own)) + 1, s, i % 3 == 0 ? a : i % 3 == 1 ? b : c);
            }
        }

        private static void SprayMist(PixelCanvas canvas, Item e, float t, Color32 light, Color32 shade, Color32 dark)
        {
            var random = new PixelRandom(e.Seed);
            var angle = Mathf.Atan2(e.Direction.y, e.Direction.x);
            for (var i = 0; i < 8; i++)
            {
                var way = angle + random.Range(-0.42f, 0.42f);
                var speed = random.Range(8f, 12f);
                var kind = random.Next();
                var q = t - i * 0.0125f;
                if (q < 0f || q >= 0.34f) continue;
                var u = q / 0.34f;
                var at = Fly(e.At + e.Direction * 0.6f, new Vector2(Mathf.Cos(way), Mathf.Sin(way)) * speed, q, 1.5f, 0f);
                if (kind < 0.45f)
                {
                    canvas.AddPuff(at, u < 0.75f ? 1.6f + 3.2f * u : 2f, e.Seed * 17 + i, 1);
                    canvas.FillPuffs(1, light, shade);
                    continue;
                }
                var cell = canvas.ToCell(at, 1);
                var size = u < 0.7f ? 2 : 1;
                canvas.Box((int)cell.x, (int)cell.y, size, size, 1, kind < 0.75f ? light : dark);
            }
        }

        // 두 칸 굵기의 둥근 테두리
        private static void Ring(PixelCanvas canvas, Vector2 at, float radius, Color32 color)
        {
            var center = canvas.ToCell(at, 2);
            var cells = radius * PixelCanvas.CellsPerUnit / 2f;
            var count = Mathf.CeilToInt(cells * 7f);
            for (var i = 0; i < count; i++)
            {
                var angle = i * Mathf.PI * 2f / count;
                canvas.Dot(Mathf.FloorToInt(center.x + Mathf.Cos(angle) * cells), Mathf.FloorToInt(center.y + Mathf.Sin(angle) * cells), 2, color);
            }
        }

        private static void Explosion(PixelCanvas canvas, Item e, int frame)
        {
            if (frame <= 1) Ball(canvas, e, 0.9f + 0.3f * frame, 0.45f, White, Yellow);
            else if (frame <= 3)
            {
                Ball(canvas, e, 1.15f, 0.8f, Yellow, Orange);
                Ball(canvas, e, 0.6f, 0.5f, White, Yellow);
            }
            else if (frame <= 5)
            {
                Ball(canvas, e, 1.05f, 1.15f, Orange, Ember);
                Ball(canvas, e, 0.5f, 0.8f, Yellow, Orange);
            }
            else if (frame <= 12) Ball(canvas, e, 1f - (frame - 6) / 7f, 1.4f + 0.07f * frame, Smoke, SmokeShade);
        }

        private static void Ball(PixelCanvas canvas, Item e, float radius, float spread, Color32 light, Color32 shade)
        {
            var random = new PixelRandom(e.Seed);
            for (var i = 0; i < 9; i++)
            {
                var offset = new Vector2(random.Range(-1f, 1f), random.Range(-1f, 1f)) * spread;
                canvas.AddPuff(e.At + offset, radius * random.Range(0.6f, 1f) * PixelCanvas.CellsPerUnit / 2f, e.Seed + i, 2);
            }
            canvas.FillPuffs(2, light, shade);
        }

        // ---------- 추락: 화면 밖에서 안쪽으로 터지는 대각선 빛줄기 ----------

        private const int FlameCell = 3;
        // 길이(칸), 벌어진 각도, 굵기(칸), 늦게 나오는 장면 수
        private static readonly Vector4[] Spikes =
        {
            new Vector4(99f, 0f, 11.2f, 0f), new Vector4(66f, -17f, 6.9f, 0f), new Vector4(70f, 15f, 7.2f, 1f), new Vector4(45f, -33f, 4.8f, 1f), new Vector4(50f, 31f, 5.1f, 0f),
        };
        private static readonly float[] FlameGrow = { 0.38f, 0.78f, 0.97f, 1.04f, 1.04f, 1.06f, 1.08f, 1.1f, 1.12f, 1.14f, 1.15f };
        private static readonly float[] FlameTail = { 0f, 0f, 0f, 0f, 0f, 0.14f, 0.32f, 0.5f, 0.66f, 0.8f, 0.92f };
        private static readonly float[] FlameThick = { 0.75f, 1f, 1f, 0.94f, 0.84f, 0.7f, 0.56f, 0.44f, 0.34f, 0.26f, 0.2f };
        // 어두운 색, 플레이어 색, 흰색 순서로 겹치는 길이와 굵기
        private static readonly Vector2[] FlameLayers = { new Vector2(1f, 1f), new Vector2(0.88f, 0.72f), new Vector2(0.68f, 0.42f) };

        private static void Flame(PixelCanvas canvas, Item e, int frame, float angle)
        {
            const float before = 21f;
            var start = canvas.ToCell(e.At, FlameCell);
            for (var layer = 0; layer < FlameLayers.Length; layer++)
            {
                var color = layer == 0 ? Darker(e.Color, 0.55f) : layer == 1 ? e.Color : White;
                for (var n = 0; n < Spikes.Length; n++)
                {
                    var spike = Spikes[n];
                    var q = frame - (int)spike.w;
                    if (q < 0 || q >= FlameGrow.Length) continue;
                    var thick = spike.z * FlameThick[q] * FlameLayers[layer].y;
                    if (layer > 0 && thick < 0.7f) continue;
                    // 장면마다 길이가 조금씩 달라서 불꽃처럼 일렁인다.
                    var full = spike.x * FlameGrow[q] * new PixelRandom(e.Seed * 100 + n * 10 + frame).Range(0.94f, 1.06f);
                    var length = full * FlameLayers[layer].x;
                    var tail = full * FlameTail[q];
                    var from = tail > 0f ? tail : -before;
                    var a = angle + spike.y * Mathf.Deg2Rad;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var reach = Mathf.Max(thick, 0.55f);

                    Vector2 p0 = start + way * from, p1 = start + way * length;
                    int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.y, p1.y) - reach)), top = Mathf.Min(canvas.Height / FlameCell - 1, Mathf.FloorToInt(Mathf.Max(p0.y, p1.y) + reach));
                    int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.x, p1.x) - reach)), right = Mathf.Min(canvas.Width / FlameCell - 1, Mathf.FloorToInt(Mathf.Max(p0.x, p1.x) + reach));
                    for (var y = bottom; y <= top; y++)
                    {
                        var dy = y - start.y;
                        int x = left, last = right;
                        Narrow(start.x, dy, way, reach, ref x, ref last);
                        for (; x <= last; x++)
                        {
                            var dx = x - start.x;
                            var v = Mathf.Abs(dy * way.x - dx * way.y);
                            if (v >= reach) continue;
                            var u = dx * way.x + dy * way.y;
                            if (u <= from || u >= length) continue;
                            // 앞으로 갈수록 뾰족하고, 떨어져 나온 뒤에는 뒤쪽도 뾰족하다.
                            var taper = Mathf.Pow(Mathf.Clamp01(1f - u / length), 0.8f);
                            taper *= tail > 0f ? Mathf.Clamp01((u - tail) / (full * 0.22f)) : Mathf.Clamp01(0.62f + u / 24f);
                            if (v < Mathf.Max(thick * taper, layer == 0 ? 0.55f : 0f)) canvas.Dot(x, y, FlameCell, color);
                        }
                    }
                }
            }
        }

        // 비스듬한 띠에서 이 줄이 지나는 칸만 남긴다. dy는 띠의 가운데에서 떨어진 높이, reach는 띠의 반너비.
        private static void Narrow(float center, float dy, Vector2 way, float reach, ref int from, ref int to)
        {
            if (Mathf.Abs(way.y) < 0.01f) return;
            float a = (dy * way.x - reach) / way.y, b = (dy * way.x + reach) / way.y;
            from = Mathf.Max(from, Mathf.FloorToInt(center + Mathf.Min(a, b)) - 1);
            to = Mathf.Min(to, Mathf.CeilToInt(center + Mathf.Max(a, b)) + 1);
        }

        private static void TrailBand(PixelCanvas canvas, Item e, float size, Color32 light, Color32 shade)
        {
            if (size <= 0.04f) return;
            for (var i = 0; i < 3; i++) canvas.AddPuff(e.At - e.Direction * (0.22f * i), size * PixelCanvas.CellsPerUnit * 0.6f, e.Seed * 13 + i, 1);
            canvas.FillPuffs(1, light, shade);
        }

        // 날아가는 방향으로 납작하게 누운 고리
        private static void SlantRing(PixelCanvas canvas, Vector2 at, float radius, float angle, Color32 color, int thick)
        {
            var center = canvas.ToCell(at, 1);
            var cells = radius * PixelCanvas.CellsPerUnit;
            var count = Mathf.CeilToInt(cells * 7f);
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            for (var i = 0; i < count; i++)
            {
                var a = i * Mathf.PI * 2f / count;
                float along = Mathf.Cos(a) * cells * 0.34f, across = Mathf.Sin(a) * cells;
                canvas.Box(Mathf.FloorToInt(center.x + along * c - across * s), Mathf.FloorToInt(center.y + along * s + across * c), thick, thick, 1, color);
            }
        }

        private static void CometBand(PixelCanvas canvas, Item e, float size, Color32 light, Color32 shade)
        {
            const float radius = 0.62f, gap = 0.4f;
            if (size <= 0f) return;
            for (var i = 0; i < 5; i++) canvas.AddPuff(e.At - e.Direction * (gap * i), radius * size * PixelCanvas.CellsPerUnit / 2f, e.Seed * 13 + i, 2);
            canvas.FillPuffs(2, light, shade);
        }

        // 화면 끝에서 안쪽으로 솟았다가 가늘어지며 사라지는 굵은 빛기둥. 어두운 색, 플레이어 색, 흰색이 겹친다.
        private static void LightBeam(PixelCanvas canvas, Item e, float q)
        {
            const float length = 23f, width = 2.9f, before = 8f;
            var cells = (float)PixelCanvas.CellsPerUnit / FlameCell;
            var reach = length * (1f - Mathf.Pow(1f - Mathf.Clamp01(q * 5f), 3f)) * cells;
            var half = width * (q < 0.35f ? 1f : Mathf.Pow(1f - (q - 0.35f) / 0.65f, 1.4f)) * (1f + 0.06f * Mathf.Sin(q * 90f)) * cells;
            if (half < 0.6f) return;
            var start = canvas.ToCell(e.At, FlameCell);
            var way = e.Direction;
            int columns = canvas.Width / FlameCell, rows = canvas.Height / FlameCell;
            var dark = Darker(e.Color, 0.5f);
            for (var y = 0; y < rows; y++)
            {
                var dy = y - start.y;
                int x = 0, last = columns - 1;
                Narrow(start.x, dy, way, half * 1.25f, ref x, ref last);
                for (; x <= last; x++)
                {
                    var dx = x - start.x;
                    var along = dx * way.x + dy * way.y;
                    if (along < -before * cells || along > reach + half) continue;
                    // 안쪽으로 갈수록 좁아지고 끝은 뾰족하다.
                    var narrow = along < reach ? Mathf.Lerp(1.25f, 0.55f, Mathf.Clamp01(along / Mathf.Max(1f, reach))) : 0.55f * (1f - (along - reach) / half);
                    var side = Mathf.Abs(dy * way.x - dx * way.y) / (half * narrow);
                    if (side < 1f) canvas.Dot(x, y, FlameCell, side < 0.5f ? White : side < 0.78f ? e.Color : dark);
                }
            }
        }

        private static void FlameChunks(PixelCanvas canvas, Item e, float t, float angle)
        {
            var random = new PixelRandom(e.Seed * 7 + 12);
            for (var i = 0; i < 12; i++)
            {
                var a = angle + random.Range(-38f, 38f) * Mathf.Deg2Rad;
                var speed = random.Range(13f, 28f);
                var life = random.Range(0.4f, 0.85f);
                var p = t - random.Range(0f, 0.08f);
                if (p < 0f || p >= life) continue;
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var at = Fly(e.At + way * 1.8f, way * speed, p, 3.2f, 10f);
                var color = i % 2 == 0 ? e.Color : White;
                if (i < 7)
                {
                    canvas.Dash(at, way, (int)(9f * (1f - p / life)) + 2, FlameCell, color);
                    continue;
                }
                var cell = canvas.ToCell(at, FlameCell);
                var size = p < life * 0.45f ? 3 : p < life * 0.8f ? 2 : 1;
                canvas.Box((int)cell.x, (int)cell.y, size, size, FlameCell, color);
            }
        }
    }
}
