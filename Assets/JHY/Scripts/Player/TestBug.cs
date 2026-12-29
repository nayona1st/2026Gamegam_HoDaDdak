using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace JHY
{
    /// <summary>
    /// 멀티 확인용 임시 곤충. 승패에 관한 계산은 방장의 TestArena가 한다.
    /// 손님은 내 곤충의 이동만 똑같은 계산으로 미리 보여 주고(기다리지 않고 바로 움직인다),
    /// 방장의 결과가 오면 그 시점부터 다시 계산해서 맞춘다.
    /// </summary>
    [RequireComponent(typeof(BugHealth), typeof(BugVisual))]
    public class TestBug : NetworkBehaviour
    {
        /// <summary>에네르기파 버튼. 손을 떼면 쏘고, 창을 열거나 다른 창으로 가면 쏘지 않고 그만둔다.</summary>
        internal enum LaserButton : byte { Released, Held, Dropped }

        private const float SendInterval = 1f / 60f;
        // 남의 곤충은 이만큼 늦게 보여 준다. 도착 간격이 들쭉날쭉해도 끊겨 보이지 않는다.
        private const float ViewDelay = 0.075f;
        private const float MaxExtrapolation = 0.1f;
        // 굵은 꼬리 하나가 메우는 길이(유닛)
        private const float CometGap = 1.5f;
        // 맞고 날아가는 꼬리: 나오기 시작하는 속도, 가장 굵어지는 속도(초당 유닛), 하나가 메우는 길이(유닛)
        private const float LaunchTrailSpeed = 6f, LaunchFullSpeed = 45f, LaunchGap = 0.45f;
        // 멈춤 때문에 입력 시각이 어긋날 수 있는 폭
        private const float PauseTolerance = 0.3f;
        // 방장이 한 번에 멈추는 시간은 길어도 0.5초쯤이다. 이보다 크게 벌어졌으면 놓친 것이므로 기다리지 않고 맞춘다.
        private const float MaxPause = 1f;

        public static readonly TestBug[] BySlot = new TestBug[MatchRules.MaxPlayers];

        /// <summary>내가 조종하는 곤충. 없으면 null.</summary>
        public static TestBug Mine
        {
            get
            {
                foreach (var bug in BySlot)
                    if (bug != null && bug.IsMine) return bug;
                return null;
            }
        }

        /// <summary>내 곤충인지. 방장에게는 봇의 곤충도 IsOwner라서 자리로 구분한다.</summary>
        public bool IsMine => IsSpawned && Slot == MatchManager.Instance.LocalSlot;

        /// <summary>주인이 가리키는 위치(월드 좌표).</summary>
        public Vector2 Aim { get; set; }

        public BugHealth Health { get; private set; }
        public int Slot => Health.Slot;
        internal BugVisual Visual => visual;

        // 이동 계산에 쓰는 상태. 단위와 이름은 프로토타입과 같다(픽셀, 아래쪽이 +y).
        internal float X, Y, Vx, Vy, Rot, Dash, DashCooldown, AirCooldown, Hit, Stagger, Hop, ShockTimer, BoostTimer, ReviveTimer, WeakTimer;
        internal int Face = 1, AirDashes;
        internal byte Dashes;
        /// <summary>떨어진 뒤 되살아나기를 기다리는 중인지. 이동도 공격도 못 하고, 맞지도 않는다.</summary>
        internal bool IsReviving => ReviveTimer > 0f;
        internal bool Grounded, DashedSinceLanding;
        internal float WeightSpeed = 1f;
        internal Vector2? PendingDash;
        /// <summary>이번 돌진에 모은 힘(0~1).</summary>
        internal float PendingCharge;
        /// <summary>지금 모으고 있는 힘(0~1). 안 모으고 있으면 0이다. 보여 주기만 하고 계산에는 쓰지 않는다.</summary>
        internal float KneelPower;
        /// <summary>마지막으로 때린 상대와 그 시각. 떨어지면 이 사람이 떨어뜨린 것으로 친다.</summary>
        internal int HitBy = -1;
        internal float HitAt = -100f;
        /// <summary>처음 섰던 자리. 연습장에서 떨어지면 여기로 돌아온다.</summary>
        internal Vector2 Home;
        /// <summary>연습장의 더미인지. 스스로 움직이지 않는다.</summary>
        internal bool IsDummy { get; private set; }
        /// <summary>연습장에서 떨어져 제자리로 돌아온 횟수.</summary>
        internal int Falls { get; private set; }
        private bool restarting;
        // 화면은 계산 단계 사이를 이어서 그린다.
        internal float OldX, OldY;

        internal BugStats Stats;
        internal bool DashedInAir;
        internal int Landings;
        /// <summary>어떻게 해도 돌아올 수 없게 날아가는 중인지. 굵은 꼬리가 붙는다.</summary>
        internal bool IsDoomed { get; private set; }
        /// <summary>판을 끝내는 한 방에 날아가는 중인지. 떨어질 때 빛기둥이 솟는다.</summary>
        internal bool IsFinished { get; private set; }
        /// <summary>1초마다 스스로 오르는 배율('메로나-19').</summary>
        internal float Infection;
        internal float InfectionIn = 1f, TroubleIn;
        /// <summary>에네르기파를 모은 시간과, 다시 쓸 때까지 남은 시간. 쏜 직후에는 쏘는 자세로 서 있는다.</summary>
        internal float LaserCharge, LaserWait;
        internal LaserButton LaserInput;
        // '고구마 100개'로 뿜은 가스. 뿜은 자리에 남는다.
        internal int GasTicksLeft;
        // '잭팟': 7의 배수가 이어진 횟수와, 다음 공격이 세지는지
        internal int Sevens;
        internal bool JackpotReady;
        internal float GasTickIn;
        internal Vector2 GasAt, GasWay;
        internal float SprayIn = 3f, SprayTickIn, ShootIn = 1f, SafeTimer;
        internal int SprayTicksLeft, RevivesLeft;

        // 무기 판정: 몸 기준 좌표와, 이번 단계의 실제 위치
        internal Vector2[] WeaponLocal = System.Array.Empty<Vector2>(), WeaponWorld = System.Array.Empty<Vector2>();
        internal DrawingShape[] WeaponShape = System.Array.Empty<DrawingShape>();
        internal float WeaponRadius;
        // 이번 단계에 무기를 감싸는 네모
        internal Vector2 WeaponMin, WeaponMax;

        private struct Command
        {
            public float Time;
            public Vector2 Aim, DashTarget;
            public bool HasDash;
            public byte DashNumber, DashCharge;
            public LaserButton Laser;
        }

        private readonly List<Command> commands = new List<Command>();
        private readonly List<BugState> states = new List<BugState>();
        private float clock, stepIn, sendIn, inputTime, lastInput, lastState, timeOffset, hostPaused, myPaused, trailLeft;
        private bool hidden, predicting, silent, dashQueued, hasOffset;
        private byte dashNumber, dashSeen, dashCharge;
        private Vector2 dashTarget, viewOffset;

        private BotBrain bot;
        private BugVisual visual;
        // 클릭을 누르기 시작한 시각. 안 누르고 있으면 음수.
        private float chargeAt = -1f;
        private float thrustUntil, launchedUntil, nextTrail;
        private bool hotDash;
        private static readonly Color HotGhost = new Color(1f, 0.56f, 0.16f);
        private Vector2 lastPosition, motion;

        private void Awake()
        {
            Health = GetComponent<BugHealth>();
            visual = GetComponent<BugVisual>();
            gameObject.AddComponent<BugStatus>();
            gameObject.AddComponent<LaserGlow>();
            gameObject.AddComponent<KneelGlow>();
        }

        public override void OnNetworkSpawn()
        {
            BySlot[Slot] = this;
            lastPosition = transform.position;
            var start = TestArena.ToPixel(transform.position);
            X = OldX = start.x;
            Y = OldY = start.y;
            Face = transform.position.x <= 0f ? 1 : -1;
            AirDashes = TestArena.MaxAirDashes;
            Aim = transform.position + Vector3.right * Face;
            MatchManager.Instance.LoadoutChanged += OnLoadoutChanged;
            Home = start;
            IsDummy = MatchManager.Instance.IsPractice && MatchManager.Instance.GetPlayer(Slot).IsBot;
            bot = IsServer && !IsDummy && MatchManager.Instance.GetPlayer(Slot).IsBot ? new BotBrain(this, MatchManager.Instance.NameOf(Slot) == BotLoadout.StrongestName) : null;
            SetUp();
        }

        public override void OnNetworkDespawn()
        {
            if (MatchManager.Instance != null) MatchManager.Instance.LoadoutChanged -= OnLoadoutChanged;
            for (var i = 0; i < BySlot.Length; i++)
                if (BySlot[i] == this) BySlot[i] = null;
        }

        private void OnLoadoutChanged(int slot)
        {
            if (slot == Slot) SetUp();
        }

        private void SetUp()
        {
            var build = MatchManager.Instance.GetLoadout(Slot);
            Stats = BugStats.From(build);
            RevivesLeft = Stats.Revive;
            Infection = Stats.Melona > 0 ? TestArena.InfectionPercent : 0f;

            var horn = Stats.BombBranch ? DrawingShape.BombBranch() : new DrawingShape(PartDrawing.Decode(build.Weapon));
            // 많이 그릴수록 무거워서 느리다.
            WeightSpeed = Mathf.Clamp(1.12f - horn.Length * 0.6f / 1900f, 0.62f, 1.12f);

            horn = horn.Moved(DrawingShape.HornPlace(build.Character, Stats.BombBranch, Stats.HornSize), Stats.HornSize);

            var shapes = new List<DrawingShape>();
            if (horn.Points.Count > 0) shapes.Add(horn);
            if (Stats.BackHorn && horn.Points.Count > 0) shapes.Add(horn.Mirrored());

            var points = new List<Vector2>();
            var owners = new List<DrawingShape>();
            WeaponRadius = 0f;
            foreach (var shape in shapes)
                foreach (var p in shape.Points)
                {
                    points.Add(p);
                    owners.Add(shape);
                    WeaponRadius = Mathf.Max(WeaponRadius, p.magnitude * TestArena.DashThrust);
                }
            WeaponLocal = points.ToArray();
            WeaponShape = owners.ToArray();
            WeaponWorld = new Vector2[WeaponLocal.Length];
        }

        /// <summary>돌진할 준비가 된 정도. 1이면 지금 쓸 수 있다.</summary>
        public float DashReadiness
        {
            get
            {
                if (IsReviving || Stats.Gun > 0 || !Grounded && (AirDashes <= 0 || Stats.NoAirDash)) return 0f;
                return 1f - Mathf.Clamp01((Grounded ? DashCooldown : AirCooldown) / TestArena.DashSeconds);
            }
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (Health.IsAlive && MatchManager.Instance.Phase == MatchPhase.Fight)
            {
                if (IsMine) ReadMouse();
                else if (IsDummy) Aim = transform.position;
                else if (bot != null && !IsReviving) bot.Think();
            }
            UpdateRevive();
            visual.SetGuarded(Stats.Ger && Health.IsAlive && TestArena.GuardActive);
            visual.SetGrounded(Grounded);
            visual.Look(Face > 0, -Rot * Mathf.Rad2Deg);
            UpdateTrail();
            visual.SetThrust(Time.time < thrustUntil ? TestArena.DashThrust : 1f);
        }

        private void UpdateRevive()
        {
            // 조금 남았을 때의 값은 흔들릴 수 있으므로 처음 기다리기 시작할 때만 숨긴다.
            if (!hidden && ReviveTimer > 0.3f)
            {
                hidden = true;
                visual.Hide();
            }
            else if (hidden && !IsReviving)
            {
                hidden = false;
                visual.Appear(restarting ? 0f : TestArena.ReviveSafeSeconds);
                if (TestEffects.Instance != null)
                {
                    if (restarting) TestEffects.Instance.Respawn(transform.position);
                    else TestEffects.Instance.Arrive(transform.position, Slot);
                }
                restarting = false;
            }
        }

        /// <summary>연습장에서 다시 시작할 때 날아가던 상태와 이번 판에만 남는 값을 지운다.</summary>
        internal void Restart()
        {
            IsDoomed = IsFinished = false;
            launchedUntil = thrustUntil = 0f;
            RevivesLeft = Stats.Revive;
            Infection = Stats.Melona > 0 ? TestArena.InfectionPercent : 0f;
            Sevens = 0;
            JackpotReady = false;
            HitBy = -1;
            restarting = true;
            Falls++;
        }

        /// <summary>연습장의 상자에 부딪혀 살짝 튕겨 나온다.</summary>
        internal void BumpFrom(float x)
        {
            Dash = 0f;
            Vx = X < x ? -260f : 260f;
            Vy = -220f;
            Grounded = false;
        }

        // 잔상과 연기는 각자의 화면에서 보이는 움직임을 기준으로 만든다.
        private void UpdateTrail()
        {
            Vector2 position = transform.position;
            if (Time.deltaTime > 0f) motion = Vector2.Lerp(motion, (position - lastPosition) / Time.deltaTime, 0.4f);
            var from = lastPosition;
            lastPosition = position;
            if (TestEffects.Instance == null || hidden) return;
            if (!IsDoomed && Time.time < thrustUntil + 0.05f)
            {
                if (Time.time < nextTrail) return;
                nextTrail = Time.time + 0.055f;
                visual.SpawnGhost(hotDash ? HotGhost : PlayerColors.Get(Slot), hotDash ? 0.28f : 0.15f);
            }
            else if (IsDoomed)
            {
                // 튕겨 나갈 때만 남기고, 그 뒤로는 평소와 같다. 연출이 멈춰 있는 동안에도 남기지 않는다.
                if (motion.magnitude < 6f || Time.time > launchedUntil || TestArena.Frozen) return;
                // 한 장면에 몇 유닛씩 날아가므로, 지나온 길을 끊기지 않게 채운다.
                var path = position - from;
                var count = Mathf.CeilToInt(path.magnitude / CometGap);
                for (var i = 1; i <= count && count < 12; i++) TestEffects.Instance.CometTrail(from + path * i / count, motion, Slot);
            }
            else if (Time.time < launchedUntil && motion.magnitude > LaunchTrailSpeed)
            {
                // 지나온 길을 끊기지 않게 채운다. 타격 멈춤으로 거의 서 있을 때는 남기지 않는다.
                var strength = Mathf.InverseLerp(LaunchTrailSpeed, LaunchFullSpeed, motion.magnitude);
                trailLeft += (position - from).magnitude;
                for (var made = 0; trailLeft >= LaunchGap && made < 8; made++)
                {
                    trailLeft -= LaunchGap;
                    TestEffects.Instance.LaunchTrail(position - motion.normalized * trailLeft, motion, Slot, strength);
                }
                // 순간이동처럼 한 번에 멀리 간 것은 다 채우지 않고 버린다.
                trailLeft = Mathf.Min(trailLeft, LaunchGap);
                if (Time.time < nextTrail) return;
                nextTrail = Time.time + 0.05f;
                TestEffects.Instance.LaunchDust(position);
            }
            else
            {
                trailLeft = 0f;
            }
        }

        private void ReadMouse()
        {
            var mouse = Mouse.current;
            LaserInput = LaserButton.Dropped;
            KneelPower = 0f;
            if (mouse == null || !Application.isFocused) return;
            if (PauseMenu.IsOpen)
            {
                chargeAt = -1f;
                return;
            }
            if (PracticeRoom.IsOpen)
            {
                // 인벤토리를 보는 동안에는 그 자리에 서 있는다.
                Aim = transform.position;
                chargeAt = -1f;
                return;
            }
            var pointed = TestArena.ScreenToWorld(mouse.position.ReadValue());
            // 주정뱅이는 좌우가 반대로 움직인다. 위아래는 그대로다.
            if (Stats.Drunk) pointed.x = 2f * transform.position.x - pointed.x;
            Aim = TestArena.ClampToArena(pointed);

            if (IsReviving)
            {
                chargeAt = -1f;
                return;
            }

            var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            LaserInput = mouse.rightButton.isPressed ? LaserButton.Held : LaserButton.Released;
            // 에네르기파를 모으는 동안에는 돌진하지 못한다. 맞고 떠 있을 때는 돌아올 수 있게 돌진을 막지 않는다.
            if (LaserCharge > 0f && (Grounded || Stats.Wings))
            {
                chargeAt = -1f;
                return;
            }
            if (Stats.Kneel == 0)
            {
                if (mouse.leftButton.wasPressedThisFrame && !overUi) RequestDash(Aim);
                return;
            }

            // 누르는 동안 힘을 모았다가 떼면 돌진한다.
            if (mouse.leftButton.wasPressedThisFrame && !overUi) chargeAt = Time.time;
            if (chargeAt < 0f) return;
            var charge = Mathf.Clamp01((Time.time - chargeAt) / TestArena.ChargeSeconds);
            if (mouse.leftButton.isPressed)
            {
                KneelPower = Mathf.Max(0.01f, charge);
                return;
            }
            chargeAt = -1f;
            RequestDash(Aim, charge);
        }

        /// <summary>에네르기파가 나갈 방향(월드). 남의 곤충은 조준한 곳을 모르므로 바라보는 쪽을 쓴다.</summary>
        internal Vector2 LaserWay
        {
            get
            {
                var way = Aim - (Vector2)transform.position;
                if (IsMine && !Stats.Spinning && way.sqrMagnitude > 0.01f) return way.normalized;
                return new Vector2(Face * Mathf.Cos(Rot), -Mathf.Sin(Rot));
            }
        }

        /// <summary>해당 위치로 돌진한다. 주인만 부른다. charge는 모은 힘(0~1).</summary>
        public void RequestDash(Vector2 target, float charge = 0f)
        {
            if (IsServer)
            {
                PendingDash = TestArena.ToPixel(target);
                PendingCharge = charge;
                return;
            }
            dashNumber++;
            dashTarget = target;
            dashCharge = (byte)Mathf.RoundToInt(charge * 100f);
            dashQueued = true;
        }

        // ---------- 방장 ----------

        /// <summary>방장이 한 단계 계산할 때마다 부른다. 손님의 시계도 같이 흐른 것으로 본다.</summary>
        internal void AdvanceInputTime(float dt)
        {
            if (inputTime > 0f) inputTime += dt;
        }

        internal void SendState(float time, float paused) => StateRpc(new BugState
        {
            Time = time, InputTime = inputTime, Paused = paused, X = X, Y = Y, Vx = Vx, Vy = Vy, Rot = Rot,
            Dash = Dash, DashCooldown = DashCooldown, AirCooldown = AirCooldown, Stagger = Stagger, Hop = Hop, ShockTimer = ShockTimer, WeakTimer = WeakTimer, Dashes = Dashes, BoostTimer = BoostTimer, ReviveTimer = ReviveTimer, LaserCharge = LaserCharge, LaserWait = LaserWait,
            AirDashes = (byte)Mathf.Max(0, AirDashes), DashSeen = dashSeen, FacingRight = Face > 0, Grounded = Grounded, KneelPower = (byte)Mathf.CeilToInt(KneelPower * 100f),
        });

        // 유실돼도 다음 것이 바로 오므로 다시 보내지 않는다. 돌진은 번호를 매겨 매번 같이 보낸다.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        private void InputRpc(float time, Vector2 aim, byte dash, Vector2 target, byte charge, LaserButton laser, byte kneel)
        {
            if (time <= lastInput || !IsFinite(aim) || !IsFinite(target) || !float.IsFinite(time)) return;
            lastInput = time;
            Aim = TestArena.ClampToArena(aim);
            LaserInput = laser;
            KneelPower = Mathf.Clamp01(kneel / 100f);
            if (dash != dashSeen)
            {
                dashSeen = dash;
                PendingDash = TestArena.ToPixel(target);
                PendingCharge = Mathf.Clamp01(charge / 100f);
            }
            // 도착 간격의 흔들림은 천천히 따라가고, 크게 어긋났을 때만 바로 맞춘다.
            // 타격 멈춤 때는 손님도 곧 같은 만큼 멈추므로 어긋난 것이 아니다. 여기서 맞추면 손님의 곤충이 앞서갔다가 끌려온다.
            if (TestArena.Instance.IsPauseEchoing && Mathf.Abs(time - inputTime) < PauseTolerance) return;
            inputTime = Mathf.Abs(time - inputTime) > 0.06f ? time : inputTime + (time - inputTime) * 0.15f;
        }

        private static bool IsFinite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);

        // ---------- 손님 ----------

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void StateRpc(BugState state)
        {
            if (state.Time <= lastState) return;
            lastState = state.Time;
            states.Add(state);
            if (states.Count > 60) states.RemoveAt(0);

            // 가장 빨리 도착한 것을 기준으로 방장과의 시각 차이를 잡는다.
            var sample = state.Time - Time.unscaledTime;
            if (!hasOffset || Mathf.Abs(sample - timeOffset) > 0.4f) timeOffset = sample;
            else timeOffset += (sample - timeOffset) * (sample > timeOffset ? 0.25f : 0.02f);
            hasOffset = true;
            hostPaused = state.Paused;

            if (predicting && state.InputTime > 0f) Reconcile(state);
        }

        /// <summary>내 곤충을 미리 움직인다. 매 프레임 한 번 부른다.</summary>
        internal void Predict(TestArena arena, bool fighting)
        {
            // 방장의 첫 상태가 오기 전에 시작하면, 방장이 경기 내내 멈춘 시간의 합을 이번에 멈춘 것으로 알고 그만큼 굳어 버린다.
            if (!hasOffset) return;
            if (!predicting)
            {
                // 지금 보이는 자리에서 이어서 시작한다.
                if (states.Count > 0) Load(states[states.Count - 1]);
                viewOffset = (Vector2)transform.position - TestArena.ToWorld(X, Y);
                OldX = X;
                OldY = Y;
                commands.Clear();
                myPaused = hostPaused;
                predicting = true;
            }

            // 방장이 멈춘 만큼 나도 멈춘다. 그래야 타격 멈춤이 똑같이 느껴지고, 앞서갔다가 끌려오지 않는다.
            if (hostPaused - myPaused > MaxPause) myPaused = hostPaused;
            var dt = Mathf.Min(0.05f, Time.deltaTime);
            var pause = Mathf.Clamp(hostPaused - myPaused, 0f, dt);
            myPaused += pause;
            stepIn += dt - pause;
            while (stepIn >= TestArena.Step)
            {
                stepIn -= TestArena.Step;
                clock += TestArena.Step;
                OldX = X;
                OldY = Y;
                var command = new Command { Time = clock, Aim = Aim, DashTarget = dashTarget, HasDash = dashQueued, DashNumber = dashNumber, DashCharge = dashCharge, Laser = LaserInput };
                dashQueued = false;
                commands.Add(command);
                if (commands.Count > 180) commands.RemoveAt(0);
                Apply(command);
                arena.Move(this, fighting, TestArena.Step);
            }

            sendIn -= Time.unscaledDeltaTime;
            if (sendIn <= 0f && clock > 0f)
            {
                sendIn = Mathf.Max(0f, sendIn + SendInterval);
                InputRpc(clock, Aim, dashNumber, dashTarget, dashCharge, LaserInput, (byte)Mathf.CeilToInt(KneelPower * 100f));
            }
            Show(Vector2.Lerp(TestArena.ToWorld(OldX, OldY), TestArena.ToWorld(X, Y), stepIn / TestArena.Step));
        }

        private void Apply(Command command)
        {
            Aim = command.Aim;
            LaserInput = command.Laser;
            if (!command.HasDash) return;
            PendingDash = TestArena.ToPixel(command.DashTarget);
            PendingCharge = command.DashCharge / 100f;
        }

        // 방장의 결과를 받아들이고, 방장이 아직 모르는 내 입력만 다시 계산한다.
        private void Reconcile(BugState state)
        {
            float beforeX = X, beforeY = Y;
            var aim = Aim;
            var laser = LaserInput;
            Load(state);
            commands.RemoveAll(c => c.Time <= state.InputTime && !(c.HasDash && (sbyte)(c.DashNumber - state.DashSeen) > 0));

            silent = true;
            var arena = TestArena.Instance;
            var fighting = MatchManager.Instance.Phase == MatchPhase.Fight;
            foreach (var command in commands)
            {
                Apply(command);
                // 방장에게 늦게 도착할 돌진은 바로 다음 단계에서 쓴다.
                if (command.Time > state.InputTime) arena.Move(this, fighting, TestArena.Step);
            }
            silent = false;
            PendingDash = null;
            Aim = aim;
            LaserInput = laser;

            // 어긋난 만큼은 순간이동하지 않고 짧은 시간에 걸쳐 메운다.
            OldX += X - beforeX;
            OldY += Y - beforeY;
            viewOffset += TestArena.ToWorld(beforeX, beforeY) - TestArena.ToWorld(X, Y);
            if (viewOffset.magnitude > 6f) viewOffset = Vector2.zero;
        }

        private void Load(BugState s)
        {
            X = s.X; Y = s.Y; Vx = s.Vx; Vy = s.Vy; Rot = s.Rot;
            Dash = s.Dash; DashCooldown = s.DashCooldown; AirCooldown = s.AirCooldown; Stagger = s.Stagger; Hop = s.Hop; ShockTimer = s.ShockTimer; WeakTimer = s.WeakTimer; Dashes = s.Dashes; BoostTimer = s.BoostTimer; ReviveTimer = s.ReviveTimer; LaserCharge = s.LaserCharge; LaserWait = s.LaserWait;
            AirDashes = s.AirDashes; Face = s.FacingRight ? 1 : -1; Grounded = s.Grounded;
        }

        /// <summary>방장이 보내 준 위치를 부드럽게 이어서 보여 준다. 남의 곤충과, 전투가 끝난 내 곤충에 쓴다.</summary>
        internal void Follow()
        {
            if (states.Count == 0) return;
            var time = Time.unscaledTime + timeOffset - ViewDelay;
            while (states.Count >= 2 && states[1].Time <= time) states.RemoveAt(0);

            var a = states[0];
            var at = new Vector2(a.X, a.Y);
            ReviveTimer = a.ReviveTimer;
            ShockTimer = a.ShockTimer;
            WeakTimer = a.WeakTimer;
            LaserCharge = a.LaserCharge;
            LaserWait = a.LaserWait;
            KneelPower = a.KneelPower / 100f;
            if (states.Count >= 2)
            {
                var b = states[1];
                // 떨어진 곳에서 되살아날 곳으로 옮겨지는 모습은 보이지 않게 한다.
                ReviveTimer = Mathf.Max(ReviveTimer, b.ReviveTimer);
                at = Vector2.Lerp(at, new Vector2(b.X, b.Y), Mathf.InverseLerp(a.Time, b.Time, time));
            }
            else
            {
                at += new Vector2(a.Vx, a.Vy) * Mathf.Clamp(time - a.Time, 0f, MaxExtrapolation);
            }
            Rot = a.Rot;
            Face = a.FacingRight ? 1 : -1;
            Grounded = a.Grounded;

            var world = TestArena.ToWorld(at.x, at.y);
            if (predicting)
            {
                predicting = false;
                viewOffset = (Vector2)transform.position - world;
            }
            Show(world);
        }

        private void Show(Vector2 world)
        {
            viewOffset *= Mathf.Exp(-11f * Time.deltaTime);
            transform.position = world + viewOffset;
        }

        // ---------- 연출 ----------

        /// <summary>연출을 모든 화면에서 재생한다. 손님이 미리 계산하는 중이면 내 화면에만 바로 보여 준다.</summary>
        internal void Emit(TestEffect effect, Vector2 position, float value, Vector2 direction = default, int by = -1)
        {
            if (IsServer) EffectRpc(effect, position, value, direction, (sbyte)by);
            else if (!silent) PlayEffect(effect, position, value, direction, by);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void EffectRpc(TestEffect effect, Vector2 position, float value, Vector2 direction, sbyte by)
        {
            // 내 움직임의 연출은 미리 보여 줬다.
            if (IsOwner && !IsServer && (effect == TestEffect.Dash || effect == TestEffect.Jump || effect == TestEffect.Land || effect == TestEffect.Bounce)) return;
            PlayEffect(effect, position, value, direction, by);
        }

        private void PlayEffect(TestEffect effect, Vector2 position, float value, Vector2 direction, int by)
        {
            switch (effect)
            {
                case TestEffect.Dash:
                    thrustUntil = Time.time + 0.2f;
                    // 힘을 모아서 돌진하면 잔상이 불꽃색이 된다.
                    hotDash = value > 0.2f;
                    visual.Squash(-0.28f);
                    visual.PlayDash();
                    break;
                case TestEffect.Jump:
                    visual.Squash(-0.2f);
                    visual.PlayJump();
                    break;
                case TestEffect.Land:
                case TestEffect.Bounce:
                    visual.Squash(0.28f);
                    break;
                case TestEffect.Finish:
                case TestEffect.Doom:
                    IsDoomed = true;
                    IsFinished = effect == TestEffect.Finish;
                    launchedUntil = Time.time + (effect == TestEffect.Finish ? FinishScene.Seconds : 0f) + 0.5f;
                    thrustUntil = 0f;
                    break;
                case TestEffect.Dodge:
                    visual.SpawnGhost(new Color(0.55f, 0.9f, 0.5f), 0.3f);
                    break;
                case TestEffect.Hit:
                    visual.Flash();
                    if (direction.sqrMagnitude < 0.01f) break;
                    visual.Squash(0.4f);
                    visual.Tumble(direction);
                    launchedUntil = Time.time + 0.7f;
                    thrustUntil = 0f;
                    break;
            }
            if (TestEffects.Instance != null) TestEffects.Instance.Play(effect, position, value, direction, Slot, IsMine, by);
        }
    }
}
