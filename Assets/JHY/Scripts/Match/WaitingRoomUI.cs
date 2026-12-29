using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 대기방: 모드 선택, 참가자 목록, 준비, 게임 시작. 경기가 끝난 뒤의 결과 화면으로도 쓴다.
    /// 방 코드와 복사 버튼도 이 창 안에 있지만 내용은 RoomUI가 채운다.
    /// </summary>
    public class WaitingRoomUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Text title;
        [Tooltip("개인전, 2대2 순서.")]
        [SerializeField] private Button[] modeTabs = new Button[2];
        [Tooltip("예전에 쓰던 나가기 탭과 화면 구석의 나가기 버튼. 지금은 ESC 창(PauseMenu)이 대신하므로 숨긴다.")]
        [SerializeField] private Button leaveTab;
        [SerializeField] private GameObject cornerLeave;

        [Header("참가자 줄")]
        [SerializeField] private Text[] numbers = new Text[4];
        [SerializeField] private Text[] names = new Text[4];
        [Tooltip("팀 이름과 점수.")]
        [SerializeField] private Text[] notes = new Text[4];
        [SerializeField] private Button[] readyButtons = new Button[4];
        [SerializeField] private Text[] readyTexts = new Text[4];
        [Tooltip("방장 자신의 줄로 옮겨 다닌다.")]
        [SerializeField] private Button startButton;
        [SerializeField] private Text startText;

        [Header("아래 줄")]
        [SerializeField] private Text rule;
        [SerializeField] private Text hint;
        [SerializeField] private Button shuffleButton;

        [Header("그림")]
        [SerializeField] private Sprite tab;
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        private static readonly Color Ink = new Color32(0x33, 0x26, 0x1A, 0xFF);
        private static readonly Color Faded = new Color32(0xB3, 0xA9, 0x99, 0xFF);
        private static readonly Color Disabled = new Color32(0x84, 0x79, 0x6B, 0xFF);
        private static readonly Color Waiting = new Color32(0x50, 0x44, 0x36, 0xFF);
        private static readonly Color TeamA = new Color32(0x28, 0x5A, 0xAA, 0xFF);
        private static readonly Color TeamB = new Color32(0xB0, 0x48, 0x1E, 0xFF);

        private MatchManager match;
        private float hintHome;
        private const float SlideSeconds = 0.4f, SlideFrom = 1080f;
        private RectTransform window;
        private Vector2 windowHome;
        private float slide = 1f;
        // 화면 오른쪽 아래의 설정 버튼. 창과 함께 올라온다.
        private const float GearSize = 96f, GearIcon = 64f, GearMargin = 48f;
        private static readonly Vector2 GearHome = new Vector2(-GearMargin - GearSize / 2f, GearMargin + GearSize / 2f);
        private RectTransform gear;
        private bool atArena = true;
        private int shownPlayers;

        private void Awake() => PixelUI.SetSprites(panel.GetComponent<Image>().sprite, buttonGreen, buttonGray);

        private void Start()
        {
            match = MatchManager.Instance;
            hintHome = hint.rectTransform.anchoredPosition.x;
            window = panel.GetComponent<RectTransform>();
            windowHome = window.anchoredPosition;
            leaveTab.gameObject.SetActive(false);
            cornerLeave.SetActive(false);
            CreateGear();
            PauseMenu.Create(GetComponentInParent<Canvas>().rootCanvas.transform);
            var content = names[0].transform.parent;
            EmoteBar.Create(content, content.Find("Footer").GetComponent<Image>().sprite, title, names);
            for (var i = 0; i < modeTabs.Length; i++)
            {
                var value = (MatchMode)i;
                modeTabs[i].onClick.AddListener(() => { if (match.Mode != value) match.SetMode(value); });
            }
            for (var i = 0; i < readyButtons.Length; i++)
            {
                var slot = i;
                readyButtons[i].onClick.AddListener(() => Press(slot));
            }
            startButton.onClick.AddListener(match.StartGame);
            shuffleButton.onClick.AddListener(match.ShuffleTeams);
            match.Changed += Refresh;
            RoomManager.Instance.Changed += Refresh;
            Refresh();
        }

        // 카메라가 맵에 도착하면 창이 아래에서 올라온다.
        private void Update()
        {
            if (atArena != TestCamera.AtArena) Refresh();
            if (slide >= 1f) return;
            slide = Mathf.Min(1f, slide + Mathf.Min(Time.deltaTime, 0.034f) / SlideSeconds);
            var left = 1f - slide;
            // 살짝 지나쳤다가 제자리로 온다.
            Slide(SlideFrom * left * left * (2.2f * left - 1.2f));
        }

        private void Slide(float down)
        {
            window.anchoredPosition = windowHome + Vector2.down * down;
            gear.anchoredPosition = GearHome + Vector2.down * down;
        }

        private void CreateGear()
        {
            var button = PixelUI.NewButton(panel.transform.parent, GearHome, Vector2.one * GearSize, "", PixelUI.Gray, PauseMenu.OpenSettings);
            gear = (RectTransform)button.transform;
            gear.anchorMin = gear.anchorMax = new Vector2(1f, 0f);
            gear.anchoredPosition = GearHome;
            var icon = PixelUI.NewImage("Gear", gear, Vector2.zero, Vector2.one * GearIcon, PixelArt.Gear);
            icon.type = Image.Type.Simple;
            icon.color = PickColors.Ink;
            icon.raycastTarget = false;
            gear.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (match != null) match.Changed -= Refresh;
            if (RoomManager.Instance != null) RoomManager.Instance.Changed -= Refresh;
        }

        // 내 줄에서는 준비, 방장이면 빈 자리와 봇의 줄에서 봇을 넣고 뺀다.
        private void Press(int slot)
        {
            if (slot >= match.PlayerCount) match.AddBot();
            else if (slot == match.LocalSlot)
            {
                var ready = !match.GetPlayer(slot).Ready;
                match.SetReady(ready);
                if (ready) GameSound.Play("Ready");
            }
            else match.RemoveBot(slot);
        }

        private void Refresh()
        {
            var me = match.LocalSlot;
            // 방 만들기가 다 끝나고 카메라가 맵에 도착한 뒤에 연다. 먼저 열면 메인 메뉴와 겹쳐 보인다.
            atArena = TestCamera.AtArena;
            var show = atArena && me >= 0 && RoomManager.Instance.Session != null && (match.Phase == MatchPhase.Lobby || match.Phase == MatchPhase.MatchEnd);
            if (show && !panel.activeSelf)
            {
                slide = 0f;
                Slide(SlideFrom);
            }
            // 열려 있는 동안 사람이 늘면 알려 준다.
            if (show && panel.activeSelf && match.PlayerCount > shownPlayers) GameSound.Play("Join");
            shownPlayers = match.PlayerCount;
            panel.SetActive(show);
            gear.gameObject.SetActive(show);
            if (!show) return;

            var teams = match.Mode == MatchMode.Teams;
            title.text = "대기방";
            for (var i = 0; i < modeTabs.Length; i++)
            {
                modeTabs[i].interactable = match.IsServer;
                modeTabs[i].image.sprite = tab;
                modeTabs[i].image.color = PickColors.Of((MatchMode)i == match.Mode);
            }

            var readyCount = 0;
            for (var i = 0; i < names.Length; i++)
            {
                var used = i < match.PlayerCount;
                numbers[i].color = names[i].color = used ? Ink : Faded;
                readyButtons[i].gameObject.SetActive(used || match.IsServer);
                notes[i].text = "";
                if (!used)
                {
                    names[i].text = "빈 자리";
                    readyButtons[i].interactable = true;
                    PickColors.SetButton(readyButtons[i], buttonGray);
                    readyTexts[i].text = "봇 추가";
                    continue;
                }
                var player = match.GetPlayer(i);
                if (player.Ready) readyCount++;

                var tags = new List<string>();
                if (player.ClientId == NetworkManager.ServerClientId) tags.Add("방장");
                if (i == me) tags.Add("나");
                // 내 버튼에는 '준비취소'가 적히므로 준비한 것은 이름 옆에 적는다.
                if (i == me && player.Ready) tags.Add("준비완료");
                names[i].text = match.NameOf(i) + (tags.Count > 0 ? $"  <size=24><color=#504436>({string.Join(" · ", tags)})</color></size>" : "");
                if (teams) notes[i].text = player.Team == 0 ? "A팀" : "B팀";
                notes[i].color = !teams ? Ink : player.Team == 0 ? TeamA : TeamB;

                var canRemove = player.IsBot && match.IsServer;
                readyButtons[i].interactable = i == me || canRemove;
                // 누구의 화면에서든, 내 것이든 남의 것이든 준비한 사람이 초록색이다.
                PickColors.SetButton(readyButtons[i], player.Ready && !canRemove ? buttonGreen : buttonGray);
                readyTexts[i].text = canRemove ? "봇 빼기" : i == me ? player.Ready ? "준비취소" : "준비하기" : player.Ready ? "준비완료" : "준비 전";
            }

            var canStart = match.CanStart;
            startButton.gameObject.SetActive(match.IsServer);
            startButton.interactable = canStart;
            PickColors.SetButton(startButton, canStart ? buttonGreen : buttonGray);
            if (!canStart) startText.color = Disabled;
            var start = startButton.transform.position;
            start.y = readyButtons[me].transform.position.y;
            startButton.transform.position = start;

            const int points = MatchRules.PointsToFinish;
            rule.text = teams ? $"4명, 2명씩 한 팀 · 같은 팀은 피해 없음 · {points}점 먼저" : $"2~4명 · 끝까지 살아남으면 승리 · {points}점 먼저";

            var canShuffle = match.IsServer && teams && match.PlayerCount > 2;
            shuffleButton.gameObject.SetActive(canShuffle);
            hint.rectTransform.anchoredPosition = new Vector2(hintHome - (canShuffle ? 232f : 0f), hint.rectTransform.anchoredPosition.y);
            var missing = MatchRules.MinPlayers(match.Mode) - match.PlayerCount;
            hint.color = canStart ? PickColors.Good : Waiting;
            hint.text = missing > 0 ? $"{missing}명 더 필요합니다" + (match.IsServer ? " (봇도 가능)" : "")
                : !canStart ? $"준비 {readyCount}/{match.PlayerCount}"
                : match.IsServer ? "모두 준비 완료!" : "방장이 시작하기를 기다리는 중";
        }
    }
}
