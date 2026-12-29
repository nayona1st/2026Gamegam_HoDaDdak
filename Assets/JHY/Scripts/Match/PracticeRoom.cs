using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 혼자 하는 연습장. 가만히 서 있는 더미와, 돌진해서 부딪히면 모든 특성이 든 인벤토리가 열리는 상자가 있다.
    /// 튜토리얼로 들어오면 위쪽의 안내판이 조작을 하나씩 알려 준다. MatchUI가 만든다.
    /// </summary>
    public class PracticeRoom : MonoBehaviour
    {
        /// <summary>서 있는 자리(유닛).</summary>
        internal const float PlayerX = -3f, DummyX = 3.5f;
        private const float ChestX = -9.3f;

        // 상자에 닿는 거리와, 다시 열 수 있게 멀어져야 하는 거리, 부딪힌 뒤 열릴 때까지의 시간
        private const float ChestReach = 1.15f, ChestLeave = 1.7f, OpenDelay = 0.3f;
        // 안내판의 크기와 자리(화면 위에서), 하나를 해낸 뒤 다음으로 넘어가는 시간, 마지막 말을 띄워 두는 시간
        private static readonly Vector2 GuideSize = new Vector2(1088f, 96f);
        private const float GuideTop = 72f, NextSeconds = 0.9f, LastSeconds = 9f;

        private enum Step { Move, Dash, AirDash, Hit, KnockOut, Chest, Wear, Done, None }

        private static readonly string[] Words =
        {
            "마우스를 움직이면 곤충이 따라갑니다", "왼쪽 클릭으로 돌진! 두 번 해 보세요", "공중에서도 돌진할 수 있어요 (세 번까지)", "뿔을 앞세워 더미에 돌진! 세 번 맞혀 보세요",
            "맞을수록 %가 오르고 멀리 날아가요. 더미를 섬 밖으로!", "왼쪽 상자로 돌진하면 인벤토리가 열려요", "써 보고 싶은 특성을 장착하고 닫아 보세요", "준비 끝! 마음껏 연습하고, 나갈 때는 ESC를 누르세요",
        };

        private static PracticeRoom instance;
        private static bool withTutorial;

        /// <summary>인벤토리가 열려 있는지. 그동안 곤충은 가만히 있는다.</summary>
        public static bool IsOpen { get; private set; }

        private MatchManager match;
        private Camera cam;
        private SpriteRenderer chest;
        private Text chestName;
        private RectTransform guide;
        private Image guideBack;
        private Text guideText, guideCount;
        private bool running, armed = true;
        private float openAt = -1f, chestHitAt = -10f;

        private Step step = Step.None;
        private float doneAt = -1f, moved, lastPercent;
        private int count, falls;
        private byte dashes;
        private Vector2 lastPlace;

        /// <summary>다음에 연습장에 들어갈 때 튜토리얼을 할지.</summary>
        public static void Prepare(bool tutorial) => withTutorial = tutorial;

        internal static void Create(Transform canvas)
        {
            var area = PixelUI.NewRect("PracticeRoom", canvas, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            instance = area.gameObject.AddComponent<PracticeRoom>();
        }

        /// <summary>카메라가 함께 담을 상자의 자리.</summary>
        internal static bool TryGetChest(out Vector2 at)
        {
            at = Vector2.zero;
            if (instance == null || !instance.running) return false;
            at = instance.ChestPlace;
            return true;
        }

        /// <summary>인벤토리를 닫고 고른 대로 갈아입는다. 열려 있지 않았으면 false.</summary>
        public static bool CloseInventory()
        {
            if (!IsOpen || instance == null) return false;
            instance.Close();
            return true;
        }

        private Vector2 ChestPlace => new Vector2(ChestX, TestArena.Instance.GroundY + 0.5f);

        private void Awake()
        {
            match = MatchManager.Instance;
            cam = Camera.main;
            chestName = PixelUI.NewText("ChestName", transform, Vector2.zero, new Vector2(320f, 48f), "인벤토리", 36);
            chestName.color = PickColors.Cream;
            chestName.gameObject.AddComponent<PixelOutline>();
            chestName.enabled = false;

            guideBack = PixelUI.NewImage("Guide", transform, Vector2.zero, GuideSize, PixelUI.Frame);
            guideBack.raycastTarget = false;
            guide = guideBack.rectTransform;
            guide.anchorMin = guide.anchorMax = new Vector2(0.5f, 1f);
            guide.anchoredPosition = new Vector2(0f, -GuideTop);
            guideText = PixelUI.NewText("Text", guide, new Vector2(40f, 0f), new Vector2(960f, 60f), "", 36);
            guideCount = PixelUI.NewText("Count", guide, new Vector2(-476f, 0f), new Vector2(96f, 40f), "", 24);
            guideCount.color = PickColors.Line;
            guide.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            IsOpen = false;
            if (instance == this) instance = null;
            if (chest != null) Destroy(chest.gameObject);
        }

        private void Update()
        {
            var active = match.IsSpawned && match.IsPractice && match.Phase == MatchPhase.Fight;
            if (active != running)
            {
                if (active) Begin();
                else End();
            }
            if (!running) return;

            var mine = TestBug.Mine;
            if (mine == null) return;
            CheckChest(mine);
            if (step != Step.None) Teach(mine);
        }

        // 카메라가 움직인 다음에 옮겨야 이름이 떨리지 않는다.
        private void LateUpdate()
        {
            if (running) ShowChest();
        }

        // ---------- 시작과 끝 ----------

        private void Begin()
        {
            running = armed = true;
            openAt = -1f;
            if (chest == null)
            {
                chest = new GameObject("PracticeChest").AddComponent<SpriteRenderer>();
                chest.sortingOrder = 4;
            }
            chest.gameObject.SetActive(true);
            chest.transform.position = new Vector3(ChestX, TestArena.Instance.GroundY);
            chestName.enabled = true;
            transform.SetAsLastSibling();
            step = Step.None;
            if (withTutorial) Go(Step.Move);
            withTutorial = false;
        }

        private void End()
        {
            running = false;
            step = Step.None;
            guide.gameObject.SetActive(false);
            chestName.enabled = false;
            if (chest != null) chest.gameObject.SetActive(false);
            SetOpen(false);
        }

        // ---------- 상자 ----------

        private void CheckChest(TestBug mine)
        {
            if (IsOpen) return;
            if (openAt >= 0f)
            {
                if (Time.time < openAt) return;
                openAt = -1f;
                ScreenFade.Through(() => SetOpen(running));
                return;
            }
            var gap = Vector2.Distance(mine.transform.position, ChestPlace);
            if (gap > ChestLeave) armed = true;
            // '비비탄'을 끼면 돌진할 수 없으므로 닿기만 해도 열린다.
            if (!armed || gap > ChestReach || mine.IsReviving || mine.Dash <= 0f && mine.Stats.Gun == 0) return;
            armed = false;
            openAt = Time.time + OpenDelay;
            chestHitAt = Time.time;
            mine.BumpFrom(TestArena.ToPixel(ChestPlace).x);
            if (TestEffects.Instance != null) TestEffects.Instance.Knock(ChestPlace);
        }

        private void ShowChest()
        {
            chest.sprite = PracticeArt.Chest(openAt >= 0f || IsOpen);
            // 부딪히면 납작해졌다가 돌아온다.
            var age = Time.time - chestHitAt;
            var squash = 0.3f * Mathf.Exp(-age * 9f) * Mathf.Cos(age * 26f);
            chest.transform.localScale = new Vector3(1f + squash, 1f - squash, 1f);
            chestName.enabled = !IsOpen;
            chestName.transform.position = cam.WorldToScreenPoint(ChestPlace + Vector2.up * (1.05f + 0.05f * Mathf.Sin(Time.time * 3f)));
        }

        private void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            IsOpen = open;
            match.Redraw();
            // 재정비 화면 위에 안내판이 보여야 한다.
            transform.SetAsLastSibling();
            GameSound.Play("Ui_Open", 1f, open ? 1f : 0.85f);
        }

        private void Close()
        {
            match.WearPractice();
            SetOpen(false);
            ScreenFade.FromBlack();
        }

        // ---------- 튜토리얼 ----------

        private void Go(Step next)
        {
            step = next;
            doneAt = -1f;
            count = 0;
            moved = 0f;
            var mine = TestBug.Mine;
            var dummy = Dummy;
            if (mine != null)
            {
                dashes = mine.Dashes;
                lastPlace = mine.transform.position;
            }
            if (dummy != null)
            {
                falls = dummy.Falls;
                // 몇 번만 더 때리면 날아가게 해 준다.
                if (next == Step.KnockOut && dummy.Health.Percent.Value < 150f) dummy.Health.AddPercent(150f - dummy.Health.Percent.Value);
                lastPercent = dummy.Health.Percent.Value;
            }
            guide.gameObject.SetActive(next != Step.None);
            if (next == Step.None) return;
            guideText.text = Words[(int)next];
            guideCount.text = next == Step.Done ? "" : $"{(int)next + 1}/{(int)Step.Done}";
            guideBack.color = Color.white;
            if (next == Step.Done) doneAt = Time.time + LastSeconds;
        }

        private static TestBug Dummy => TestBug.BySlot[MatchManager.DummySlot];

        private void Teach(TestBug mine)
        {
            // 새 안내가 나올 때 살짝 튀어나온다.
            guide.localScale = Vector3.one * Mathf.Lerp(guide.localScale.x, 1f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (doneAt >= 0f)
            {
                if (Time.time < doneAt) return;
                Go(step == Step.Done ? Step.None : step + 1);
                guide.localScale = Vector3.one * 1.08f;
                return;
            }
            if (!IsDone(mine)) return;
            guideBack.color = PickColors.Card;
            GameSound.Play("Ready");
            // 인벤토리가 열리면 기다리지 않고 바로 다음 안내를 보여 준다.
            doneAt = Time.time + (step == Step.Chest ? 0f : NextSeconds);
        }

        private bool IsDone(TestBug mine)
        {
            Vector2 place = mine.transform.position;
            var dashed = mine.Dashes != dashes;
            dashes = mine.Dashes;
            switch (step)
            {
                case Step.Move:
                    moved += Mathf.Min(1f, Vector2.Distance(place, lastPlace));
                    lastPlace = place;
                    return moved > 8f;
                case Step.Dash:
                    if (dashed) count++;
                    return count >= 2;
                case Step.AirDash:
                    return dashed && mine.DashedInAir;
                case Step.Hit:
                    var percent = Dummy != null ? Dummy.Health.Percent.Value : 0f;
                    if (percent > lastPercent) count++;
                    lastPercent = percent;
                    return count >= 3;
                case Step.KnockOut:
                    return Dummy != null && Dummy.Falls != falls;
                case Step.Chest:
                    return IsOpen;
                case Step.Wear:
                    // 닫을 때까지 하나라도 끼고 있어야 한다.
                    guideText.text = IsOpen ? Words[(int)step] : "상자로 다시 돌진해서 특성을 장착해 보세요";
                    return !IsOpen && WearsAny;
                default:
                    return false;
            }
        }

        private bool WearsAny
        {
            get
            {
                var build = match.GetLoadout(match.LocalSlot);
                for (var i = 0; i < build.Count; i++)
                    if (build.IsOn(i)) return true;
                return false;
            }
        }
    }
}
