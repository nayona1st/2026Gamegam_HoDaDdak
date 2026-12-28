using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>전투 화면: 넉백 배율, 이름표, 점수, 카운트다운과 결과 글자.</summary>
    public class MatchUI : MonoBehaviour
    {
        [Serializable]
        private class PlayerBar
        {
            public RectTransform Root;
            public Text Name;
            [Tooltip("플레이어 색을 보여 주는 칸.")]
            public Image Chip;
            [Tooltip("넉백 배율. 오를수록 빨개진다.")]
            public Text Percent;
            [Tooltip("곤충 머리 위를 따라다니는 이름표.")]
            public Text Tag;
            [Tooltip("내 칸에만 켜는 노란 배경.")]
            public GameObject Mine;
            [NonSerialized] public Image Shock, Weak;
            [NonSerialized] public float Shown;
            [NonSerialized] public float ChangedAt = -10f;
        }

        [Header("방 화면에서 경기 중에 숨길 것")]
        [SerializeField] private GameObject[] roomOnly;
        [SerializeField] private GameObject buildPanel;
        [Tooltip("방장이 바뀌는 동안 화면을 덮는 안내.")]
        [SerializeField] private GameObject recoverPanel;

        [Header("전투")]
        [SerializeField] private GameObject hud;
        [SerializeField] private PlayerBar[] bars = new PlayerBar[4];
        [SerializeField] private Text scoreText;
        [SerializeField] private Text roundText;
        [SerializeField] private Text bigText;
        [SerializeField] private Image winnerDrawing;

        [Header("이름표 옆 상태 아이콘")]
        [SerializeField] private Sprite shockIcon;
        [SerializeField] private Sprite weakIcon;

        private const float StatusSize = 30f;
        private const float CountdownHeight = 385f;

        /// <summary>내 이름표가 차지하는 화면 영역. 안 보이면 너비가 0이다.</summary>
        internal static Rect MyTagArea { get; private set; }

        private MatchManager match;
        private MatchPhase shownPhase;
        private float fightStartedAt, bigTextAt;
        private string shownBigText;
        private Camera cam;
        private Vector2 bigTextHome;

        private void Start()
        {
            match = MatchManager.Instance;
            cam = Camera.main;
            bigTextHome = bigText.rectTransform.anchoredPosition;
            foreach (var bar in bars)
            {
                bar.Shock = CreateStatus(bar.Tag, shockIcon);
                bar.Weak = CreateStatus(bar.Tag, weakIcon);
            }
            match.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (match != null) match.Changed -= Refresh;
        }

        private void Refresh()
        {
            var online = match.LocalSlot >= 0;
            var phase = match.IsRecovering ? MatchPhase.Restoring : online ? match.Phase : MatchPhase.Lobby;
            var inArena = phase == MatchPhase.Countdown || phase == MatchPhase.Fight || phase == MatchPhase.RoundEnd;

            foreach (var item in roomOnly) item.SetActive(phase == MatchPhase.Lobby);
            buildPanel.SetActive(phase == MatchPhase.Build);
            recoverPanel.SetActive(phase == MatchPhase.Restoring);
            hud.SetActive(inArena);
            bigText.gameObject.SetActive(inArena);
            if (!online || !inArena) foreach (var bar in bars) bar.Tag.gameObject.SetActive(false);

            if (phase != shownPhase)
            {
                shownPhase = phase;
                if (phase == MatchPhase.Fight) fightStartedAt = Time.time;
                winnerDrawing.gameObject.SetActive(phase == MatchPhase.RoundEnd && WinnerHasTaunt());
            }
            if (!online || !inArena) return;

            LayOut(phase);
            var points = MatchRules.PointsToFinish(match.Mode, match.PlayerCount);
            scoreText.text = IsBrawl ? "개인전" : $"{TeamPoints(LeftTeam)} : {TeamPoints(1 - LeftTeam)}";
            roundText.text = $"2판 이기면 1점 · {points}점 먼저";
        }

        // 셋 이상이 각자 싸우는 경기. 둘이면 팀전처럼 양쪽으로 나눠 보여 준다.
        private bool IsBrawl => match.Mode == MatchMode.FreeForAll && match.PlayerCount > 2;

        // 이름 순서대로 왼쪽에 놓이는 팀
        private static int LeftTeam => 0;

        private int TeamPoints(int team)
        {
            for (var i = 0; i < match.PlayerCount; i++)
                if (match.GetPlayer(i).Team == team) return match.GetPlayer(i).Points;
            return 0;
        }

        // 두 명이면 크게 양쪽에, 더 많으면 팀끼리 모아 작게 놓는다.
        private void LayOut(MatchPhase phase)
        {
            var count = match.PlayerCount;
            var width = count <= 2 ? 640f : 345f;
            int left = 0, right = 0;
            for (var i = 0; i < bars.Length; i++)
            {
                var bar = bars[i];
                bar.Root.gameObject.SetActive(i < count);
                if (i >= count) continue;

                var player = match.GetPlayer(i);
                var onLeft = IsBrawl ? i < 2 : player.Team == LeftTeam;
                var order = onLeft ? left++ : right++;
                var x = count <= 2 ? 560f : onLeft ? 755f - order * 370f : 385f + order * 370f;
                bar.Root.anchoredPosition = new Vector2(onLeft ? -x : x, 0f);
                bar.Root.sizeDelta = new Vector2(width, 108f);

                var text = new StringBuilder(match.NameOf(i));
                if (player.Connected)
                {
                    text.Append("  ").Append('●', player.Rounds).Append('○', Mathf.Max(0, MatchRules.RoundsPerPoint - player.Rounds));
                    if (IsBrawl) text.Append($"  {player.Points}점");
                }
                else
                {
                    text.Append("  (나감)");
                }
                bar.Name.text = text.ToString();
                bar.Chip.color = PlayerColors.Get(i);
                bar.Mine.SetActive(i == match.LocalSlot);
                bar.Tag.text = match.NameOf(i);
                bar.Tag.fontSize = i == match.LocalSlot ? 40 : 22;
                bar.Tag.color = i == match.LocalSlot ? new Color(1f, 0.93f, 0.4f)
                    : player.Team == match.LocalTeam ? new Color(0.65f, 1f, 0.6f) : Color.white;
                // 싸우는 동안 남의 이름은 눈에 덜 띄게 한다.
                if (i != match.LocalSlot && phase == MatchPhase.Fight) bar.Tag.color *= new Color(1f, 1f, 1f, 0.6f);
            }
        }

        // 카메라가 움직인 뒤에 이름표를 옮겨야 떨리지 않는다.
        private void LateUpdate()
        {
            MyTagArea = default;
            if (!hud.activeSelf || match.LocalSlot < 0) return;
            UpdateBigText();

            for (var i = 0; i < bars.Length && i < match.PlayerCount; i++)
            {
                var bar = bars[i];
                var bug = match.GetBug(i);
                // 되살아나기를 기다리는 동안에는 곤충이 안 보이므로 이름도 감춘다.
                var state = TestBug.BySlot[i];
                var hidden = state != null && state.IsReviving;
                bar.Tag.gameObject.SetActive(bug != null && bug.IsAlive && !hidden);
                ShowPercent(bar, bug);
                ShowStatus(bar, state, i == match.LocalSlot);
                if (bug == null) continue;
                if (i == match.LocalSlot)
                {
                    ShowMyTag(bar.Tag, bug.transform.position);
                    if (!bar.Tag.gameObject.activeSelf) continue;
                    var size = new Vector2(bar.Tag.preferredWidth, bar.Tag.preferredHeight) * bar.Tag.transform.lossyScale.x;
                    MyTagArea = new Rect((Vector2)bar.Tag.transform.position - size / 2f, size);
                }
                else bar.Tag.transform.position = cam.WorldToScreenPoint(bug.transform.position + Vector3.up * 1.2f);
            }
        }

        private static Image CreateStatus(Text tag, Sprite sprite)
        {
            var image = new GameObject("Status").AddComponent<Image>();
            image.transform.SetParent(tag.transform, false);
            image.rectTransform.sizeDelta = Vector2.one * StatusSize;
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        // 걸려 있는 상태를 이름 오른쪽에 차례로 놓는다.
        private static void ShowStatus(PlayerBar bar, TestBug bug, bool mine)
        {
            bar.Shock.enabled = bug != null && bug.ShockTimer > 0f;
            bar.Weak.enabled = bug != null && bug.Weakened;
            if (!bar.Shock.enabled && !bar.Weak.enabled) return;
            // 내 이름표는 두 줄이라 윗줄에 맞춘다.
            var at = new Vector2(bar.Tag.preferredWidth / 2f + StatusSize * 0.7f, mine ? bar.Tag.preferredHeight / 4f : 0f);
            if (bar.Shock.enabled)
            {
                bar.Shock.rectTransform.anchoredPosition = at;
                at.x += StatusSize * 1.1f;
            }
            bar.Weak.rectTransform.anchoredPosition = at;
        }

        // 맞아서 배율이 오르면 숫자가 튀어나왔다가 돌아온다.
        private static void ShowPercent(PlayerBar bar, BugHealth bug)
        {
            var percent = bug != null ? bug.Percent.Value : 0f;
            if (percent > bar.Shown + 1f) bar.ChangedAt = Time.time;
            bar.Shown = percent;
            var alive = bug != null && bug.IsAlive;
            bar.Percent.text = bug == null ? "" : alive ? $"{Mathf.RoundToInt(percent)}%" : "탈락";
            bar.Percent.color = alive ? PercentColor(percent) : new Color(0.6f, 0.6f, 0.6f);
            bar.Percent.transform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-(Time.time - bar.ChangedAt) * 9f));
        }

        private static Color PercentColor(float percent)
        {
            Color yellow = new Color(1f, 0.87f, 0.24f), orange = new Color(1f, 0.55f, 0.15f), red = new Color(1f, 0.25f, 0.2f);
            if (percent < 60f) return Color.Lerp(Color.white, yellow, percent / 60f);
            return percent < 120f ? Color.Lerp(yellow, orange, percent / 60f - 1f) : Color.Lerp(orange, red, percent / 60f - 2f);
        }

        // 내 곤충 위에는 통통 튀는 화살표를 띄우고, 시작하기 전에는 더 크게 알려 준다.
        private void ShowMyTag(Text label, Vector3 bug)
        {
            var intro = match.Phase == MatchPhase.Countdown;
            var bounce = Mathf.Abs(Mathf.Sin(Time.time * (intro ? 7f : 4f)));
            label.text = intro ? "이게 나!\n▼" : match.NameOf(match.LocalSlot) + "\n▼";
            label.transform.localScale = Vector3.one * (intro ? 1.5f + 0.15f * bounce : 1f);
            label.transform.position = cam.WorldToScreenPoint(bug + Vector3.up * (1.45f + 0.18f * bounce));
        }

        private void UpdateBigText()
        {
            // 숫자를 세는 동안에는 "이게 나!"와 겹치지 않게 위로 올린다.
            bigText.rectTransform.anchoredPosition = match.Phase == MatchPhase.Countdown ? new Vector2(bigTextHome.x, CountdownHeight) : bigTextHome;
            switch (match.Phase)
            {
                case MatchPhase.Countdown:
                    bigText.text = Mathf.Max(1, Mathf.CeilToInt(match.PhaseTimeLeft)).ToString();
                    break;
                case MatchPhase.Fight:
                    bigText.text = Time.time - fightStartedAt < 0.7f ? "싸워!" : "";
                    break;
                case MatchPhase.RoundEnd:
                    var won = match.WinnerTeam == match.LocalTeam;
                    bigText.text = match.PointScored ? (won ? "1점 획득!" : "1점 내줬다...") : won ? "이겼다!" : "졌다...";
                    break;
            }

            // 글자가 바뀔 때마다 크게 튀어나왔다가 제자리로 온다.
            if (bigText.text != shownBigText)
            {
                shownBigText = bigText.text;
                bigTextAt = Time.time;
            }
            bigText.transform.localScale = Vector3.one * (1f + 1.1f * Mathf.Exp(-(Time.time - bigTextAt) * 11f));
        }

        private bool WinnerHasTaunt()
        {
            for (var i = 0; i < match.PlayerCount; i++)
            {
                if (match.GetPlayer(i).Team != match.WinnerTeam) continue;
                var build = match.GetLoadout(i);
                var index = build.IndexWith(EffectDatabase.Taunt);
                if (index < 0) continue;
                winnerDrawing.sprite = PartSprites.Full(build.Drawings[index]);
                return winnerDrawing.sprite != null;
            }
            return false;
        }
    }
}
