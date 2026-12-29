using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 코드로 만드는 창과 버튼. 대기방 화면의 그림을 함께 써서 모든 창이 같은 모양이 된다.
    /// 그림 한 칸이 8이라 크기와 자리도 8의 배수로 맞춘다.
    /// </summary>
    public static class PixelUI
    {
        /// <summary>창 그림.</summary>
        public static Sprite Frame { get; private set; }
        /// <summary>주요 버튼 그림.</summary>
        public static Sprite Green { get; private set; }
        /// <summary>보조 버튼 그림.</summary>
        public static Sprite Gray { get; private set; }

        /// <summary>대기방 화면(WaitingRoomUI)이 깨어날 때 그림을 넘겨준다. 다른 화면은 Start부터 쓴다.</summary>
        public static void SetSprites(Sprite frame, Sprite green, Sprite gray)
        {
            Frame = frame;
            Green = green;
            Gray = gray;
        }

        /// <summary>창 뒤를 어둡게 덮는 칸. 누르면 pressed를 부른다. 창을 이 칸의 자식으로 두면 창을 눌러도 닫히므로 옆에 둔다.</summary>
        public static void NewBackdrop(Transform parent, UnityAction pressed)
        {
            var outside = NewImage("Outside", parent, Vector2.zero, Vector2.zero, null);
            Stretch(outside.rectTransform);
            outside.color = new Color(0.1f, 0.07f, 0.05f, 0.6f);
            AddButton(outside, pressed).transition = Selectable.Transition.None;
        }

        /// <summary>씬에 있던 버튼에 버튼 그림을 입히고 자리를 옮긴다.</summary>
        public static void Restyle(Button button, Sprite sprite, string label, Vector2 at, Vector2 size)
        {
            button.image.type = Image.Type.Sliced;
            button.image.color = Color.white;
            PickColors.SetButton(button, sprite);
            var text = button.GetComponentInChildren<Text>(true);
            text.text = label;
            text.rectTransform.sizeDelta = size;
            var rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }

        /// <summary>씬에 있던 입력칸을 창 안으로 옮기고 테두리를 두른다.</summary>
        public static void Restyle(InputField input, Transform panel, Vector2 at, Vector2 size)
        {
            var line = NewImage("InputLine", panel, at, size + Vector2.one * 16f, null);
            line.color = PickColors.Ink;
            var rect = input.GetComponent<RectTransform>();
            rect.SetParent(panel, false);
            rect.SetAsLastSibling();
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            input.image.color = PickColors.Paper;
        }

        public static RectTransform NewRect(string label, Transform parent, Vector2 at, Vector2 size)
        {
            var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Image NewImage(string label, Transform parent, Vector2 at, Vector2 size, Sprite sprite)
        {
            var image = NewRect(label, parent, at, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            return image;
        }

        public static Text NewText(string label, Transform parent, Vector2 at, Vector2 size, string message, int fontSize)
        {
            var text = NewRect(label, parent, at, size).gameObject.AddComponent<Text>();
            text.text = message;
            text.color = PickColors.Ink;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            PixelFont.Set(text, fontSize);
            return text;
        }

        /// <summary>제목 아래에 본문을 붙이고, 둘을 합쳐 칸의 세로 가운데에 놓는다. room보다 높아지면 줄 간격을 좁힌다.</summary>
        public static void Stack(Text title, Text body, float room)
        {
            title.lineSpacing = body.lineSpacing = 1f;
            if (title.preferredHeight + body.preferredHeight > room + 1f) title.lineSpacing = body.lineSpacing = PixelFont.TightSpacing;
            float top = title.preferredHeight, bottom = body.preferredHeight;
            Place(title.rectTransform, bottom / 2f, top);
            Place(body.rectTransform, -top / 2f, bottom);
        }

        private static void Place(RectTransform rect, float y, float height)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Round(y));
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        /// <summary>씬에 있는 버튼을 글자가 들어가게 넓힌다.</summary>
        public static void Widen(Button button, float x, float width)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            var label = button.GetComponentInChildren<Text>(true).rectTransform;
            label.sizeDelta = new Vector2(width, label.sizeDelta.y);
        }

        public static Button NewButton(Transform parent, Vector2 at, Vector2 size, string label, Sprite sprite, UnityAction pressed)
        {
            var image = NewImage(label, parent, at, size, sprite);
            NewText("Label", image.transform, Vector2.zero, size, label, 48);
            var button = AddButton(image, pressed);
            PickColors.SetButton(button, sprite);
            return button;
        }

        private static Button AddButton(Image image, UnityAction pressed)
        {
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(pressed);
            return button;
        }
    }
}
