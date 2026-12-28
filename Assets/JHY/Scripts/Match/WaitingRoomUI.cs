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
        [SerializeField] private Button leaveTab;
        [Tooltip("경기 중에 화면 구석에 뜨는 나가기 버튼. 대기방에서는 탭이 대신한다.")]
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
        [SerializeField] private Sprite tabSelected;
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        private static readonly Color Ink = new Color32(0x18, 0x18, 0x18, 0xFF);
        private static readonly Color Faded = new Color32(0xA0, 0xA0, 0xA0, 0xFF);
        private static readonly Color Disabled = new Color32(0x6E, 0x6E, 0x6E, 0xFF);
        private static readonly Color Waiting = new Color32(0x5A, 0x5A, 0x5A, 0xFF);
        private static readonly Color Good = new Color32(0x1C, 0x5C, 0x42, 0xFF);
        private static readonly Color TeamA = new Color32(0x28, 0x5A, 0xAA, 0xFF);
        private static readonly Color TeamB = new Color32(0xB0, 0x48, 0x1E, 0xFF);

        private MatchManager match;
        private float hintHome;

        private void Start()
        {
            match = MatchManager.Instance;
            hintHome = hint.rectTransform.anchoredPosition.x;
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
            leaveTab.onClick.AddListener(() => _ = RoomManager.Instance.LeaveRoomAsync());
            startButton.onClick.AddListener(match.StartGame);
            shuffleButton.onClick.AddListener(match.ShuffleTeams);
            match.Changed += Refresh;
            RoomManager.Instance.Changed += Refresh;
            Refresh();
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
            else if (slot == match.LocalSlot) match.SetReady(!match.GetPlayer(slot).Ready);
            else match.RemoveBot(slot);
        }

        private void Refresh()
        {
            var me = match.LocalSlot;
            // 방 만들기가 다 끝난 뒤에 연다. 먼저 열면 메인 메뉴와 겹쳐 보인다.
            var show = me >= 0 && RoomManager.Instance.Session != null && (match.Phase == MatchPhase.Lobby || match.Phase == MatchPhase.MatchEnd);
            panel.SetActive(show);
            cornerLeave.SetActive(!show);
            if (!show) return;

            var teams = match.Mode == MatchMode.Teams;
            var ended = match.Phase == MatchPhase.MatchEnd;
            title.text = !ended ? "대기방" : match.WinnerTeam == match.LocalTeam ? "최종 승리!" : "최종 패배";
            for (var i = 0; i < modeTabs.Length; i++)
            {
                modeTabs[i].interactable = match.IsServer;
                modeTabs[i].image.sprite = (MatchMode)i == match.Mode ? tabSelected : tab;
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
                    readyButtons[i].image.sprite = buttonGray;
                    readyTexts[i].text = "봇 추가";
                    continue;
                }
                var player = match.GetPlayer(i);
                if (player.Ready) readyCount++;

                var tags = new List<string>();
                if (player.ClientId == NetworkManager.ServerClientId) tags.Add("방장");
                if (i == me) tags.Add("나");
                names[i].text = match.NameOf(i) + (tags.Count > 0 ? $"  <size=28><color=#5a5a5a>({string.Join(" · ", tags)})</color></size>" : "");
                if (teams) notes[i].text = player.Team == 0 ? "A팀" : "B팀";
                if (ended) notes[i].text += $" {player.Points}점";
                notes[i].color = !teams ? Ink : player.Team == 0 ? TeamA : TeamB;

                var canRemove = player.IsBot && match.IsServer;
                readyButtons[i].interactable = i == me || canRemove;
                readyButtons[i].image.sprite = player.Ready && !canRemove ? buttonGreen : buttonGray;
                readyTexts[i].text = canRemove ? "봇 빼기" : player.Ready ? "준비완료" : i == me ? "준비하기" : "준비 전";
            }

            var canStart = match.CanStart;
            startButton.gameObject.SetActive(match.IsServer);
            startButton.interactable = canStart;
            startButton.image.sprite = canStart ? buttonGreen : buttonGray;
            startText.color = canStart ? Ink : Disabled;
            var start = startButton.transform.position;
            start.y = readyButtons[me].transform.position.y;
            startButton.transform.position = start;

            var points = MatchRules.PointsToFinish(match.Mode, match.PlayerCount);
            rule.text = teams ? $"4명, 2명씩 한 팀 · 같은 팀은 피해 없음 · {points}점 먼저" : $"2~4명 · 끝까지 살아남으면 승리 · {points}점 먼저";

            var canShuffle = match.IsServer && teams && match.PlayerCount > 2;
            shuffleButton.gameObject.SetActive(canShuffle);
            hint.rectTransform.anchoredPosition = new Vector2(hintHome - (canShuffle ? 232f : 0f), hint.rectTransform.anchoredPosition.y);
            var missing = MatchRules.MinPlayers(match.Mode) - match.PlayerCount;
            hint.color = canStart ? Good : Waiting;
            hint.text = missing > 0 ? $"{missing}명 더 필요합니다" + (match.IsServer ? " (봇도 가능)" : "")
                : !canStart ? $"준비 {readyCount}/{match.PlayerCount}"
                : match.IsServer ? "모두 준비 완료!" : "방장이 시작하기를 기다리는 중";
        }
    }
}
