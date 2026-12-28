using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// '맹2쌤의 가호'가 발동했을 때의 배경 연출. 숲이 보라색으로 물들고 거대한 메타몽이 통나무 뒤에서 솟아오른다.
    /// 경기는 멈추지 않으며, 계산에는 영향을 주지 않고 각자의 화면에서만 재생된다.
    /// </summary>
    public class ReviveScene : MonoBehaviour
    {
        // 떨어진 순간부터의 시각(초)
        private const float DarkAt = 0.1f, DarkSeconds = 0.35f, RiseAt = 0.35f, RiseSeconds = 0.6f, BeamLead = 0.25f;
        // 되살아난 뒤 메타몽이 머무는 시간과 사라지는 시간
        private const float StaySeconds = 1.1f, LeaveSeconds = 0.6f, BeamFade = 0.45f;
        private const float DittoHeight = 2.42f, DittoPad = 1.25f;
        private const float Depth = 0.92f;
        private const int SmokeCount = 26, SparkCount = 40;

        private static readonly Color BackTint = new Color(0.45f, 0.28f, 0.65f), GroundTint = new Color(0.74f, 0.64f, 0.88f);
        private static readonly Color Purple = new Color(0.6f, 0.24f, 0.95f), Violet = new Color(0.75f, 0.45f, 1f), Pink = new Color(1f, 0.66f, 1f);

        [Header("그림 (흰색, 크기 1)")]
        [SerializeField] private Sprite square;
        [SerializeField] private Sprite glow;
        [SerializeField] private Sprite rays;
        [SerializeField] private Sprite beam;

        [Header("재질")]
        [Tooltip("꿀렁임과 테두리 빛.")]
        [SerializeField] private Material dittoMaterial;
        [Tooltip("밝기를 더하는 재질.")]
        [SerializeField] private Material additiveMaterial;
        [Tooltip("평소의 꿀렁이는 정도.")]
        [SerializeField, Range(0f, 3f)] private float wobble = 1f;

        private class Arrival { public int Slot; public Vector2 At; public float BeamAt, DoneAt; public SpriteRenderer Beam; }

        private struct Mote { public float X, Delay, Size, Speed, Drift; public Color Color; public SpriteRenderer Sprite; }

        private static readonly int WobbleId = Shader.PropertyToID("_Wobble"), CutTopId = Shader.PropertyToID("_CutTop"), CutBottomId = Shader.PropertyToID("_CutBottom");

        private readonly List<Arrival> arrivals = new List<Arrival>();
        private readonly Mote[] smoke = new Mote[SmokeCount], sparks = new Mote[SparkCount];
        private GameObject stage;
        private SpriteRenderer ditto, haze, halo, raysBack, raysFront;
        private Sprite dittoSprite;
        private Material dittoInstance;
        private float startAt, leaveAt, jolt, squash, squashVelocity;
        private bool risen;

        private bool Playing => stage != null && stage.activeSelf;

        /// <summary>곤충이 떨어져서 되살아나기를 기다리기 시작했다.</summary>
        /// <param name="at">되살아날 위치.</param>
        /// <param name="wait">되살아날 때까지 걸리는 시간.</param>
        public void Play(int slot, Vector2 at, float wait)
        {
            if (stage == null) Build();
            var now = Time.time;
            if (!Playing || now > leaveAt)
            {
                // 사라지는 중이었으면 다시 솟아오른다.
                startAt = now;
                risen = false;
                stage.SetActive(true);
            }
            leaveAt = Mathf.Max(leaveAt, now + wait + StaySeconds);
            arrivals.Add(new Arrival { Slot = slot, At = at, BeamAt = now + wait - BeamLead, DoneAt = float.MaxValue, Beam = Create("Beam", beam, 5, additiveMaterial) });
        }

        /// <summary>곤충이 되살아났다. 빛기둥을 거두고 메타몽을 한 번 출렁이게 한다.</summary>
        public void Arrive(int slot)
        {
            foreach (var arrival in arrivals)
                if (arrival.Slot == slot) arrival.DoneAt = Mathf.Min(arrival.DoneAt, Time.time);
            leaveAt = Time.time + StaySeconds;
            Jolt(0.09f);
        }

        // 몸 전체를 눌렀다 놓은 것처럼 출렁이게 한다.
        private void Jolt(float amount)
        {
            squash = amount;
            squashVelocity = 0f;
            jolt = 1f;
        }

        private void Build()
        {
            stage = new GameObject("ReviveStage");
            stage.transform.SetParent(transform, false);
            stage.SetActive(false);

            var source = Resources.Load<Sprite>("SpecialPart");
            // 출렁여도 끝이 잘리지 않도록 사각형 전체를 쓰는 그림으로 다시 만든다.
            dittoSprite = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), source.rect.height, 0, SpriteMeshType.FullRect);
            dittoInstance = new Material(dittoMaterial);
            dittoInstance.SetFloat("_Pad", DittoPad);

            haze = Create("Haze", square, -47, additiveMaterial);
            halo = Create("Halo", glow, -46, additiveMaterial);
            raysBack = Create("Rays", rays, -45, additiveMaterial);
            raysFront = Create("Rays", rays, -44, additiveMaterial);
            ditto = Create("Ditto", dittoSprite, -40, dittoInstance);

            for (var i = 0; i < SmokeCount; i++)
                smoke[i] = new Mote
                {
                    X = Random.Range(-1.1f, 1.1f), Delay = Random.Range(0f, 0.9f), Size = Random.Range(0.3f, 0.75f), Speed = Random.Range(0.35f, 0.7f), Drift = Random.Range(-0.2f, 0.2f),
                    Color = Color.Lerp(new Color(0.42f, 0.18f, 0.7f), new Color(0.75f, 0.5f, 0.95f), Random.value), Sprite = Create("Smoke", glow, -30, null),
                };
            for (var i = 0; i < SparkCount; i++)
                sparks[i] = new Mote
                {
                    X = Random.Range(-1.6f, 1.6f), Delay = Random.Range(0f, 1f), Size = Random.Range(0.03f, 0.08f), Speed = Random.Range(0.6f, 1.5f), Drift = Random.Range(0f, 6f),
                    Color = Color.Lerp(Violet, Pink, Random.value), Sprite = Create("Spark", glow, 2, additiveMaterial),
                };
        }

        private SpriteRenderer Create(string label, Sprite sprite, int order, Material material)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(stage.transform, false);
            item.sprite = sprite;
            item.sortingOrder = order;
            item.color = Color.clear;
            if (material != null) item.sharedMaterial = material;
            return item;
        }

        // 카메라가 움직인 다음에 맞춰 놓는다(TestCamera는 -10번이라 먼저 끝난다).
        private void LateUpdate()
        {
            if (!Playing) return;
            var match = MatchManager.Instance;
            var camera = TestCamera.Instance;
            var arena = TestArena.Instance;
            if (camera == null || arena == null) return;
            var showing = match != null && match.IsSpawned && (match.Phase == MatchPhase.Fight || match.Phase == MatchPhase.RoundEnd);
            if (!showing || Time.time > leaveAt + LeaveSeconds)
            {
                Stop();
                return;
            }

            var t = Time.time - startAt;
            var leave = Mathf.Clamp01((Time.time - leaveAt) / LeaveSeconds);
            var dark = EaseOut(Mathf.Clamp01((t - DarkAt) / DarkSeconds)) * (1f - Mathf.SmoothStep(0f, 1f, leave));
            var light = Mathf.Clamp01((t - RiseAt) / 0.4f) * (1f - leave);
            camera.Background.color = Color.Lerp(Color.white, BackTint, dark);
            arena.Tint(Color.Lerp(Color.white, GroundTint, dark));

            var size = camera.ViewSize;
            var center = camera.View(Depth);
            var heart = center + Vector2.up * (0.33f * size);
            Place(haze, center, new Vector2(8f, 4f) * size, 0f, new Color(0.3f, 0.08f, 0.5f), 0.12f * dark);
            Place(halo, heart, Vector2.one * (4.6f * size), 0f, Purple, 0.55f * light);
            Place(raysBack, heart, Vector2.one * (4.6f * size), t * 16f, Violet, 0.6f * light);
            Place(raysFront, heart, Vector2.one * (3.8f * size), -t * 24f + 11f, Pink, 0.3f * light);

            ShowDitto(t, leave, center, size, arena);
            ShowMotes(t, leave, center, size, arena);
            ShowBeams(size);
        }

        private void ShowDitto(float t, float leave, Vector2 center, float size, TestArena arena)
        {
            var rise = Mathf.Clamp01((t - RiseAt) / RiseSeconds);
            // 다 솟아오르면서 한 번 크게 출렁인다.
            if (!risen && rise > 0.6f)
            {
                risen = true;
                Jolt(0.1f);
            }

            var dt = Mathf.Min(Time.deltaTime, 0.03f);
            squashVelocity += (-190f * squash - 5.5f * squashVelocity) * dt;
            squash += squashVelocity * dt;
            jolt = Mathf.MoveTowards(jolt, 0f, dt * 0.9f);

            // 부피가 그대로인 것처럼, 납작해지면 옆으로 퍼진다. 사라질 때는 녹아내린다.
            var flat = squash + 0.02f * Mathf.Sin(t * 5.5f) + 0.22f * leave * leave;
            var height = DittoHeight * size;
            var scale = new Vector2(1f + flat * 0.8f, 1f - flat);
            // 바닥이 붙어 있도록 줄어든 만큼 내린다.
            var y = -0.03f * size - height * flat * 0.5f - (1f - Back(rise)) * 1.78f * size - leave * 0.15f * size;
            Place(ditto, center + new Vector2(0f, y), scale * (height * DittoPad), 0f, Color.white, rise > 0f ? 0.94f * (1f - leave) : 0f);

            dittoInstance.SetFloat(WobbleId, wobble * (1f + 1.6f * jolt * jolt + leave));
            // 통나무 아래로는 보이지 않게 흐려진다.
            var ground = arena.GroundY;
            dittoInstance.SetFloat(CutTopId, ground - 0.1f);
            dittoInstance.SetFloat(CutBottomId, ground - 1.4f);
        }

        private void ShowMotes(float t, float leave, Vector2 center, float size, TestArena arena)
        {
            var ground = arena.GroundY;
            foreach (var mote in smoke)
            {
                var q = (t - RiseAt + 0.05f - mote.Delay) / 1.2f;
                var at = new Vector2(center.x + (mote.X + mote.Drift * q) * size, ground + (mote.Speed * q - 0.08f) * size);
                Place(mote.Sprite, at, Vector2.one * (mote.Size * size * (0.7f + q)), 0f, mote.Color, q > 0f && q < 1f ? 0.6f * (1f - q) * (1f - leave) : 0f);
            }
            // 반짝이는 메타몽이 있는 동안 계속 올라온다.
            foreach (var mote in sparks)
            {
                var q = Mathf.Repeat((t - RiseAt) * mote.Speed * 0.7f - mote.Delay, 1f);
                var started = (t - RiseAt) * mote.Speed * 0.7f > mote.Delay;
                var at = center + new Vector2(mote.X + 0.02f * Mathf.Sin(t * 3f + mote.Drift), -0.8f + 1.5f * q) * size;
                Place(mote.Sprite, at, Vector2.one * (mote.Size * size), 0f, mote.Color, started ? Mathf.Sin(q * Mathf.PI) * (1f - leave) : 0f);
            }
        }

        // 하늘에서 되살아날 자리로 빛기둥이 내려온다.
        private void ShowBeams(float size)
        {
            for (var i = arrivals.Count - 1; i >= 0; i--)
            {
                var arrival = arrivals[i];
                // 신호를 놓쳐도 빛기둥이 남지 않게 한다.
                var done = Mathf.Min(arrival.DoneAt, arrival.BeamAt + BeamLead + 1f);
                var fade = Mathf.Clamp01((Time.time - done) / BeamFade);
                if (fade >= 1f)
                {
                    Destroy(arrival.Beam.gameObject);
                    arrivals.RemoveAt(i);
                    continue;
                }
                var power = Mathf.Clamp01((Time.time - arrival.BeamAt) / 0.18f) * (1f - fade);
                var length = 3f * size;
                // 그림의 아래 끝은 흐려지므로 조금 더 내려서 발밑까지 닿게 한다.
                var bottom = arrival.At.y - 0.55f - length * 0.07f;
                Place(arrival.Beam, new Vector2(arrival.At.x, bottom + length / 2f), new Vector2((2.6f + 0.35f * Mathf.Sin(Time.time * 30f)) * power, length), 0f, new Color(0.9f, 0.6f, 1f), 0.75f * power);
            }
        }

        private static void Place(SpriteRenderer item, Vector2 at, Vector2 scale, float angle, Color color, float alpha)
        {
            item.enabled = alpha > 0.002f;
            if (!item.enabled) return;
            item.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, angle));
            item.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            color.a = alpha;
            item.color = color;
        }

        private void Stop()
        {
            foreach (var arrival in arrivals) Destroy(arrival.Beam.gameObject);
            arrivals.Clear();
            stage.SetActive(false);
            leaveAt = 0f;
            if (TestCamera.Instance != null) TestCamera.Instance.Background.color = Color.white;
            if (TestArena.Instance != null) TestArena.Instance.Tint(Color.white);
        }

        private void OnDestroy()
        {
            Destroy(dittoSprite);
            Destroy(dittoInstance);
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        // 목표를 살짝 지나쳤다가 돌아온다.
        private static float Back(float t)
        {
            const float c = 0.9f;
            var u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }
    }
}
