using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 모든 화면이 함께 쓰는 색. 숲과 통나무에 맞춰 창은 크림색, 테두리와 글자는 갈색, 누르는 버튼은 초록,
    /// 고른 것은 나무색이다. 창과 버튼의 그림(GGui, ButtonGray)도 같은 색으로 칠해져 있다.
    /// </summary>
    public static class PickColors
    {
        /// <summary>고른 탭, 카드, 줄의 바탕. 크림색 그림 위에 곱해진다.</summary>
        public static readonly Color Card = new Color32(0xE7, 0xB0, 0x72, 0xFF);
        /// <summary>고른 카드 안의 이름 칸.</summary>
        public static readonly Color Box = new Color32(0xC8, 0x92, 0x54, 0xFF);
        /// <summary>고른 카드의 테두리와 그 안의 글자.</summary>
        public static readonly Color Line = new Color32(0x6E, 0x48, 0x28, 0xFF);
        /// <summary>좋은 소식을 알리는 글자.</summary>
        public static readonly Color Good = new Color32(0x3F, 0x6B, 0x12, 0xFF);
        /// <summary>문제가 있을 때 알리는 글자.</summary>
        public static readonly Color Bad = new Color32(0xB2, 0x21, 0x1A, 0xFF);
        /// <summary>보통 글자.</summary>
        public static readonly Color Ink = new Color32(0x33, 0x26, 0x1A, 0xFF);
        /// <summary>밝은 글자와 입력칸.</summary>
        public static readonly Color Cream = new Color32(0xF5, 0xED, 0xDB, 0xFF), Paper = new Color32(0xFF, 0xFC, 0xF2, 0xFF);

        private static readonly Color OnGreen = new Color32(0xFF, 0xFA, 0xEE, 0xFF);
        private static readonly Color Forest = new Color32(0x3E, 0x58, 0x3C, 0xFF);
        private const string GreenSprite = "Button";

        // 씬에 회색과 하늘색으로 놓여 있는 글자와 칸을 이 색들로 맞춘다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void PaintScene()
        {
            foreach (var text in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) text.color = Warm(text.color);
            foreach (var image in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (image.sprite != null) continue;
                image.color = IsSky(image.color) ? Forest : Warm(image.color);
            }
            foreach (var button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (button.image != null && button.image.sprite != null && button.image.sprite.name == GreenSprite) SetButton(button, button.image.sprite);
        }

        // 화면 전체를 덮는 창의 하늘색 바탕
        private static bool IsSky(Color c) => Mathf.Abs(c.r - 0.678f) < 0.01f && Mathf.Abs(c.g - 0.839f) < 0.01f && Mathf.Abs(c.b - 0.91f) < 0.01f;

        // 회색을 같은 밝기의 갈색~크림색으로 바꾼다. 흰색과 다른 색은 그대로 둔다.
        private static Color Warm(Color c)
        {
            if (c.r > 0.98f || Mathf.Max(c.r, c.g, c.b) - Mathf.Min(c.r, c.g, c.b) > 0.02f) return c;
            var warm = Color.Lerp(Ink, Cream, (c.r - 0.094f) / 0.808f);
            warm.a = c.a;
            return warm;
        }

        /// <summary>버튼 그림을 바꾸고 글자색도 그림에 맞춘다.</summary>
        public static void SetButton(Button button, Sprite sprite)
        {
            button.image.sprite = sprite;
            button.GetComponentInChildren<Text>(true).color = sprite.name == GreenSprite ? OnGreen : Ink;
        }

        public static Color Of(bool picked) => picked ? Card : Color.white;
    }
}
