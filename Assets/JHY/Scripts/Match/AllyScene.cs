using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// '이번만 임시동맹이다'로 손잡은 둘을 싸우기 전에 모두에게 보여 준다.
    /// 양쪽에서 달려와 등을 맞대고, 제목과 두 사람의 이름이 뜬 다음 평소처럼 3, 2, 1을 센다.
    /// 남은 시간만 보고 장면을 정하므로 모두의 화면에서 똑같이 나온다.
    /// </summary>
    public class AllyScene : MonoBehaviour
    {
        // 한 쌍을 보여 주는 동안의 시각(초): 부딪힘, 제목, 끝나기 시작
        private const float HitAt = 0.62f, TitleAt = 0.95f, LeaveSeconds = 0.45f;
        // 달려오기 시작하는 거리와, 등을 맞대고 선 거리(가운데에서, 유닛)
        private const float RunFrom = 6.4f, StandAt = 0.8f;
        // 가장 짧은 통나무의 가운데에서 끝까지
        private const float LogHalf = 9.3f;
        private const float FarView = 3.6f, NearView = 1.95f;

        // 뒤에 깔리는 빛. 화면에 붙어 있고, 배경(-50)보다 앞이라 통나무와 곤충은 가리지 않는다.
        private const int LightWidth = 320, LightHeight = 180, LightOrder = -40, Beams = 36;
        private const float LightFrame = 1f / 15f, TurnSpeed = 0.1f;
        // 곤충이 놓이는 높이(화면 아래에서의 비율). 빛도 여기에서 퍼진다.
        private const float BugHeight = 0.41f;
        private static readonly Color GroundDark = new Color(0.55f, 0.5f, 0.55f);

        private const float TitleTop = 238f, PlateTop = 440f;

        private MatchManager match;
        private CanvasGroup hud;
        private Lettering title;
        private readonly Image[] plates = new Image[2];
        private readonly Text[] names = new Text[2];

        private SpriteRenderer lightView;
        private Texture2D lightTexture;
        private Color32[] pixels;
        // 칸마다 미리 계산한 방향(0~Beams)과 가운데에서의 거리
        private float[] ways, distances;
        private float nextLight, nextGhost;

        private readonly List<Vector2Int> pairs = new List<Vector2Int>();
        private int shownPair = -1;
        private bool playing, struck;

        /// <summary>연출이 나오는 중인지. 이름표처럼 가리는 것을 숨길 때 본다.</summary>
        public static bool IsPlaying { get; private set; }

        /// <param name="parent">제목과 이름을 놓을 화면.</param>
        /// <param name="hud">연출 동안 감출 전투 표시.</param>
        public static void Create(Transform parent, GameObject hud)
        {
            var area = PixelUI.NewRect("AllyScene", parent, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            area.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);
            var made = area.gameObject.AddComponent<AllyScene>();
            if (!hud.TryGetComponent(out made.hud)) made.hud = hud.AddComponent<CanvasGroup>();
            made.Build(area);
        }

        private void Build(RectTransform area)
        {
            for (var i = 0; i < plates.Length; i++)
            {
                plates[i] = PixelUI.NewImage("Plate", area, Vector2.zero, Vector2.zero, PixelArt.Plate);
                plates[i].raycastTarget = false;
                plates[i].rectTransform.anchorMin = plates[i].rectTransform.anchorMax = new Vector2(0.5f, 1f);
                names[i] = PixelUI.NewText("Name", plates[i].transform, Vector2.zero, new Vector2(900f, 96f), "", 84);
                names[i].color = PickColors.Paper;
                names[i].gameObject.AddComponent<PixelOutline>();
            }
            var place = PixelUI.NewText("Title", area, new Vector2(0f, -TitleTop), new Vector2(1600f, 200f), "", 84);
            place.rectTransform.anchorMin = place.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title = Lettering.Create(place);
            ShowUI(false);
        }

        private void Start() => match = MatchManager.Instance;

        private void OnDestroy()
        {
            IsPlaying = false;
            if (lightView == null) return;
            Destroy(lightView.sprite);
            Destroy(lightTexture);
            Destroy(lightView.gameObject);
        }

        // ---------- 진행 ----------

        private void Update()
        {
            var left = match.PhaseTimeLeft - MatchRules.CountSeconds;
            var show = match.Phase == MatchPhase.Countdown && match.HasAllyScene && left > -LeaveSeconds;
            if (!show)
            {
                if (playing) Stop();
                return;
            }
            if (!playing) Begin();
            if (pairs.Count == 0) return;

            // 여러 쌍이면 이어서 보여 주고, 많을수록 빨리 넘긴다.
            var total = MatchRules.AllySceneSeconds(pairs.Count);
            var each = total / pairs.Count;
            var past = Mathf.Max(0f, total - left);
            var index = Mathf.Min(pairs.Count - 1, (int)(past / each));
            var speed = MatchRules.AllySceneSeconds(1) / each;
            IsPlaying = left > 0f;
            if (index != shownPair) ShowPair(index);
            Play(pairs[index], (past - index * each) * speed, left);
        }

        private void Begin()
        {
            playing = true;
            shownPair = -1;
            pairs.Clear();
            pairs.AddRange(match.AllyPairs());
            if (lightView == null) BuildLight();
        }

        private void Stop()
        {
            playing = IsPlaying = false;
            ShowUI(false);
            hud.alpha = 1f;
            if (lightView != null) lightView.enabled = false;
            if (TestArena.Instance != null) TestArena.Instance.SetStage(0f, Color.white);
            foreach (var bug in TestBug.BySlot)
                if (bug != null) bug.Visual.EndPose();
        }

        private void ShowPair(int index)
        {
            shownPair = index;
            struck = false;
            var pair = pairs[index];
            // 왼쪽에 서 있는 사람을 왼쪽에 적는다.
            if (Place(pair.x) > Place(pair.y)) pairs[index] = pair = new Vector2Int(pair.y, pair.x);
            for (var i = 0; i < 2; i++)
            {
                var slot = i == 0 ? pair.x : pair.y;
                names[i].text = slot == match.LocalSlot ? "나 · " + match.NameOf(slot) : match.NameOf(slot);
                plates[i].color = PlayerColors.Get(slot);
                plates[i].rectTransform.sizeDelta = new Vector2(Mathf.Ceil((names[i].preferredWidth + 136f) / 8f) * 8f, 120f);
            }
            if (TestEffects.Instance != null) TestEffects.Instance.AllyRun();
        }

        private static float Place(int slot) => TestBug.BySlot[slot] != null ? TestBug.BySlot[slot].transform.position.x : 0f;

        private void Play(Vector2Int pair, float t, float left)
        {
            TestBug a = TestBug.BySlot[pair.x], b = TestBug.BySlot[pair.y];
            // 손님에게는 곤충이 조금 늦게 생긴다.
            if (a == null || b == null || !a.IsSpawned || !b.IsSpawned) return;

            // 마지막 쌍이 끝나면 빛이 걷히면서 셈이 시작된다.
            var leave = Mathf.Clamp01(1f + Mathf.Min(0f, left) / LeaveSeconds);
            var near = left > 0f;
            Vector2 center = (a.transform.position + b.transform.position) / 2f;
            var run = Mathf.Clamp01(t / HitAt);
            var after = t - HitAt;
            // 달리는 동안 깡충거리고, 부딪히면 눌렸다가 돌아온다.
            var hop = after < 0f ? Mathf.Abs(Mathf.Sin(t * 26f)) * 0.14f : 0f;

            foreach (var bug in TestBug.BySlot)
            {
                if (bug == null || !bug.IsSpawned) continue;
                var first = bug == a;
                if (!first && bug != b)
                {
                    bug.Visual.Conceal(near);
                    continue;
                }
                bug.Visual.Conceal(false);
                var side = first ? -1f : 1f;
                // 부딪힌 뒤에는 등을 맞대고 서로 바깥을 본다.
                // 통나무 밖에서 달려오지 않게 한다. 둘이 떨어져서 시작하면 끝날 때 제자리로 돌아간다.
                var distance = Mathf.Lerp(Mathf.Min(RunFrom, LogHalf - side * center.x), StandAt, Mathf.Pow(run, 1.3f));
                var offset = (center.x + side * distance - bug.transform.position.x) * leave;
                bug.Visual.Pose(new Vector2(offset, near ? hop : 0f), after < 0f ? first : !first, after < 0f ? 8f : 0f);
            }

            if (after < 0f && Time.time >= nextGhost)
            {
                nextGhost = Time.time + 0.05f;
                a.Visual.SpawnGhost(PlayerColors.Get(pair.x), 0.2f);
                b.Visual.SpawnGhost(PlayerColors.Get(pair.y), 0.2f);
            }
            if (after >= 0f && !struck)
            {
                struck = true;
                // 늦게 들어온 화면에서는 이미 지나간 충돌을 다시 터뜨리지 않는다.
                if (after < 0.3f)
                {
                    a.Visual.Squash(0.35f);
                    b.Visual.Squash(0.35f);
                    if (TestEffects.Instance != null) TestEffects.Instance.AllyMeet(center);
                }
            }

            hud.alpha = near ? 0f : 1f - leave;
            TestArena.Instance.SetStage(leave, Color.Lerp(Color.white, GroundDark, leave));
            if (near && TestCamera.Instance != null)
            {
                var size = after < 0f ? Mathf.Lerp(FarView, NearView, run * run * run) : NearView - 0.05f * Mathf.Min(after, 2f);
                TestCamera.Instance.Focus(center + Vector2.up * ((0.5f - BugHeight) * 2f * size), 0.12f, size);
            }
            ShowLight(leave, after < 0f);
            ShowNames(after, t - TitleAt, near ? 1f : leave);
        }

        // ---------- 제목과 이름 ----------

        private void ShowUI(bool value)
        {
            title.Show(value ? "Ally" : null);
            foreach (var plate in plates) plate.gameObject.SetActive(value);
        }

        private void ShowNames(float nameAge, float titleAge, float size)
        {
            title.Show(titleAge >= 0f ? "Ally" : null);
            title.transform.localScale = Vector3.one * ((1f + Mathf.Exp(-Mathf.Max(0f, titleAge) * 15f)) * size);
            var slide = 1f - Mathf.Clamp01((nameAge - 0.08f) / 0.2f);
            for (var i = 0; i < plates.Length; i++)
            {
                plates[i].gameObject.SetActive(nameAge > 0.08f);
                var side = i == 0 ? -1f : 1f;
                var rect = plates[i].rectTransform;
                rect.anchoredPosition = new Vector2(side * (rect.sizeDelta.x / 2f - 20f + 900f * slide * slide * slide), -PlateTop);
                rect.localScale = Vector3.one * size;
            }
        }

        // ---------- 뒤에서 퍼지는 빛 ----------

        private void BuildLight()
        {
            lightTexture = new Texture2D(LightWidth, LightHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "AllyLight" };
            lightView = new GameObject("AllyLight").AddComponent<SpriteRenderer>();
            lightView.sprite = Sprite.Create(lightTexture, new Rect(0, 0, LightWidth, LightHeight), new Vector2(0.5f, 0.5f), LightHeight, 0, SpriteMeshType.FullRect);
            lightView.sortingOrder = LightOrder;
            pixels = new Color32[LightWidth * LightHeight];
            ways = new float[pixels.Length];
            distances = new float[pixels.Length];
            for (var y = 0; y < LightHeight; y++)
                for (var x = 0; x < LightWidth; x++)
                {
                    float dx = x + 0.5f - LightWidth / 2f, dy = y + 0.5f - LightHeight * BugHeight;
                    ways[y * LightWidth + x] = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) * Beams;
                    distances[y * LightWidth + x] = Mathf.Sqrt(dx * dx + dy * dy) / LightWidth;
                }
        }

        private void ShowLight(float alpha, bool rushing)
        {
            lightView.enabled = alpha > 0f;
            lightView.color = new Color(1f, 1f, 1f, alpha);
            if (Time.time < nextLight) return;
            nextLight = Time.time + LightFrame;

            var turn = Time.time * TurnSpeed / (Mathf.PI * 2f) * Beams;
            for (var i = 0; i < pixels.Length; i++)
            {
                var d = distances[i];
                float r, g, b;
                if ((int)(ways[i] + turn) % 2 == 0)
                {
                    float hot = Mathf.Max(0f, 1.05f - d * 1.5f), cold = Mathf.Min(1f, d * 1.5f);
                    r = 255f * hot + 60f * cold;
                    g = 226f * hot + 120f * cold;
                    b = 150f * hot + 104f * cold;
                }
                else
                {
                    r = 39f - 24f * d;
                    g = 96f - 63f * d;
                    b = 99f - 60f * d;
                }
                var core = Mathf.Max(0f, 1f - d * 3.4f) * 0.6f;
                // 색을 계단으로 나눠서 픽셀 그림처럼 보이게 한다.
                pixels[i] = new Color32(Step(r + (255f - r) * core), Step(g + (246f - g) * core), Step(b + (214f - b) * core), 255);
            }
            if (rushing)
                for (var n = 0; n < 28; n++)
                {
                    // 달려드는 동안 옆으로 스치는 바람
                    int y = Random.Range(0, LightHeight), from = Random.Range(0, LightWidth), to = Mathf.Min(LightWidth, from + Random.Range(26, 110));
                    for (var x = from; x < to; x++) pixels[y * LightWidth + x] = new Color32(255, 250, 226, 255);
                }
            lightTexture.SetPixelData(pixels, 0);
            lightTexture.Apply(false);
        }

        private static byte Step(float value) => (byte)Mathf.Clamp(Mathf.Round(value / 18f) * 18f, 0f, 255f);

        // 카메라가 움직인 다음에 화면에 꼭 맞춘다. 흔들리거나 기울어도 끝이 보이지 않게 조금 크게 둔다.
        private void LateUpdate()
        {
            if (!playing || lightView == null) return;
            var view = Camera.main;
            lightView.transform.SetPositionAndRotation((Vector2)view.transform.position, view.transform.rotation);
            var height = view.orthographicSize * 2f * 1.12f;
            lightView.transform.localScale = new Vector3(height * Mathf.Max(1f, view.aspect / ((float)LightWidth / LightHeight)), height, 1f);
        }
    }
}
