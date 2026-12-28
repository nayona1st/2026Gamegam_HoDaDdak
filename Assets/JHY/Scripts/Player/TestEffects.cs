using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    public enum TestEffect : byte { Hit, Clash, Dash, KnockOut, Dodge, Shock, Weaken, Heal, Spray, Fall, Jump, Land, Shoot, Rero, Explode, Revive }

    /// <summary>타격, 돌진, 점프, KO, 승리 연출과 소리. 계산에는 영향을 주지 않고 각자의 화면에서만 재생된다.</summary>
    public class TestEffects : MonoBehaviour
    {
        private class Bit
        {
            public SpriteRenderer Sprite;
            public Vector2 Velocity, Scale, EndScale;
            public Color Color;
            public float Life, MaxLife, Gravity, Drag, Spin;
        }

        private class Shot { public Transform Body; public SpriteRenderer Sprite; public Vector2 Velocity; public float Life; public int Slot; }

        private const float ShotTrail = 0.4f;
        private const int SampleRate = 44100;
        private const int MaxBits = 800;

        private static readonly Color Yellow = new Color(1f, 0.87f, 0.24f);
        private static readonly Color Dust = new Color(0.95f, 0.9f, 0.8f, 0.85f);
        private static readonly Color[] Confetti =
        {
            new Color(1f, 0.55f, 0.2f), new Color(1f, 0.87f, 0.24f), new Color(0.5f, 0.85f, 0.4f), new Color(0.4f, 0.75f, 1f), new Color(0.8f, 0.5f, 1f),
        };

        public static TestEffects Instance { get; private set; }

        [Header("글자와 화면")]
        [SerializeField] private BattleText text;
        [SerializeField] private RectTransform cursor;
        [SerializeField] private Image cursorFill;
        [SerializeField] private GameObject suddenDeathNotice;
        [SerializeField] private Image flash;
        [Tooltip("위와 아래의 검은 띠.")]
        [SerializeField] private RectTransform[] letterbox = new RectTransform[2];

        [Header("입자 그림 (흰색)")]
        [SerializeField] private Sprite square;
        [SerializeField] private Sprite circle;
        [SerializeField] private Sprite ring;
        [SerializeField] private Sprite star;
        [SerializeField] private Sprite streak;

        [Header("소리 파일")]
        [Tooltip("'레로레로레로'로 맞혔을 때.")]
        [SerializeField] private AudioClip reroClip;

        [Header("부활")]
        [SerializeField] private ReviveScene reviveScene;

        private readonly List<Bit> bits = new List<Bit>();
        private readonly List<Shot> shots = new List<Shot>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private AudioSource audioSource;
        private Camera cam;
        private float shake, bars, confettiUntil, nextConfetti;
        private MatchPhase lastPhase;
        private int lastCount;

        /// <summary>카메라가 더할 흔들림.</summary>
        public Vector2 ShakeOffset => Random.insideUnitCircle * (shake * 0.5f / 55f);

        private void Awake()
        {
            Instance = this;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            cam = Camera.main;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var clip in clips.Values) Destroy(clip);
        }

        /// <param name="direction">날아가는 방향과 세기(초당 유닛). 없으면 0.</param>
        /// <param name="by">상대에게 이 일을 한 사람. 없으면 -1.</param>
        public void Play(TestEffect effect, Vector2 at, float value, Vector2 direction, int slot, bool mine, int by)
        {
            var camera = TestCamera.Instance;
            switch (effect)
            {
                case TestEffect.Hit:
                    PlayHit(at, value, direction, slot, by);
                    break;
                case TestEffect.Clash:
                    Add(star, at, Vector2.zero, 0.14f, 1.3f, 0.5f, Color.white, spin: 200f, order: 24);
                    Ring(at, 0.3f, 2.2f, 0.22f, Yellow);
                    for (var i = 0; i < 12; i++) Spark(at, Random.insideUnitCircle.normalized, Random.Range(5f, 13f), Yellow);
                    shake = Mathf.Max(shake, 4f);
                    Sound("clash", 1900f, 1100f, 0.1f, false, 0.16f);
                    break;
                case TestEffect.Dash:
                    Ring(at, 0.4f, 1.7f, 0.2f, new Color(1f, 1f, 1f, 0.7f));
                    for (var i = 0; i < 7; i++)
                    {
                        var back = -direction.normalized + Random.insideUnitCircle * 0.5f;
                        Puff(at + back * 0.3f, back * Random.Range(1.5f, 4f), Random.Range(0.25f, 0.45f), Dust);
                    }
                    Sound("dash", 260f, 700f, 0.12f, true, 0.05f);
                    break;
                case TestEffect.Jump:
                    for (var i = 0; i < 4; i++) Puff(at + Vector2.down * 0.45f, new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(0f, 0.8f)), Random.Range(0.14f, 0.26f), Dust);
                    if (mine) Sound("jump", 220f, 420f, 0.07f, false, 0.05f);
                    break;
                case TestEffect.Land:
                    for (var i = 0; i < 8; i++) Puff(at + Vector2.down * 0.45f, new Vector2((i % 2 == 0 ? 1f : -1f) * Random.Range(1.5f, 4.5f), Random.Range(0.1f, 1f)), Random.Range(0.18f, 0.36f), Dust);
                    if (mine) Sound("land", 130f, 60f, 0.08f, false, 0.1f);
                    break;
                case TestEffect.KnockOut:
                    BigFinish(at, slot, value > 0f);
                    // 여럿이 싸우는 중이면 남은 사람의 시야를 가리지 않도록 확대하지 않는다.
                    if (camera != null && value > 0f) camera.Focus(at, 0.75f, 3.4f);
                    Sound("ko", 160f, 30f, 0.7f, true, 0.2f);
                    break;
                case TestEffect.Fall:
                    PlayFall(at, slot);
                    break;
                case TestEffect.Dodge:
                    // 내가 피했거나, 내 공격이 빗나갔을 때만 글자로 알려 준다.
                    if (mine || by == MatchManager.Instance.LocalSlot) text.ShowOnce(slot, at + Vector2.up * 0.7f, "회피!", new Color(0.55f, 0.9f, 0.5f), 46);
                    Ring(at, 0.8f, 1.5f, 0.25f, new Color(0.55f, 0.9f, 0.5f));
                    Sound("dodge", 400f, 900f, 0.12f, false, 0.12f);
                    break;
                case TestEffect.Shock:
                    // 상태는 이름표 옆의 아이콘(MatchUI)으로 보여 준다.
                    for (var i = 0; i < 10; i++) Spark(at, Random.insideUnitCircle.normalized, Random.Range(3f, 8f), Yellow);
                    break;
                case TestEffect.Weaken:
                    Ring(at, 0.5f, 1.5f, 0.3f, new Color(0.6f, 0.85f, 0.95f));
                    break;
                case TestEffect.Heal:
                    if (mine && value >= 2f) text.ShowOnce(slot, at + Vector2.up * 0.9f, $"-{value:0.#}%", new Color(0.4f, 0.85f, 0.45f), 36);
                    for (var i = 0; i < 6; i++) Add(circle, at + Random.insideUnitCircle * 0.5f, Vector2.up * Random.Range(1f, 2.5f), 0.6f, 0.2f, 0f, new Color(0.5f, 0.95f, 0.5f), order: 21);
                    break;
                case TestEffect.Spray:
                    SprayMist(at, value);
                    Sound("spray", 3200f, 2400f, 0.09f, true, 0.02f);
                    break;
                case TestEffect.Shoot:
                    AddShot(at, direction, slot);
                    Sound("shoot", 1500f, 500f, 0.06f, true, 0.06f);
                    break;
                case TestEffect.Rero:
                    if (reroClip != null) audioSource.PlayOneShot(reroClip, 0.9f);
                    break;
                case TestEffect.Explode:
                    PlayExplosion(at, slot);
                    break;
                case TestEffect.Revive:
                    reviveScene.Play(slot, at, value);
                    Sound("rise", 60f, 210f, 0.9f, false, 0.4f);
                    break;
            }
        }

        /// <summary>'맹2쌤의 가호'로 곤충이 다시 나타나는 순간.</summary>
        public void Arrive(Vector2 at, int slot)
        {
            reviveScene.Arrive(slot);
            var purple = new Color(0.85f, 0.65f, 1f);
            text.Show(at + new Vector2(2.6f, 0.35f), "부활!", new Color(0.89f, 0.77f, 1f), 80);
            for (var i = 0; i < 3; i++) Ring(at, 0.8f, 5f + i * 3.5f, 0.55f + i * 0.12f, i == 0 ? Color.white : purple);
            for (var i = 0; i < 44; i++)
                Spark(at, Random.insideUnitCircle.normalized, Random.Range(6f, 20f), i % 3 == 0 ? Yellow : i % 3 == 1 ? Color.white : purple);
            for (var i = 0; i < 18; i++)
                Add(streak, at + new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(-0.5f, 1.5f)), Vector2.up * Random.Range(3f, 9f), Random.Range(0.4f, 0.9f), 1f, 0f,
                    purple, drag: 1.5f, order: 24, scaleX: 0.7f, scaleY: 0.25f, angle: 90f);
            Flash(new Color(0.94f, 0.84f, 1f, 0.5f));
            shake = Mathf.Max(shake, 9f);
            if (TestCamera.Instance != null) TestCamera.Instance.Punch(0.5f);
            Sound("revive", 420f, 1300f, 0.45f, false, 0.2f);
            Sound("boom", 95f, 32f, 0.28f, false, 0.25f);
        }

        private void PlayHit(Vector2 at, float damage, Vector2 direction, int slot, int by)
        {
            var strong = damage > 12f;
            text.Damage(slot, by, damage, at, direction.sqrMagnitude < 0.01f);

            // 방향이 없는 피해(분사, 자기 피해)는 가볍게 표시한다.
            var speed = direction.magnitude;
            if (speed < 0.1f)
            {
                for (var i = 0; i < 3; i++) Spark(at, Random.insideUnitCircle.normalized, 3f, PlayerColors.Get(slot));
                return;
            }

            var power = Mathf.Clamp01(speed / 15f);
            var forward = direction / speed;
            Add(star, at, Vector2.zero, 0.1f + 0.06f * power, 1.4f + 1.6f * power, 0.6f, Color.white, spin: 260f, order: 25);
            Add(circle, at, Vector2.zero, 0.12f, 0.9f + power, 0.2f, new Color(1f, 0.95f, 0.7f, 0.9f), order: 24);
            Ring(at, 0.4f, 2f + 2.6f * power, 0.28f, strong ? Yellow : Color.white);
            for (var i = 0; i < 8 + (int)(14 * power); i++)
                Spark(at, (forward + Random.insideUnitCircle * 0.8f).normalized, Random.Range(5f, 9f + 12f * power), i % 3 == 0 ? Color.white : i % 3 == 1 ? Yellow : PlayerColors.Get(slot));

            shake = Mathf.Max(shake, 4f + 8f * power);
            var camera = TestCamera.Instance;
            if (camera != null)
            {
                camera.Kick(forward, 0.25f + 0.75f * power);
                if (strong || power > 0.6f) camera.Punch(0.4f + 0.6f * power);
            }
            if (power > 0.75f) Flash(new Color(1f, 1f, 1f, 0.22f));
            Sound("hit", 200f, 55f, 0.11f, true, 0.08f + 0.05f * power);
            if (power > 0.5f) Sound("boom", 95f, 32f, 0.28f, false, 0.3f * power);
        }

        // 터진 곳은 화면 밖일 때가 많아서 가까운 화면 가장자리에서 터뜨린다.
        private void PlayExplosion(Vector2 at, int slot)
        {
            var view = cam.WorldToViewportPoint(at);
            Vector2 edge = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp(view.x, 0.1f, 0.9f), Mathf.Clamp(view.y, 0.2f, 0.85f), view.z));
            text.Show(edge + Vector2.up, "펑!!", new Color(1f, 0.5f, 0.2f), 110);
            Add(star, edge, Vector2.zero, 0.3f, 6f, 1f, new Color(1f, 0.75f, 0.3f), spin: 160f, order: 27);
            Ring(edge, 0.5f, 11f, 0.5f, new Color(1f, 0.5f, 0.2f));
            Ring(edge, 0.3f, 7f, 0.4f, Yellow);
            for (var i = 0; i < 44; i++) Spark(edge, Random.insideUnitCircle.normalized, Random.Range(8f, 26f), i % 2 == 0 ? PlayerColors.Get(slot) : Yellow);
            for (var i = 0; i < 16; i++) Puff(edge, Random.insideUnitCircle * 8f, Random.Range(0.6f, 1.3f), new Color(0.45f, 0.35f, 0.3f, 0.9f));
            shake = 24f;
            Sound("boom", 95f, 32f, 0.28f, false, 0.45f);
            Sound("ko", 160f, 30f, 0.7f, true, 0.2f);
        }

        private void PlayFall(Vector2 at, int slot)
        {
            // 떨어진 곳은 대개 화면 밖이므로 가장 가까운 화면 가장자리에 표시한다.
            var view = cam.WorldToViewportPoint(at);
            Vector2 edge = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp(view.x, 0.06f, 0.94f), Mathf.Clamp(view.y, 0.16f, 0.9f), view.z));
            Vector2 center = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.55f, view.z));
            var inward = (center - edge).normalized;

            text.Show(edge + inward * 1.2f, "추락!", Yellow, 96);
            // 떨어진 쪽에서 화면 안으로 빛기둥이 솟는다.
            for (var i = 0; i < 46; i++)
            {
                var direction = (inward + Random.insideUnitCircle * 0.28f).normalized;
                Add(streak, edge + Random.insideUnitCircle * 0.6f, direction * Random.Range(10f, 30f), Random.Range(0.3f, 0.75f), 1f, 0f,
                    i % 3 == 0 ? Color.white : i % 3 == 1 ? Yellow : PlayerColors.Get(slot), drag: 2.5f, order: 26, scaleX: Random.Range(1.2f, 2.6f), scaleY: 0.35f, angle: Angle(direction));
            }
            Ring(edge, 1f, 8f, 0.5f, PlayerColors.Get(slot));
            Ring(edge, 0.5f, 5f, 0.35f, Color.white);
            Flash(new Color(1f, 1f, 1f, 0.45f));
            shake = 20f;
            if (TestCamera.Instance != null) TestCamera.Instance.Kick(-inward, 1f);
            Sound("fall", 700f, 60f, 0.6f, false, 0.25f);
            Sound("boom", 95f, 32f, 0.28f, false, 0.35f);
        }

        private void BigFinish(Vector2 at, int slot, bool last)
        {
            Flash(new Color(1f, 1f, 1f, last ? 0.6f : 0.25f));
            shake = 20f;
            if (TestCamera.Instance != null) TestCamera.Instance.Punch(1f);
            Add(star, at, Vector2.zero, 0.35f, 5f, 1f, Color.white, spin: 120f, order: 25);
            Ring(at, 0.5f, 7f, 0.45f, Color.white);
            Ring(at, 0.3f, 4.5f, 0.6f, PlayerColors.Get(slot));
            for (var i = 0; i < 40; i++) Spark(at, Random.insideUnitCircle.normalized, Random.Range(6f, 22f), i % 2 == 0 ? PlayerColors.Get(slot) : Yellow);
            for (var i = 0; i < 12; i++) Puff(at, Random.insideUnitCircle * 5f, Random.Range(0.5f, 1f), Dust);
        }

        // ---------- 곤충이 직접 부르는 것 ----------

        /// <summary>돌진 잔상 한 장.</summary>
        public void Ghost(SpriteRenderer source, Color tint)
        {
            if (source.sprite == null) return;
            var bit = Add(source.sprite, source.transform.position, Vector2.zero, 0.24f, 1f, 1f, tint, order: source.sortingOrder - 20);
            if (bit == null) return;
            bit.Scale = bit.EndScale = source.transform.lossyScale;
            // 좌우로 뒤집힌 상태의 각도까지 그대로 옮긴다.
            bit.Sprite.transform.rotation = source.transform.rotation;
            bit.Sprite.transform.localScale = bit.Scale;
        }

        /// <summary>돌진의 힘을 모으는 동안 주변의 빛이 몸으로 모여든다.</summary>
        public void Charge(Vector2 at, float ratio)
        {
            var from = Random.insideUnitCircle.normalized * Random.Range(1f, 1.7f);
            var color = Color.Lerp(Color.white, ratio >= 1f ? new Color(1f, 0.55f, 0.15f) : Yellow, ratio);
            Add(streak, at + from, -from * 5f, 0.18f, 1f, 0.2f, color, order: 21, scaleX: 0.5f + ratio * 0.5f, scaleY: 0.25f, angle: Angle(from));
            if (ratio >= 1f) Ring(at, 0.9f, 1.3f, 0.12f, color);
        }

        // 탄의 그림. 판정은 방장이 하고, 여기서는 같은 속도로 날아가는 모습만 보여 준다.
        private void AddShot(Vector2 at, Vector2 velocity, int slot)
        {
            var body = new GameObject("Shot").AddComponent<SpriteRenderer>();
            body.transform.SetParent(transform, false);
            body.transform.position = at;
            body.transform.localScale = Vector3.one * 0.28f;
            body.sprite = circle;
            body.sortingOrder = 19;
            var trail = body.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = body.sharedMaterial;
            trail.time = ShotTrail;
            trail.startWidth = 0.2f;
            trail.endWidth = 0f;
            trail.startColor = Color.white;
            trail.endColor = new Color(1f, 1f, 1f, 0f);
            trail.sortingOrder = 18;
            shots.Add(new Shot { Body = body.transform, Sprite = body, Velocity = velocity, Life = 2f, Slot = slot });
        }

        private void UpdateShots(float dt)
        {
            var match = MatchManager.Instance;
            for (var i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                shot.Life = shot.Slot < match.PlayerCount ? shot.Life - dt : 0f;
                shot.Body.position += (Vector3)(shot.Velocity * dt);
                var stop = shot.Life <= 0f || TestArena.Instance.IsBlocked(shot.Body.position);
                for (var k = 0; k < TestBug.BySlot.Length && !stop; k++)
                {
                    var bug = TestBug.BySlot[k];
                    stop = bug != null && bug.IsSpawned && bug.Health.IsAlive && bug.Slot != shot.Slot && !match.SameTeam(bug.Slot, shot.Slot)
                        && Vector2.Distance(bug.transform.position, shot.Body.position) < 0.62f;
                }
                if (!stop) continue;
                shot.Sprite.enabled = false;
                Destroy(shot.Body.gameObject, ShotTrail);
                shots.RemoveAt(i);
            }
        }

        /// <summary>세게 날아가는 곤충의 꼬리 연기.</summary>
        public void LaunchTrail(Vector2 at, int slot)
        {
            Puff(at + Random.insideUnitCircle * 0.15f, Random.insideUnitCircle * 0.5f, Random.Range(0.35f, 0.6f), Dust);
            Add(circle, at, Vector2.zero, 0.3f, 0.45f, 0f, PlayerColors.Get(slot), order: 3);
        }

        // ---------- 입자 ----------

        private void Spark(Vector2 at, Vector2 direction, float speed, Color color) =>
            Add(streak, at, direction * speed, Random.Range(0.18f, 0.42f), 1f, 0f, color, gravity: 6f, drag: 3f, order: 23, scaleX: 0.3f + speed * 0.05f, scaleY: 0.3f, angle: Angle(direction));

        private void Puff(Vector2 at, Vector2 velocity, float size, Color color) =>
            Add(circle, at, velocity, Random.Range(0.25f, 0.5f), size * 0.6f, size * 1.4f, color, drag: 4f, order: 3);

        private void Ring(Vector2 at, float from, float to, float life, Color color) =>
            Add(ring, at, Vector2.zero, life, from, to, color, order: 22);

        private void SprayMist(Vector2 at, float angle)
        {
            for (var i = 0; i < 7; i++)
            {
                var direction = angle + Random.Range(-0.45f, 0.45f);
                Add(circle, at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.6f, new Vector2(Mathf.Cos(direction), Mathf.Sin(direction)) * Random.Range(9f, 14f),
                    0.36f, 0.25f, 0.9f, new Color(0.6f, 0.9f, 0.85f, 0.6f), drag: 1.5f, order: 20);
            }
        }

        private static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

        private Bit Add(Sprite sprite, Vector2 at, Vector2 velocity, float life, float size, float endSize, Color color,
            float gravity = 0f, float drag = 0f, float spin = 0f, int order = 20, float scaleX = 1f, float scaleY = 1f, float angle = 0f)
        {
            if (bits.Count >= MaxBits) return null;
            var item = pool.Count > 0 ? pool.Pop() : new GameObject("Effect").AddComponent<SpriteRenderer>();
            item.transform.SetParent(transform, false);
            item.gameObject.SetActive(true);
            item.sprite = sprite;
            item.color = color;
            item.sortingOrder = order;
            item.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, spin != 0f ? Random.Range(0f, 360f) : angle));
            var bit = new Bit
            {
                Sprite = item, Velocity = velocity, Life = life, MaxLife = life, Color = color, Gravity = gravity, Drag = drag, Spin = spin,
                Scale = new Vector2(scaleX, scaleY) * size, EndScale = new Vector2(scaleX, scaleY) * endSize,
            };
            item.transform.localScale = bit.Scale;
            bits.Add(bit);
            return bit;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            shake *= Mathf.Pow(0.88f, dt * 60f);
            if (shake < 0.05f) shake = 0f;

            UpdateBits(dt);
            UpdateShots(dt);
            UpdatePhase();

            var c = flash.color;
            c.a = Mathf.MoveTowards(c.a, 0f, dt * 2.2f);
            flash.color = c;
            flash.enabled = c.a > 0f;
        }

        private void UpdateBits(float dt)
        {
            for (var i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Life -= dt;
                if (b.Life <= 0f)
                {
                    b.Sprite.sprite = null;
                    b.Sprite.gameObject.SetActive(false);
                    pool.Push(b.Sprite);
                    bits.RemoveAt(i);
                    continue;
                }
                b.Velocity *= Mathf.Exp(-b.Drag * dt);
                b.Velocity += Vector2.down * (b.Gravity * dt);
                var t = 1f - b.Life / b.MaxLife;
                var item = b.Sprite.transform;
                item.position += (Vector3)(b.Velocity * dt);
                item.localScale = Vector2.Lerp(b.Scale, b.EndScale, 1f - (1f - t) * (1f - t));
                if (b.Spin != 0f) item.Rotate(0f, 0f, b.Spin * dt);
                var color = b.Color;
                color.a *= 1f - t * t;
                b.Sprite.color = color;
            }
        }

        // 단계가 바뀔 때의 연출: 검은 띠, 카운트 소리, 시작, 색종이
        private void UpdatePhase()
        {
            var match = MatchManager.Instance;
            var phase = match != null && match.IsSpawned ? match.Phase : MatchPhase.Lobby;
            var fighting = phase == MatchPhase.Fight;

            if (phase != lastPhase)
            {
                if (fighting)
                {
                    Flash(new Color(1f, 1f, 1f, 0.35f));
                    if (TestCamera.Instance != null) TestCamera.Instance.Punch(0.8f);
                    Sound("go", 880f, 870f, 0.35f, true, 0.06f);
                }
                if (phase == MatchPhase.RoundEnd && match.PointScored) confettiUntil = Time.time + 2f;
                lastPhase = phase;
                lastCount = 0;
            }

            if (phase == MatchPhase.Countdown)
            {
                var count = Mathf.CeilToInt(match.PhaseTimeLeft);
                if (count != lastCount && count > 0) Sound("count", 440f, 435f, 0.12f, true, 0.05f);
                lastCount = count;
            }

            if (Time.time < confettiUntil && Time.time > nextConfetti && phase == MatchPhase.RoundEnd)
            {
                nextConfetti = Time.time + 0.05f;
                for (var i = 0; i < 4; i++)
                {
                    Vector2 top = cam.ViewportToWorldPoint(new Vector3(Random.value, 1.05f, -cam.transform.position.z));
                    Add(square, top, new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(-4f, -1f)), Random.Range(1.2f, 2f), 1f, 1f,
                        Confetti[Random.Range(0, Confetti.Length)], gravity: 2.5f, drag: 0.6f, spin: Random.Range(-500f, 500f), order: 27, scaleX: 0.12f, scaleY: 0.22f);
                }
            }

            var showBars = phase == MatchPhase.RoundEnd || phase == MatchPhase.Countdown && match.PhaseTimeLeft > 1.1f;
            bars = Mathf.MoveTowards(bars, showBars ? 1f : 0f, Time.deltaTime * 5f);
            foreach (var bar in letterbox) bar.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, bars), 1f);

            suddenDeathNotice.SetActive(TestArena.SuddenDeath);
            cursor.gameObject.SetActive(fighting && Mouse.current != null);
            if (!cursor.gameObject.activeSelf) return;
            cursor.position = Mouse.current.position.ReadValue();
            var mine = TestBug.Mine;
            var ready = mine != null ? mine.DashReadiness : 0f;
            cursorFill.fillAmount = ready;
            cursorFill.color = ready >= 1f ? Yellow : Color.white;
            cursor.localScale = Vector3.one * (ready >= 1f ? 1f + 0.06f * Mathf.Sin(Time.time * 9f) : 0.85f);
        }

        private void Flash(Color color)
        {
            if (color.a > flash.color.a) flash.color = color;
        }

        // 소리 파일 없이 짧은 효과음을 만든다.
        private void Sound(string key, float from, float to, float seconds, bool isSquare, float volume)
        {
            if (!clips.TryGetValue(key, out var clip))
            {
                var samples = new float[(int)(SampleRate * seconds)];
                var phase = 0f;
                for (var i = 0; i < samples.Length; i++)
                {
                    var t = (float)i / samples.Length;
                    phase += from * Mathf.Pow(to / from, t) / SampleRate;
                    var wave = Mathf.Sin(phase * Mathf.PI * 2f);
                    samples[i] = (isSquare ? Mathf.Sign(wave) : wave) * Mathf.Pow(0.02f, t);
                }
                clip = AudioClip.Create(key, samples.Length, 1, SampleRate, false);
                clip.SetData(samples, 0);
                clips[key] = clip;
            }
            audioSource.PlayOneShot(clip, volume);
        }
    }
}
