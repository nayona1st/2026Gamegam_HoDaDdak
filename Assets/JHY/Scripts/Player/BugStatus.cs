using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 걸려 있는 상태를 곤충의 몸 위에 픽셀 그림으로 보여 준다. 공격력이 줄면 빨간 화살표, 속도가 줄면 파란 화살표가 내려가고,
    /// 감전되면 번개가 찌릿거린다. 그림의 픽셀 크기는 곤충 그림과 같다. TestBug가 실행 중에 붙인다.
    /// </summary>
    public class BugStatus : MonoBehaviour
    {
        private const float Pixel = 1f / PixelArt.BugPixels;
        // 화살표가 한 번 내려가는 시간, 내려가는 거리, 끊어서 움직이는 횟수
        private const float ArrowSeconds = 1.2f, ArrowTop = 0.62f, ArrowDrop = 0.55f;
        private const int ArrowSteps = 14;
        // 1초마다 두 번 연달아 찌릿한다.
        private const float ZapEvery = 1f, ZapSeconds = 0.15f, ZapAgain = 0.21f, ZapFrame = 0.07f;

        private static readonly float[] ArrowX = { -0.42f, 0.36f, -0.08f, 0.2f };
        private static readonly Color AttackDown = new Color32(255, 84, 84, 255), SpeedDown = new Color32(90, 205, 255, 255);

        private TestBug bug;
        private BugVisual visual;
        private readonly SpriteRenderer[] arrows = new SpriteRenderer[4], bolts = new SpriteRenderer[2], sparks = new SpriteRenderer[3];
        private float shockedAt;
        private int zapFrame = -1;

        private void Awake()
        {
            bug = GetComponent<TestBug>();
            visual = GetComponent<BugVisual>();
            for (var i = 0; i < arrows.Length; i++) arrows[i] = Create("Arrow", 22);
            for (var i = 0; i < bolts.Length; i++) bolts[i] = Create("Bolt", 21);
            for (var i = 0; i < sparks.Length; i++) sparks[i] = Create("Spark", 21);
            foreach (var item in arrows) item.sprite = PixelArt.Arrow;
            foreach (var item in sparks) item.sprite = PixelArt.Spark;
        }

        private SpriteRenderer Create(string label, int order)
        {
            var item = new GameObject(label).AddComponent<SpriteRenderer>();
            item.transform.SetParent(transform, false);
            item.sortingOrder = order;
            item.enabled = false;
            return item;
        }

        private void LateUpdate()
        {
            var visible = bug.IsSpawned && bug.Health.IsAlive && !bug.IsReviving;
            var slow = visible && bug.ShockTimer > 0f;
            ShowArrows(visible && bug.WeakTimer > 0f, slow);
            ShowZap(slow);
        }

        // 하나만 걸리면 세 개, 둘 다 걸리면 색을 번갈아 두 개씩 내려간다.
        private void ShowArrows(bool weak, bool slow)
        {
            var count = weak && slow ? 4 : weak || slow ? 3 : 0;
            for (var i = 0; i < arrows.Length; i++)
            {
                var item = arrows[i];
                item.enabled = i < count;
                if (!item.enabled) continue;
                var step = (int)(Mathf.Repeat(Time.time / ArrowSeconds + (float)i / count, 1f) * ArrowSteps);
                item.transform.localPosition = Snap(new Vector2(ArrowX[i], ArrowTop - ArrowDrop * step / ArrowSteps));
                var color = weak && (!slow || i % 2 == 0) ? AttackDown : SpeedDown;
                // 나타날 때와 사라질 때 한 칸만 옅고, 나머지는 또렷하다.
                color.a = step == 0 || step == ArrowSteps - 1 ? 0.5f : 1f;
                item.color = color;
            }
        }

        private void ShowZap(bool shocked)
        {
            if (!shocked) shockedAt = Time.time;
            var t = Mathf.Repeat(Time.time - shockedAt, ZapEvery);
            var zapping = shocked && (t < ZapSeconds || t >= ZapAgain && t < ZapAgain + ZapSeconds);
            visual.Shake(zapping ? (int)(Time.time * 30f) % 2 == 0 ? Pixel : -Pixel : 0f);
            foreach (var item in bolts) item.enabled = zapping;
            foreach (var item in sparks) item.enabled = zapping;
            if (!zapping)
            {
                zapFrame = -1;
                return;
            }

            // 몇 장면마다 번개의 모양과 자리를 바꾼다.
            var zaps = PixelArt.Zaps;
            var frame = (int)(t / ZapFrame);
            if (frame == zapFrame) return;
            if (zapFrame < 0) GameSound.Play("Zap", 1f, GameSound.Vary);
            zapFrame = frame;
            for (var i = 0; i < bolts.Length; i++)
            {
                bolts[i].sprite = zaps[Random.Range(0, zaps.Length)];
                bolts[i].flipX = Random.value < 0.5f;
                bolts[i].transform.localPosition = Snap(new Vector2(i == 0 ? Random.Range(-0.45f, -0.05f) : Random.Range(0.05f, 0.45f), Random.Range(-0.25f, 0.3f)));
                bolts[i].transform.localRotation = Quaternion.Euler(0f, 0f, Random.value < 0.5f ? 90f : 0f);
            }
            foreach (var item in sparks) item.transform.localPosition = Snap(Random.insideUnitCircle.normalized * Random.Range(0.45f, 0.7f));
        }

        private static Vector2 Snap(Vector2 at) => new Vector2(Mathf.Round(at.x / Pixel) * Pixel, Mathf.Round(at.y / Pixel) * Pixel);
    }
}
