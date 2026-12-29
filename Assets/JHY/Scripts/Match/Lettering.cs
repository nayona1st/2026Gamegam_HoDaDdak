using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 글꼴 대신 붓글씨 그림(Resources/Lettering)을 보여 주는 칸. 씬에 있던 글자의 자식으로 붙어서 같이 움직인다.
    /// 그림은 아트가 그린 '승리', '패배'와 같은 모양이고, 파일을 바꾸면 그대로 바뀐다.
    /// </summary>
    public class Lettering : MonoBehaviour
    {
        // 그림 한 칸의 화면 크기
        private const float Pixel = 2f;

        private Image image;

        /// <summary>보이는 너비. 숨겨져 있으면 0.</summary>
        public float Width => image.enabled ? image.rectTransform.sizeDelta.x : 0f;

        public static Lettering Create(Text place)
        {
            var image = PixelUI.NewImage("Lettering", place.transform, Vector2.zero, Vector2.zero, null);
            image.raycastTarget = false;
            image.enabled = false;
            var made = image.gameObject.AddComponent<Lettering>();
            made.image = image;
            return made;
        }

        /// <param name="picture">그림 파일의 이름. null이면 숨긴다.</param>
        public void Show(string picture)
        {
            var sprite = picture != null ? Resources.Load<Sprite>("Lettering/" + picture) : null;
            image.enabled = sprite != null;
            if (sprite == null) return;
            image.sprite = sprite;
            image.rectTransform.sizeDelta = sprite.rect.size * Pixel;
        }
    }
}
