using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>방 만들기/참가 화면과 방 코드 표시. 디자인 전 임시 UI.</summary>
    public class RoomUI : MonoBehaviour
    {
        [SerializeField] private RoomManager room;
        [SerializeField] private NicknamePopup nickname;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject roomPanel;
        [SerializeField] private Button createButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button copyButton;
        [SerializeField] private Button leaveButton;
        [SerializeField] private InputField codeInput;
        [SerializeField] private Text codeText;
        [SerializeField] private Text statusText;

        private void OnEnable()
        {
            createButton.onClick.AddListener(OnCreate);
            joinButton.onClick.AddListener(OnJoin);
            copyButton.onClick.AddListener(OnCopy);
            leaveButton.onClick.AddListener(OnLeave);
            room.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            createButton.onClick.RemoveListener(OnCreate);
            joinButton.onClick.RemoveListener(OnJoin);
            copyButton.onClick.RemoveListener(OnCopy);
            leaveButton.onClick.RemoveListener(OnLeave);
            room.Changed -= Refresh;
        }

        private void OnCreate() => nickname.Open(() => _ = room.CreateRoomAsync());

        private void OnJoin()
        {
            // 코드를 안 적었으면 닉네임을 묻기 전에 바로 알려 준다.
            if (string.IsNullOrWhiteSpace(codeInput.text)) _ = room.JoinRoomAsync("");
            else nickname.Open(() => _ = room.JoinRoomAsync(codeInput.text));
        }

        private void OnLeave() => _ = room.LeaveRoomAsync();

        private void OnCopy()
        {
            if (room.Session != null) GUIUtility.systemCopyBuffer = room.Session.Code;
        }

        private void Refresh()
        {
            var inRoom = room.Session != null || room.IsRecovering;
            lobbyPanel.SetActive(!inRoom);
            roomPanel.SetActive(inRoom);
            createButton.interactable = joinButton.interactable = leaveButton.interactable = !room.IsBusy;
            codeText.text = room.Session != null ? room.Session.Code : "";
            statusText.text = room.Status;
        }
    }
}
