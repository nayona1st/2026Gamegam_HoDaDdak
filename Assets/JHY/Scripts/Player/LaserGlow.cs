using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 에네르기파를 낀 곤충에게만 보이는 것: 모이는 구슬과 발밑의 게이지. TestBug가 실행 중에 붙인다.
    /// 게이지는 다시 쓸 때까지 기다리는 동안 회색, 모으는 동안 파란색, 꽉 차면 금색으로 깜빡인다. 쓸 수 있으면 뿔 앞에 작은 구슬이 떠 있다.
    /// </summary>
    public class LaserGlow : MonoBehaviour
    {
        // 게이지의 크기(칸)와 자리(유닛)
        private const int BarWidth = 60, BarHeight = 7;
        private const float Cell = 1f / PixelCanvas.CellsPerUnit, BarY = -0.86f;
        // 구슬까지의 거리, 부스러기가 떠오르는 발밑, 번쩍이는 간격(초)
        private const float OrbReach = 1.17f, SeedReach = 1.2f, Feet = -0.47f, StageSeconds = 2f, BlinkSeconds = 0.1f;

        private static readonly Color Ink = new Color32(40, 30, 24, 255), Empty = new Color32(92, 76, 60, 255), Gold = new Color32(255, 214, 84, 255), GoldLight = new Color32(255, 244, 190, 255);
        private static readonly Color Blue = new Color32(40, 160, 255, 255), BlueLight = new Color32(120, 232, 255, 255), Gray = new Color32(150, 150, 150, 255), GrayLight = new Color32(196, 196, 196, 255);

        private TestBug bug;
        private PixelEffects.Item orb;
        private Transform bar;
        private SpriteRenderer rim, fill, shine, seed;
        private readonly SpriteRenderer[] marks = new SpriteRenderer[2];
        private float lastCharge;
        private bool wasWaiting;

        private void Awake() => bug = GetComponent<TestBug>();

        private void OnDisable() => DropOrb();

        private void LateUpdate()
        {
            var match = MatchManager.Instance;
            var active = bug.IsSpawned && bug.Stats.Laser > 0 && bug.Health.IsAlive && !bug.IsReviving && match != null && match.Phase == MatchPhase.Fight && TestEffects.Instance != null;
            if (!active)
            {
                DropOrb();
                lastCharge = 0f;
                if (bar == null) return;
                bar.gameObject.SetActive(false);
                seed.enabled = false;
                return;
            }
            if (bar == null) Build();

            var charge = bug.LaserCharge;
            var waiting = bug.LaserWait > 0f;
            if (charge > 0f) ShowCharge(charge);
            else DropOrb();
            ShowSeed(charge <= 0f && !waiting);
            ShowBar(charge, waiting);
            if (wasWaiting && !waiting && charge <= 0f) TestEffects.Instance.LaserReady(seed.transform.position, bug.IsMine, bug.Visual);
            wasWaiting = waiting;
            lastCharge = charge;
        }

        private void ShowCharge(float charge)
        {
            var effects = TestEffects.Instance;
            var power = Mathf.Clamp01(charge / TestArena.LaserSeconds);
            if (orb == null) orb = effects.HoldOrb();
            Vector2 at = transform.position;
            var way = bug.LaserWay;
            orb.At = at + way * (OrbReach + PixelEffects.OrbRadius(power) * 1.3f);
            orb.From = at + Vector2.up * Feet;
            orb.Direction = way;
            orb.Power = power;
            orb.Mine = bug.IsMine;

            var full = power >= 1f;
            // 2초마다 한 번씩, 꽉 차면 금색으로 크게 번쩍인다.
            if (lastCharge > 0f && (int)(charge / StageSeconds) > (int)(lastCharge / StageSeconds)) effects.LaserStage(orb.At, full);
            if (full && (int)(Time.time / BlinkSeconds) % 2 == 0) bug.Visual.Shine(0.05f);
            effects.LaserHum(charge, power, charge > lastCharge);
        }

        private void DropOrb()
        {
            if (orb == null) return;
            if (TestEffects.Instance != null) TestEffects.Instance.DropOrb(orb);
            orb = null;
        }

        private void ShowSeed(bool visible)
        {
            seed.enabled = visible;
            if (!visible) return;
            seed.sprite = PixelArt.LaserSeed((int)(Time.time * 9f) % 2);
            seed.transform.localPosition = bug.LaserWay * SeedReach + Vector2.up * (0.05f * Mathf.Sin(Time.time * 6f));
        }

        private void ShowBar(float charge, bool waiting)
        {
            bar.gameObject.SetActive(charge > 0f || waiting);
            if (!bar.gameObject.activeSelf) return;
            var full = charge >= TestArena.LaserSeconds;
            var blink = full && (int)(Time.time / BlinkSeconds) % 2 == 0;
            var part = charge > 0f ? charge / TestArena.LaserSeconds : 1f - bug.LaserWait / TestArena.LaserWaitSeconds;
            var cells = Mathf.RoundToInt(BarWidth * Mathf.Clamp01(part));
            rim.enabled = full;
            rim.color = blink ? Color.white : Gold;
            Stretch(fill, -BarWidth / 2f, -BarHeight / 2f, cells, BarHeight);
            Stretch(shine, -BarWidth / 2f, BarHeight / 2f - 2f, cells, 2);
            fill.color = blink ? Color.white : full ? Gold : charge > 0f ? Blue : Gray;
            shine.color = blink ? Color.white : full ? GoldLight : charge > 0f ? BlueLight : GrayLight;
            foreach (var mark in marks) mark.enabled = charge > 0f && !full;
        }

        // ---------- 만들기 ----------

        private void Build()
        {
            bar = new GameObject("LaserBar").transform;
            bar.SetParent(transform, false);
            bar.localPosition = new Vector3(0f, BarY);
            rim = Create("Rim", bar, 20);
            Stretch(rim, -BarWidth / 2f - 4f, -BarHeight / 2f - 4f, BarWidth + 8, BarHeight + 8);
            var frame = Create("Frame", bar, 21);
            Stretch(frame, -BarWidth / 2f - 2f, -BarHeight / 2f - 2f, BarWidth + 4, BarHeight + 4);
            frame.color = Ink;
            var empty = Create("Empty", bar, 22);
            Stretch(empty, -BarWidth / 2f, -BarHeight / 2f, BarWidth, BarHeight);
            empty.color = Empty;
            fill = Create("Fill", bar, 23);
            shine = Create("Shine", bar, 24);
            for (var i = 0; i < marks.Length; i++)
            {
                marks[i] = Create("Mark", bar, 25);
                marks[i].color = Ink;
                Stretch(marks[i], -BarWidth / 2f + BarWidth * (i + 1) / 3f - 1f, -BarHeight / 2f, 2, BarHeight);
            }
            seed = Create("Seed", transform, 21);
        }

        private static SpriteRenderer Create(string label, Transform parent, int order)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(parent, false);
            item.sprite = PixelArt.Square;
            item.sortingOrder = order;
            return item;
        }

        // 왼쪽 아래 모서리와 크기를 칸으로 정한다.
        private static void Stretch(SpriteRenderer item, float left, float bottom, int width, int height)
        {
            item.transform.localScale = new Vector3(width, height, 1f);
            item.transform.localPosition = new Vector3((left + width / 2f) * Cell, (bottom + height / 2f) * Cell);
        }
    }
}
