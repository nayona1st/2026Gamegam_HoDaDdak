using System;
using System.Collections.Generic;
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
            [Tooltip("곤충 머리 위를 따라다니는 이름표.")]
            public Text Tag;
            [NonSerialized] public LeafHud Hud;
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

        // 승패 그림은 커서 가운데의 곤충을 가리지 않게 조금 올린다.
        private const float CountdownHeight = 385f, ResultHeight = 300f;
        // 남은 시간: 화면 위에서 떨어진 거리, 이만큼 남으면 빨개진다(초)
        private const float TimeHeight = 60f;
        private const int TimeWarning = 5;
        private static readonly Color TimeRed = new Color32(255, 78, 54, 255);
        private static readonly string[] CountPictures = { "Count1", "Count2", "Count3" };

        /// <summary>나와 우리 팀의 이름표가 차지하는 화면 영역.</summary>
        internal static readonly List<Rect> TagAreas = new List<Rect>();

        private MatchManager match;
        private MatchPhase shownPhase;
        private float fightStartedAt, bigTextAt;
        private string shownBigText;
        private Lettering lettering;
        private Camera cam;
        private Vector2 bigTextHome, drawingHome, drawingSize;
        private float drawingAt;
        // '줴줴이야' 사진의 자리와 가장 큰 크기. 위의 승패 글자와 아래의 배율 사이에 놓는다.
        private static readonly Vector2 PhotoPlace = new Vector2(0f, -92f), PhotoSize = new Vector2(960f, 520f);
        private EdgeArrows edgeArrows;
        private Text timeText;
        private int shownTime = -1;
        private float timeAt;
        // 화살표를 달아 준 우리 편인지
        private readonly bool[] mates = new bool[MatchRules.MaxPlayers];
        // 이름표의 화살표
        private readonly Image[] tagArrows = new Image[MatchRules.MaxPlayers];
        // 내 곤충에는 이름 대신 이렇게 쓴다.
        private const string MyTag = "나";
        // 글자의 가운데에서 화살표까지
        private const float TagGap = 34f;
        // 곤충의 가운데에서 머리 위까지(유닛)
        private const float HeadHeight = 0.75f;
        // 화살표 그림 한 칸의 크기: 나, 우리 팀
        private const float MyArrow = 10f, MateArrow = 5f;

        private void Start()
        {
            match = MatchManager.Instance;
            cam = Camera.main;
            bigTextHome = bigText.rectTransform.anchoredPosition;
            drawingHome = winnerDrawing.rectTransform.anchoredPosition;
            drawingSize = winnerDrawing.rectTransform.sizeDelta;
            BuildHud();
            match.Changed += Refresh;
            Refresh();
        }

        // 네모 칸으로 된 예전 표시를 숨기고, 잎과 도토리로 새로 만든다.
        private void BuildHud()
        {
            for (var i = 0; i < bars.Length; i++)
            {
                bars[i].Hud = LeafHud.Create(bars[i].Root);
                // 이름은 숲에 묻히지 않게 테두리를 두르고, 아래에 큰 화살표를 단다.
                bars[i].Tag.gameObject.AddComponent<PixelOutline>();
                var arrow = tagArrows[i] = PixelUI.NewImage("Arrow", bars[i].Tag.transform, Vector2.zero, Vector2.zero, PixelArt.ArrowSide);
                arrow.type = Image.Type.Simple;
                arrow.raycastTarget = false;
                arrow.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
            edgeArrows = EdgeArrows.Create(hud.transform);
            AllyScene.Create(hud.transform.parent, hud);
            PracticeRoom.Create(hud.transform.parent);
            AllyMarks.Create(hud.transform, System.Array.ConvertAll(bars, bar => bar.Hud));
            hud.transform.Find("ScoreBack").gameObject.SetActive(false);
            Restyle(scoreText, 60, 48f);
            roundText.gameObject.SetActive(false);

            timeText = PixelUI.NewText("Time", hud.transform, new Vector2(0f, -TimeHeight), new Vector2(240f, 80f), "", 72);
            timeText.rectTransform.anchorMin = timeText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            timeText.gameObject.AddComponent<PixelOutline>();

            // 가운데에는 글꼴 대신 붓글씨 그림을 띄운다.
            bigText.enabled = false;
            lettering = Lettering.Create(bigText);
        }

        private static void Restyle(Text text, int size, float height)
        {
            PixelFont.Set(text, size);
            text.color = PickColors.Cream;
            text.gameObject.AddComponent<PixelOutline>();
            var rect = text.rectTransform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, height);
        }

        private void OnDestroy()
        {
            if (match != null) match.Changed -= Refresh;
        }

        private void Refresh()
        {
            var online = match.LocalSlot >= 0;
            var phase = match.IsRecovering ? MatchPhase.Restoring : online ? match.Phase : MatchPhase.Lobby;
            // 연습장의 인벤토리는 재정비 화면을 그대로 쓴다.
            var shopping = phase == MatchPhase.Build || PracticeRoom.IsOpen;
            var inArena = !shopping && (phase == MatchPhase.Countdown || phase == MatchPhase.Fight || phase == MatchPhase.RoundEnd);

            foreach (var item in roomOnly) item.SetActive(phase == MatchPhase.Lobby);
            buildPanel.SetActive(shopping);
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
            // 셋 이상의 개인전은 양쪽으로 나눌 수 없어서 점수를 적지 않는다.
            scoreText.text = IsBrawl || match.IsPractice ? "" : $"{TeamPoints(LeftTeam)} : {TeamPoints(1 - LeftTeam)}";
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

        // 팀끼리 모아 가운데 점수의 양쪽에 놓고, 개인전이면 고르게 늘어놓는다.
        private void LayOut(MatchPhase phase)
        {
            var count = match.PlayerCount;
            int left = 0, right = 0;
            for (var i = 0; i < bars.Length; i++)
            {
                var bar = bars[i];
                bar.Root.gameObject.SetActive(i < count);
                if (i >= count) continue;

                var player = match.GetPlayer(i);
                float x;
                if (IsBrawl)
                {
                    x = (i - (count - 1) / 2f) * (count == 3 ? 440f : 380f);
                }
                else
                {
                    var onLeft = player.Team == LeftTeam;
                    var order = onLeft ? left++ : right++;
                    x = count <= 2 ? 340f : order == 0 ? 280f : 620f;
                    if (onLeft) x = -x;
                }
                bar.Root.anchoredPosition = new Vector2(x, 0f);

                var label = match.NameOf(i);
                if (!player.Connected) label += " (나감)";
                if (i == match.LocalSlot) label = MyTag + " · " + label;
                bar.Hud.ShowPlayer(label, PlayerColors.Get(i), player.Rounds, player.Connected);
                var mine = i == match.LocalSlot;
                bar.Tag.text = mine ? MyTag : match.NameOf(i);
                mates[i] = !mine && TestArena.Friends(i, match.LocalSlot);
                PixelFont.Set(bar.Tag, mine ? 60 : mates[i] ? 48 : 24);
                // 나와 우리 팀(임시동맹 포함)은 저마다의 색, 상대는 흰색이다.
                bar.Tag.color = mine || mates[i] ? PlayerColors.Get(i) : Color.white;
                bar.Tag.transform.localScale = Vector3.one;
                tagArrows[i].enabled = mine || mates[i];
                tagArrows[i].color = PlayerColors.Get(i);
                // 싸우는 동안 상대의 이름은 눈에 덜 띄게 한다.
                if (!mine && !mates[i] && phase == MatchPhase.Fight) bar.Tag.color *= new Color(1f, 1f, 1f, 0.6f);
            }
        }

        // 카메라가 움직인 뒤에 이름표를 옮겨야 떨리지 않는다.
        private void LateUpdate()
        {
            TagAreas.Clear();
            for (var i = 0; i < bars.Length; i++)
                if (match.LocalSlot < 0 || i >= match.PlayerCount) edgeArrows.Hide(i);
            if (!hud.activeSelf || match.LocalSlot < 0) return;
            UpdateBigText();
            UpdateTime();
            ShakeDrawing();

            for (var i = 0; i < bars.Length && i < match.PlayerCount; i++)
            {
                var bar = bars[i];
                var bug = match.GetBug(i);
                // 되살아나기를 기다리는 동안에는 곤충이 안 보이므로 이름도 감춘다.
                var state = TestBug.BySlot[i];
                var hidden = state != null && state.IsReviving;
                var visible = bug != null && bug.IsAlive && !hidden;
                // 화면 밖으로 날아갔으면 이름표 대신 화면 끝의 화살표로 알려 준다.
                var away = false;
                // 시작 전에는 카메라가 한 명씩 비추느라 다른 사람이 화면 밖에 있으므로, 싸우는 동안에만 쓴다.
                var holding = FinishScene.IsHolding || AllyScene.IsPlaying;
                if (visible && !holding && match.Phase == MatchPhase.Fight) away = edgeArrows.Show(i, bug.transform.position, i == match.LocalSlot ? MyTag : match.NameOf(i), PlayerColors.Get(i));
                else edgeArrows.Hide(i);
                bar.Tag.gameObject.SetActive(visible && !away && !holding);
                if (bug != null) bar.Hud.ShowPercent(bug.Percent.Value, bug.IsAlive);
                if (bug == null) continue;
                var mine = i == match.LocalSlot;
                // 임시동맹은 싸우는 중에 맺어지고, 둘만 남으면 풀린다.
                if (!mine && mates[i] != TestArena.Friends(i, match.LocalSlot)) LayOut(match.Phase);
                if (mine || mates[i])
                {
                    ShowArrowTag(bar.Tag, bug.transform.position, i, mine);
                    if (!bar.Tag.gameObject.activeSelf) continue;
                    // 글자와 그 아래의 화살표를 합친 자리
                    var unit = bar.Tag.transform.lossyScale.x;
                    var size = new Vector2(Mathf.Max(bar.Tag.preferredWidth, 90f), 136f) * unit;
                    TagAreas.Add(new Rect((Vector2)bar.Tag.transform.position + Vector2.down * (34f * unit) - size / 2f, size));
                }
                else bar.Tag.transform.position = cam.WorldToScreenPoint(bug.transform.position + Vector3.up * 1.2f);
            }
        }

        // 나와 우리 팀 위에는 이름과 통통 튀는 화살표를 띄운다. 내 것은 시작하기 전에 더 크게 알려 준다.
        private void ShowArrowTag(Text label, Vector3 bug, int slot, bool mine)
        {
            var intro = mine && match.Phase == MatchPhase.Countdown;
            var bounce = Mathf.Abs(Mathf.Sin(Time.time * (intro ? 7f : 4f)));
            var scale = intro ? 1.2f + 0.1f * bounce : 1f;
            label.transform.localScale = Vector3.one * scale;

            // 화살표 끝이 곤충 머리 바로 위에 오게 하고, 글자는 그 위에 놓는다. 화면이 멀어져도 서로 겹치지 않는다.
            var arrow = tagArrows[slot];
            var pixel = mine ? MyArrow : MateArrow;
            var height = arrow.sprite.rect.width * pixel;
            arrow.rectTransform.sizeDelta = arrow.sprite.rect.size * pixel;
            arrow.rectTransform.anchoredPosition = Vector2.down * (height / 2f + TagGap);
            // 내 화살표는 플레이어 색과 하양을 오가며 반짝인다.
            if (mine) arrow.color = Color.Lerp(PlayerColors.Get(slot), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
            Vector2 head = cam.WorldToScreenPoint(bug + Vector3.up * HeadHeight);
            label.transform.position = head + Vector2.up * ((height + TagGap + 14f * bounce) * label.transform.lossyScale.x);
        }

        // 시간 초과까지 남은 시간. 다 되면 '시간 초과' 안내가 대신 나온다.
        private void UpdateTime()
        {
            timeText.enabled = match.Phase == MatchPhase.Fight && !TestArena.SuddenDeath && !match.IsPractice;
            if (!timeText.enabled) return;
            var left = Mathf.CeilToInt(TestArena.TimeLeft);
            var hurry = left <= TimeWarning;
            if (left != shownTime)
            {
                shownTime = left;
                timeAt = Time.time;
                timeText.text = left.ToString();
                if (hurry && left > 0) GameSound.Play("Tick", 1f, 1f + 0.05f * (TimeWarning - left));
                timeText.color = hurry ? TimeRed : PickColors.Cream;
            }
            // 얼마 안 남았으면 1초마다 튀어나왔다가 돌아온다.
            timeText.transform.localScale = Vector3.one * (hurry ? 1f + 0.4f * Mathf.Exp(-(Time.time - timeAt) * 9f) : 1f);
        }

        private void UpdateBigText()
        {
            // 숫자를 세는 동안에는 "나"와 겹치지 않게 위로 올린다.
            bigText.rectTransform.anchoredPosition = match.Phase == MatchPhase.Countdown ? new Vector2(bigTextHome.x, CountdownHeight) : match.Phase == MatchPhase.RoundEnd ? new Vector2(bigTextHome.x, ResultHeight) : bigTextHome;
            string picture = null;
            switch (match.Phase)
            {
                case MatchPhase.Countdown:
                    // 동맹 연출이 나오는 동안에는 아직 세지 않는다.
                    var count = Mathf.CeilToInt(match.PhaseTimeLeft);
                    if (count <= CountPictures.Length) picture = CountPictures[Mathf.Max(1, count) - 1];
                    break;
                case MatchPhase.Fight:
                    if (Time.time - fightStartedAt < 0.7f) picture = "Go";
                    break;
                case MatchPhase.RoundEnd:
                    var won = match.WinnerTeam == match.LocalTeam;
                    // 최종 승패는 여기서만 크게 보여 주고, 대기방에는 남기지 않는다.
                    picture = match.IsDecided ? (won ? "FinalWin" : "FinalLose") : match.PointScored ? (won ? "PointWin" : "PointLose") : won ? "Win" : "Lose";
                    break;
            }

            // 글자가 바뀔 때마다 크게 튀어나왔다가 제자리로 온다.
            if (picture != shownBigText)
            {
                shownBigText = picture;
                lettering.Show(picture);
                // 승패의 소리는 그림과 이름이 같다. 숫자와 시작은 TestEffects가 낸다.
                if (match.Phase == MatchPhase.RoundEnd) GameSound.Jingle(picture);
                bigTextAt = Time.time;
            }
            bigText.transform.localScale = Vector3.one * (1f + 0.7f * Mathf.Exp(-(Time.time - bigTextAt) * 11f));
        }

        // 이긴 사람의 그림은 확 튀어나와서 약 올리듯 흔들거린다.
        private void ShakeDrawing()
        {
            if (!winnerDrawing.gameObject.activeSelf) return;
            var age = Time.time - drawingAt;
            var pop = Mathf.Clamp01(age / 0.25f) - 1f;
            winnerDrawing.transform.localScale = Vector3.one * (1f + 2.7f * pop * pop * pop + 1.7f * pop * pop);
            winnerDrawing.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 9f) * 4f);
        }

        private bool WinnerHasTaunt()
        {
            for (var i = 0; i < match.PlayerCount; i++)
            {
                if (match.GetPlayer(i).Team != match.WinnerTeam) continue;
                var build = match.GetLoadout(i);
                if (!build.Wears(EffectDatabase.Taunt)) continue;
                // 고른 사진이 있으면 사진을, 없으면 이긴 곤충을 띄운다.
                var photo = match.GetPhoto(i);
                winnerDrawing.sprite = photo != null ? photo : CharacterSprites.Get(build.Character, i).Idle[0];
                winnerDrawing.preserveAspect = true;
                winnerDrawing.rectTransform.anchoredPosition = photo != null ? PhotoPlace : drawingHome;
                winnerDrawing.rectTransform.sizeDelta = photo != null ? PhotoSize : drawingSize;
                drawingAt = Time.time;
                // 승리 소리가 한 번 울린 다음에 놀린다. 세 가지가 판마다 돌아가고, 모두에게 같은 것이 들린다.
                if (winnerDrawing.sprite != null) GameSound.Play("Taunt" + (1 + match.Round % 3), delay: 0.7f);
                return winnerDrawing.sprite != null;
            }
            return false;
        }
    }
}
