using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>메인 메뉴(제목과 방 만들기, 방 참여하기, 커스터마이징)와 방 코드 표시.</summary>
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
        private static readonly Vector2 ButtonSize = new Vector2(432f, 112f);
        private const float ButtonGap = 32f, ButtonHeight = 152f;

        private GameObject joinPopup;
        private Text joinMessage;
        private Button joinConfirm;
        private RectTransform lobby;
        private CanvasGroup lobbyGroup;

        private static RoomUI instance;
        private GameObject workshopPanel;
        // ESC로 창을 닫은 장면. 같은 ESC로 메뉴 창(PauseMenu)까지 열리지 않게 한다.
        private int closedFrame = -1;

        /// <summary>메인 메뉴에 다른 창 없이 서 있어서 ESC로 메뉴 창을 열어도 되는지.</summary>
        internal static bool IsMenuFree => instance != null && instance.room.Session == null && !instance.room.IsRecovering && !instance.room.IsBusy
            && TestCamera.Instance != null && TestCamera.Instance.AtMenu && instance.closedFrame != Time.frameCount
            && !instance.joinPopup.activeInHierarchy && !instance.nickname.gameObject.activeInHierarchy && !instance.workshopPanel.activeInHierarchy;

        private void Start()
        {
            BuildMenu();
            BuildJoinPopup();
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

        // 씬의 버튼을 그대로 쓰고, 제목은 위쪽 가운데에, 버튼은 아래쪽에 나란히 놓는다.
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

            var step = ButtonSize.x + ButtonGap;
            Place(createButton, PixelUI.Green, "방 만들기", -step);
            Place(joinButton, PixelUI.Green, "방 참여하기", 0f);
            Place(lobby.Find("WorkshopButton").GetComponent<Button>(), PixelUI.Gray, "커스터마이징", step);

            // 안내 글자는 어두운 통나무 위에 놓이므로 밝게 쓴다.
            statusText.color = PickColors.Paper;
            if (statusText.TryGetComponent<Outline>(out var outline)) outline.effectColor = PickColors.Ink;
        }

        private static void Place(Button button, Sprite sprite, string label, float x)
        {
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            PixelUI.Restyle(button, sprite, label, new Vector2(x, ButtonHeight), ButtonSize);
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
            var inRoom = room.Session != null || room.IsRecovering;
            if (TestCamera.Instance != null) TestCamera.Instance.GoTo(!inRoom);
            roomPanel.SetActive(inRoom);
            createButton.interactable = joinButton.interactable = !room.IsBusy;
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
