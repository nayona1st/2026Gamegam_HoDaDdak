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
        [Tooltip("둘이 멀어졌을 때 최대로 물러나는 정도.")]
        [SerializeField] private float farthestSize = 8.2f;
        [Tooltip("두 곤충 바깥으로 남겨 둘 여백.")]
        [SerializeField] private float margin = 2.6f;
        [Tooltip("0이면 섬에 고정, 1이면 곤충을 그대로 따라간다. 크면 조준이 흔들린다.")]
        [SerializeField, Range(0f, 1f)] private float follow = 0.9f;
        [SerializeField] private float smoothTime = 0.28f;

        [Header("연출")]
        [SerializeField] private float introSize = 2.6f;
        [SerializeField] private float winnerSize = 3.2f;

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
        private float focusUntil, focusSize;
        private readonly List<Vector2> alive = new List<Vector2>();

        internal SpriteRenderer Background => background;
        /// <summary>흔들림과 순간 확대를 뺀, 지금 보는 높이의 절반.</summary>
        internal float ViewSize => size;
        /// <summary>멀리 있는 것을 놓을 자리. 1이면 화면에 붙어 있고, 0이면 맵에 고정된다.</summary>
        internal Vector2 View(float depth) => home + (position - home) * depth;

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            position = home = transform.position;
            size = homeSize = cam.orthographicSize;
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
        }

        private void LateUpdate()
        {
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
                    else alive.Add(bug.transform.position);
                }
                if (mine != null) alive.Add(mine.transform.position);
            }
            if (match != null && match.IsSpawned && alive.Count > 0)
            {
                switch (match.Phase)
                {
                    case MatchPhase.Countdown:
                        // 3초 중 앞의 2초 동안 한 명씩 비추고, 마지막 1초에 전체로 빠진다.
                        var left = match.PhaseTimeLeft;
                        if (left > 1.1f)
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
                        Frame(out target, out targetSize);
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
                smooth = 0.09f;
            }

            position = Vector2.SmoothDamp(position, target, ref velocity, smooth);
            size = Mathf.SmoothDamp(size, targetSize, ref sizeVelocity, smooth);
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 4f);

            var dt = Mathf.Min(Time.deltaTime, 0.03f);
            kickVelocity += (-260f * kick - 20f * kickVelocity) * dt;
            kick += kickVelocity * dt;
            rollVelocity += (-240f * roll - 18f * rollVelocity) * dt;
            roll = Mathf.Clamp(roll + rollVelocity * dt, -4f, 4f);
            transform.rotation = Quaternion.Euler(0f, 0f, roll);

            var shake = TestEffects.Instance != null ? TestEffects.Instance.ShakeOffset : Vector2.zero;
            cam.orthographicSize = size * (1f - 0.12f * punch);
            transform.position = new Vector3(position.x + kick.x + shake.x, position.y + kick.y + shake.y, transform.position.z);

            // 배경은 카메라를 조금 덜 따라가고, 확대할 때도 덜 커진다.
            var place = View(backgroundDepth);
            background.transform.position = new Vector3(place.x, place.y, 0f);
            var extents = background.sprite.bounds.extents;
            // 화면이 그림보다 옆으로 넓으면 그만큼 더 키운다.
            var widen = Mathf.Max(1f, cam.aspect / (extents.x / extents.y));
            background.transform.localScale = Vector3.one * (backgroundHalfHeight * widen * Mathf.Lerp(0.25f, 1f, size / farthestSize) / extents.y);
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
            wanted = Mathf.Clamp(Mathf.Max(x / aspect, y), closestSize, farthestSize);
        }
    }
}
