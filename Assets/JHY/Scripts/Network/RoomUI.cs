using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>메인 메뉴(제목과 플레이, 커스터마이징, 설정, 게임 종료)와, 플레이를 누르면 바뀌는 메뉴(방 만들기, 방 참여하기, 연습장, 뒤로), 방 코드 표시.</summary>
    public class RoomUI : MonoBehaviour
    {
        [SerializeField] private RoomManager room;
        [SerializeField] private NicknamePopup nickname;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject roomPanel;
        [SerializeField] private Button createButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button copyButton;
        [SerializeField] private InputField codeInput;
        [SerializeField] private Text codeText;
        [SerializeField] private Text statusText;

        // 제목 그림의 한 칸을 화면에서 몇으로 보여 줄지. 창 그림과 같다.
        private const float TitlePixel = 8f;
        // 메뉴 버튼의 크기와, 맨 위 버튼의 높이(화면 아래에서), 버튼 사이의 간격
        private static readonly Vector2 ButtonSize = new Vector2(560f, 112f);
        private const float ButtonTop = 590f, ButtonStep = 125f;
        // 버튼 아래 안내 글자의 크기와, 화면 아래에서의 높이
        private const int StatusSize = 48;
        private const float StatusHeight = 60f;

        private GameObject joinPopup;
        private Text joinMessage;
        private Button joinConfirm, playButton, workshopButton, settingsButton, quitButton, practiceButton, backButton;
        // 플레이를 눌러서 방과 연습장을 고르는 중인지
        private bool choosingPlay, wasPlaying;

        // 튜토리얼을 할지 처음 한 번만 묻는다.
        private const string TutorialKey = "JHY.TutorialAsked";
        private GameObject tutorialPopup;
        private RectTransform lobby;
        private CanvasGroup lobbyGroup;

        private static RoomUI instance;
        private GameObject workshopPanel;
        // ESC로 창을 닫은 장면. 같은 ESC로 메뉴 창(PauseMenu)까지 열리지 않게 한다.
        private int closedFrame = -1;

        /// <summary>메인 메뉴에 다른 창 없이 서 있어서 ESC로 메뉴 창을 열어도 되는지.</summary>
        internal static bool IsMenuFree => instance != null && !instance.room.IsPlaying && !instance.room.IsBusy && !instance.choosingPlay && !instance.tutorialPopup.activeInHierarchy
            && TestCamera.Instance != null && TestCamera.Instance.AtMenu && instance.closedFrame != Time.frameCount
            && !instance.joinPopup.activeInHierarchy && !instance.nickname.gameObject.activeInHierarchy && !instance.workshopPanel.activeInHierarchy;

        private void Start()
        {
            BuildMenu();
            BuildJoinPopup();
            BuildTutorialPopup();
            workshopPanel = transform.Find("Workshop/Panel").gameObject;
            instance = this;
            Refresh();
        }

        private void OnEnable()
        {
            createButton.onClick.AddListener(OnCreate);
            joinButton.onClick.AddListener(OpenJoin);
            copyButton.onClick.AddListener(OnCopy);
            codeInput.onSubmit.AddListener(OnSubmitCode);
            room.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            createButton.onClick.RemoveListener(OnCreate);
            joinButton.onClick.RemoveListener(OpenJoin);
            copyButton.onClick.RemoveListener(OnCopy);
            codeInput.onSubmit.RemoveListener(OnSubmitCode);
            room.Changed -= Refresh;
        }

        private void Update()
        {
            // 닉네임 창이 위에 떠 있는 동안에는 뒤에 있는 창을 닫지 않는다.
            var escaped = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (!escaped) return;
            if (joinPopup.activeInHierarchy && !nickname.gameObject.activeSelf)
            {
                closedFrame = Time.frameCount;
                CloseJoin();
            }
            else if (tutorialPopup.activeInHierarchy)
            {
                closedFrame = Time.frameCount;
                tutorialPopup.SetActive(false);
            }
            else if (choosingPlay && !room.IsPlaying && !room.IsBusy && !nickname.gameObject.activeSelf)
            {
                closedFrame = Time.frameCount;
                ChoosePlay(false);
            }
        }

        // 카메라가 내려가면 제목과 버튼은 메뉴 자리에 남아 화면 위로 사라진다. 카메라가 움직인 다음에 맞춘다.
        private void LateUpdate()
        {
            var view = TestCamera.Instance;
            if (view == null) return;
            var show = !TestCamera.AtArena;
            if (lobbyPanel.activeSelf != show) lobbyPanel.SetActive(show);
            if (!show) return;
            lobby.anchoredPosition = Vector2.up * (view.MenuScroll * ((RectTransform)transform).rect.height);
            lobbyGroup.blocksRaycasts = view.AtMenu;
        }

        // ---------- 메인 메뉴 ----------

        // 씬의 버튼을 그대로 쓰고, 제목은 위쪽 가운데에, 버튼은 그 아래에 세로로 놓는다.
        private void BuildMenu()
        {
            lobbyPanel.GetComponent<Image>().enabled = false;
            lobby = lobbyPanel.GetComponent<RectTransform>();
            lobbyGroup = lobbyPanel.AddComponent<CanvasGroup>();
            PixelUI.Stretch(lobby);

            // 제목 그림을 못 읽으면 원래 글자 제목을 위쪽에 둔다.
            var words = lobby.Find("Title").GetComponent<RectTransform>();
            words.anchorMin = words.anchorMax = new Vector2(0.5f, 1f);
            words.anchoredPosition = new Vector2(0f, -160f);
            var sprite = Resources.Load<Sprite>("Title");
            if (sprite != null)
            {
                words.gameObject.SetActive(false);
                var title = PixelUI.NewImage("TitleImage", lobby, Vector2.zero, sprite.rect.size * TitlePixel, sprite);
                title.type = Image.Type.Simple;
                title.raycastTarget = false;
                var rect = title.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -40f);
            }

            playButton = NewMenuButton(MenuWords.Play, 0, OnPlay);
            workshopButton = lobby.Find("WorkshopButton").GetComponent<Button>();
            MenuButton.Restyle(workshopButton, MenuWords.Customize, ButtonTop - ButtonStep, ButtonSize);
            settingsButton = NewMenuButton(MenuWords.Settings, 2, PauseMenu.OpenSettings);
            quitButton = NewMenuButton(MenuWords.Quit, 3, PauseMenu.Quit);

            MenuButton.Restyle(createButton, MenuWords.Create, ButtonTop, ButtonSize);
            MenuButton.Restyle(joinButton, MenuWords.Join, ButtonTop - ButtonStep, ButtonSize);
            practiceButton = NewMenuButton(MenuWords.Practice, 2, () => StartPractice(false));
            backButton = NewMenuButton(MenuWords.Back, 3, () => ChoosePlay(false));
            ChoosePlay(false);

            // 안내 글자('방을 만드는 중...' 등)도 버튼과 같은 모양으로 쓴다.
            statusText.color = PickColors.Paper;
            PixelFont.Set(statusText, StatusSize);
            statusText.rectTransform.anchoredPosition = new Vector2(0f, StatusHeight);
            if (statusText.TryGetComponent<Outline>(out var outline)) outline.enabled = false;
            statusText.gameObject.AddComponent<SharpText>();
        }

        private Button NewMenuButton(string[] word, int row, UnityEngine.Events.UnityAction pressed)
        {
            var button = PixelUI.NewButton(lobby, Vector2.zero, ButtonSize, "", PixelUI.Gray, pressed);
            MenuButton.Restyle(button, word, ButtonTop - ButtonStep * row, ButtonSize);
            return button;
        }

        // 메인 메뉴와 플레이 메뉴를 바꿔 보여 준다. 버튼은 같은 자리를 쓴다.
        private void ChoosePlay(bool value)
        {
            choosingPlay = value;
            foreach (var button in new[] { playButton, workshopButton, settingsButton, quitButton }) button.gameObject.SetActive(!value);
            foreach (var button in new[] { practiceButton, createButton, joinButton, backButton }) button.gameObject.SetActive(value);
        }

        private void OnPlay()
        {
            if (PlayerPrefs.GetInt(TutorialKey, 0) != 0)
            {
                ChoosePlay(true);
                return;
            }
            tutorialPopup.SetActive(true);
            GameSound.Play("Ui_Open");
        }

        private void StartPractice(bool tutorial)
        {
            PracticeRoom.Prepare(tutorial);
            _ = room.StartPracticeAsync();
        }

        // ---------- 튜토리얼을 할지 묻는 창 ----------

        private void BuildTutorialPopup()
        {
            var area = PixelUI.NewRect("TutorialPopup", lobbyPanel.transform, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            tutorialPopup = area.gameObject;
            PixelUI.NewBackdrop(area, () => tutorialPopup.SetActive(false));

            var panel = PixelUI.NewImage("Panel", area, Vector2.zero, new Vector2(880f, 512f), PixelUI.Frame).transform;
            PixelUI.NewText("Title", panel, new Vector2(0f, 160f), new Vector2(800f, 88f), "처음이신가요?", 84);
            PixelUI.NewText("Text", panel, new Vector2(0f, 24f), new Vector2(800f, 120f), "연습장에서 조작법을 하나씩 알려 드려요.\n튜토리얼을 해 볼까요?", 36);
            PixelUI.NewButton(panel, new Vector2(-184f, -152f), new Vector2(336f, 96f), "해 볼래요", PixelUI.Green, () => AnswerTutorial(true));
            PixelUI.NewButton(panel, new Vector2(184f, -152f), new Vector2(336f, 96f), "건너뛰기", PixelUI.Gray, () => AnswerTutorial(false));
            tutorialPopup.SetActive(false);
        }

        private void AnswerTutorial(bool accepted)
        {
            PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
            tutorialPopup.SetActive(false);
            if (accepted) StartPractice(true);
            else ChoosePlay(true);
        }

        private void OnCreate() => nickname.Open(() => _ = room.CreateRoomAsync());

        // ---------- 방 참여하기 창 ----------

        private void BuildJoinPopup()
        {
            var area = PixelUI.NewRect("JoinPopup", lobbyPanel.transform, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            joinPopup = area.gameObject;
            PixelUI.NewBackdrop(area, CloseJoin);

            var panel = PixelUI.NewImage("Panel", area, Vector2.zero, new Vector2(752f, 512f), PixelUI.Frame).transform;
            PixelUI.NewText("Title", panel, new Vector2(0f, 176f), new Vector2(640f, 80f), "방 참여하기", 84);
            PixelUI.Restyle(codeInput, panel, new Vector2(0f, 48f), new Vector2(576f, 96f));
            joinMessage = PixelUI.NewText("Message", panel, new Vector2(0f, -48f), new Vector2(688f, 40f), "", 24);
            PixelUI.NewButton(panel, new Vector2(-152f, -152f), new Vector2(272f, 96f), "취소", PixelUI.Gray, CloseJoin);
            joinConfirm = PixelUI.NewButton(panel, new Vector2(152f, -152f), new Vector2(272f, 96f), "참여", PixelUI.Green, OnJoin);
            joinPopup.SetActive(false);
        }

        private void OpenJoin() => ShowJoin("방장에게 받은 코드를 입력해 주세요", false);

        private void ShowJoin(string message, bool isError)
        {
            joinMessage.text = message;
            joinMessage.color = isError ? PickColors.Bad : PickColors.Ink;
            statusText.text = "";
            joinPopup.SetActive(true);
            GameSound.Play(isError ? "Ui_Error" : "Ui_Open");
            codeInput.ActivateInputField();
        }

        private void CloseJoin() => joinPopup.SetActive(false);

        private void OnSubmitCode(string code) => OnJoin();

        private void OnJoin()
        {
            if (room.IsBusy || nickname.gameObject.activeSelf) return;
            // 코드를 안 적었으면 닉네임을 묻기 전에 바로 알려 준다.
            if (string.IsNullOrWhiteSpace(codeInput.text)) ShowJoin("방 코드를 입력해 주세요", true);
            else nickname.Open(() => Join(codeInput.text));
        }

        // 못 들어갔으면 코드를 고칠 수 있게 이유와 함께 창을 다시 띄운다.
        private async void Join(string code)
        {
            CloseJoin();
            await room.JoinRoomAsync(code);
            if (this != null && room.Session == null && !room.IsBusy) ShowJoin(room.Status, true);
        }

        // ---------- 방 안 ----------

        private void OnCopy()
        {
            if (room.Session != null) GUIUtility.systemCopyBuffer = room.Session.Code;
        }

        private void Refresh()
        {
            var inRoom = room.IsPlaying;
            if (TestCamera.Instance != null) TestCamera.Instance.GoTo(!inRoom);
            roomPanel.SetActive(inRoom && !room.IsPractice);
            // 놀다가 돌아오면 처음 메뉴부터 보여 준다.
            if (wasPlaying && !inRoom) ChoosePlay(false);
            wasPlaying = inRoom;
            createButton.interactable = joinButton.interactable = !room.IsBusy;
            if (settingsButton != null)
                foreach (var button in new[] { playButton, settingsButton, quitButton, practiceButton, backButton }) button.interactable = !room.IsBusy;
            if (joinPopup != null)
            {
                joinConfirm.interactable = !room.IsBusy;
                if (inRoom) CloseJoin();
            }
            codeText.text = room.Session != null ? room.Session.Code : "";
            statusText.text = room.Status;
        }
    }
}
