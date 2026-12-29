using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 전투 카메라. 시작할 때 두 곤충을 차례로 비추고, 싸우는 동안 둘을 함께 담으며,
    /// 세게 맞거나 판이 끝나면 확대한다. 각자의 화면에서만 움직인다.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(Camera))]
    public class TestCamera : MonoBehaviour
    {
        public static TestCamera Instance { get; private set; }

        [Header("전투 중")]
        [Tooltip("작을수록 가까이 본다.")]
        [SerializeField] private float closestSize = 4.6f;
        [Tooltip("모두 섬 근처에 있을 때 최대로 물러나는 정도. 배경의 크기도 여기에 맞춘다.")]
        [SerializeField] private float farthestSize = 8.2f;
        [Tooltip("섬 밖으로 날아간 곤충을 담으려고 최대로 물러나는 정도.")]
        [SerializeField] private float returnSize = 11f;
        [Tooltip("모두 화면 밖으로 나갔을 때, 맵과 곤충을 함께 담으려고 최대로 물러나는 정도. 키우면 PixelEffects의 ViewHeight도 키워야 한다.")]
        [SerializeField] private float wideSize = 18f;
        [Tooltip("두 곤충 바깥으로 남겨 둘 여백.")]
        [SerializeField] private float margin = 2.6f;
        [Tooltip("0이면 섬에 고정, 1이면 곤충을 그대로 따라간다. 크면 조준이 흔들린다.")]
        [SerializeField, Range(0f, 1f)] private float follow = 0.9f;
        [SerializeField] private float smoothTime = 0.28f;

        [Header("연출")]
        [SerializeField] private float introSize = 2.6f;
        [SerializeField] private float winnerSize = 3.2f;

        [Header("메인 메뉴")]
        [Tooltip("메뉴가 맵보다 얼마나 위에 있는지. 너무 크면 배경 그림의 끝이 보인다.")]
        [SerializeField] private float menuHeight = 22f;
        [SerializeField] private float dropSeconds = 1.25f;
        [SerializeField] private float riseSeconds = 0.8f;

        [Header("배경 숲")]
        [SerializeField] private SpriteRenderer background;
        [Tooltip("1에 가까울수록 멀리 있는 것처럼 천천히 움직인다.")]
        [SerializeField, Range(0.85f, 1f)] private float backgroundDepth = 0.9f;
        [Tooltip("가장 멀리서 볼 때 배경 높이의 절반. 화면이 흔들리거나 기울어도 끝이 보이지 않을 만큼 커야 한다.")]
        [SerializeField] private float backgroundHalfHeight = 11.4f;

        private Camera cam;
        private Vector2 home, position, velocity;
        private float homeSize, size, sizeVelocity;
        private float punch;
        private Vector2 kick, kickVelocity;
        private float roll, rollVelocity;
        private Vector2 focusPoint;
        private float focusUntil, focusSize, focusSmooth;
        private float tilt, tiltGoal, tiltUntil;
        private Vector2 lingerPoint;
        private float lingerUntil;
        private readonly List<Vector2> alive = new List<Vector2>();
        // 모두 화면 밖에 있어서 맵 전체를 담고 있는지
        private bool wide;

        // 메뉴와 맵 사이를 오가는 이동. 1이면 다 간 것이다.
        private bool inMenu = true, landed = true;
        private float travel = 1f;
        private Vector2 travelFrom;
        private float travelFromSize;
        private MenuDrop drop;

        private Vector2 MenuPoint => home + Vector2.up * menuHeight;

        /// <summary>맵에 와 있는지. 메뉴에 있거나 오가는 중이면 false.</summary>
        public static bool AtArena => Instance == null || !Instance.inMenu && Instance.travel >= 1f;
        /// <summary>메뉴에 멈춰 있는지.</summary>
        internal bool AtMenu => inMenu && travel >= 1f;
        /// <summary>메뉴 자리에서 얼마나 내려왔는지(화면 높이의 배수). 메뉴의 제목과 버튼을 그만큼 위로 올린다.</summary>
        internal float MenuScroll => (MenuPoint.y - position.y) / (size * 2f);

        internal SpriteRenderer Background => background;
        /// <summary>흔들림과 순간 확대를 뺀, 지금 보는 높이의 절반.</summary>
        internal float ViewSize => size;
        /// <summary>멀리 있는 것을 놓을 자리. 1이면 화면에 붙어 있고, 0이면 맵에 고정된다.</summary>
        internal Vector2 View(float depth) => home + (position - home) * depth;

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            home = transform.position;
            position = MenuPoint;
            size = homeSize = cam.orthographicSize;
        }

        private void Start() => drop = MenuDrop.Create(MenuPoint, home, homeSize);

        /// <summary>메뉴로 올라가거나 맵으로 내려간다. 이미 그쪽이면 아무 일도 하지 않는다.</summary>
        public void GoTo(bool menu)
        {
            if (menu == inMenu) return;
            inMenu = menu;
            travel = 0f;
            travelFrom = position;
            travelFromSize = size;
            focusUntil = lingerUntil = 0f;
            landed = menu;
            if (!menu && TestEffects.Instance != null) TestEffects.Instance.StartDrop();
        }

        // 방을 만드는 순간에는 화면이 잠깐 멈출 수 있어서, 한 번에 많이 건너뛰지 않게 시간을 끊어서 흘린다.
        private void Travel()
        {
            var before = position.y;
            var dt = Mathf.Min(Time.deltaTime, 0.034f);
            travel = Mathf.Min(1f, travel + dt / (inMenu ? riseSeconds : dropSeconds));
            position = Vector2.LerpUnclamped(travelFrom, inMenu ? MenuPoint : home, inMenu ? Mathf.SmoothStep(0f, 1f, travel) : DropCurve(travel));
            size = Mathf.Lerp(travelFromSize, homeSize, Mathf.SmoothStep(0f, 1f, travel));
            velocity = Vector2.zero;
            sizeVelocity = 0f;
            drop.Show(!AtArena, dt > 0f ? Mathf.Abs(position.y - before) / dt : 0f);

            if (landed || travel < DropLanding) return;
            landed = true;
            if (TestEffects.Instance != null) TestEffects.Instance.LandDrop(TestArena.Instance.GroundY);
        }

        private const float DropWindUp = 0.16f, DropLanding = 0.8f;

        // 살짝 올라갔다가 쓩 떨어지고, 바닥에서 조금 더 내려갔다가 제자리로 온다.
        private static float DropCurve(float t)
        {
            if (t < DropWindUp) return -0.022f * Mathf.Sin(t / DropWindUp * Mathf.PI * 0.5f);
            if (t < DropLanding)
            {
                var u = (t - DropWindUp) / (DropLanding - DropWindUp);
                // 뒤로 갈수록 빨라지다가 마지막에만 줄인다.
                var fall = u * u * (3f - 2f * u);
                return Mathf.Lerp(-0.022f, 1f, Mathf.Lerp(fall, u * u * u, 0.35f));
            }
            var after = (t - DropLanding) / (1f - DropLanding);
            return 1f + 0.03f * Mathf.Sin(after * Mathf.PI) * (1f - after);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>세게 맞았을 때 순간적으로 당겨 본다. 0~1.</summary>
        public void Punch(float strength) => punch = Mathf.Max(punch, Mathf.Clamp01(strength));

        /// <summary>맞은 방향으로 카메라가 밀렸다가 돌아온다. 살짝 기울기도 한다.</summary>
        public void Kick(Vector2 direction, float strength)
        {
            kickVelocity += direction * (strength * 13f);
            rollVelocity += -Mathf.Sign(direction.x) * strength * 42f;
        }

        /// <summary>잠깐 한 곳을 확대해서 비춘다.</summary>
        public void Focus(Vector2 point, float seconds, float viewSize)
        {
            focusPoint = point;
            focusUntil = Time.time + seconds;
            focusSize = viewSize;
            focusSmooth = 0.09f;
        }

        /// <summary>판을 끝내는 한 방에 바싹 다가가면서 화면을 기울인다.</summary>
        public void Finish(Vector2 point, float seconds, float viewSize, float roll)
        {
            Focus(point, seconds, viewSize);
            focusSmooth = 0.045f;
            tiltGoal = roll;
            tiltUntil = Time.time + seconds;
        }

        /// <summary>누가 떨어진 화면 가장자리를 잠깐 더 담는다. 맵에 고정된 추락 이펙트가 확대에 밀려 바로 사라지지 않게 한다.</summary>
        public void Linger(Vector2 edge, Vector2 inward, float seconds)
        {
            // 여백만큼 안쪽에 있던 것으로 쳐야 화면이 더 물러나지 않는다.
            lingerPoint = edge + inward * margin;
            lingerUntil = Time.time + seconds;
        }

        private void LateUpdate()
        {
            if (inMenu || travel < 1f)
            {
                Travel();
                Place();
                return;
            }

            var target = home;
            var targetSize = homeSize;
            var smooth = smoothTime;

            var match = MatchManager.Instance;
            alive.Clear();
            if (match != null && match.IsSpawned)
            {
                // 내 곤충은 맨 뒤에 넣는다. 시작할 때 마지막으로 비춰야 어디 있는지 기억에 남는다.
                TestBug mine = null;
                foreach (var bug in TestBug.BySlot)
                {
                    if (bug == null || !bug.IsSpawned || !bug.Health.IsAlive && match.Phase != MatchPhase.Countdown) continue;
                    if (bug.IsMine) mine = bug;
                    else alive.Add(Near(bug));
                }
                if (mine != null) alive.Add(Near(mine));
            }
            if (match != null && match.IsSpawned && alive.Count > 0)
            {
                if (Time.time < lingerUntil && match.Phase != MatchPhase.Countdown) alive.Add(lingerPoint);
                switch (match.Phase)
                {
                    case MatchPhase.Countdown:
                        // 3초 중 앞의 2초 동안 한 명씩 비추고, 마지막 1초에 전체로 빠진다.
                        var left = match.PhaseTimeLeft;
                        // 동맹 연출에서 이미 비췄으면 바로 전체를 보여 준다.
                        if (left > 1.1f && !match.HasAllyScene)
                        {
                            var turn = Mathf.Clamp((int)((3f - left) / 1.9f * alive.Count), 0, alive.Count - 1);
                            target = alive[turn] + Vector2.up * 0.3f;
                            targetSize = introSize;
                            smooth = alive.Count > 2 ? 0.12f : 0.2f;
                        }
                        else
                        {
                            Frame(out target, out targetSize);
                        }
                        break;
                    case MatchPhase.Fight:
                        AddEdges();
                        if (PracticeRoom.TryGetChest(out var chest)) alive.Add(chest);
                        Frame(out target, out targetSize);
                        wide = IsNobodyIn(target, targetSize);
                        if (wide) FrameAll(out target, out targetSize);
                        break;
                    case MatchPhase.RoundEnd:
                        Frame(out target, out targetSize);
                        target += Vector2.up * 0.4f;
                        targetSize = alive.Count == 1 ? winnerSize : targetSize;
                        smooth = 0.4f;
                        break;
                }
            }

            if (Time.time < focusUntil)
            {
                target = focusPoint;
                targetSize = focusSize;
                smooth = focusSmooth;
            }

            position = Vector2.SmoothDamp(position, target, ref velocity, smooth);
            size = Mathf.SmoothDamp(size, targetSize, ref sizeVelocity, smooth);
            Place();
        }

        // 적당히 날아간 곤충은 화면을 넓혀서 담고, 더 멀리 가면 거기서 멈춰 기다린다. 화면 밖에 있으면 EdgeArrows가 알려 준다.
        // 돌아올 수 없이 날아간 곤충은 기다리지 않는다.
        private static Vector2 Near(TestBug bug)
        {
            var area = TestArena.Instance.ViewArea(!bug.IsDoomed);
            Vector2 at = bug.transform.position;
            return new Vector2(Mathf.Clamp(at.x, area.xMin, area.xMax), Mathf.Clamp(at.y, area.yMin, area.yMax));
        }

        // 섬 밖에 있는 사람이 어디로 돌아가야 하는지 보이게 가까운 섬 끝도 함께 담는다.
        private void AddEdges()
        {
            foreach (var bug in TestBug.BySlot)
                if (bug != null && bug.IsSpawned && bug.Health.IsAlive && !bug.IsDoomed && TestArena.Instance.TryGetNearEdge(bug.transform.position, out var edge)) alive.Add(edge);
        }

        // 정해진 자리와 크기에 흔들림을 더해서 카메라와 배경을 놓는다.
        private void Place()
        {
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 4f);

            var dt = Mathf.Min(Time.deltaTime, 0.03f);
            kickVelocity += (-260f * kick - 20f * kickVelocity) * dt;
            kick += kickVelocity * dt;
            rollVelocity += (-240f * roll - 18f * rollVelocity) * dt;
            roll = Mathf.Clamp(roll + rollVelocity * dt, -4f, 4f);
            tilt = Mathf.Lerp(tilt, Time.time < tiltUntil ? tiltGoal : 0f, 1f - Mathf.Exp(-16f * dt));
            transform.rotation = Quaternion.Euler(0f, 0f, roll + tilt);

            var shake = TestEffects.Instance != null ? TestEffects.Instance.ShakeOffset : Vector2.zero;
            cam.orthographicSize = size * (1f - 0.12f * punch);
            transform.position = new Vector3(position.x + kick.x + shake.x, position.y + kick.y + shake.y, transform.position.z);

            // 배경은 카메라를 조금 덜 따라가고, 확대할 때도 덜 커진다.
            var place = View(backgroundDepth);
            background.transform.position = new Vector3(place.x, place.y, 0f);
            var extents = background.sprite.bounds.extents;
            // 화면이 그림보다 옆으로 넓으면 그만큼 더 키운다.
            var widen = Mathf.Max(1f, cam.aspect / (extents.x / extents.y));
            background.transform.localScale = Vector3.one * (backgroundHalfHeight * widen * Mathf.LerpUnclamped(0.25f, 1f, size / farthestSize) / extents.y);
        }

        // 살아 있는 곤충이 모두 화면 안에 들어오는 위치와 크기를 구한다.
        private void Frame(out Vector2 center, out float wanted)
        {
            Vector2 min = alive[0], max = alive[0];
            foreach (var point in alive)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            center = Vector2.Lerp(home, (min + max) / 2f, follow);
            var aspect = Mathf.Max(0.1f, cam.aspect);
            var x = Mathf.Max(max.x - center.x, center.x - min.x) + margin;
            var y = Mathf.Max(max.y - center.y, center.y - min.y) + margin;
            wanted = Mathf.Clamp(Mathf.Max(x / aspect, y), closestSize, returnSize);
        }

        // 맵 어딘가에 살아 있는지. 되살아나기를 기다리는 곤충은 아직 없는 것으로 친다.
        private static bool IsHere(TestBug bug) => bug != null && bug.IsSpawned && bug.Health.IsAlive && !bug.IsReviving;

        // 평소처럼 담으면 살아 있는 곤충이 한 마리도 보이지 않는지. 돌아올 수 없이 날아간 곤충만 남았으면 따라가지 않는다.
        private bool IsNobodyIn(Vector2 center, float half)
        {
            // 경계에서 화면이 왔다 갔다 하지 않게, 물러나 있는 동안에는 조금 더 안쪽까지 들어와야 돌아온다.
            half += wide ? -1.5f : 0.4f;
            var anyone = false;
            foreach (var bug in TestBug.BySlot)
            {
                if (!IsHere(bug)) continue;
                var gap = (Vector2)bug.transform.position - center;
                if (Mathf.Abs(gap.x) < half * cam.aspect && Mathf.Abs(gap.y) < half) return false;
                anyone |= !bug.IsDoomed;
            }
            return anyone;
        }

        // 맵 전체와, 돌아올 수 있는 곤충을 모두 한 화면에 담는다.
        private void FrameAll(out Vector2 center, out float wanted)
        {
            var area = TestArena.Instance.StageArea;
            Vector2 min = area.min, max = area.max;
            foreach (var bug in TestBug.BySlot)
            {
                if (!IsHere(bug) || bug.IsDoomed) continue;
                min = Vector2.Min(min, bug.transform.position);
                max = Vector2.Max(max, bug.transform.position);
            }
            center = (min + max) / 2f;
            var half = (max - min) / 2f + Vector2.one * margin;
            wanted = Mathf.Clamp(Mathf.Max(half.x / Mathf.Max(0.1f, cam.aspect), half.y), closestSize, wideSize);
        }
    }
}
