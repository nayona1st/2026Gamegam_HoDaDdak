using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    public enum TestEffect : byte { Hit, Clash, Dash, KnockOut, Dodge, Heal, Spray, Fall, Jump, Land, Shoot, Rero, Explode, Revive, Gas, Wave, Bomb, Laser, Infect, Steal, SixSeven, Jam, Jackpot, Finish, Doom, Bounce }

    /// <summary>타격, 돌진, 점프, KO, 승리 연출과 소리. 계산에는 영향을 주지 않고 각자의 화면에서만 재생된다.</summary>
    public class TestEffects : MonoBehaviour
    {
        private class Bit
        {
            public SpriteRenderer Sprite;
            public Vector2 Velocity, Scale, EndScale;
            public Color Color;
            public float Life, MaxLife, Gravity, Drag, Spin;
            /// <summary>흐려지지 않고 있다가 한 번에 사라진다.</summary>
            public bool Solid;
        }

        private class Shot { public Transform Body; public Vector2 Velocity; public float Life, Moved; public int Slot, Crumbs; }
        private class Crumb { public SpriteRenderer Sprite; public Vector2 At; public float Age, Life; }

        private const int MaxBits = 800;

        private static readonly Color Yellow = new Color(1f, 0.87f, 0.24f);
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

        [Header("부활에 쓰는 매끈한 그림 (흰색)")]
        [SerializeField] private Sprite ring;
        [SerializeField] private Sprite streak;

        [Header("소리 파일")]
        [Tooltip("'레로레로레로'로 맞혔을 때.")]
        [SerializeField] private AudioClip reroClip;

        [Header("부활")]
        [SerializeField] private ReviveScene reviveScene;

        private readonly List<Bit> bits = new List<Bit>();
        private readonly List<Shot> shots = new List<Shot>();
        private readonly List<Crumb> crumbs = new List<Crumb>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        private AudioSource audioSource;
        private PixelEffects pixels;
        private ScreenBlur blur;
        private FinishScene finish;
        private AudioClip sixSevenClip;
        private float sixSevenUntil;
        private Camera cam;
        private float shake, bars, confettiUntil, nextConfetti;
        private MatchPhase lastPhase;
        // 시간 초과 안내를 보여 주는 시간과, 그 뒤에 흐려지며 사라지는 시간
        private const float NoticeSeconds = 3f, NoticeFade = 0.8f;
        private CanvasGroup noticeGroup;
        private bool wasOvertime;
        private float overtimeAt;
        private int lastCount;

        /// <summary>시간 초과 안내가 떠 있는지. 같은 자리의 다른 안내가 비켜날 때 본다.</summary>
        public bool ShowsOvertime => suddenDeathNotice.activeSelf;

        /// <summary>카메라가 더할 흔들림.</summary>
        public Vector2 ShakeOffset => Random.insideUnitCircle * (shake * 0.5f / 55f);

        private void Awake()
        {
            Instance = this;
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            cam = Camera.main;
            pixels = gameObject.AddComponent<PixelEffects>();
            blur = gameObject.AddComponent<ScreenBlur>();
            finish = gameObject.AddComponent<FinishScene>();
            StyleNotice(suddenDeathNotice.GetComponentInChildren<Text>(true));
            noticeGroup = suddenDeathNotice.AddComponent<CanvasGroup>();
            noticeGroup.blocksRaycasts = false;
            sixSevenClip = Resources.Load<AudioClip>("67");
        }

        // 시간 초과 안내. 글꼴 대신 붓글씨 그림을 띄운다.
        private static void StyleNotice(Text notice)
        {
            notice.enabled = false;
            Lettering.Create(notice).Show("Overtime");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
                    pixels.Play(PixelEffects.Kind.Clash, at, Vector2.zero, Yellow);
                    shake = Mathf.Max(shake, 4f);
                    GameSound.Play("Clash", 1f, GameSound.Vary);
                    break;
                case TestEffect.Dash:
                    // value는 '추진력을 얻기 위함'으로 모은 힘이다.
                    if (value > MinThrust)
                    {
                        PlayThrust(at, direction, value, mine);
                        break;
                    }
                    pixels.Play(PixelEffects.Kind.Dash, at, direction, Color.white);
                    GameSound.Play("Dash", mine ? 1f : 0.6f, GameSound.Vary);
                    break;
                case TestEffect.Jump:
                    pixels.Play(PixelEffects.Kind.Jump, at + Vector2.down * 0.43f, Vector2.zero, Color.white);
                    if (mine) GameSound.Play("Jump", 1f, GameSound.Vary);
                    break;
                case TestEffect.Land:
                    pixels.Play(PixelEffects.Kind.Land, at + Vector2.down * 0.43f, Vector2.zero, Color.white);
                    if (mine) GameSound.Play("Land", 1f, GameSound.Vary);
                    break;
                case TestEffect.Bounce:
                    pixels.Play(PixelEffects.Kind.Land, at + Vector2.down * 0.43f, Vector2.zero, Color.white);
                    GameSound.Play("Bounce", mine ? 1f : 0.7f, GameSound.Vary);
                    break;
                case TestEffect.KnockOut:
                    BigFinish(at, slot, value > 0f);
                    // 여럿이 싸우는 중이면 남은 사람의 시야를 가리지 않도록 확대하지 않는다.
                    if (camera != null && value > 0f) camera.Focus(at, 0.75f, 3.4f);
                    GameSound.Play("Explosion", 0.6f);
                    break;
                case TestEffect.Fall:
                    PlayFall(at, slot);
                    break;
                case TestEffect.Dodge:
                    // 잔상은 곤충(TestBug)이 직접 남긴다.
                    GameSound.Play("Dodge", 1f, GameSound.Vary);
                    break;
                case TestEffect.Heal:
                    pixels.Play(PixelEffects.Kind.Heal, at, Vector2.zero, Color.white);
                    break;
                case TestEffect.Spray:
                    pixels.Play(PixelEffects.Kind.Spray, at, new Vector2(Mathf.Cos(value), Mathf.Sin(value)), Color.white);
                    GameSound.Play("Spray", 1f, 1f, 0.95f);
                    break;
                case TestEffect.Shoot:
                    AddShot(at, direction, slot);
                    GameSound.Play("Shoot", 1f, GameSound.Vary);
                    break;
                case TestEffect.Rero:
                    if (reroClip != null) audioSource.PlayOneShot(reroClip, 0.2f * GameSettings.Sfx);
                    break;
                case TestEffect.Explode:
                    PlayExplosion(at, slot);
                    break;
                case TestEffect.Gas:
                    pixels.Play(PixelEffects.Kind.Gas, at, new Vector2(Mathf.Cos(value), Mathf.Sin(value)), Color.white);
                    GameSound.Play("Fart", 1f, Random.Range(0.85f, 1.15f), 0.5f);
                    break;
                case TestEffect.Wave:
                    pixels.Play(PixelEffects.Kind.Wave, at, Vector2.zero, PlayerColors.Get(slot));
                    GameSound.Play("Wave");
                    break;
                case TestEffect.Bomb:
                    pixels.Play(PixelEffects.Kind.Explode, at, Vector2.zero, PlayerColors.Get(slot));
                    // 범위 피해가 있는 폭발은 퍼지는 고리로 범위를 보여 준다.
                    if (value > 0f) pixels.Play(PixelEffects.Kind.Wave, at, Vector2.zero, Yellow, 1f);
                    shake = 24f;
                    GameSound.Play("Explosion", TraitBlast);
                    break;
                case TestEffect.Laser:
                    PlayLaser(at, value, slot);
                    break;
                case TestEffect.Infect:
                    pixels.Play(PixelEffects.Kind.Germ, at, Vector2.zero, Color.white);
                    GameSound.Play("Infect", 1f, 1f, 3f);
                    break;
                case TestEffect.Steal:
                    if (mine) GameSound.Play("Coin", 0.5f, GameSound.Vary);
                    break;
                case TestEffect.SixSeven:
                    // 원본이 아주 크게 녹음돼 있어서 줄이고, 자주 맞혀도 겹쳐 울리지 않게 끝난 뒤에 다시 낸다.
                    if (sixSevenClip == null || Time.time < sixSevenUntil) break;
                    sixSevenUntil = Time.time + sixSevenClip.length;
                    audioSource.PlayOneShot(sixSevenClip, 0.13f * GameSettings.Sfx);
                    break;
                case TestEffect.Finish:
                    TestArena.Instance.Freeze(FinishScene.Seconds);
                    finish.Play(at, direction, slot);
                    Flash(new Color(1f, 0.98f, 0.9f, 0.85f));
                    shake = 0f;
                    GameSound.Play("Finish");
                    break;
                case TestEffect.Doom:
                    PlayDoom(at, direction, slot);
                    break;
                case TestEffect.Jackpot:
                    pixels.Play(PixelEffects.Kind.KnockOut, at, Vector2.zero, Yellow);
                    GameSound.Play("Jackpot");
                    break;
                case TestEffect.Jam:
                    blur.Add(slot, Mathf.RoundToInt(value));
                    GameSound.Play("Jam");
                    break;
                case TestEffect.Revive:
                    reviveScene.Play(slot, at, value);
                    // 땅이 울리다가 1.15초에 튀어나오는 소리라서, 곤충이 나타나는 때에 맞춰 늦게 낸다.
                    GameSound.Play("Revive", delay: Mathf.Max(0f, value - 1.15f));
                    break;
            }
        }

        /// <summary>'맹2쌤의 가호'로 곤충이 다시 나타나는 순간.</summary>
        public void Arrive(Vector2 at, int slot)
        {
            reviveScene.Arrive(slot);
            var purple = new Color(0.85f, 0.65f, 1f);
            for (var i = 0; i < 3; i++) Ring(at, 0.8f, 5f + i * 3.5f, 0.55f + i * 0.12f, i == 0 ? Color.white : purple);
            for (var i = 0; i < 44; i++)
                Spark(at, Random.insideUnitCircle.normalized, Random.Range(6f, 20f), i % 3 == 0 ? Yellow : i % 3 == 1 ? Color.white : purple);
            for (var i = 0; i < 18; i++)
                Add(streak, at + new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(-0.5f, 1.5f)), Vector2.up * Random.Range(3f, 9f), Random.Range(0.4f, 0.9f), 1f, 0f,
                    purple, drag: 1.5f, order: 24, scaleX: 0.7f, scaleY: 0.25f, angle: 90f);
            Flash(new Color(0.94f, 0.84f, 1f, 0.5f));
            shake = Mathf.Max(shake, 9f);
            if (TestCamera.Instance != null) TestCamera.Instance.Punch(0.5f);
        }

        private void PlayHit(Vector2 at, float damage, Vector2 direction, int slot, int by)
        {
            var strong = damage > 12f;
            text.Damage(slot, by, damage, at, direction.sqrMagnitude < 0.01f);

            // 방향이 없는 피해(분사, 자기 피해)는 가볍게 표시한다.
            var speed = direction.magnitude;
            if (speed < 0.1f)
            {
                pixels.Play(PixelEffects.Kind.Scratch, at, Random.insideUnitCircle, PlayerColors.Get(slot));
                return;
            }

            var power = Mathf.Clamp01(speed / 37f);
            var forward = direction / speed;
            pixels.Play(PixelEffects.Kind.Hit, at, forward, PlayerColors.Get(slot), power);
            pixels.Play(PixelEffects.Kind.Blow, at, forward, PlayerColors.Get(slot), power);
            if (power > 0.35f) GameSound.Play("Launch", 0.5f + 0.5f * power, GameSound.Vary);

            shake = Mathf.Max(shake, 4f + 8f * power);
            var camera = TestCamera.Instance;
            if (camera != null)
            {
                camera.Kick(forward, 0.25f + 0.75f * power);
                if (strong || power > 0.6f) camera.Punch(0.4f + 0.6f * power);
            }
            if (power > 0.75f) Flash(new Color(1f, 1f, 1f, 0.22f));
            var heavy = strong || power > 0.5f;
            GameSound.Play(heavy ? "Hit_Heavy" : "Hit_Light", heavy ? 0.7f + 0.3f * power : 0.7f + 0.6f * power, GameSound.Vary);
        }

        // 특성으로 터지는 폭발은 탈락할 때의 폭발보다 작게 낸다.
        private const float TraitBlast = 0.5f;

        // 터진 곳은 화면 밖일 때가 많아서 가까운 화면 가장자리에서 터뜨린다.
        private void PlayExplosion(Vector2 at, int slot)
        {
            var view = cam.WorldToViewportPoint(at);
            Vector2 edge = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp(view.x, 0.1f, 0.9f), Mathf.Clamp(view.y, 0.2f, 0.85f), view.z));
            pixels.Play(PixelEffects.Kind.Explode, edge, Vector2.zero, PlayerColors.Get(slot));
            shake = 24f;
            GameSound.Play("Explosion", TraitBlast);
        }

        /// <summary>연습장에서 떨어졌다가 제자리에 다시 나타날 때.</summary>
        public void Respawn(Vector2 at)
        {
            pixels.Play(PixelEffects.Kind.Land, at + Vector2.down * 0.43f, Vector2.zero, Color.white);
            pixels.Play(PixelEffects.Kind.Wave, at, Vector2.zero, Color.white);
            GameSound.Play("Attach");
        }

        /// <summary>연습장의 상자에 부딪혔을 때.</summary>
        public void Knock(Vector2 at)
        {
            pixels.Play(PixelEffects.Kind.Hit, at, Vector2.left, Yellow, 0.5f);
            shake = Mathf.Max(shake, 6f);
            GameSound.Play("Craft");
        }

        // ---------- 에네르기파 ----------

        // 쏘는 동안과 모으는 동안 배경과 발판이 푸르게 어두워진다.
        private static readonly Color DimColor = new Color(0.02f, 0.09f, 0.2f);
        private SpriteRenderer dim;
        private float dimLevel, dimWanted, laserUntil;

        private void PlayLaser(Vector2 at, float angle, int slot)
        {
            var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            pixels.Play(PixelEffects.Kind.LaserDust, at + Vector2.down * 0.43f, new Vector2(way.x < 0f ? 1f : -1f, 0f), Color.white);
            pixels.Play(PixelEffects.Kind.Laser, at + way * TestArena.LaserMuzzle, way, Color.white);
            laserUntil = Time.time + TestArena.LaserShowSeconds;
            Flash(new Color(1f, 1f, 1f, 0.45f));
            shake = 30f;
            if (TestCamera.Instance != null) TestCamera.Instance.Kick(way, 1f);
            var bug = TestBug.BySlot[slot];
            if (bug != null)
            {
                bug.Visual.Squash(0.35f);
                bug.Visual.Shine(0.25f);
            }
            GameSound.Play("Laser_Fire");
        }

        /// <summary>모으는 구슬을 띄운다. 값을 바꿔 가며 쓰고, 끝나면 DropOrb로 치운다.</summary>
        public PixelEffects.Item HoldOrb() => pixels.Hold(PixelEffects.Kind.LaserOrb);

        public void DropOrb(PixelEffects.Item orb) => pixels.Drop(orb);

        /// <summary>모으는 동안 매 프레임 부른다. 많이 모일수록 어두워지고 떨린다.</summary>
        /// <param name="growing">지금 모이고 있는지. 맞고 날아가느라 멈춘 동안에는 소리도 멎는다.</param>
        public void LaserHum(float seconds, float power, bool growing)
        {
            dimWanted = Mathf.Max(dimWanted, 0.5f * Mathf.Pow(power, 1.5f));
            shake = Mathf.Max(shake, 5f * Mathf.Max(0f, power - 0.6f));
            if (power >= 1f) GameSound.Hold("Laser_Full", 0.15f);
            else if (growing) GameSound.Hold("Laser_Charge", 0.15f, seconds);
        }

        /// <summary>한 칸이 찼을 때. full이면 이제 쏠 수 있다.</summary>
        public void LaserStage(Vector2 at, bool full)
        {
            pixels.Play(PixelEffects.Kind.LaserStage, at, Vector2.zero, full ? new Color32(255, 214, 84, 255) : (Color32)Color.white, full ? 1f : 0f);
            GameSound.Play("Laser_Ready", full ? 1.3f : 0.6f, full ? 1.26f : 0.8f);
        }

        /// <summary>쏜 뒤 다시 쓸 수 있게 됐을 때.</summary>
        public void LaserReady(Vector2 at, bool mine, BugVisual visual)
        {
            pixels.Play(PixelEffects.Kind.LaserReady, at, Vector2.zero, Color.white);
            visual.Shine(0.1f);
            if (mine) GameSound.Play("Laser_Ready");
        }

        private void UpdateDim(float dt)
        {
            var left = laserUntil - Time.time;
            if (left > 0f) dimWanted = Mathf.Max(dimWanted, Mathf.Clamp01(left / (TestArena.LaserShowSeconds * 0.35f)));
            dimLevel = Mathf.MoveTowards(dimLevel, dimWanted, dt * 6f);
            dimWanted = 0f;
            if (dim == null)
            {
                if (dimLevel <= 0f) return;
                dim = new GameObject("LaserDim").AddComponent<SpriteRenderer>();
                dim.transform.SetParent(transform, false);
                dim.sprite = PixelArt.Square;
                // 발판(0)보다는 앞, 이펙트(3)와 곤충보다는 뒤
                dim.sortingOrder = 2;
                dim.transform.localScale = Vector3.one * (80f * PixelCanvas.CellsPerUnit);
            }
            dim.enabled = dimLevel > 0f;
            var color = DimColor;
            color.a = 0.68f * dimLevel;
            dim.color = color;
            dim.transform.position = (Vector2)cam.transform.position;
        }

        /// <summary>멈춰 있던 피니쉬가 풀려서 날아가기 시작할 때.</summary>
        public void ReleaseFinish(Vector2 at, Vector2 way)
        {
            Flash(new Color(1f, 1f, 1f, 0.75f));
            pixels.Play(PixelEffects.Kind.KnockOut, at, way, Yellow, 1f);
            pixels.Play(PixelEffects.Kind.Wave, at, Vector2.zero, Color.white, 1f);
            shake = 26f;
            if (TestCamera.Instance != null) TestCamera.Instance.Kick(way, 1.2f);
            GameSound.Play("Explosion");
            GameSound.Play("Launch");
        }

        // 판은 안 끝나지만 돌아올 수 없는 한 방. 싸움을 끊지 않게 멈추지 않고, 크게 터지면서 날아간다.
        private void PlayDoom(Vector2 at, Vector2 direction, int slot)
        {
            var way = direction.normalized;
            pixels.Play(PixelEffects.Kind.KnockOut, at, way, PlayerColors.Get(slot), 1f);
            pixels.Play(PixelEffects.Kind.Explode, at, Vector2.zero, PlayerColors.Get(slot));
            pixels.Play(PixelEffects.Kind.Wave, at, Vector2.zero, Color.white, 1f);
            Flash(new Color(1f, 1f, 1f, 0.4f));
            shake = Mathf.Max(shake, 22f);
            if (TestCamera.Instance != null)
            {
                TestCamera.Instance.Kick(way, 1.2f);
                TestCamera.Instance.Punch(1f);
            }
            GameSound.Play("Doom");
        }

        /// <summary>돌아올 수 없이 날아가는 곤충의 굵은 꼬리.</summary>
        public void CometTrail(Vector2 at, Vector2 way, int slot) => pixels.Play(PixelEffects.Kind.Comet, at, way, PlayerColors.Get(slot));

        // 탈락 소리의 원본이 아주 낮아서 이만큼 빠르게 튼다.
        private const float FallPitch = 2.5f;

        private void PlayFall(Vector2 at, int slot)
        {
            // 떨어진 곳은 대개 화면 밖이므로 가장 가까운 화면 가장자리에서 터뜨린다.
            var view = cam.WorldToViewportPoint(at);
            Vector2 edge = cam.ViewportToWorldPoint(new Vector3(Mathf.Clamp01(view.x), Mathf.Clamp01(view.y), view.z));
            Vector2 center = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.55f, view.z));
            var inward = (center - edge).normalized;

            // 시작점을 화면 밖에 두어 빛줄기의 끝이 잘려 보이지 않게 한다. 한번 터지면 카메라가 움직여도 맵의 그 자리에 남는다.
            // 판을 끝내는 한 방이었으면 훨씬 굵은 빛기둥이 솟는다.
            var bug = TestBug.BySlot[slot];
            var finishing = bug != null && bug.IsFinished;
            pixels.Play(finishing ? PixelEffects.Kind.Beam : PixelEffects.Kind.Fall, edge - inward * 0.6f, inward, PlayerColors.Get(slot));
            Flash(new Color(1f, 1f, 1f, finishing ? 0.7f : 0.45f));
            shake = finishing ? 30f : 20f;
            if (TestCamera.Instance != null)
            {
                TestCamera.Instance.Kick(-inward, 1f);
                TestCamera.Instance.Linger(edge, inward, 0.5f);
            }
            GameSound.Play("KO_Fall", pitch: FallPitch);
        }

        private void BigFinish(Vector2 at, int slot, bool last)
        {
            Flash(new Color(1f, 1f, 1f, last ? 0.6f : 0.25f));
            shake = 20f;
            if (TestCamera.Instance != null) TestCamera.Instance.Punch(1f);
            pixels.Play(PixelEffects.Kind.KnockOut, at, Vector2.zero, PlayerColors.Get(slot), last ? 1f : 0f);
        }

        // ---------- 곤충이 직접 부르는 것 ----------

        /// <summary>곤충의 지금 자세를 한 가지 색으로 잠깐 남긴다.</summary>
        /// <param name="dotted">점무늬로 만든 그림. 없으면 원래 그림을 옅게 남긴다.</param>
        public void Ghost(SpriteRenderer source, Sprite dotted, Color tint, float seconds)
        {
            if (source.sprite == null) return;
            if (dotted == null) tint.a = 0.35f;
            var bit = Add(dotted != null ? dotted : source.sprite, source.transform.position, Vector2.zero, seconds, 1f, 1f, tint, order: source.sortingOrder - 20);
            if (bit == null) return;
            bit.Solid = true;
            bit.Scale = bit.EndScale = source.transform.lossyScale;
            // 좌우로 뒤집힌 상태의 각도까지 그대로 옮긴다.
            bit.Sprite.transform.rotation = source.transform.rotation;
            bit.Sprite.transform.localScale = bit.Scale;
        }

        // 이만큼도 안 모으고 떼면 평소 돌진처럼 보인다.
        private const float MinThrust = 0.2f;

        /// <summary>돌진의 힘을 모으는 동안 몸을 감싸는 불꽃. 끝나면 DropOrb로 치운다.</summary>
        public PixelEffects.Item HoldFlame() => pixels.Hold(PixelEffects.Kind.Kneel);

        /// <summary>힘이 꽉 찼을 때.</summary>
        public void KneelFull(Vector2 at, bool mine)
        {
            pixels.Play(PixelEffects.Kind.KneelFull, at, Vector2.zero, Color.white);
            if (mine) GameSound.Play("Laser_Ready", 0.8f, 0.9f);
        }

        /// <summary>무언가를 모으는 동안 화면을 조금씩 떤다. 매 프레임 부른다.</summary>
        public void Rumble(float strength) => shake = Mathf.Max(shake, strength);

        // 모은 힘으로 튀어 나가는 순간
        private void PlayThrust(Vector2 at, Vector2 direction, float power, bool mine)
        {
            pixels.Play(PixelEffects.Kind.Thrust, at, direction, Color.white, power);
            shake = Mathf.Max(shake, 6f + 10f * power);
            if (mine && TestCamera.Instance != null) TestCamera.Instance.Kick(direction.normalized, 0.25f + 0.45f * power);
            GameSound.Play("Dash", mine ? 1.3f : 0.8f, Mathf.Lerp(0.95f, 0.72f, power));
        }

        // 탄의 그림. 판정은 방장이 하고, 여기서는 같은 속도로 날아가는 모습만 보여 준다.
        private void AddShot(Vector2 at, Vector2 velocity, int slot)
        {
            var body = new GameObject("Shot").AddComponent<SpriteRenderer>();
            body.transform.SetParent(transform, false);
            body.transform.position = at;
            body.sprite = PixelArt.Bullet;
            body.sortingOrder = 19;
            shots.Add(new Shot { Body = body.transform, Velocity = velocity, Life = 2f, Slot = slot });
        }

        // 탄이 지나간 자리에 남는 네모난 칸. 다른 픽셀 이펙트와 같은 격자에 맞춰 놓고, 여섯 칸에서 한 칸까지 뚝뚝 끊어지며 작아진다.
        private const float CrumbGap = 5f / PixelCanvas.CellsPerUnit, CrumbSeconds = 0.36f;
        private static readonly Color32[] CrumbColors = { new Color32(200, 190, 183, 255), new Color32(230, 219, 211, 255), new Color32(230, 219, 211, 255), new Color32(243, 233, 226, 255), new Color32(249, 238, 231, 255), new Color32(249, 238, 231, 255) };

        private void DropCrumbs(Shot shot, float distance)
        {
            Vector2 at = shot.Body.position, way = shot.Velocity.normalized;
            shot.Moved += distance;
            while (shot.Moved >= CrumbGap)
            {
                shot.Moved -= CrumbGap;
                var item = pool.Count > 0 ? pool.Pop() : new GameObject("Effect").AddComponent<SpriteRenderer>();
                item.transform.SetParent(transform, false);
                item.gameObject.SetActive(true);
                item.sprite = PixelArt.Cell;
                item.sortingOrder = 18;
                // 하나 걸러 먼저 사라져서 끝으로 갈수록 띄엄띄엄해진다.
                var crumb = new Crumb { Sprite = item, At = at - way * shot.Moved, Life = CrumbSeconds * (shot.Crumbs++ % 2 == 0 ? 1f : 0.6f) };
                crumbs.Add(crumb);
                ShowCrumb(crumb);
            }
        }

        private static void ShowCrumb(Crumb crumb)
        {
            const float cell = 1f / PixelCanvas.CellsPerUnit;
            var size = Mathf.Clamp(CrumbColors.Length - (int)(crumb.Age / crumb.Life * CrumbColors.Length), 1, CrumbColors.Length);
            var corner = new Vector2(Mathf.Round(crumb.At.x / cell - size / 2f), Mathf.Round(crumb.At.y / cell - size / 2f));
            crumb.Sprite.transform.SetPositionAndRotation((corner + Vector2.one * (size / 2f)) * cell, Quaternion.identity);
            crumb.Sprite.transform.localScale = Vector3.one * size;
            crumb.Sprite.color = CrumbColors[size - 1];
        }

        private void UpdateCrumbs(float dt)
        {
            for (var i = crumbs.Count - 1; i >= 0; i--)
            {
                var crumb = crumbs[i];
                crumb.Age += dt;
                if (crumb.Age < crumb.Life)
                {
                    ShowCrumb(crumb);
                    continue;
                }
                crumb.Sprite.gameObject.SetActive(false);
                pool.Push(crumb.Sprite);
                crumbs.RemoveAt(i);
            }
        }

        private void UpdateShots(float dt)
        {
            UpdateCrumbs(dt);
            var match = MatchManager.Instance;
            for (var i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                shot.Life = shot.Slot < match.PlayerCount ? shot.Life - dt : 0f;
                shot.Body.position += (Vector3)(shot.Velocity * dt);
                DropCrumbs(shot, shot.Velocity.magnitude * dt);
                var stop = shot.Life <= 0f || TestArena.Instance.IsBlocked(shot.Body.position);
                for (var k = 0; k < TestBug.BySlot.Length && !stop; k++)
                {
                    var bug = TestBug.BySlot[k];
                    stop = bug != null && bug.IsSpawned && bug.Health.IsAlive && bug.Slot != shot.Slot && !TestArena.Friends(bug.Slot, shot.Slot)
                        && Vector2.Distance(bug.transform.position, shot.Body.position) < 0.62f;
                }
                if (!stop) continue;
                Destroy(shot.Body.gameObject);
                shots.RemoveAt(i);
            }
        }

        /// <summary>맞고 날아가는 곤충의 꼬리.</summary>
        /// <param name="strength">날아가는 빠르기(0~1). 빠를수록 굵다.</param>
        public void LaunchTrail(Vector2 at, Vector2 way, int slot, float strength) => pixels.Play(PixelEffects.Kind.Launch, at, way, PlayerColors.Get(slot), strength);

        /// <summary>꼬리 사이사이에 피어오르는 큰 먼지.</summary>
        public void LaunchDust(Vector2 at) => pixels.Play(PixelEffects.Kind.Trail, at, Vector2.zero, new Color(0.95f, 0.9f, 0.8f), 1f);

        // ---------- 입자 ----------

        private void Spark(Vector2 at, Vector2 direction, float speed, Color color) =>
            Add(streak, at, direction * speed, Random.Range(0.18f, 0.42f), 1f, 0f, color, gravity: 6f, drag: 3f, order: 23, scaleX: 0.3f + speed * 0.05f, scaleY: 0.3f, angle: Angle(direction));

        private void Ring(Vector2 at, float from, float to, float life, Color color) =>
            Add(ring, at, Vector2.zero, life, from, to, color, order: 22);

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
            UpdateDim(dt);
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
                if (!b.Solid) color.a *= 1f - t * t;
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
                    GameSound.Play("Go");
                }
                if (phase == MatchPhase.RoundEnd && match.PointScored) confettiUntil = Time.time + 2f;
                lastPhase = phase;
                lastCount = 0;
            }

            if (phase == MatchPhase.Countdown)
            {
                var count = Mathf.CeilToInt(match.PhaseTimeLeft);
                if (count != lastCount && count > 0 && count <= MatchRules.CountSeconds) GameSound.Play("Count");
                lastCount = count;
            }

            if (Time.time < confettiUntil && Time.time > nextConfetti && phase == MatchPhase.RoundEnd)
            {
                nextConfetti = Time.time + 0.05f;
                for (var i = 0; i < 4; i++)
                {
                    Vector2 top = cam.ViewportToWorldPoint(new Vector3(Random.value, 1.05f, -cam.transform.position.z));
                    var bit = Add(PixelArt.Square, top, new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(-4f, -1f)), Random.Range(1.2f, 2f), 1f, 1f,
                        Confetti[Random.Range(0, Confetti.Length)], gravity: 2.5f, drag: 0.6f, order: 27, scaleX: Random.Range(3, 6), scaleY: Random.Range(3, 6));
                    if (bit != null) bit.Solid = true;
                }
            }

            var showBars = phase == MatchPhase.RoundEnd || phase == MatchPhase.Countdown && match.PhaseTimeLeft > 1.1f;
            bars = Mathf.MoveTowards(bars, showBars ? 1f : 0f, Time.deltaTime * 5f);
            foreach (var bar in letterbox) bar.localScale = new Vector3(1f, Mathf.SmoothStep(0f, 1f, bars), 1f);

            ShowOvertime(TestArena.SuddenDeath);
            cursor.gameObject.SetActive(fighting && !PauseMenu.IsOpen && !PracticeRoom.IsOpen && Mouse.current != null);
            if (!cursor.gameObject.activeSelf) return;
            cursor.position = Mouse.current.position.ReadValue();
            var mine = TestBug.Mine;
            var ready = mine != null ? mine.DashReadiness : 0f;
            cursorFill.fillAmount = ready;
            cursorFill.color = ready >= 1f ? Yellow : Color.white;
            cursor.localScale = Vector3.one * (ready >= 1f ? 1f + 0.06f * Mathf.Sin(Time.time * 9f) : 0.85f);
        }

        // 시간 초과가 되면 잠깐 알리고 사라진다. 넉백 2배는 판이 끝날 때까지 이어진다.
        private void ShowOvertime(bool overtime)
        {
            if (overtime && !wasOvertime)
            {
                overtimeAt = Time.time;
                GameSound.Play("Overtime");
            }
            wasOvertime = overtime;
            var left = overtime ? 1f - Mathf.Clamp01((Time.time - overtimeAt - NoticeSeconds) / NoticeFade) : 0f;
            suddenDeathNotice.SetActive(left > 0f);
            noticeGroup.alpha = left;
        }

        private void Flash(Color color)
        {
            if (color.a > flash.color.a) flash.color = color;
        }

        /// <summary>동맹이 된 둘이 서로에게 달려가기 시작할 때.</summary>
        public void AllyRun() => GameSound.Play("Launch");

        /// <summary>동맹이 된 둘이 등을 맞대고 부딪힌 순간.</summary>
        public void AllyMeet(Vector2 at)
        {
            Flash(new Color(1f, 0.97f, 0.86f, 0.6f));
            shake = Mathf.Max(shake, 16f);
            pixels.Play(PixelEffects.Kind.KnockOut, at + Vector2.up * 0.15f, Vector2.zero, Yellow, 0f);
            for (var i = -1; i <= 1; i += 2)
                for (var k = 1; k <= 3; k++) pixels.Play(PixelEffects.Kind.Land, at + new Vector2(i * 0.7f * k, -0.4f), Vector2.zero, Color.white);
            GameSound.Play("Ally");
        }

        /// <summary>카메라가 메뉴에서 맵으로 내려가기 시작할 때.</summary>
        public void StartDrop() => GameSound.Play("Drop");

        /// <summary>카메라가 맵에 도착했을 때. 바닥에서 먼지가 인다.</summary>
        public void LandDrop(float groundY)
        {
            for (var i = -3; i <= 3; i++) pixels.Play(PixelEffects.Kind.Land, new Vector2(i * 2.6f, groundY), Vector2.zero, Color.white);
            shake = Mathf.Max(shake, 9f);
            GameSound.Play("Land", 1.6f, 0.7f);
        }

        /// <summary>이모티콘이 튀어나올 때.</summary>
        public void Emote() => GameSound.Play("Emote");

        /// <summary>이모티콘이 하나씩 펼쳐질 때의 짧은 소리. 뒤로 갈수록 높아진다.</summary>
        public void Flick(int order) => GameSound.Play("Ui_Hover", 1.5f, 1f + 0.08f * order, 0f);

        /// <summary>소리 크기를 바꿀 때 들려주는 짧은 소리.</summary>
        public void Beep() => GameSound.Play("Count");
    }
}
