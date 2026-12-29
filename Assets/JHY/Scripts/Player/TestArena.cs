using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 전투 계산. 무기 판정과 튕김은 충격대전 프로토타입의 step()과 같은 숫자이고,
    /// 이동은 마우스 쪽으로 알아서 뛰다가 클릭하면 돌진하는 방식이다. 특성의 효과도 여기서 적용한다.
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
        // 타격 멈춤과 슬로모션 동안 시간이 흐르는 빠르기
        private const float HitStopSpeed = 0.05f, SlowMotionSpeed = 0.2f;
        // 손님이 멈춤을 늦게 따라 하는 동안 입력 시각이 흔들리는 시간
        private const float PauseEcho = 0.35f;
        private const float SuddenDeathTime = 30f;

        private const float MoveSpeed = 430f, DashPower = 860f;
        // 한 번에 뛰어오르는 속도의 상한. 키우면 더 높이 난다.
        private const float MaxJump = 860f;
        /// <summary>땅에 닿기 전까지 공중에서 돌진할 수 있는 횟수.</summary>
        internal const int MaxAirDashes = 3;
        internal const float DashSeconds = 0.95f;
        // 공중에서 이어서 돌진할 때의 짧은 간격.
        private const float AirDashGap = 0.3f;
        // 때리면 이 시간 안에 다시 돌진할 수 있다.
        private const float DashRefund = 0.3f;
        private const float SprayInterval = 10f, SprayTickGap = 0.1f, SprayDamage = 2f, SprayRange = 230f, SprayHalfAngle = 30f;
        private const int SprayTicks = 10;
        private const float DebuffSeconds = 3f, WeakSeconds = 5f;

        /// <summary>돌진의 힘을 끝까지 모으는 데 걸리는 시간.</summary>
        internal const float ChargeSeconds = 1f;
        // 역돌격
        private const float BoostSeconds = 1f, BoostSpeed = 0.25f;
        // 황금장방형이 도는 속도(초당 라디안)
        private const float SpinSpeed = Mathf.PI * 2f * 3f;
        // 비비탄. 넉백은 이 속도로 부딪힌 것과 같다.
        private const float ShootInterval = 1f, BulletDamage = 20f, BulletSpeed = 1100f, BulletRadius = 7f, BulletImpact = 700f, BulletLife = 2f;
        // 겉날개: 내려가면 빨라지고 올라가면 느려진다. 너무 느리면 더 올라가지 못한다.
        private const float GlideMin = 190f, GlideMax = 1000f, GlidePull = 900f, GlideDrag = 0.28f, GlideStall = 300f;
        private const float InfestedPercent = 25f;
        // 공격 간격을 아무리 줄여도 돌진은 이보다 자주 할 수 없다. 더 짧으면 끝없이 미끄러진다.
        private const float DashSecondsMin = 0.35f;
        // 고구마 100개: 절반의 확률로 가스를 뿜으며 돌진한다. +50%와 +125%는 서로 더한다.
        private const float GasChance = 0.5f, GasBoost = (1.5f + 1.25f) / 1.5f;
        // 길동무
        private const float ComradePercent = 200f, ComradeKnockback = 0.5f;
        // 터질듯한 뿔
        internal const float WaveRadius = 130f;
        private const float WaveRatio = 0.5f;
        // 에네르기파. 넉백은 이 속도로 부딪힌 것과 같다.
        private const float LaserDamage = 300f, LaserImpact = 900f, LaserKnockback = 1.6f, LaserGrace = 0.15f;
        // 꽉 모으는 시간, 쏜 뒤 다시 쓸 때까지의 시간, 쏘고 버티는 시간, 맞아서 끊긴 뒤 다시 모을 때까지의 시간, 빛이 보이는 시간
        internal const float LaserSeconds = 6f, LaserWaitSeconds = 10f, LaserFireSeconds = 0.8f, LaserShowSeconds = 1.55f;
        // 빛줄기의 반너비(유닛), 터지는 자리가 그보다 굵은 배수, 몸에서 쏘는 자리까지의 거리(유닛)
        internal const float LaserHalf = 1.27f, LaserBurst = 1.95f, LaserMuzzle = 0.83f;
        // 트러블메이커: 몸이 닿아 있는 동안 1초에 5씩, 다섯 번에 나눠서.
        private const float TroublePerSecond = 5f, TroubleTick = 0.2f, TroubleReach = 8f;
        private const float LuckyChance = 0.0005f;
        private const float BombChance = 0.02f, BombWeak = 0.1f, BombDamage = 12f, BombKnockback = 2f, BlastImpact = 700f;
        internal const float BlastRadius = 150f;
        private const float GuardSeconds = 10f;
        // 내가 고자라니
        private const float StunSeconds = 0.1f;
        // 잭팟
        private const int JackpotSevens = 3;
        private const float JackpotDamage = 7f;
        // 메로나-19
        internal const float InfectionPercent = 2f;
        private const float InfectionAfter = 1f, InfectionChance = 0.05f;
        // 맹2쌤의 가호: 메타몽이 솟아오르는 동안 기다렸다가 나타나고, 나타난 뒤 잠깐은 맞지 않는다.
        private const float ReviveSeconds = 1.4f, RespawnSeconds = 1f;
        // 맞고 나서 이 시간 안에 떨어지면 때린 사람의 킬이다.
        private const float KillSeconds = 8f;
        internal const float ReviveSafeSeconds = 3f;

        // 넉백 = (기본 + 때린 순간의 속도 x 비율) x 맞은 쪽의 넉백 배율. 처음에는 버틸 만하고, 많이 맞을수록 멀리 날아간다.
        private const float KnockbackBase = 225f, KnockbackPerSpeed = 1.25f;
        // 날아가는 동안의 공기 저항. 처음에는 확 튕겨 나가고 점점 느려져서 돌아올 틈이 생긴다.
        private const float LaunchDrag = 3f;
        // 시간이 다 되면 넉백에 이만큼을 더 곱한다.
        private const float OvertimeKnockback = 2f;
        // 넉백이 이보다 세면 넘는 만큼을 더 키운다. 약한 공격은 그대로 두고, 센 공격일수록 확 멀리 날아가게 한다.
        private const float StrongKnockback = 2000f, StrongBoost = 0.5f;
        // 이보다 빠른 만큼은 일부만 넉백이 된다. 아주 빠른 돌진 한 방에 바로 끝나지 않게 한다.
        private const float FastImpact = 1150f, FastImpactRatio = 0.2f;
        // 날아가는 속도와 조작할 수 없는 시간의 상한.
        private const float MaxLaunch = 18000f, MaxStagger = 0.75f, StaggerSpeed = 9000f;
        // 무기끼리 부딪혔을 때 서로 밀려나는 속도
        private const float ClashPush = 800f, ClashLift = 260f;
        // 맞고 날아가다 섬이나 발판에 부딪히면 튕긴다: 이보다 느리게 부딪히면 튕기지 않고, 튕긴 뒤에는 속도가 이만큼 남는다.
        private const float BounceSpeed = 260f, BounceKeep = 0.7f;
        // 탈락이 정해진 곤충은 이보다 느려지지 않고, 바닥에 튕길 때 옆으로 적어도 이만큼 나아가서 반드시 섬 밖으로 나간다.
        private const float DoomSpeed = 1400f, DoomSide = 900f;
        // 공중에서 방향을 바꾸는 빠르기와, 땅에서보다 빨라지는 정도
        private const float AirControl = 5.5f, AirSpeed = 1.25f;
        // 이 범위를 벗어나면 떨어진 것으로 보고 판을 진다.
        private const float FallLeft = -1500f, FallRight = 2460f, FallTop = -1400f, FallBottom = 1250f;
        // 카메라가 따라가는 범위. 섬의 끝과 윗면에서 이만큼 바깥까지만 본다.
        private const float ViewSide = 170f, ViewAbove = 430f, ViewBelow = 150f;
        // 살아 돌아올 수 있는 곤충은 이만큼 바깥까지 담는다. 더 멀리 있으면 화살표로 알려 주고, 이 안으로 돌아오면 다시 보인다.
        private const float ReturnSide = 550f, ReturnAbove = 500f, ReturnBelow = 350f;

        // 그림마다 평평하게 설 수 있는 윗면의 시작과 끝(그림 픽셀). 그루터기는 비스듬히 보이는 윗면의 한가운데(LogTop)를 딛고 선다.
        private const float LogLeft = 15f, LogRight = 350f, LogTop = 19f, LogHeight = 367f;
        private const float BranchLeft = 3f, BranchRight = 101f, LeafLeft = 12f, LeafRight = 94f;
        // 발판의 종류
        private const float Branch = 0f, Leaf = 1f;

        private static Rect Log(float x, float y, float width) => new Rect(x, y, width, width / (LogRight - LogLeft) * LogHeight);

        private class Map
        {
            /// <summary>그루터기. 옆으로는 통과할 수 없고, 화면 아래까지 이어진다. 높이는 그림의 비율로 정해진다.</summary>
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
        private class LaserBeam { public TestBug Owner; public Vector2 From, Way; public float Left; public readonly List<TestBug> Hit = new List<TestBug>(); }
        private readonly List<LaserBeam> lasers = new List<LaserBeam>();
        private MatchManager match;
        private Map map = Maps[0];
        private int shownMap = -1;
        private MatchPhase lastPhase;
        private float accumulator, slowMotion, hitStop, fightTime, sendIn;
        // 지금까지 멈춘 시간의 합과, 멈춘 영향이 손님의 입력에 남아 있는 시각
        private float paused, pausedUntil;
        private bool finished;
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        private float freezeUntil;

        /// <summary>이번 전투가 시작된 뒤 흐른 시간이 시간 초과를 넘었는지.</summary>
        public static bool SuddenDeath { get; private set; }

        /// <summary>시간 초과까지 남은 시간(초). 싸우는 동안에만 줄어든다.</summary>
        internal static float TimeLeft { get; private set; } = SuddenDeathTime;

        /// <summary>'G.E.R'가 공격을 무효로 하는 시간인지.</summary>
        internal static bool GuardActive { get; private set; }

        /// <summary>'이번만 임시동맹이다'로 맺은 동맹인지. 둘만 남으면 풀린다.</summary>
        public static bool Allied(int a, int b)
        {
            if (a < 0 || b < 0 || !MatchManager.Instance.ArePicked(a, b) || TestBug.BySlot[a] == null || TestBug.BySlot[b] == null) return false;
            var alive = 0;
            foreach (var bug in TestBug.BySlot)
                if (bug != null && bug.IsSpawned && bug.Health.IsAlive) alive++;
            return alive > 2;
        }

        /// <summary>피니쉬 연출로 모두 멈춰 있는지.</summary>
        internal static bool Frozen => Instance != null && Time.time < Instance.freezeUntil;

        /// <summary>싸움을 잠깐 멈춘다. 각자의 컴퓨터에서 연출과 함께 부른다.</summary>
        internal void Freeze(float seconds) => freezeUntil = Time.time + seconds;

        /// <summary>방장이 멈췄고 손님은 아직 다 따라 하지 못했을 수 있는 때인지.</summary>
        internal bool IsPauseEchoing => Time.unscaledTime < pausedUntil;

        /// <summary>서로 피해를 주지 않는 사이인지.</summary>
        public static bool Friends(int a, int b) => MatchManager.Instance.SameTeam(a, b) || Allied(a, b);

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

        /// <summary>카메라가 담으려고 하는 범위(월드 좌표).</summary>
        /// <param name="canReturn">살아 돌아올 수 있는 곤충이면 true. 더 멀리까지 담는다.</param>
        internal Rect ViewArea(bool canReturn)
        {
            var island = map.Island;
            float side = canReturn ? ReturnSide : ViewSide, above = canReturn ? ReturnAbove : ViewAbove, below = canReturn ? ReturnBelow : ViewBelow;
            Vector2 a = ToWorld(island.xMin - side, island.yMin + below), b = ToWorld(island.xMax + side, island.yMin - above);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        /// <summary>그루터기 윗면부터 가장 높은 발판까지의 범위(월드 좌표).</summary>
        internal Rect StageArea
        {
            get
            {
                var island = map.Island;
                var highest = island.yMin;
                foreach (var platform in map.Platforms) highest = Mathf.Min(highest, platform.y);
                Vector2 a = ToWorld(island.xMin, island.yMin), b = ToWorld(island.xMax, highest);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
        }

        /// <summary>곤충이 섬 옆으로 나가 있으면, 돌아와야 할 섬의 끝(월드 좌표)을 알려 준다.</summary>
        internal bool TryGetNearEdge(Vector2 bug, out Vector2 edge)
        {
            var island = map.Island;
            var x = ToPixel(bug).x;
            edge = ToWorld(x < island.center.x ? island.xMin : island.xMax, island.yMin);
            return x < island.xMin || x > island.xMax;
        }

        /// <summary>섬 윗면의 높이(월드 좌표).</summary>
        internal float GroundY => ToWorld(0f, map.Island.yMin).y;

        /// <summary>발판과 그루터기의 색을 물들인다. 하양이면 원래 색.</summary>
        internal void Tint(Color color)
        {
            foreach (var platform in platforms) platform.color = color;
        }

        /// <summary>동맹 연출 동안 발판을 감추고 그루터기를 물들인다.</summary>
        /// <param name="hidden">발판이 사라진 정도(0~1).</param>
        internal void SetStage(float hidden, Color ground)
        {
            // 맨 앞의 것이 그루터기다(ShowMap).
            for (var i = 0; i < platforms.Count; i++) platforms[i].color = i == 0 ? ground : new Color(1f, 1f, 1f, 1f - hidden);
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            match = MatchManager.Instance;
            // 메뉴에서 내려올 때 맵이 이미 놓여 있어야 한다.
            ShowMap(0);
        }

        private void Update()
        {
            if (!match.IsSpawned)
            {
                SuddenDeath = GuardActive = false;
                return;
            }

            ShowMap(Mathf.Max(0, match.Round - 1) % Maps.Length);
            if (match.Phase != lastPhase)
            {
                lastPhase = match.Phase;
                if (lastPhase == MatchPhase.Fight) fightTime = 0f;
                if (lastPhase == MatchPhase.Countdown) accumulator = slowMotion = hitStop = 0f;
                bullets.Clear();
                lasers.Clear();
                finished = false;
            }
            if (match.Phase == MatchPhase.Fight && !Frozen) fightTime += Time.deltaTime;
            // 연습장에는 시간 제한이 없다.
            SuddenDeath = match.Phase == MatchPhase.Fight && fightTime > SuddenDeathTime && !match.IsPractice;
            TimeLeft = match.IsPractice ? SuddenDeathTime : Mathf.Max(0f, SuddenDeathTime - fightTime);
            GuardActive = match.Phase == MatchPhase.Countdown || match.Phase == MatchPhase.Fight && fightTime < GuardSeconds;

            bugs.Clear();
            foreach (var bug in TestBug.BySlot)
                if (bug != null && bug.IsSpawned) bugs.Add(bug);
            if (bugs.Count == 0) return;
            watch.Restart();
            if (match.IsServer) RunHost();
            else RunGuest();
            PerfMeter.AddArena(watch.Elapsed.TotalMilliseconds);
        }

        private void RunHost()
        {
            var dt = Frozen ? 0f : Mathf.Min(0.05f, Time.deltaTime);
            slowMotion = Mathf.Max(0f, slowMotion - dt);
            // 맞는 순간 아주 잠깐 멈춰서 타격감을 준다.
            hitStop = Mathf.Max(0f, hitStop - dt);
            var flow = hitStop > 0f ? HitStopSpeed : slowMotion > 0f ? SlowMotionSpeed : 1f;
            accumulator += dt * flow;
            paused += dt * (1f - flow);
            if (flow < 1f) pausedUntil = Time.unscaledTime + PauseEcho;
            while (accumulator >= Step && !Frozen)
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
            // 남은 멈춤까지 미리 알려 줘야 손님이 끊기지 않고 한 번에 멈춘다.
            var total = paused + hitStop * (1f - HitStopSpeed) + Mathf.Max(0f, slowMotion - hitStop) * (1f - SlowMotionSpeed);
            foreach (var bug in bugs) bug.SendState(Time.unscaledTime - accumulator, total);
        }

        private void RunGuest()
        {
            var fighting = match.Phase == MatchPhase.Fight;
            foreach (var bug in bugs)
            {
                if (bug.IsOwner && bug.Health.IsAlive && (fighting || match.Phase == MatchPhase.Countdown))
                {
                    // 피니쉬 동안에는 방장도 멈춰 있으므로 미리 움직이지 않는다.
                    if (!Frozen) bug.Predict(this, fighting);
                }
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
            AddGround(logSprite, LogLeft, LogRight, island.x, island.y, island.width, 0, false, LogTop);
            foreach (var p in map.Platforms)
            {
                // 오른쪽에 있는 것은 뒤집어서 좌우가 대칭이 되게 한다.
                var flip = p.x + p.z / 2f > island.center.x + 1f;
                if (p.w == Leaf) AddGround(leafSprite, LeafLeft, LeafRight, p.x, p.y, p.z, 1, flip);
                else AddGround(branchSprite, BranchLeft, BranchRight, p.x, p.y, p.z, 1, flip);
            }
        }

        // 그림의 평평한 윗면(left~right, 그림의 위에서 top만큼 아래)이 (x, y)에서 width만큼 이어지게 놓는다. 나머지 부분은 장식이라 판정이 없다.
        private void AddGround(Sprite sprite, float left, float right, float x, float y, float width, int order, bool flip, float top = 0f)
        {
            var ground = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            ground.transform.SetParent(transform, false);
            ground.sprite = sprite;
            ground.sortingOrder = order;
            ground.flipX = flip;
            var pixel = width / (right - left);
            var size = sprite.rect.size;
            var before = flip ? size.x - right : left;
            ground.transform.position = ToWorld(x + (size.x / 2f - before) * pixel, y + (size.y / 2f - top) * pixel);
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
                if (SuddenDeath) Overtime(u, dt);
                Spray(u, dt);
                Shoot(u, dt);
                Gas(u, dt);
                Infection(u, dt);
                if (match.Phase != MatchPhase.Fight) return;
                for (var k = 1; k < fighters.Count; k++)
                {
                    var v = fighters[(first + i + k) % fighters.Count];
                    if (!Friends(u.Slot, v.Slot)) WeaponHit(u, v);
                }
            }
            MoveBullets(dt);
            MoveLasers(dt);
            for (var i = 0; i < fighters.Count; i++)
                for (var k = i + 1; k < fighters.Count; k++)
                    BodyContact(fighters[i], fighters[k], dt);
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
            u.WeakTimer = Mathf.Max(0f, u.WeakTimer - dt);
            u.BoostTimer = Mathf.Max(0f, u.BoostTimer - dt);
            if (u.IsReviving)
            {
                u.ReviveTimer = Mathf.Max(0f, u.ReviveTimer - dt);
                u.PendingDash = null;
                return;
            }
            var gliding = false;
            // 탈락이 정해졌으면 다시 조작할 수 없다. 연출이 나왔는데 살아 돌아오면 안 된다.
            var doomed = fighting && u.IsDoomed;
            if (doomed) u.Stagger = Mathf.Max(u.Stagger, 0.1f);
            // 날아가는 곤충은 날개가 있어도 떨어지고, 싸우기 전에는 누구나 땅에 서서 기다린다.
            var floating = u.Stats.Wings && fighting && !doomed;

            var aim = ToPixel(u.Aim);
            float dx = aim.x - u.X, dy = aim.y - u.Y;
            var can = fighting && u.Health.IsAlive;
            var firing = IsFiring(u);
            var rooted = Laser(u, can && !doomed, dt);
            var speed = MoveSpeed * u.WeightSpeed * u.Stats.MoveSpeed;
            // 마우스가 섬 밖에 있어도 스스로 뛰어내리지는 않는다.
            var steer = Mathf.Clamp(aim.x, map.Island.xMin + 14f, map.Island.xMax - 14f) - u.X;
            if (u.IsDummy) steer = 0f;

            if (can)
            {
                var wanted = Mathf.Clamp(Mathf.Atan2(dy, Mathf.Max(12f, Mathf.Abs(dx))), -1.25f, 1.25f);
                if (rooted && firing)
                {
                    // 쏘는 동안에는 겨눈 쪽을 그대로 본다.
                }
                else if (u.Stats.Spinning)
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
                    else if (!doomed || u.Vx * u.Vx + u.Vy * u.Vy > DoomSpeed * DoomSpeed)
                    {
                        u.Vx *= Mathf.Exp(-LaunchDrag * dt);
                        u.Vy *= Mathf.Exp(-LaunchDrag * dt);
                    }
                }
                else if (rooted)
                {
                    u.Dash = 0f;
                    u.Vx *= Mathf.Exp(-20f * dt);
                    if (floating) u.Vy *= Mathf.Exp(-20f * dt);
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
                else if (u.Dash > 0f)
                {
                    if (u.Stats.FreeDash) SteerDash(u, dx, dy);
                }
                else
                {
                    // 뛰어오르는 동안은 그대로 뛰고, 내려오기 시작하거나 속도가 붙어 있으면 활공한다.
                    gliding = u.Stats.Elytra && !u.Stats.Wings && (u.Vy > -80f || Mathf.Abs(u.Vx) > 560f);
                    if (gliding) Glide(u, steer, wanted, dt);
                    else u.Vx += (Mathf.Clamp(steer * 4f, -speed * AirSpeed, speed * AirSpeed) - u.Vx) * Mathf.Min(1f, AirControl * dt);
                    // 중력이 없으면 위아래로도 마우스를 따라간다.
                    if (floating) u.Vy += (Mathf.Clamp(Mathf.Max(aim.y, FallTop + 200f) * 4f - u.Y * 4f, -speed * AirSpeed, speed * AirSpeed) - u.Vy) * Mathf.Min(1f, AirControl * dt);
                }

                var ready = u.Stats.Gun == 0 && (u.Grounded ? u.DashCooldown <= 0f : !u.Stats.NoAirDash && u.AirDashes > 0 && u.AirCooldown <= 0f);
                if (u.PendingDash.HasValue && u.Stagger <= 0f && ready && !rooted) StartDash(u);
            }
            else if (u.Grounded)
            {
                u.Vx *= Mathf.Exp(-9f * dt);
            }
            u.PendingDash = null;

            if (u.Dash <= 0f)
            {
                if (!gliding && !floating) u.Vy += 1500f * dt;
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
            if ((dy < 56f || !can || rooted) && u.Vy >= 0f && !doomed)
                foreach (var p in map.Platforms)
                {
                    if (u.X < p.x - 8f || u.X > p.x + p.z + 8f || oldY + Body > p.y + 3f || u.Y + Body < p.y) continue;
                    u.Y = p.y - Body;
                    if (Bounces(u, u.Vy))
                    {
                        u.Emit(TestEffect.Bounce, ToWorld(u.X, u.Y), u.Vy);
                        u.Vy *= -BounceKeep;
                        break;
                    }
                    u.Vy = 0f;
                    u.Grounded = true;
                }
            CollideIsland(u, oldY, doomed);

            if (!u.Grounded) return;
            u.AirDashes = MaxAirDashes;
            // 저절로 뛰는 점프는 세지 않고, 돌진한 뒤 땅에 닿은 것만 센다.
            if (!wasGrounded && u.DashedSinceLanding && fighting) u.Landings++;
            if (!wasGrounded && impact > 420f) u.Emit(TestEffect.Land, ToWorld(u.X, u.Y), impact);
            u.DashedSinceLanding = false;
        }

        // 둥근 몸이 섬에 파고들지 않게 밀어낸다. 모서리에서는 자연스럽게 미끄러진다.
        // 맞고 날아가는 중에 세게 부딪혔는지
        private static bool Bounces(TestBug u, float speed) => u.Stagger > 0f && speed > BounceSpeed;

        private void CollideIsland(TestBug u, float oldY, bool doomed)
        {
            var island = map.Island;
            var nearest = new Vector2(Mathf.Clamp(u.X, island.xMin, island.xMax), Mathf.Clamp(u.Y, island.yMin, island.yMax));
            var offset = new Vector2(u.X, u.Y) - nearest;
            var distance = offset.magnitude;
            if (distance >= Body) return;

            // 너무 빨라서 한 번에 속까지 들어갔으면, 위에서 왔을 때는 위로, 아니면 가까운 옆으로 꺼낸다.
            var right = u.X > island.center.x;
            var n = distance > 0.01f ? offset / distance : oldY <= island.yMin ? Vector2.down : right ? Vector2.right : Vector2.left;
            if (distance <= 0.01f) nearest = n.y < 0f ? new Vector2(u.X, island.yMin) : new Vector2(right ? island.xMax : island.xMin, u.Y);
            u.X = nearest.x + n.x * Body;
            u.Y = nearest.y + n.y * Body;
            var into = u.Vx * n.x + u.Vy * n.y;
            if (doomed)
            {
                // 어디에 부딪혀도 힘을 잃지 않고 튕겨서, 날아가던 쪽(멈춰 있었으면 가까운 쪽)의 섬 밖으로 나간다.
                if (into > 0f) return;
                u.Emit(TestEffect.Bounce, ToWorld(u.X, u.Y), -into);
                into = Mathf.Min(into, -BounceSpeed);
                u.Vx -= 2f * n.x * into;
                u.Vy -= 2f * n.y * into;
                var side = Mathf.Abs(u.Vx) > 60f ? Mathf.Sign(u.Vx) : u.X < island.center.x ? -1f : 1f;
                if (Mathf.Abs(u.Vx) < DoomSide) u.Vx = side * DoomSide;
                return;
            }
            if (Bounces(u, -into))
            {
                u.Emit(TestEffect.Bounce, ToWorld(u.X, u.Y), -into);
                u.Vx -= n.x * into * (1f + BounceKeep);
                u.Vy -= n.y * into * (1f + BounceKeep);
                return;
            }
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

        /// <summary>싸움이 막 시작된 것으로 친다. 연습장에서 시작할 때만 듣는 특성('G.E.R')을 갈아 끼웠을 때도 볼 수 있게 한다.</summary>
        internal void RestartClock() => fightTime = 0f;

        // 연습장에서 떨어졌을 때: 잠깐 뒤에 처음 섰던 자리에서 배율 0%로 다시 나타난다.
        private static void Respawn(TestBug u)
        {
            u.X = u.OldX = u.Home.x;
            u.Y = u.OldY = u.Home.y;
            u.Vx = u.Vy = u.Dash = u.Stagger = u.DashCooldown = u.AirCooldown = u.ShockTimer = u.WeakTimer = u.BoostTimer = u.LaserCharge = u.LaserWait = 0f;
            u.AirDashes = MaxAirDashes;
            u.PendingDash = null;
            u.Grounded = true;
            u.ReviveTimer = u.SafeTimer = RespawnSeconds;
            u.Restart();
            u.Health.AddPercent(-BugHealth.MaxPercent);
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
            u.LaserCharge = 0f;
            u.Health.AddPercent(-0.5f * u.Health.Percent.Value);
            u.Emit(TestEffect.Revive, ToWorld(u.X, u.Y), ReviveSeconds);
        }

        // 인페스티드 테란은 탈락하면서 폭발한다. 그 순간 판이 끝나면 남은 상대가 다음 판에서 그만큼 불리하게 시작한다.
        private void Eliminate(TestBug u)
        {
            var amount = InfestedPercent * u.Stats.Infested;
            var hit = new List<TestBug>();
            if (amount > 0f)
                foreach (var v in bugs)
                    if (v != u && v.Health.IsAlive && !v.IsReviving && !Untouchable(v) && !Friends(u.Slot, v.Slot)) hit.Add(v);
            if (hit.Count > 0) u.Emit(TestEffect.Explode, ToWorld(u.X, u.Y), 0f);
            foreach (var v in hit)
            {
                v.Emit(TestEffect.Hit, ToWorld(v.X, v.Y), amount, by: u.Slot);
                Raise(v, u, amount);
            }
            // 조금 전에 때린 상대가 있으면 그 사람이 떨어뜨린 것이다. 혼자 떨어진 것은 세지 않는다.
            if (u.HitBy >= 0 && Time.time - u.HitAt < KillSeconds) match.AddKill(u.HitBy);
            if (match.IsPractice) Respawn(u);
            else u.Health.Eliminate();
            // 전파방해도 판이 끝났으면 다음 판에 적용한다.
            if (u.Stats.Jam) u.Emit(TestEffect.Jam, ToWorld(u.X, u.Y), match.Phase == MatchPhase.Fight ? match.Round : match.Round + 1);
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
            var gas = HasGas(u);
            u.Dashes++;
            if (gas) power *= GasBoost;
            to *= power / Mathf.Max(1f, to.magnitude);
            u.Vx = to.x;
            u.Vy = to.y;
            u.Dash = 0.2f;
            u.DashedInAir = !u.Grounded;
            // 계속 날아다니지 못하도록 공중 돌진은 착지 전까지 세 번만 되고, 다 쓰면 오래 기다려야 한다.
            if (!u.Grounded) u.AirDashes--;
            u.DashCooldown = DashWait(u, DashSeconds);
            u.AirCooldown = DashWait(u, u.AirDashes > 0 ? AirDashGap : DashSeconds);
            u.Grounded = false;
            u.DashedSinceLanding = true;
            u.Emit(TestEffect.Dash, ToWorld(u.X, u.Y), u.Stats.Kneel > 0 ? u.PendingCharge : 0f, new Vector2(to.x, -to.y) / PixelsPerUnit);

            if (!match.IsServer) return;
            if (gas)
            {
                u.GasTicksLeft = SprayTicks;
                u.GasTickIn = 0f;
                u.GasAt = new Vector2(u.X, u.Y);
                u.GasWay = -to.normalized;
            }
            if (u.Stats.DashSelfPercent <= 0f) return;
            u.Emit(TestEffect.Hit, ToWorld(u.X, u.Y), u.Stats.DashSelfPercent);
            u.Health.AddPercent(u.Stats.DashSelfPercent);
        }

        // 공격 간격이 줄면 돌진도 자주 하지만, 정해진 최소보다 짧아지지는 않는다.
        private static float DashWait(TestBug u, float seconds)
        {
            var normal = seconds * u.Stats.DashCooldown;
            return Mathf.Min(normal, Mathf.Max(DashSecondsMin, normal * u.Stats.AttackInterval));
        }

        // 이번 돌진에 가스를 뿜는지. 손님이 미리 움직인 결과와 방장의 결과가 같아야 하므로 난수 대신 돌진 횟수로 정한다.
        private bool HasGas(TestBug u)
        {
            if (u.Stats.SweetPotato == 0) return false;
            var hash = (uint)(u.Dashes * 73856093 ^ (u.Slot + 1) * 19349663 ^ (int)u.NetworkObjectId * 83492791);
            hash = (hash ^ hash >> 13) * 0x5bd1e995u;
            hash = (hash ^ hash >> 15) * 0x27d4eb2du;
            return (hash >> 8 & 1023) < 1024f * (1f - Mathf.Pow(1f - GasChance, u.Stats.SweetPotato));
        }

        // 개쌉고수: 돌진하는 동안 빠르기는 그대로 두고 방향만 마우스 쪽으로 바꾼다.
        private static void SteerDash(TestBug u, float dx, float dy)
        {
            var to = new Vector2(dx, dy);
            if (to.sqrMagnitude < 400f) return;
            to *= new Vector2(u.Vx, u.Vy).magnitude / to.magnitude;
            u.Vx = to.x;
            u.Vy = to.y;
        }

        // 뿜은 자리에 남은 가스. 에프킬라와 같은 피해를 주지만 공격력은 줄이지 않는다.
        private void Gas(TestBug u, float dt)
        {
            if (u.GasTicksLeft <= 0) return;
            u.GasTickIn -= dt;
            if (u.GasTickIn > 0f) return;
            u.GasTickIn = SprayTickGap;
            u.GasTicksLeft--;
            u.Emit(TestEffect.Gas, ToWorld(u.GasAt.x, u.GasAt.y), Mathf.Atan2(-u.GasWay.y, u.GasWay.x));
            Mist(u, u.GasAt, u.GasWay, u.Stats.SweetPotato, false);
        }

        // 메로나-19: 1초마다 스스로 배율이 오른다.
        private void Infection(TestBug u, float dt)
        {
            if (u.Infection <= 0f || !u.Health.IsAlive) return;
            u.InfectionIn -= dt;
            if (u.InfectionIn > 0f) return;
            u.InfectionIn += 1f;
            u.Emit(TestEffect.Hit, ToWorld(u.X, u.Y), u.Infection);
            u.Health.AddPercent(u.Infection);
        }

        // 에네르기파: 땅에 서서 6초를 꽉 모은 뒤 손을 떼면 쏜다. 모으는 동안과 쏘는 동안에는 움직일 수 없다.
        // 모으다 맞으면 두 배로 아프고 네 배로 날아가지만, 버튼을 놓지 않으면 모은 힘은 그대로 남아서 착지한 뒤 이어서 모은다.
        // 손님의 예측도 거치므로 결과가 입력과 상태만으로 정해져야 한다. 움직일 수 없으면 true.
        private bool Laser(TestBug u, bool can, float dt)
        {
            if (u.Stats.Laser == 0) return false;
            var firing = IsFiring(u);
            u.LaserWait = Mathf.Max(0f, u.LaserWait - dt);
            if (firing) return can && u.Stagger <= 0f;
            if (!can || u.LaserWait > 0f || u.LaserInput == TestBug.LaserButton.Dropped)
            {
                u.LaserCharge = 0f;
                return false;
            }
            if (u.Stagger > 0f) return false;
            if (u.LaserInput == TestBug.LaserButton.Held)
            {
                if (!u.Grounded && !u.Stats.Wings) return false;
                u.LaserCharge = Mathf.Min(LaserSeconds, u.LaserCharge + dt);
                return true;
            }
            // 손님의 화면에서 꽉 찬 순간에 떼면 방장에게는 몇 단계 모자랄 수 있다.
            var full = u.LaserCharge >= LaserSeconds - LaserGrace;
            u.LaserCharge = 0f;
            if (!full) return false;
            u.LaserWait = LaserWaitSeconds;
            if (match.IsServer) FireLaser(u);
            return true;
        }

        /// <summary>방금 쏴서 쏘는 자세로 버티는 중인지.</summary>
        internal static bool IsFiring(TestBug u) => u.LaserWait > LaserWaitSeconds - LaserFireSeconds;

        private void FireLaser(TestBug u)
        {
            var way = u.Stats.Spinning ? Facing(u) : ToPixel(u.Aim) - new Vector2(u.X, u.Y);
            if (way.sqrMagnitude < 1f) way = new Vector2(u.Face, 0f);
            way.Normalize();
            lasers.Add(new LaserBeam { Owner = u, From = new Vector2(u.X, u.Y) + way * (LaserMuzzle * PixelsPerUnit), Way = way, Left = LaserFireSeconds });
            u.Emit(TestEffect.Laser, ToWorld(u.X, u.Y), Mathf.Atan2(-way.y, way.x));
        }

        // 빛줄기에 닿은 상대만 한 번씩 맞는다. 쏘는 동안 뒤늦게 들어와도 맞는다.
        private void MoveLasers(float dt)
        {
            for (var i = lasers.Count - 1; i >= 0; i--)
            {
                var beam = lasers[i];
                var u = beam.Owner;
                foreach (var v in fighters)
                {
                    if (u == null || v == u || beam.Hit.Contains(v) || !v.Health.IsAlive || Untouchable(v) || Friends(u.Slot, v.Slot)) continue;
                    var gap = new Vector2(v.X, v.Y) - beam.From;
                    var along = Vector2.Dot(gap, beam.Way);
                    if (along < -Body || Mathf.Abs(gap.x * beam.Way.y - gap.y * beam.Way.x) > LaserWidth(along / PixelsPerUnit) * PixelsPerUnit + Body * 0.6f) continue;
                    beam.Hit.Add(v);
                    if (Dodged(v, u)) continue;
                    var damage = LaserDamage * u.Stats.Laser * Taken(v) * Softness(v);
                    var launch = Launch(u, v, damage, beam.Way, LaserImpact, LaserKnockback);
                    Hurt(v, u, damage, ToWorld(v.X, v.Y), new Vector2(launch.x, -launch.y) / PixelsPerUnit);
                    CheckDoom(u, v, new Vector2(v.X, v.Y));
                    hitStop = Mathf.Max(hitStop, 0.1f);
                }
                beam.Left -= dt;
                if (beam.Left <= 0f) lasers.RemoveAt(i);
            }
        }

        // 쏜 자리에서 along만큼 떨어진 곳의 반너비(유닛). 그림(LaserArt)의 모양과 맞춘다.
        private static float LaserWidth(float along)
        {
            var burst = LaserHalf * LaserBurst;
            if (along >= burst * 2f) return LaserHalf;
            if (along >= burst * 0.8f) return Mathf.Lerp(burst, LaserHalf, (along - burst * 0.8f) / (burst * 1.2f));
            var side = 1f - Mathf.Max(0f, along) / (burst * 0.8f);
            return burst * Mathf.Sqrt(1f - side * side);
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

            Mist(u, from, aim, u.Stats.Spray, true);
        }

        // 부채꼴로 퍼지는 분사에 닿은 상대를 한 번 아프게 한다.
        private void Mist(TestBug u, Vector2 from, Vector2 way, int power, bool weakens)
        {
            foreach (var v in fighters)
            {
                if (v == u || Friends(u.Slot, v.Slot)) continue;
                var to = new Vector2(v.X, v.Y) - from;
                if (!v.Health.IsAlive || Untouchable(v) || to.magnitude > SprayRange + Body || Vector2.Angle(way, to) > SprayHalfAngle) continue;
                if (weakens) v.WeakTimer = WeakSeconds;
                Hurt(v, u, SprayDamage * power * Taken(v) * Softness(v), ToWorld(v.X, v.Y));
            }
        }

        // 비비탄: 1초마다 한 발. 같은 효과를 두 개 끼면 두 배 자주 쏜다.
        private void Shoot(TestBug u, float dt)
        {
            if (u.Stats.Gun == 0 || !u.Health.IsAlive) return;
            u.ShootIn -= dt;
            if (u.ShootIn > 0f) return;
            u.ShootIn = ShootInterval / u.Stats.Gun * u.Stats.AttackInterval;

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
                        if (v == b.Owner || !v.Health.IsAlive || Friends(b.Owner.Slot, v.Slot)) continue;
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
            v.Stats.DamageTaken * (1f + 0.04f * v.Stats.Justice * v.Landings) * Exposed(v);

        // 에네르기파를 모으는 동안에는 받는 피해가 두 배, 넉백이 네 배다.
        private static float Exposed(TestBug v) => v.LaserCharge > 0f ? 2f : 1f;
        private static float ExposedKnockback(TestBug v) => v.LaserCharge > 0f ? 4f : 1f;

        // 지금은 어떤 공격도 통하지 않는지.
        private static bool Untouchable(TestBug v) => v.SafeTimer > 0f || v.Stats.Ger && GuardActive;

        private static bool Dodged(TestBug v, TestBug by)
        {
            if (Random.value >= v.Stats.DodgeChance) return false;
            v.Emit(TestEffect.Dodge, ToWorld(v.X, v.Y), 0f, by: by.Slot);
            return true;
        }

        // 배율이 높을 때만 켜지는 길동무
        private static float Comrade(TestBug u) => u.Health.Percent.Value >= ComradePercent ? 1f + ComradeKnockback * u.Stats.Comrade : 1f;

        private static float Impact(float speed) => speed <= FastImpact ? speed : FastImpact + (speed - FastImpact) * FastImpactRatio;

        // 맷집이 낮을수록 같은 공격에도 배율이 많이 오른다.
        private static float Softness(TestBug v) => BugStats.BaseToughness / v.Stats.Toughness;

        // 무기 점들의 실제 위치를 단계마다 한 번만 구해 둔다.
        private static void PlaceWeapon(TestBug u)
        {
            var thrust = u.Dash > 0f ? DashThrust : 1f;
            float c = Mathf.Cos(u.Rot) * thrust, s = Mathf.Sin(u.Rot) * thrust;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (var i = 0; i < u.WeaponLocal.Length; i++)
            {
                var p = u.WeaponLocal[i];
                float x = u.X + u.Face * (p.x * c - p.y * s), y = u.Y + p.x * s + p.y * c;
                u.WeaponWorld[i] = new Vector2(x, y);
                if (x < min.x) min.x = x;
                if (x > max.x) max.x = x;
                if (y < min.y) min.y = y;
                if (y > max.y) max.y = y;
            }
            u.WeaponMin = min;
            u.WeaponMax = max;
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
                u.Hit = (0.42f + weapon.Reach / 320f) * u.Stats.AttackInterval;
                return;
            }

            // 무기끼리 부딪히면 서로 튕겨 나간다.
            if (v.Hit > 0f || v.Stats.Gun > 0 || !TryFindClash(u, v, out var clash)) return;
            u.Stagger = v.Stagger = 0.15f;
            u.Vx -= n.x * ClashPush;
            v.Vx += n.x * ClashPush;
            u.Vy -= ClashLift;
            v.Vy -= ClashLift;
            u.Hit = v.Hit = 0.22f;
            u.Emit(TestEffect.Clash, ToWorld(clash.x, clash.y), 0f);

            // 폭탄 가지는 뿔끼리 부딪혀도 터질 수 있다.
            if (RollBomb(u)) Blast(u, clash, weapon.Damage * Power(u) * BombDamage);
            if (RollBomb(v)) Blast(v, clash, v.WeaponShape[0].Damage * Power(v) * BombDamage);
        }

        private static bool RollBomb(TestBug u) => u.Stats.BombBranch && Random.value < BombChance;

        // 공격력과 약화까지 반영한, 때리는 쪽의 피해 배율
        private static float Power(TestBug u) => u.Stats.Attack / BugStats.BaseAttack * u.Stats.DamageDealt * (u.WeakTimer > 0f ? 0.75f : 1f);

        // 폭탄이 터진 자리 주변의 상대를 모두 바깥으로 날린다. except는 이미 따로 맞은 사람.
        private void Blast(TestBug u, Vector2 at, float damage, TestBug except = null)
        {
            u.Emit(TestEffect.Bomb, ToWorld(at.x, at.y), 1f);
            foreach (var v in fighters)
            {
                if (v == u || v == except || !v.Health.IsAlive || Friends(u.Slot, v.Slot) || Untouchable(v)) continue;
                var away = new Vector2(v.X, v.Y) - at;
                if (away.magnitude > BlastRadius + Body || Dodged(v, u)) continue;
                var taken = damage * Taken(v) * Softness(v);
                var launch = Launch(u, v, taken, away.normalized, BlastImpact, BombKnockback);
                Hurt(v, u, taken, ToWorld(v.X, v.Y), new Vector2(launch.x, -launch.y) / PixelsPerUnit);
                CheckDoom(u, v, new Vector2(v.X, v.Y));
            }
        }

        private static bool TryFindClash(TestBug u, TestBug v, out Vector2 point)
        {
            // 상대 무기를 감싼 네모(닿는 거리 7만큼 넓힌 것) 안의 점만 비교한다.
            float left = v.WeaponMin.x - 7f, right = v.WeaponMax.x + 7f, top = v.WeaponMin.y - 7f, bottom = v.WeaponMax.y + 7f;
            foreach (var mine in u.WeaponWorld)
            {
                if (mine.x < left || mine.x > right || mine.y < top || mine.y > bottom) continue;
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
        private void BodyContact(TestBug a, TestBug b, float dt)
        {
            if (!a.Health.IsAlive || !b.Health.IsAlive) return;
            var d = Mathf.Max(1f, new Vector2(b.X - a.X, b.Y - a.Y).magnitude);
            // 닿으면 바로 밀려나므로 조금 떨어진 것까지 닿아 있는 것으로 본다.
            if (d < Body * 1.8f + TroubleReach && !Friends(a.Slot, b.Slot))
            {
                Trouble(a, b, dt);
                Trouble(b, a, dt);
            }
            if (d >= Body * 1.8f) return;
            var push = (Body * 1.8f - d) / 2f;
            var n = new Vector2(b.X - a.X, b.Y - a.Y) / d;
            a.X -= n.x * push;
            a.Y -= n.y * push;
            b.X += n.x * push;
            b.Y += n.y * push;
            if (Friends(a.Slot, b.Slot)) return;
            BodyDash(a, b, n);
            BodyDash(b, a, -n);
        }

        private void Trouble(TestBug u, TestBug v, float dt)
        {
            if (u.Stats.Trouble == 0) return;
            u.TroubleIn -= dt;
            if (u.TroubleIn > 0f) return;
            u.TroubleIn = TroubleTick;
            Hurt(v, u, TroublePerSecond * TroubleTick * u.Stats.Trouble * Taken(v) * Softness(v), ToWorld(v.X, v.Y));
        }

        private void BodyDash(TestBug u, TestBug v, Vector2 n)
        {
            if (u.Dash <= 0f || u.Hit > 0f || !u.Health.IsAlive) return;
            u.Hit = 0.4f * u.Stats.AttackInterval;
            Strike(u, v, 4f, n, new Vector2(v.X, v.Y));
        }

        /// <param name="shotImpact">탄으로 맞혔을 때의 세기. 0이면 직접 부딪힌 것이라 때린 쪽의 속도를 쓴다.</param>
        private void Strike(TestBug u, TestBug v, float damage, Vector2 n, Vector2 point, float shotImpact = 0f)
        {
            if (!v.Health.IsAlive || Untouchable(v) || match.Phase != MatchPhase.Fight || Dodged(v, u)) return;

            // 폭탄 가지는 평소에는 약하고, 가끔 터지면 약해지는 것 없이 크게 들어간다.
            var bomb = RollBomb(u);
            damage *= Power(u) * (bomb ? BombDamage : u.Stats.BombBranch ? BombWeak : 1f);
            if (u.Dash > 0f && u.DashedInAir) damage *= Mathf.Pow(1.25f, u.Stats.Justice);
            damage += u.Stats.Rero;
            var jackpot = u.JackpotReady;
            if (jackpot) damage *= JackpotDamage;
            u.JackpotReady = false;
            // 충격파는 맞은 사람마다 받는 피해를 따로 계산한다.
            var wave = damage * WaveRatio * u.Stats.Shockwave;
            var blast = damage;
            damage *= Taken(v) * Softness(v);

            // 수플렉스는 때린 쪽의 머리 위로 넘겨서 뒤로 날린다.
            if (u.Stats.Suplex) n = new Vector2(-n.x, -0.6f);
            var launch = Launch(u, v, damage, n, shotImpact > 0f ? shotImpact : new Vector2(u.Vx, u.Vy).magnitude, bomb ? BombKnockback : u.Stats.BombBranch ? BombWeak : 1f);
            var knockback = launch.magnitude;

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

            // 같은 효과를 두 개 끼면 두 배 오래 간다.
            if (u.Stats.Electric > 0) v.ShockTimer = DebuffSeconds * u.Stats.Electric;
            if (u.Stats.LifeSteal > 0f)
            {
                var heal = Mathf.Min(damage * u.Stats.LifeSteal, u.Health.Percent.Value);
                u.Health.AddPercent(-heal);
                if (heal >= 0.1f) u.Emit(TestEffect.Heal, ToWorld(u.X, u.Y), heal);
            }
            if (u.Stats.Rero > 0) v.Emit(TestEffect.Rero, ToWorld(point.x, point.y), 0f);
            var shown = Mathf.RoundToInt(damage);
            if (u.Stats.SixSeven && shown > 0 && (shown % 6 == 0 || shown % 7 == 0)) u.Emit(TestEffect.SixSeven, ToWorld(point.x, point.y), 0f);
            if (jackpot) u.Emit(TestEffect.Bomb, ToWorld(point.x, point.y), 0f);
            else if (u.Stats.Jackpot)
            {
                u.Sevens = shown > 0 && shown % 7 == 0 ? u.Sevens + 1 : 0;
                if (u.Sevens >= JackpotSevens)
                {
                    u.Sevens = 0;
                    u.JackpotReady = true;
                    u.Emit(TestEffect.Jackpot, ToWorld(u.X, u.Y), 0f);
                }
            }
            if (u.Stats.Beggar > 0)
            {
                match.StealCost(u.Slot, v.Slot, u.Stats.Beggar);
                u.Emit(TestEffect.Steal, ToWorld(u.X, u.Y), 0f);
            }
            if (u.Infection > 0f && Random.value < InfectionChance * Mathf.Max(1, u.Stats.Melona))
            {
                if (v.Infection <= 0f) v.Emit(TestEffect.Infect, ToWorld(v.X, v.Y), 0f);
                v.Infection = InfectionPercent;
                u.Infection = InfectionAfter;
            }
            u.AirDashes = Mathf.Max(u.AirDashes, 1);
            u.DashCooldown = Mathf.Min(u.DashCooldown, DashRefund);
            u.AirCooldown = Mathf.Min(u.AirCooldown, DashRefund);
            // 아주 자주 때리는 약한 공격까지 멈추면 모두가 느려진다.
            if (u.Stats.AttackInterval > 0.3f || knockback > 1500f) hitStop = Mathf.Max(hitStop, Mathf.Clamp(0.025f + knockback / 22500f, 0.03f, 0.12f));
            Hurt(v, u, damage, ToWorld(point.x, point.y), new Vector2(launch.x, -launch.y) / PixelsPerUnit);
            if (bomb) Blast(u, point, blast, v);
            if (wave > 0f) Shockwave(u, point, wave);
            CheckDoom(u, v, point);

            if (u.Stats.Lucky > 0 && match.Phase == MatchPhase.Fight && Random.value < LuckyChance * u.Stats.Lucky)
            {
                slowMotion = 0.45f;
                match.WinPoint(u.Slot);
            }
        }

        // 이번에 맞은 것까지 더한 배율로 날려 보낸다. 때린 순간의 속도가 빠를수록 멀리 가고, 살짝 위로 띄운다.
        private Vector2 Launch(TestBug u, TestBug v, float damage, Vector2 way, float speed, float scale)
        {
            var knockback = (KnockbackBase + KnockbackPerSpeed * Impact(speed)) * BugHealth.Knockback(v.Health.Percent.Value + damage)
                * u.Stats.KnockbackDealt * v.Stats.KnockbackTaken * ExposedKnockback(v) * Comrade(u) * Comrade(v) * scale
                * (fightTime > SuddenDeathTime ? OvertimeKnockback : 1f);
            knockback = Mathf.Min(knockback + Mathf.Max(0f, knockback - StrongKnockback) * StrongBoost, MaxLaunch);
            var launch = (way + new Vector2(0f, -0.45f)).normalized * knockback;
            v.Vx = launch.x;
            v.Vy = launch.y;
            v.Dash = 0f;
            // 아주 자주 때리는 공격은 조작을 막는 시간도 짧다. 그렇지 않으면 계속 맞아서 움직이지 못한다.
            v.Stagger = Mathf.Min(MaxStagger, 0.12f * Mathf.Min(1f, u.Stats.AttackInterval * 2f) + knockback / StaggerSpeed) + StunSeconds * u.Stats.Stun;
            v.Grounded = false;
            // 날아갈 때마다 공중 돌진을 모두 돌려줘서 돌아올 수 있게 한다.
            v.AirDashes = MaxAirDashes;
            v.AirCooldown = Mathf.Min(v.AirCooldown, AirDashGap);
            return launch;
        }

        // ---------- 돌아올 수 없는 한 방 ----------

        // 어차피 떨어질 것이므로 더 시원하게 날린다.
        private const float DoomBoost = 1.7f;
        // 못 돌아오는 한 방에서는 맞는 순간의 멈칫도 짧게 끝내고 바로 날린다.
        private const float DoomHitStop = 0.04f;
        // 돌아오는 길을 미리 계산할 때의 간격과 시간
        private const float PlanStep = 1f / 45f, PlanSeconds = 6f;
        // 돌진을 쓰는 방법: 바로, 떨어지기 시작하면, 섬보다 낮아지면
        private const int Plans = 3;

        // 어떻게 조작해도 못 돌아오면 연출을 넣는다. 그 한 방으로 판이 끝나면 모두 멈추는 피니쉬, 아니면 더 세게 날아가기만 한다.
        private void CheckDoom(TestBug u, TestBug v, Vector2 at)
        {
            if (!v.Health.IsAlive || v.RevivesLeft > 0 || match.Phase != MatchPhase.Fight || v.IsDoomed) return;
            for (var plan = 0; plan < Plans; plan++)
                if (CanReturn(v, plan)) return;

            v.Vx = Mathf.Clamp(v.Vx * DoomBoost, -MaxLaunch, MaxLaunch);
            v.Vy = Mathf.Clamp(v.Vy * DoomBoost, -MaxLaunch, MaxLaunch);
            // 연습장에서는 더미를 날릴 때마다 화면이 멎지 않게 한다.
            var last = !finished && !match.IsPractice && IsLastTeamWithout(v);
            v.Emit(last ? TestEffect.Finish : TestEffect.Doom, ToWorld(at.x, at.y), 0f, new Vector2(v.Vx, -v.Vy) / PixelsPerUnit, u.Slot);
            hitStop = Mathf.Min(hitStop, DoomHitStop);
            if (!last) return;
            finished = true;
            hitStop = slowMotion = 0f;
        }

        // v가 탈락하면 한 팀만 남는지
        private bool IsLastTeamWithout(TestBug v)
        {
            var team = -1;
            foreach (var bug in bugs)
            {
                // 같이 날아가고 있는 사람도 곧 탈락한다.
                if (bug == v || !bug.Health.IsAlive || bug.IsDoomed) continue;
                int other = match.GetPlayer(bug.Slot).Team;
                if (team >= 0 && team != other) return false;
                team = other;
            }
            return true;
        }

        // Move와 같은 숫자로, 섬까지 돌아오는 가장 좋은 조작을 흉내 낸다. 애매하면 돌아올 수 있는 것으로 본다.
        private bool CanReturn(TestBug v, int plan)
        {
            var island = map.Island;
            var stats = v.Stats;
            float x = v.X, y = v.Y, vx = v.Vx, vy = v.Vy, stagger = v.Stagger, dash = 0f, wait = v.AirCooldown;
            // 연습장의 더미는 스스로 돌아오지 않는다.
            var dashes = stats.NoAirDash || stats.Gun > 0 || v.IsDummy ? 0 : v.AirDashes;
            var speed = v.IsDummy ? 0f : MoveSpeed * v.WeightSpeed * stats.MoveSpeed * AirSpeed;
            var power = DashPower * stats.DashSpeed * (1f + stats.Kneel) * (1f + BoostSpeed * stats.CounterCharge) * (stats.SweetPotato > 0 ? GasBoost : 1f);
            for (var t = 0f; t < PlanSeconds; t += PlanStep)
            {
                stagger -= PlanStep;
                dash -= PlanStep;
                wait -= PlanStep;
                var edge = Mathf.Clamp(x, island.xMin + 40f, island.xMax - 40f);
                if (stagger > 0f)
                {
                    vx *= Mathf.Exp(-LaunchDrag * PlanStep);
                    vy *= Mathf.Exp(-LaunchDrag * PlanStep);
                }
                else if (dash <= 0f)
                {
                    var turn = Mathf.Min(1f, AirControl * PlanStep);
                    vx += (Mathf.Clamp((edge - x) * 4f, -speed, speed) - vx) * turn;
                    if (stats.Wings) vy += (Mathf.Clamp((island.yMin - 60f - y) * 4f, -speed, speed) - vy) * turn;
                    if (dashes > 0 && wait <= 0f && (plan == 0 || plan == 1 && vy > 0f || plan == 2 && y > island.yMin))
                    {
                        var to = new Vector2(edge - x, island.yMin - 90f - Mathf.Abs(edge - x) * 0.45f - y).normalized * power;
                        vx = to.x;
                        vy = to.y;
                        dash = 0.2f;
                        dashes--;
                        wait = DashWait(v, dashes > 0 ? AirDashGap : DashSeconds);
                    }
                }

                if (dash > 0f)
                {
                    vx *= Mathf.Exp(-1.5f * PlanStep);
                    vy *= Mathf.Exp(-1.5f * PlanStep);
                }
                else if (!stats.Wings)
                {
                    // 활공하면 훨씬 천천히 떨어진다.
                    vy += 1500f * (stats.Elytra && stagger <= 0f ? 0.25f : 1f) * PlanStep;
                }
                vy = Mathf.Min(vy, stagger > 0f ? MaxLaunch : 1200f);
                x += vx * PlanStep;
                y += vy * PlanStep;

                if (x < FallLeft || x > FallRight || y < FallTop || y > FallBottom) return false;
                if (x < island.xMin - Body || x > island.xMax + Body) continue;
                if (y + Body >= island.yMin && y < island.yMin + Body * 2f && vy >= 0f)
                {
                    // 맞은 힘이 남아 있으면 바닥에 닿아도 튕긴다.
                    if (stagger <= 0f || vy <= BounceSpeed) return true;
                    y = island.yMin - Body;
                    vy *= -BounceKeep;
                }
                // 섬 옆면에 막혀서 바깥으로 밀려난다.
                if (y > island.yMin + Body) x = x < island.center.x ? island.xMin - Body : island.xMax + Body;
            }
            return true;
        }

        // 터질듯한 뿔: 맞힌 자리에서 퍼진다. 피해만 주고 밀어내지는 않는다.
        private void Shockwave(TestBug u, Vector2 at, float damage)
        {
            u.Emit(TestEffect.Wave, ToWorld(at.x, at.y), 0f);
            foreach (var v in fighters)
            {
                if (v == u || Friends(u.Slot, v.Slot) || Vector2.Distance(at, new Vector2(v.X, v.Y)) > WaveRadius + Body) continue;
                Hurt(v, u, damage * Taken(v) * Softness(v), ToWorld(v.X, v.Y));
            }
        }

        /// <param name="damage">오르는 배율(%).</param>
        private void Hurt(TestBug v, TestBug by, float damage, Vector2 at, Vector2 direction = default)
        {
            if (Untouchable(v) || !v.Health.IsAlive || match.Phase != MatchPhase.Fight) return;
            v.Emit(TestEffect.Hit, at, damage, direction, by.Slot);
            Raise(v, by, damage);
            if (v.Stats.CounterCharge > 0) v.BoostTimer = BoostSeconds;
        }

        // 상대가 올린 배율은 준 피해로 세어 둔다. 점수가 나면 그만큼 코스트를 받는다.
        private void Raise(TestBug v, TestBug by, float amount)
        {
            var before = v.Health.Percent.Value;
            v.Health.AddPercent(amount);
            match.AddDamage(by.Slot, v.Slot, v.Health.Percent.Value - before);
            v.HitBy = by.Slot;
            v.HitAt = Time.time;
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
