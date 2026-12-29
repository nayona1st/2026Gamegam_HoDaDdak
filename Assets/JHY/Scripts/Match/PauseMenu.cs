using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// ESC를 누르면 뜨는 창. 방 안에서는 설정, 나가기, 게임으로이고, 메인 메뉴에서는 설정, 게임 종료, 닫기다.
    /// 온라인이라 창을 열어도 경기는 멈추지 않는다.
    /// 대기방과 같은 그림을 쓰며, 대기방 화면(WaitingRoomUI)이 만든다.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        /// <summary>창이 떠 있는지. 떠 있는 동안에는 곤충을 조작하지 않는다.</summary>
        public static bool IsOpen { get; private set; }

        private static readonly Color Filled = new Color32(0x54, 0x82, 0x3E, 0xFF), Empty = new Color32(0xF3, 0xEB, 0xD9, 0xFF);

        private static PauseMenu instance;

        private GameObject popup, menu, settings;
        private Button closeButton, settingsButton, leaveButton;
        // 메뉴 버튼 세 개의 자리(위부터)
        private static readonly float[] ButtonY = { 80f, -40f, -160f };
        private Text closeText, leaveText;
        // 메인 메뉴에서 연 창인지
        private bool inMenu;
        // 메인 메뉴나 대기방의 설정 버튼으로 바로 열었는지. 설정을 닫으면 창도 함께 닫힌다.
        private bool settingsOnly;
        private Text fullScreenText;
        // SoundKind마다 소리 크기를 보여 주는 칸
        private readonly Image[][] volumeCells = new Image[3][];

        public static void Create(Transform canvas)
        {
            var root = PixelUI.NewRect("PauseMenu", canvas, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(root);
            instance = root.gameObject.AddComponent<PauseMenu>();
            instance.Build(root);
        }

        private void OnDestroy() => IsOpen = false;

        // ---------- 열고 닫기 ----------

        /// <summary>메인 메뉴나 대기방에서 설정을 바로 연다. 닫으면 있던 화면으로 돌아간다.</summary>
        public static void OpenSettings()
        {
            if (instance == null || IsOpen || !RoomUI.IsMenuFree && !InRoom) return;
            instance.Open(RoomUI.IsMenuFree);
            instance.settingsOnly = true;
            instance.ShowSettings();
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static bool InRoom
        {
            get
            {
                var room = RoomManager.Instance;
                return room != null && room.IsPlaying && TestCamera.AtArena;
            }
        }

        private void Update()
        {
            // 방에 들어가거나 나와서 있던 곳이 바뀌면 닫는다.
            if (IsOpen && (inMenu ? !RoomUI.IsMenuFree : !InRoom)) Close();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (settings.activeInHierarchy) LeaveSettings();
                else if (IsOpen) Close();
                else if (SellPopup.Cancel() || PhotoPopup.Cancel() || PracticeRoom.CloseInventory()) { }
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
            settingsOnly = false;
            closeText.text = inMenu ? "닫기" : "게임으로";
            leaveText.text = inMenu ? "게임 종료" : "나가기";
            // 게임 중에는 돌아가기가 맨 위, 메인 메뉴에서는 닫기가 맨 아래다.
            Place(closeButton, inMenu ? 2 : 0);
            Place(settingsButton, inMenu ? 0 : 1);
            Place(leaveButton, inMenu ? 1 : 2);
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

        private void LeaveSettings()
        {
            if (settingsOnly) Close();
            else ShowMenu();
        }

        private static void Place(Button button, int row) => ((RectTransform)button.transform).anchoredPosition = new Vector2(0f, ButtonY[row]);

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
            if (quit) Quit();
            else _ = RoomManager.Instance.LeaveRoomAsync();
        }

        private void ChangeVolume(SoundKind kind, int step)
        {
            GameSettings.SetVolume(kind, GameSettings.GetVolume(kind) + step);
            ShowVolume();
            // 바뀐 크기를 바로 들어 볼 수 있게 한다. 배경음악은 틀어져 있는 곡이 바로 바뀐다.
            if (kind != SoundKind.Bgm && TestEffects.Instance != null) TestEffects.Instance.Beep();
        }

        private void ShowVolume()
        {
            for (var kind = 0; kind < volumeCells.Length; kind++)
                for (var i = 0; i < GameSettings.MaxVolume; i++) volumeCells[kind][i].color = i < GameSettings.GetVolume((SoundKind)kind) ? Filled : Empty;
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
            closeButton = PixelUI.NewButton(panel, new Vector2(0f, ButtonY[0]), new Vector2(432f, 96f), "게임으로", PixelUI.Green, Close);
            closeText = closeButton.GetComponentInChildren<Text>();
            settingsButton = PixelUI.NewButton(panel, new Vector2(0f, ButtonY[1]), new Vector2(432f, 96f), "설정", PixelUI.Gray, ShowSettings);
            leaveButton = PixelUI.NewButton(panel, new Vector2(0f, ButtonY[2]), new Vector2(432f, 96f), "나가기", PixelUI.Gray, Leave);
            leaveText = leaveButton.GetComponentInChildren<Text>();

            panel = PixelUI.NewImage("Settings", area, Vector2.zero, new Vector2(816f, 736f), PixelUI.Frame).transform;
            settings = panel.gameObject;
            PixelUI.NewText("Title", panel, new Vector2(0f, 288f), new Vector2(480f, 80f), "설정", 84);
            NewVolumeRow(panel, SoundKind.Master, "Master", 176f);
            NewVolumeRow(panel, SoundKind.Sfx, "SFX", 88f);
            NewVolumeRow(panel, SoundKind.Bgm, "BGM", 0f);
            PixelUI.NewText("FullScreenLabel", panel, new Vector2(-240f, -104f), new Vector2(208f, 64f), "전체 화면", 48).alignment = TextAnchor.MiddleLeft;
            fullScreenText = PixelUI.NewButton(panel, new Vector2(240f, -104f), new Vector2(208f, 80f), "켜짐", PixelUI.Gray, () => GameSettings.FullScreen = !GameSettings.FullScreen)
                .GetComponentInChildren<Text>();
            PixelUI.NewButton(panel, new Vector2(0f, -248f), new Vector2(304f, 96f), "뒤로", PixelUI.Green, LeaveSettings);

            popup.SetActive(false);
        }

        // 이름, -, 열 칸짜리 막대, +
        private void NewVolumeRow(Transform panel, SoundKind kind, string label, float y)
        {
            PixelUI.NewText(kind + "Label", panel, new Vector2(-240f, y), new Vector2(208f, 64f), label, 48).alignment = TextAnchor.MiddleLeft;
            PixelUI.NewButton(panel, new Vector2(-104f, y), new Vector2(64f, 64f), "-", PixelUI.Gray, () => ChangeVolume(kind, -1));
            PixelUI.NewButton(panel, new Vector2(312f, y), new Vector2(64f, 64f), "+", PixelUI.Gray, () => ChangeVolume(kind, 1));
            var bar = PixelUI.NewImage(kind + "Bar", panel, new Vector2(104f, y), new Vector2(328f, 56f), null);
            bar.color = PickColors.Ink;
            var cells = volumeCells[(int)kind] = new Image[GameSettings.MaxVolume];
            for (var i = 0; i < cells.Length; i++)
                cells[i] = PixelUI.NewImage("Cell", bar.transform, new Vector2(-144f + 32f * i, 0f), new Vector2(24f, 40f), null);
        }
    }
}
