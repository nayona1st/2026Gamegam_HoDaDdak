using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>재정비 화면에서 '줴줴이야' 사진을 보고 고르는 창. 이 특성을 가진 사람만 연다.</summary>
    public class PhotoPopup : MonoBehaviour
    {
        private static PhotoPopup open;

        private Image photo;
        private Text message, chooseText;
        private Button chooseButton;
        private Action whenChanged;

        /// <param name="screen">창을 띄울 화면. 이 화면이 닫히면 창도 함께 닫힌다.</param>
        /// <param name="changed">사진을 바꿨을 때 부른다.</param>
        public static void Open(Transform screen, Action changed)
        {
            var popup = Find(screen);
            if (popup == null) popup = Build(screen);
            popup.gameObject.SetActive(true);
            popup.transform.SetAsLastSibling();
            open = popup;
            popup.whenChanged = changed;
            GameSound.Play("Ui_Open");
            popup.Say("");
            popup.Refresh();
        }

        /// <summary>열려 있으면 닫고 true를 돌려준다. ESC를 눌렀을 때 쓴다.</summary>
        public static bool Cancel()
        {
            if (open == null) return false;
            open.Close();
            return true;
        }

        /// <summary>화면이 닫힐 때 열려 있던 창이 다음에 다시 보이지 않게 한다.</summary>
        public static void Reset(Transform screen)
        {
            var popup = Find(screen);
            if (popup != null) popup.Close();
        }

        private static PhotoPopup Find(Transform screen)
        {
            var found = screen.Find("PhotoPopup");
            return found != null ? found.GetComponent<PhotoPopup>() : null;
        }

        private static PhotoPopup Build(Transform screen)
        {
            var area = PixelUI.NewRect("PhotoPopup", screen, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            var popup = area.gameObject.AddComponent<PhotoPopup>();
            PixelUI.NewBackdrop(area, popup.Close);
            var panel = PixelUI.NewImage("Panel", area, Vector2.zero, new Vector2(800f, 560f), PixelUI.Frame).transform;
            PixelUI.NewText("Title", panel, new Vector2(0f, 212f), new Vector2(720f, 72f), "'줴줴이야' 사진", 60);
            var place = new Vector2(-216f, 24f);
            PixelUI.NewImage("Frame", panel, place, Vector2.one * 272f, null).color = PickColors.Line;
            PixelUI.NewImage("Back", panel, place, Vector2.one * 264f, null);
            popup.photo = PixelUI.NewImage("Photo", panel, place, Vector2.one * 248f, null);
            popup.photo.type = Image.Type.Simple;
            popup.photo.preserveAspect = true;
            var note = PixelUI.NewText("Note", panel, new Vector2(152f, 64f), new Vector2(400f, 160f), "이 특성을 끼고 이기면\n모두의 화면에 크게 떠요.\n\n사진을 고르지 않으면\n내 곤충이 대신 떠요.", 24);
            note.alignment = TextAnchor.MiddleLeft;
            popup.message = PixelUI.NewText("Message", panel, new Vector2(152f, -72f), new Vector2(400f, 64f), "", 24);
            popup.message.alignment = TextAnchor.MiddleLeft;
            popup.message.horizontalOverflow = HorizontalWrapMode.Wrap;
            PixelUI.NewButton(panel, new Vector2(-168f, -196f), new Vector2(312f, 96f), "닫기", PixelUI.Gray, popup.Close);
            popup.chooseButton = PixelUI.NewButton(panel, new Vector2(168f, -196f), new Vector2(312f, 96f), "", PixelUI.Green, popup.Choose);
            popup.chooseText = popup.chooseButton.GetComponentInChildren<Text>();
            return popup;
        }

        // 사진을 고르는 동안에도 경기는 계속 돌아가므로, 그 사이에 창이 닫혔을 수 있다.
        private async void Choose()
        {
            if (TauntPhoto.IsChoosing) return;
            Say("");
            var choosing = TauntPhoto.ChooseAsync();
            Refresh();
            var (changed, problem) = await choosing;
            if (changed && MatchManager.Instance != null) MatchManager.Instance.SendPhoto();
            if (this == null) return;
            if (changed)
            {
                Say("사진을 바꿨습니다");
                GameSound.Play("Attach");
                whenChanged?.Invoke();
            }
            else if (problem.Length > 0)
            {
                Say(problem, true);
                GameSound.Play("Ui_Error");
            }
            Refresh();
        }

        private void Refresh()
        {
            var match = MatchManager.Instance;
            photo.sprite = TauntPhoto.Preview != null ? TauntPhoto.Preview : CharacterSprites.Get(match.MyBuild.Character, Mathf.Max(0, match.LocalSlot)).Idle[0];
            chooseButton.interactable = !TauntPhoto.IsChoosing;
            chooseText.text = TauntPhoto.IsChoosing ? "고르는 중" : TauntPhoto.Has ? "사진 바꾸기" : "사진 고르기";
        }

        private void Say(string text, bool isProblem = false)
        {
            message.text = text;
            message.color = isProblem ? PickColors.Bad : PickColors.Good;
        }

        private void Close()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (open == this) open = null;
        }
    }
}
