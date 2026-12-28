using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 전투 계산. 무기 판정과 튕김은 충격대전 프로토타입의 step()과 같은 숫자이고,
    /// 이동은 마우스 쪽으로 알아서 뛰다가 클릭하면 돌진하는 방식이다. 파츠 효과도 여기서 적용한다.
    /// 방장이 전부 계산하고, 손님은 내 곤충의 이동(Move)만 미리 계산한다.
    /// 계산은 프로토타입의 960x600 픽셀 좌표(아래쪽이 +y)로 하고, 화면에 놓을 때만 유니티 좌표로 바꾼다.
    /// </summary>
    public class TestArena : MonoBehaviour
    {
        public const float DashThrust = 1.18f;
        private const float PixelsPerUnit = 55f;
        // 픽셀 좌표 (480, 540)이 유니티 좌표 (0, -4)에 놓인다.
        private const float OriginX = 480f, OriginY = 540f, OriginWorldY = -4f;
        private const float Body = DrawingShape.BodyRadius;
        /// <summary>한 단계의 길이. 화면 주사율과 상관없이 늘 같다.</summary>
        internal const float Step = 1f / 90f;
        private const float StateInterval = 1f / 60f;
        private const float SuddenDeathTime = 30f;

        private const float MoveSpeed = 430f, DashPower = 860f;
        // 한 번에 뛰어오르는 속도의 상한. 키우면 더 높이 난다.
        private const float MaxJump = 860f;
        /// <summary>땅에 닿기 전까지 공중에서 돌진할 수 있는 횟수.</summary>
        internal const int MaxAirDashes = 2;
        internal const float DashSeconds = 0.95f;
        // 공중에서 이어서 돌진할 때의 짧은 간격.
        private const float AirDashGap = 0.4f;
        // 때리면 이 시간 안에 다시 돌진할 수 있다.
        private const float DashRefund = 0.3f;
        private const float SprayInterval = 10f, SprayTickGap = 0.1f, SprayDamage = 2f, SprayRange = 230f, SprayHalfAngle = 30f;
        private const int SprayTicks = 10;
        private const float DebuffSeconds = 3f;

        /// <summary>돌진의 힘을 끝까지 모으는 데 걸리는 시간.</summary>
        internal const float ChargeSeconds = 1f;
        // 역돌격
        private const float BoostSeconds = 1f, BoostSpeed = 0.25f;
        // 황금장방형이 도는 속도(초당 라디안)
        private const float SpinSpeed = 11f;
        // 비비탄. 넉백은 이 속도로 부딪힌 것과 같다.
        private const float ShootInterval = 1f, BulletDamage = 20f, BulletSpeed = 1100f, BulletRadius = 7f, BulletImpact = 700f, BulletLife = 2f;
        // 겉날개: 내려가면 빨라지고 올라가면 느려진다. 너무 느리면 더 올라가지 못한다.
        private const float GlideMin = 190f, GlideMax = 1000f, GlidePull = 900f, GlideDrag = 0.28f, GlideStall = 300f;
        private const float InfestedPercent = 25f;
        // 맹2쌤의 가호: 메타몽이 솟아오르는 동안 기다렸다가 나타나고, 나타난 뒤 잠깐은 맞지 않는다.
        private const float ReviveSeconds = 1.4f;
        internal const float ReviveSafeSeconds = 1.5f;

        // 넉백 = (기본 + 때린 순간의 속도 x 비율) x 맞은 쪽의 넉백 배율. 처음에는 버틸 만하고, 많이 맞을수록 멀리 날아간다.
        private const float KnockbackBase = 90f, KnockbackPerSpeed = 0.5f;
        // 이보다 빠른 만큼은 일부만 넉백이 된다. 아주 빠른 돌진 한 방에 바로 끝나지 않게 한다.
        private const float FastImpact = 1150f, FastImpactRatio = 0.2f;
        // 날아가는 속도와 조작할 수 없는 시간의 상한.
        private const float MaxLaunch = 3000f, MaxStagger = 1.2f;
        // 이 범위를 벗어나면 떨어진 것으로 보고 판을 진다.
        private const float FallLeft = -560f, FallRight = 1520f, FallTop = -700f, FallBottom = 900f;

        // 그림마다 평평하게 설 수 있는 윗면의 시작과 끝, 통나무의 전체 높이(그림 픽셀)
        private const float LogLeft = 9f, LogRight = 280f, LogHeight = 56f;
        private const float BranchLeft = 3f, BranchRight = 101f, LeafLeft = 12f, LeafRight = 94f;
        // 발판의 종류
        private const float Branch = 0f, Leaf = 1f;

        private static Rect Log(float x, float y, float width) => new Rect(x, y, width, width / (LogRight - LogLeft) * LogHeight);

        private class Map
        {
            /// <summary>떠 있는 통나무. 옆과 아래로는 통과할 수 없다. 높이는 그림의 비율로 정해진다.</summary>
            public Rect Island;
            /// <summary>x, y, 너비, 종류(가지나 잎). 아래에서 뚫고 올라갈 수 있는 얇은 발판.</summary>
            public Vector4[] Platforms;
        }

        private static readonly Map[] Maps =
        {
            new Map { Island = Log(-120, 440, 1200), Platforms = new[] { new Vector4(10, 330, 200, Branch), new Vector4(750, 330, 200, Branch), new Vector4(380, 235, 200, Leaf) } },
            new Map { Island = Log(-200, 440, 1360), Platforms = new[] { new Vector4(-60, 335, 190, Leaf), new Vector4(830, 335, 190, Leaf) } },
            new Map { Island = Log(-60, 440, 1080), Platforms = new[] { new Vector4(40, 335, 180, Branch), new Vector4(740, 335, 180, Branch), new Vector4(225, 235, 170, Leaf), new Vector4(565, 235, 170, Leaf), new Vector4(395, 135, 170, Branch) } },
        };

        [SerializeField] private Sprite logSprite;
        [SerializeField] private Sprite branchSprite;
        [SerializeField] private Sprite leafSprite;

        public static TestArena Instance { get; private set; }

        private readonly List<SpriteRenderer> platforms = new List<SpriteRenderer>();
        private readonly List<TestBug> bugs = new List<TestBug>();
        // 이번 단계에 싸울 수 있는 곤충. 되살아나기를 기다리는 중이면 빠진다.
        private readonly List<TestBug> fighters = new List<TestBug>();

        private class Bullet { public TestBug Owner; public Vector2 At, Velocity; public float Life; }
        private readonly List<Bullet> bullets = new List<Bullet>();
        private MatchManager match;
        private Map map = Maps[0];
        private int shownMap = -1;
        private MatchPhase lastPhase;
        private float accumulator, slowMotion, hitStop, fightTime, sendIn;

        /// <summary>이번 전투가 시작된 뒤 흐른 시간이 시간 초과를 넘었는지.</summary>
        public static bool SuddenDeath { get; private set; }

        public static Vector2 ToPixel(Vector2 world) =>
            new Vector2(world.x * PixelsPerUnit + OriginX, OriginY - (world.y - OriginWorldY) * PixelsPerUnit);

        public static Vector2 ToWorld(float x, float y) =>
            new Vector2((x - OriginX) / PixelsPerUnit, OriginWorldY + (OriginY - y) / PixelsPerUnit);

        public static Vector2 ClampToArena(Vector2 world)
        {
            var p = ToPixel(world);
            return ToWorld(Mathf.Clamp(p.x, FallLeft, FallRight), Mathf.Clamp(p.y, FallTop, FallBottom));
        }

        public static Vector2 ScreenToWorld(Vector2 screen) => Camera.main.ScreenToWorldPoint(screen);

        /// <summary>지금 맵의 섬(픽셀 좌표). 봇이 떨어지지 않으려고 본다.</summary>
        internal Rect Island => map.Island;

        /// <summary>섬 윗면의 높이(월드 좌표).</summary>
        internal float GroundY => ToWorld(0f, map.Island.yMin).y;

        /// <summary>발판과 통나무의 색을 물들인다. 하양이면 원래 색.</summary>
        internal void Tint(Color color)
        {
            foreach (var platform in platforms) platform.color = color;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start() => match = MatchManager.Instance;

        private void Update()
        {
            if (!match.IsSpawned)
            {
                SuddenDeath = false;
                return;
            }

            ShowMap(Mathf.Max(0, match.Round - 1) % Maps.Length);
            if (match.Phase != lastPhase)
            {
                lastPhase = match.Phase;
                if (lastPhase == MatchPhase.Fight) fightTime = 0f;
                if (lastPhase == MatchPhase.Countdown) accumulator = slowMotion = hitStop = 0f;
                bullets.Clear();
            }
            if (match.Phase == MatchPhase.Fight) fightTime += Time.deltaTime;
            SuddenDeath = match.Phase == MatchPhase.Fight && fightTime > SuddenDeathTime;

            bugs.Clear();
            foreach (var bug in TestBug.BySlot)
                if (bug != null && bug.IsSpawned) bugs.Add(bug);
            if (bugs.Count == 0) return;
            if (match.IsServer) RunHost();
            else RunGuest();
        }

        private void RunHost()
        {
            var dt = Mathf.Min(0.05f, Time.deltaTime);
            slowMotion = Mathf.Max(0f, slowMotion - dt);
            // 맞는 순간 아주 잠깐 멈춰서 타격감을 준다.
            hitStop = Mathf.Max(0f, hitStop - dt);
            accumulator += dt * (hitStop > 0f ? 0.05f : slowMotion > 0f ? 0.2f : 1f);
            while (accumulator >= Step)
            {
                accumulator -= Step;
                foreach (var bug in bugs)
                {
                    bug.OldX = bug.X;
                    bug.OldY = bug.Y;
                    bug.AdvanceInputTime(Step);
                }
                Simulate(Step);
            }

            // 계산 간격과 화면 간격이 달라도 매끄럽게 보이도록 두 단계 사이를 이어서 그린다.
            var between = accumulator / Step;
            foreach (var bug in bugs) bug.transform.position = Vector2.Lerp(ToWorld(bug.OldX, bug.OldY), ToWorld(bug.X, bug.Y), between);

            sendIn -= Time.unscaledDeltaTime;
            if (sendIn > 0f) return;
            sendIn = Mathf.Max(0f, sendIn + StateInterval);
            foreach (var bug in bugs) bug.SendState(Time.unscaledTime - accumulator);
        }

        private void RunGuest()
        {
            var fighting = match.Phase == MatchPhase.Fight;
            foreach (var bug in bugs)
            {
                if (bug.IsOwner && bug.Health.IsAlive && (fighting || match.Phase == MatchPhase.Countdown)) bug.Predict(this, fighting);
                else bug.Follow();
            }
        }

        private void ShowMap(int index)
        {
            if (index == shownMap) return;
            shownMap = index;
            map = Maps[index];
            foreach (var platform in platforms) Destroy(platform.gameObject);
            platforms.Clear();

            var island = map.Island;
            AddGround(logSprite, LogLeft, LogRight, island.x, island.y, island.width, 0, false);
            foreach (var p in map.Platforms)
            {
                // 오른쪽에 있는 것은 뒤집어서 좌우가 대칭이 되게 한다.
                var flip = p.x + p.z / 2f > island.center.x + 1f;
                if (p.w == Leaf) AddGround(leafSprite, LeafLeft, LeafRight, p.x, p.y, p.z, -8, flip);
                else AddGround(branchSprite, BranchLeft, BranchRight, p.x, p.y, p.z, -8, flip);
            }
        }

        // 그림의 평평한 윗면(left~right)이 (x, y)에서 width만큼 이어지게 놓는다. 나머지 부분은 장식이라 판정이 없다.
        private void AddGround(Sprite sprite, float left, float right, float x, float y, float width, int order, bool flip)
        {
            var ground = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            ground.transform.SetParent(transform, false);
            ground.sprite = sprite;
            ground.sortingOrder = order;
            ground.flipX = flip;
            var pixel = width / (right - left);
            var size = sprite.rect.size;
            var before = flip ? size.x - right : left;
            ground.transform.position = ToWorld(x + (size.x / 2f - before) * pixel, y + size.y / 2f * pixel);
            ground.transform.localScale = Vector3.one * (pixel / PixelsPerUnit * sprite.pixelsPerUnit);
            platforms.Add(ground);
        }

        // ---------- 한 단계 계산 ----------

        private void Simulate(float dt)
        {
            var fighting = match.Phase == MatchPhase.Fight;
            foreach (var bug in bugs) Move(bug, fighting, dt);
            if (!fighting) return;
            foreach (var bug in bugs) CheckFall(bug);

            fighters.Clear();
            foreach (var bug in bugs)
                if (!bug.IsReviving) fighters.Add(bug);
            foreach (var bug in fighters) PlaceWeapon(bug);

            // 먼저 때리는 순서가 늘 같으면 불공평하므로 매번 시작 자리를 바꾼다.
            var first = Random.Range(0, fighters.Count);
            for (var i = 0; i < fighters.Count; i++)
            {
                var u = fighters[(first + i) % fighters.Count];
                if (fightTime > SuddenDeathTime) Overtime(u, dt);
                Spray(u, dt);
                Shoot(u, dt);
                for (var k = 1; k < fighters.Count; k++)
                {
                    var v = fighters[(first + i + k) % fighters.Count];
                    if (!match.SameTeam(u.Slot, v.Slot)) WeaponHit(u, v);
                }
            }
            MoveBullets(dt);
            for (var i = 0; i < fighters.Count; i++)
                for (var k = i + 1; k < fighters.Count; k++)
                    BodyContact(fighters[i], fighters[k]);
        }

        /// <summary>곤충 하나를 한 단계 움직인다. 손님의 예측도 이 함수를 쓰므로, 결과가 입력과 상태만으로 정해져야 한다.</summary>
        internal void Move(TestBug u, bool fighting, float dt)
        {
            u.Dash = Mathf.Max(0f, u.Dash - dt);
            u.DashCooldown = Mathf.Max(0f, u.DashCooldown - dt);
            u.AirCooldown = Mathf.Max(0f, u.AirCooldown - dt);
            u.Hit = Mathf.Max(0f, u.Hit - dt);
            u.Stagger = Mathf.Max(0f, u.Stagger - dt);
            u.SafeTimer = Mathf.Max(0f, u.SafeTimer - dt);
            u.ShockTimer = Mathf.Max(0f, u.ShockTimer - dt);
            u.BoostTimer = Mathf.Max(0f, u.BoostTimer - dt);
            if (u.IsReviving)
            {
                u.ReviveTimer = Mathf.Max(0f, u.ReviveTimer - dt);
                u.PendingDash = null;
                return;
            }
            var gliding = false;

            var aim = ToPixel(u.Aim);
            float dx = aim.x - u.X, dy = aim.y - u.Y;
            var can = fighting && u.Health.IsAlive;
            var speed = MoveSpeed * u.WeightSpeed * u.Stats.MoveSpeed;
            // 마우스가 섬 밖에 있어도 스스로 뛰어내리지는 않는다.
            var steer = Mathf.Clamp(aim.x, map.Island.xMin + 14f, map.Island.xMax - 14f) - u.X;

            if (can)
            {
                var wanted = Mathf.Clamp(Mathf.Atan2(dy, Mathf.Max(12f, Mathf.Abs(dx))), -1.25f, 1.25f);
                if (u.Stats.Spinning)
                {
                    u.Face = 1;
                    u.Rot = Mathf.Repeat(u.Rot + SpinSpeed * dt, Mathf.PI * 2f);
                }
                else
                {
                    if (Mathf.Abs(dx) > 8f) u.Face = dx > 0f ? 1 : -1;
                    u.Rot += (wanted - u.Rot) * Mathf.Min(1f, 14f * dt);
                }

                if (u.Stagger > 0f)
                {
                    // 맞고 날아가는 동안에는 조작할 수 없다.
                    if (u.Grounded) u.Vx *= Mathf.Exp(-2.5f * dt);
                }
                else if (u.Grounded)
                {
                    // 마우스 높이까지 닿을 만큼 뛴다.
                    u.Vx *= Mathf.Exp(-9f * dt);
                    u.Hop -= dt;
                    if (u.Hop <= 0f && (Mathf.Abs(steer) > 30f || dy < -55f))
                    {
                        u.Vx = Mathf.Clamp(steer * 3.4f, -speed, speed);
                        u.Vy = -Mathf.Min(MaxJump * u.Stats.Jump, Mathf.Sqrt(3000f * (Mathf.Max(0f, -dy) + 34f)));
                        u.Grounded = false;
                        u.Hop = 0.05f;
                        u.Emit(TestEffect.Jump, ToWorld(u.X, u.Y), 0f);
                    }
                }
                else if (u.Dash <= 0f)
                {
                    // 뛰어오르는 동안은 그대로 뛰고, 내려오기 시작하거나 속도가 붙어 있으면 활공한다.
                    gliding = u.Stats.Elytra && !u.Stats.Wings && (u.Vy > -80f || Mathf.Abs(u.Vx) > 560f);
                    if (gliding) Glide(u, steer, wanted, dt);
                    else u.Vx += (Mathf.Clamp(steer * 4f, -speed, speed) - u.Vx) * Mathf.Min(1f, 3.6f * dt);
                    // 중력이 없으면 위아래로도 마우스를 따라간다.
                    if (u.Stats.Wings) u.Vy += (Mathf.Clamp(Mathf.Max(aim.y, FallTop + 200f) * 4f - u.Y * 4f, -speed, speed) - u.Vy) * Mathf.Min(1f, 3.6f * dt);
                }

                var ready = u.Stats.Gun == 0 && (u.Grounded ? u.DashCooldown <= 0f : !u.Stats.Elytra && u.AirDashes > 0 && u.AirCooldown <= 0f);
                if (u.PendingDash.HasValue && u.Stagger <= 0f && ready) StartDash(u);
            }
            else if (u.Grounded)
            {
                u.Vx *= Mathf.Exp(-9f * dt);
            }
            u.PendingDash = null;

            if (u.Dash <= 0f)
            {
                if (!gliding && !u.Stats.Wings) u.Vy += 1500f * dt;
            }
            else
            {
                u.Vx *= Mathf.Exp(-1.5f * dt);
                u.Vy *= Mathf.Exp(-1.5f * dt);
            }
            u.Vx = Mathf.Clamp(u.Vx, -MaxLaunch, MaxLaunch);
            u.Vy = Mathf.Clamp(u.Vy, -MaxLaunch, u.Stagger > 0f ? MaxLaunch : 1200f);

            var oldY = u.Y;
            u.X += u.Vx * dt;
            u.Y += u.Vy * dt;

            var wasGrounded = u.Grounded;
            var impact = u.Vy;
            u.Grounded = false;

            // 발판은 위에서만 밟히고, 마우스가 아래에 있으면 내려간다.
            if ((dy < 56f || !can) && u.Vy >= 0f)
                foreach (var p in map.Platforms)
                {
                    if (u.X < p.x - 8f || u.X > p.x + p.z + 8f || oldY + Body > p.y + 3f || u.Y + Body < p.y) continue;
                    u.Y = p.y - Body;
                    u.Vy = 0f;
                    u.Grounded = true;
                }
            CollideIsland(u, oldY);

            if (!u.Grounded) return;
            u.AirDashes = MaxAirDashes;
            // 저절로 뛰는 점프는 세지 않고, 돌진한 뒤 땅에 닿은 것만 센다.
            if (!wasGrounded && u.DashedSinceLanding && fighting) u.Landings++;
            if (!wasGrounded && impact > 420f) u.Emit(TestEffect.Land, ToWorld(u.X, u.Y), impact);
            u.DashedSinceLanding = false;
        }

        // 둥근 몸이 섬에 파고들지 않게 밀어낸다. 모서리에서는 자연스럽게 미끄러진다.
        private void CollideIsland(TestBug u, float oldY)
        {
            var island = map.Island;
            var nearest = new Vector2(Mathf.Clamp(u.X, island.xMin, island.xMax), Mathf.Clamp(u.Y, island.yMin, island.yMax));
            var offset = new Vector2(u.X, u.Y) - nearest;
            var distance = offset.magnitude;
            if (distance >= Body) return;

            var n = distance > 0.01f ? offset / distance : oldY <= island.yMin ? Vector2.down : Vector2.up;
            if (distance <= 0.01f) nearest = new Vector2(u.X, n.y < 0f ? island.yMin : island.yMax);
            u.X = nearest.x + n.x * Body;
            u.Y = nearest.y + n.y * Body;
            var into = u.Vx * n.x + u.Vy * n.y;
            if (into < 0f)
            {
                u.Vx -= n.x * into;
                u.Vy -= n.y * into;
            }
            if (n.y < -0.6f) u.Grounded = true;
        }

        private void CheckFall(TestBug u)
        {
            if (!u.Health.IsAlive || match.Phase != MatchPhase.Fight) return;
            if (u.X > FallLeft && u.X < FallRight && u.Y > FallTop && u.Y < FallBottom) return;
            u.Emit(TestEffect.Fall, ToWorld(u.X, u.Y), 0f);
            if (u.RevivesLeft > 0)
            {
                Revive(u);
                return;
            }
            Eliminate(u);
            slowMotion = match.Phase == MatchPhase.Fight ? 0.08f : 0.45f;
        }

        // 맹2쌤의 가호: 섬 가운데에서 가장 가까운 발판 위로 되살아난다. 그 자리에서 숨은 채로 잠깐 기다린다.
        private void Revive(TestBug u)
        {
            u.RevivesLeft--;
            var spot = map.Platforms[0];
            foreach (var p in map.Platforms)
                if (Mathf.Abs(p.x + p.z / 2f - map.Island.center.x) < Mathf.Abs(spot.x + spot.z / 2f - map.Island.center.x)) spot = p;
            u.X = u.OldX = spot.x + spot.z / 2f;
            u.Y = u.OldY = spot.y - Body - 1f;
            u.Vx = u.Vy = u.Dash = u.Stagger = u.DashCooldown = u.AirCooldown = 0f;
            u.AirDashes = MaxAirDashes;
            u.PendingDash = null;
            u.Grounded = true;
            u.ReviveTimer = ReviveSeconds;
            u.SafeTimer = ReviveSeconds + ReviveSafeSeconds;
            u.Health.AddPercent(-BugHealth.MaxPercent);
            u.Emit(TestEffect.Revive, ToWorld(u.X, u.Y), ReviveSeconds);
        }

        // 인페스티드 테란은 탈락하면서 폭발한다. 그 순간 판이 끝나면 남은 상대가 다음 판에서 그만큼 불리하게 시작한다.
        private void Eliminate(TestBug u)
        {
            var amount = InfestedPercent * u.Stats.Infested;
            var hit = new List<TestBug>();
            if (amount > 0f)
                foreach (var v in bugs)
                    if (v != u && v.Health.IsAlive && !v.IsReviving && !match.SameTeam(u.Slot, v.Slot)) hit.Add(v);
            if (hit.Count > 0) u.Emit(TestEffect.Explode, ToWorld(u.X, u.Y), 0f);
            foreach (var v in hit)
            {
                v.Emit(TestEffect.Hit, ToWorld(v.X, v.Y), amount, by: u.Slot);
                v.Health.AddPercent(amount);
            }
            u.Health.Eliminate();
            if (match.Phase == MatchPhase.Fight) return;
            foreach (var v in hit) match.AddStartPercent(v.Slot, amount);
        }

        // 마우스 높이로 기울기를 정하는 활공. 속도가 붙어야 다시 올라갈 수 있다.
        private static void Glide(TestBug u, float steer, float pitch, float dt)
        {
            var speed = new Vector2(u.Vx, u.Vy).magnitude;
            if (speed < GlideStall) pitch = Mathf.Max(pitch, 0.22f);
            speed += (Mathf.Sin(pitch) * GlidePull - speed * GlideDrag) * dt;
            speed = Mathf.Clamp(speed, GlideMin, GlideMax);
            // 속도는 그대로 두고 방향만 서서히 튼다. 마우스 바로 위에서는 지나치지 않게 아래로 내려간다.
            var side = Mathf.Clamp(steer / 150f, -1f, 1f);
            var wanted = new Vector2(side * Mathf.Cos(pitch), Mathf.Abs(side) < 0.2f ? Mathf.Max(0.3f, Mathf.Sin(pitch)) : Mathf.Sin(pitch));
            var direction = Vector2.Lerp(new Vector2(u.Vx, u.Vy).normalized, wanted.normalized, Mathf.Min(1f, 6f * dt));
            if (direction.sqrMagnitude < 0.01f) direction = wanted;
            direction = direction.normalized * speed;
            u.Vx = direction.x;
            u.Vy = direction.y;
        }

        private static Vector2 Facing(TestBug u) => new Vector2(u.Face * Mathf.Cos(u.Rot), Mathf.Sin(u.Rot));

        private void StartDash(TestBug u)
        {
            var to = u.Stats.Spinning ? Facing(u) * 100f : u.PendingDash.Value - new Vector2(u.X, u.Y);
            var power = DashPower * u.Stats.DashSpeed * (u.ShockTimer > 0f ? 0.8f : 1f)
                * (u.BoostTimer > 0f ? 1f + BoostSpeed * u.Stats.CounterCharge : 1f) * (1f + u.PendingCharge * u.Stats.Kneel);
            to *= power / Mathf.Max(1f, to.magnitude);
            u.Vx = to.x;
            u.Vy = to.y;
            u.Dash = 0.2f;
            u.DashedInAir = !u.Grounded;
            // 계속 날아다니지 못하도록 공중 돌진은 착지 전까지 두 번만 되고, 다 쓰면 오래 기다려야 한다.
            if (!u.Grounded) u.AirDashes--;
            u.DashCooldown = DashSeconds * u.Stats.DashCooldown;
            u.AirCooldown = (u.AirDashes > 0 ? AirDashGap : DashSeconds) * u.Stats.DashCooldown;
            u.Grounded = false;
            u.DashedSinceLanding = true;
            u.Emit(TestEffect.Dash, ToWorld(u.X, u.Y), 0f, new Vector2(to.x, -to.y) / PixelsPerUnit);

            if (!match.IsServer || u.Stats.DashSelfPercent <= 0f) return;
            u.Emit(TestEffect.Hit, ToWorld(u.X, u.Y), u.Stats.DashSelfPercent);
            u.Health.AddPercent(u.Stats.DashSelfPercent);
        }

        // 에프킬라: 10초마다 마우스 방향으로 1초 동안 뿌린다.
        private void Spray(TestBug u, float dt)
        {
            if (u.Stats.Spray == 0 || !u.Health.IsAlive) return;
            u.SprayIn -= dt;
            if (u.SprayIn <= 0f)
            {
                u.SprayIn = SprayInterval;
                u.SprayTicksLeft = SprayTicks;
                u.SprayTickIn = 0f;
            }
            if (u.SprayTicksLeft <= 0) return;
            u.SprayTickIn -= dt;
            if (u.SprayTickIn > 0f) return;
            u.SprayTickIn = SprayTickGap;
            u.SprayTicksLeft--;

            var from = new Vector2(u.X, u.Y);
            var aim = ToPixel(u.Aim) - from;
            if (aim.sqrMagnitude < 1f) aim = new Vector2(u.Face, 0f);
            u.Emit(TestEffect.Spray, ToWorld(u.X, u.Y), Mathf.Atan2(-aim.y, aim.x));

            foreach (var v in fighters)
            {
                if (v == u || match.SameTeam(u.Slot, v.Slot)) continue;
                var to = new Vector2(v.X, v.Y) - from;
                if (!v.Health.IsAlive || v.SafeTimer > 0f || to.magnitude > SprayRange + Body || Vector2.Angle(aim, to) > SprayHalfAngle) continue;
                if (!v.Weakened) v.Emit(TestEffect.Weaken, ToWorld(v.X, v.Y), 0f);
                v.Weakened = true;
                Hurt(v, u, SprayDamage * u.Stats.Spray * Taken(v) * Softness(v), ToWorld(v.X, v.Y));
            }
        }

        // 비비탄: 1초마다 한 발. 같은 효과를 두 개 끼면 두 배 자주 쏜다.
        private void Shoot(TestBug u, float dt)
        {
            if (u.Stats.Gun == 0 || !u.Health.IsAlive) return;
            u.ShootIn -= dt;
            if (u.ShootIn > 0f) return;
            u.ShootIn = ShootInterval / u.Stats.Gun;

            var from = new Vector2(u.X, u.Y);
            var aim = u.Stats.Spinning ? Facing(u) : ToPixel(u.Aim) - from;
            if (aim.sqrMagnitude < 1f && !u.Stats.Spinning) aim = new Vector2(u.Face, 0f);
            aim.Normalize();
            var bullet = new Bullet { Owner = u, At = from + aim * Body, Velocity = aim * BulletSpeed, Life = BulletLife };
            bullets.Add(bullet);
            u.Emit(TestEffect.Shoot, ToWorld(bullet.At.x, bullet.At.y), 0f, new Vector2(aim.x, -aim.y) * (BulletSpeed / PixelsPerUnit));
        }

        private void MoveBullets(float dt)
        {
            for (var i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                b.Life -= dt;
                b.At += b.Velocity * dt;
                var gone = b.Life <= 0f || b.Owner == null || !b.Owner.IsSpawned || map.Island.Contains(b.At);
                if (!gone)
                    foreach (var v in fighters)
                    {
                        if (v == b.Owner || !v.Health.IsAlive || match.SameTeam(b.Owner.Slot, v.Slot)) continue;
                        if (Vector2.Distance(b.At, new Vector2(v.X, v.Y)) > Body + BulletRadius) continue;
                        Strike(b.Owner, v, BulletDamage, b.Velocity.normalized, b.At, BulletImpact);
                        gone = true;
                        break;
                    }
                if (gone) bullets.RemoveAt(i);
            }
        }

        /// <summary>그 위치가 섬에 막히는지. 탄의 그림을 지울 때 쓴다.</summary>
        internal bool IsBlocked(Vector2 world) => map.Island.Contains(ToPixel(world));

        // 하늘에 서겠다: 땅에 닿은 횟수만큼 더 아프게 맞는다.
        private static float Taken(TestBug v) =>
            v.Stats.DamageTaken * (1f + 0.04f * v.Stats.Justice * v.Landings);

        private static float Impact(float speed) => speed <= FastImpact ? speed : FastImpact + (speed - FastImpact) * FastImpactRatio;

        // 맷집이 낮을수록 같은 공격에도 배율이 많이 오른다.
        private static float Softness(TestBug v) => BugStats.BaseToughness / v.Stats.Toughness;

        // 무기 점들의 실제 위치를 단계마다 한 번만 구해 둔다.
        private static void PlaceWeapon(TestBug u)
        {
            var thrust = u.Dash > 0f ? DashThrust : 1f;
            float c = Mathf.Cos(u.Rot) * thrust, s = Mathf.Sin(u.Rot) * thrust;
            for (var i = 0; i < u.WeaponLocal.Length; i++)
            {
                var p = u.WeaponLocal[i];
                u.WeaponWorld[i] = new Vector2(u.X + u.Face * (p.x * c - p.y * s), u.Y + p.x * s + p.y * c);
            }
        }

        // 그린 무기가 상대 몸에 닿기만 해도 피해를 준다. 돌진 중이면 더 아프다.
        private void WeaponHit(TestBug u, TestBug v)
        {
            if (u.Stats.Gun > 0 || u.Hit > 0f || !u.Health.IsAlive || !v.Health.IsAlive || u.WeaponWorld.Length == 0) return;

            // 멀리 있으면 점을 하나하나 비교할 필요가 없다.
            var target = new Vector2(v.X, v.Y);
            var gap = Vector2.Distance(new Vector2(u.X, u.Y), target);
            if (gap > u.WeaponRadius + Mathf.Max(Body, v.WeaponRadius) + 10f) return;

            var closest = 0;
            var best = float.MaxValue;
            for (var i = 0; i < u.WeaponWorld.Length; i++)
            {
                var d = (u.WeaponWorld[i] - target).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                closest = i;
            }
            best = Mathf.Sqrt(best);
            var weapon = u.WeaponShape[closest];
            var hitPoint = u.WeaponWorld[closest];

            var n = new Vector2(v.X - u.X, v.Y - u.Y);
            n /= Mathf.Max(1f, n.magnitude);

            if (best < Body + 3f)
            {
                var closing = Mathf.Max(0f, (u.Vx - v.Vx) * n.x + (u.Vy - v.Vy) * n.y);
                var damage = (weapon.Damage + Mathf.Min(6f, closing / 150f)) * (u.Dash > 0f ? 1.45f : 1f);
                Strike(u, v, damage, n, hitPoint);
                u.Hit = 0.42f + weapon.Reach / 320f;
                return;
            }

            // 무기끼리 부딪히면 서로 튕겨 나간다.
            if (v.Hit > 0f || v.Stats.Gun > 0 || !TryFindClash(u, v, out var clash)) return;
            u.Stagger = v.Stagger = 0.15f;
            u.Vx -= n.x * 330f;
            v.Vx += n.x * 330f;
            u.Vy -= 170f;
            v.Vy -= 170f;
            u.Hit = v.Hit = 0.22f;
            u.Emit(TestEffect.Clash, ToWorld(clash.x, clash.y), 0f);
        }

        private static bool TryFindClash(TestBug u, TestBug v, out Vector2 point)
        {
            // 상대 무기가 닿을 수 있는 원 안의 점만 비교한다.
            var center = new Vector2(v.X, v.Y);
            var reach = (v.WeaponRadius + 7f) * (v.WeaponRadius + 7f);
            foreach (var mine in u.WeaponWorld)
            {
                if ((mine - center).sqrMagnitude > reach) continue;
                foreach (var other in v.WeaponWorld)
                {
                    float dx = other.x - mine.x, dy = other.y - mine.y;
                    if (dx * dx + dy * dy >= 49f) continue;
                    point = mine;
                    return true;
                }
            }
            point = default;
            return false;
        }

        // 몸끼리는 부드럽게 밀려나고, 돌진으로 부딪히면 작은 피해를 준다.
        private void BodyContact(TestBug a, TestBug b)
        {
            if (!a.Health.IsAlive || !b.Health.IsAlive) return;
            var d = Mathf.Max(1f, new Vector2(b.X - a.X, b.Y - a.Y).magnitude);
            if (d >= Body * 1.8f) return;
            var push = (Body * 1.8f - d) / 2f;
            var n = new Vector2(b.X - a.X, b.Y - a.Y) / d;
            a.X -= n.x * push;
            a.Y -= n.y * push;
            b.X += n.x * push;
            b.Y += n.y * push;
            if (match.SameTeam(a.Slot, b.Slot)) return;
            BodyDash(a, b, n);
            BodyDash(b, a, -n);
        }

        private void BodyDash(TestBug u, TestBug v, Vector2 n)
        {
            if (u.Dash <= 0f || u.Hit > 0f || !u.Health.IsAlive) return;
            u.Hit = 0.4f;
            Strike(u, v, 4f, n, new Vector2(v.X, v.Y));
        }

        /// <param name="shotImpact">탄으로 맞혔을 때의 세기. 0이면 직접 부딪힌 것이라 때린 쪽의 속도를 쓴다.</param>
        private void Strike(TestBug u, TestBug v, float damage, Vector2 n, Vector2 point, float shotImpact = 0f)
        {
            if (!v.Health.IsAlive || v.SafeTimer > 0f || match.Phase != MatchPhase.Fight) return;
            if (Random.value < v.Stats.DodgeChance)
            {
                v.Emit(TestEffect.Dodge, ToWorld(v.X, v.Y), 0f, by: u.Slot);
                return;
            }

            damage *= u.Stats.Attack / BugStats.BaseAttack * u.Stats.DamageDealt;
            if (u.Weakened) damage *= 0.75f;
            if (u.Dash > 0f && u.DashedInAir) damage *= Mathf.Pow(1.25f, u.Stats.Justice);
            damage *= Taken(v) * Softness(v);

            // 이번에 맞은 것까지 더한 배율로 날아간다. 때린 순간의 속도가 빠를수록 멀리 가고, 살짝 위로 띄운다.
            var knockback = (KnockbackBase + KnockbackPerSpeed * Impact(shotImpact > 0f ? shotImpact : new Vector2(u.Vx, u.Vy).magnitude))
                * BugHealth.Knockback(v.Health.Percent.Value + damage) * u.Stats.KnockbackDealt * v.Stats.KnockbackTaken;
            knockback = Mathf.Min(knockback, MaxLaunch);
            var launch = (n + new Vector2(0f, -0.45f)).normalized * knockback;
            v.Vx = launch.x;
            v.Vy = launch.y;
            v.Dash = 0f;
            v.Stagger = Mathf.Min(MaxStagger, 0.12f + knockback / 2600f);
            v.Grounded = false;
            // 날아가도 돌아올 기회는 한 번 준다.
            v.AirDashes = Mathf.Max(v.AirDashes, 1);
            v.AirCooldown = Mathf.Min(v.AirCooldown, AirDashGap);

            // 때린 쪽은 부딪힌 자리에서 멈칫한다.
            if (shotImpact > 0f)
            {
                // 멀리서 쏜 쪽은 밀리지 않는다.
            }
            else if (u.Dash > 0f)
            {
                u.Dash = 0f;
                u.Vx *= 0.35f;
                u.Vy *= 0.35f;
                // 공중에서 맞히면 떨어지지 않고 이어서 싸울 수 있다.
                if (!u.Grounded) u.Vy = Mathf.Min(u.Vy, -260f);
            }
            else
            {
                u.Vx -= n.x * 120f;
            }

            if (u.Stats.Electric > 0)
            {
                if (v.ShockTimer <= 0f) v.Emit(TestEffect.Shock, ToWorld(v.X, v.Y), 0f);
                // 같은 효과를 두 개 끼면 두 배 오래 간다.
                v.ShockTimer = DebuffSeconds * u.Stats.Electric;
            }
            if (u.Stats.LifeSteal > 0f)
            {
                var heal = Mathf.Min(damage * u.Stats.LifeSteal, u.Health.Percent.Value);
                u.Health.AddPercent(-heal);
                if (heal >= 0.1f) u.Emit(TestEffect.Heal, ToWorld(u.X, u.Y), heal);
            }
            if (u.Stats.Rero > 0) v.Emit(TestEffect.Rero, ToWorld(point.x, point.y), 0f);
            u.AirDashes = Mathf.Max(u.AirDashes, 1);
            u.DashCooldown = Mathf.Min(u.DashCooldown, DashRefund);
            u.AirCooldown = Mathf.Min(u.AirCooldown, DashRefund);
            hitStop = Mathf.Max(hitStop, Mathf.Clamp(0.025f + knockback / 9000f, 0.03f, 0.12f));
            Hurt(v, u, damage, ToWorld(point.x, point.y), new Vector2(launch.x, -launch.y) / PixelsPerUnit);
        }

        /// <param name="damage">오르는 배율(%).</param>
        private void Hurt(TestBug v, TestBug by, float damage, Vector2 at, Vector2 direction = default)
        {
            if (v.SafeTimer > 0f || !v.Health.IsAlive || match.Phase != MatchPhase.Fight) return;
            v.Emit(TestEffect.Hit, at, damage, direction, by.Slot);
            v.Health.AddPercent(damage);
            if (v.Stats.CounterCharge > 0) v.BoostTimer = BoostSeconds;
        }

        // 시간이 지나면 모두의 배율이 점점 빨리 오른다. 끝까지 오르면 저절로 탈락하므로 판이 반드시 끝난다.
        private void Overtime(TestBug u, float dt)
        {
            if (!u.Health.IsAlive || match.Phase != MatchPhase.Fight) return;
            u.Health.AddPercent((2f + (fightTime - SuddenDeathTime) * 0.8f) * dt);
            if (u.Health.Percent.Value < BugHealth.MaxPercent) return;
            Eliminate(u);
            KnockOut(u);
        }

        private void KnockOut(TestBug loser)
        {
            loser.Vy = -700f;
            loser.Vx = -loser.Face * 260f;
            // 마지막 한 방이면 크게, 아직 싸움이 남았으면 짧게 연출한다.
            var last = match.Phase != MatchPhase.Fight;
            slowMotion = last ? 0.45f : 0.08f;
            loser.Emit(TestEffect.KnockOut, ToWorld(loser.X, loser.Y), last ? 1f : 0f);
        }
    }
}
