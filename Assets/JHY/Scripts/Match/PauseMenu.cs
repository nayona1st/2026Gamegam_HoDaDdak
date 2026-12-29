using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// ESC를 누르면 뜨는 창. 방 안에서는 게임으로, 설정, 나가기이고, 메인 메뉴에서는 닫기, 설정, 게임 종료다.
    /// 온라인이라 창을 열어도 경기는 멈추지 않는다.
    /// 대기방과 같은 그림을 쓰며, 대기방 화면(WaitingRoomUI)이 만든다.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        /// <summary>창이 떠 있는지. 떠 있는 동안에는 곤충을 조작하지 않는다.</summary>
        public static bool IsOpen { get; private set; }

        private static readonly Color Filled = new Color32(0x54, 0x82, 0x3E, 0xFF), Empty = new Color32(0xF3, 0xEB, 0xD9, 0xFF);

        private GameObject popup, menu, settings;
        private Button leaveButton;
        private Text closeText, leaveText;
        // 메인 메뉴에서 연 창인지
        private bool inMenu;
        private Text fullScreenText;
        private readonly Image[] volumeCells = new Image[GameSettings.MaxVolume];

        public static void Create(Transform canvas)
        {
            var root = PixelUI.NewRect("PauseMenu", canvas, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(root);
            root.gameObject.AddComponent<PauseMenu>().Build(root);
        }

        private void OnDestroy() => IsOpen = false;

        // ---------- 열고 닫기 ----------

        private static bool InRoom
        {
            get
            {
                var room = RoomManager.Instance;
                return room != null && (room.IsRecovering || room.Session != null) && TestCamera.AtArena;
            }
        }

        private void Update()
        {
            // 방에 들어가거나 나와서 있던 곳이 바뀌면 닫는다.
            if (IsOpen && (inMenu ? !RoomUI.IsMenuFree : !InRoom)) Close();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (settings.activeInHierarchy) ShowMenu();
                else if (IsOpen) Close();
                else if (SellPopup.Cancel()) { }
                else if (InRoom && (RoomManager.Instance.IsRecovering || !RoomManager.Instance.IsBusy)) Open(false);
                else if (RoomUI.IsMenuFree) Open(true);
            }
            if (!IsOpen) return;
            leaveButton.interactable = RoomManager.Instance.IsRecovering || !RoomManager.Instance.IsBusy;
            // 전체 화면은 한 박자 늦게 바뀌고 Alt+Enter로도 바뀌므로 계속 맞춘다.
            var fullScreen = GameSettings.FullScreen ? "켜짐" : "꺼짐";
            if (fullScreenText.text != fullScreen) fullScreenText.text = fullScreen;
        }

        private void Open(bool menuScreen)
        {
            IsOpen = true;
            inMenu = menuScreen;
            closeText.text = inMenu ? "닫기" : "게임으로";
            leaveText.text = inMenu ? "게임 종료" : "나가기";
            // 나중에 생긴 화면보다도 앞에 보이게 한다.
            transform.SetAsLastSibling();
            popup.SetActive(true);
            GameSound.Play("Ui_Open");
            ShowMenu();
        }

        private void Close()
        {
            if (IsOpen) GameSound.Play("Ui_Open", 0.7f, 0.85f);
            IsOpen = false;
            popup.SetActive(false);
        }

        private void ShowMenu()
        {
            menu.SetActive(true);
            settings.SetActive(false);
        }

        private void ShowSettings()
        {
            menu.SetActive(false);
            settings.SetActive(true);
            ShowVolume();
        }

        private void Leave()
        {
            var quit = inMenu;
            Close();
            if (!quit)
            {
                _ = RoomManager.Instance.LeaveRoomAsync();
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ChangeVolume(int step)
        {
            GameSettings.Volume += step;
            ShowVolume();
            // 바뀐 크기를 바로 들어 볼 수 있게 한다.
            if (TestEffects.Instance != null) TestEffects.Instance.Beep();
        }

        private void ShowVolume()
        {
            for (var i = 0; i < volumeCells.Length; i++) volumeCells[i].color = i < GameSettings.Volume ? Filled : Empty;
        }

        // ---------- 화면 만들기: 그림 한 칸이 8이라 크기와 자리도 8의 배수로 맞춘다 ----------

        private void Build(Transform root)
        {
            var area = PixelUI.NewRect("Popup", root, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            popup = area.gameObject;

            PixelUI.NewBackdrop(area, Close);

            var panel = PixelUI.NewImage("Menu", area, Vector2.zero, new Vector2(560f, 560f), PixelUI.Frame).transform;
            menu = panel.gameObject;
            PixelUI.NewText("Title", panel, new Vector2(0f, 200f), new Vector2(480f, 80f), "메뉴", 84);
            closeText = PixelUI.NewButton(panel, new Vector2(0f, 80f), new Vector2(432f, 96f), "게임으로", PixelUI.Green, Close).GetComponentInChildren<Text>();
            PixelUI.NewButton(panel, new Vector2(0f, -40f), new Vector2(432f, 96f), "설정", PixelUI.Gray, ShowSettings);
            leaveButton = PixelUI.NewButton(panel, new Vector2(0f, -160f), new Vector2(432f, 96f), "나가기", PixelUI.Gray, Leave);
            leaveText = leaveButton.GetComponentInChildren<Text>();

            panel = PixelUI.NewImage("Settings", area, Vector2.zero, new Vector2(752f, 560f), PixelUI.Frame).transform;
            settings = panel.gameObject;
            PixelUI.NewText("Title", panel, new Vector2(0f, 200f), new Vector2(480f, 80f), "설정", 84);
            PixelUI.NewText("VolumeLabel", panel, new Vector2(-208f, 80f), new Vector2(208f, 64f), "소리", 48).alignment = TextAnchor.MiddleLeft;
            PixelUI.NewButton(panel, new Vector2(-136f, 80f), new Vector2(64f, 64f), "-", PixelUI.Gray, () => ChangeVolume(-1));
            PixelUI.NewButton(panel, new Vector2(280f, 80f), new Vector2(64f, 64f), "+", PixelUI.Gray, () => ChangeVolume(1));
            var bar = PixelUI.NewImage("VolumeBar", panel, new Vector2(72f, 80f), new Vector2(328f, 56f), null);
            bar.color = PickColors.Ink;
            for (var i = 0; i < volumeCells.Length; i++)
                volumeCells[i] = PixelUI.NewImage("Cell", bar.transform, new Vector2(-144f + 32f * i, 0f), new Vector2(24f, 40f), null);
            PixelUI.NewText("FullScreenLabel", panel, new Vector2(-208f, -32f), new Vector2(208f, 64f), "전체 화면", 48).alignment = TextAnchor.MiddleLeft;
            fullScreenText = PixelUI.NewButton(panel, new Vector2(208f, -32f), new Vector2(208f, 80f), "켜짐", PixelUI.Gray, () => GameSettings.FullScreen = !GameSettings.FullScreen)
                .GetComponentInChildren<Text>();
            PixelUI.NewButton(panel, new Vector2(0f, -168f), new Vector2(304f, 96f), "뒤로", PixelUI.Green, ShowMenu);

            popup.SetActive(false);
        }
    }
}
