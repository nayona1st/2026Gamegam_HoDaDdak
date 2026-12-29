using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 메인 메뉴의 글자만 있는 버튼. 마우스를 올리면 글자가 한 단계 커지고, 글자 뒤에 양옆으로 갈수록 옅어지는 네모난 빛이 켜진다.
    /// </summary>
    public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // 글자 한 칸의 크기. 평소와 마우스를 올렸을 때.
        private const float NormalCell = 6f, HoverCell = 7f, FadeSeconds = 0.12f;
        private static readonly Color Gold = new Color32(255, 216, 110, 184);
        private static readonly Color Faded = new Color(1f, 1f, 1f, 0.45f);
        // 빛이 글자 밖으로 나가는 폭
        private static readonly Vector2 Edge = new Vector2(180f, 14f);
        // 빛 그림의 칸 수와, 양 끝에서 옅어지는 구간의 비율
        private const int GlowWidth = 192;
        private const float FadePart = 0.38f;

        private static Sprite glowSprite;

        private Button button;
        private Canvas canvas;
        private Image word, glow;
        private bool hovered;
        private float lit;

        /// <summary>씬에 있던 버튼을 글자만 있는 버튼으로 바꾼다.</summary>
        /// <param name="y">화면 아래에서 버튼 가운데까지의 높이.</param>
        internal static void Restyle(Button button, string[] word, float y, Vector2 size)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = size;
            // 바탕은 보이지 않지만 마우스를 받는다.
            button.image.sprite = null;
            button.image.color = Color.clear;
            button.GetComponentInChildren<Text>(true).gameObject.SetActive(false);

            var made = button.gameObject.AddComponent<MenuButton>();
            made.button = button;
            made.canvas = button.image.canvas.rootCanvas;
            made.glow = made.NewImage("Glow", GlowSprite);
            made.word = made.NewImage("Word", MenuWords.Draw(word));
            made.Show();
        }

        private Image NewImage(string label, Sprite sprite)
        {
            var image = PixelUI.NewImage(label, transform, Vector2.zero, Vector2.zero, sprite);
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        public void OnPointerEnter(PointerEventData e) => hovered = true;

        public void OnPointerExit(PointerEventData e) => hovered = false;

        // 방에 들어가면서 화면이 꺼질 때 켜진 채로 남지 않게 한다.
        private void OnDisable()
        {
            hovered = false;
            lit = 0f;
        }

        private void LateUpdate()
        {
            lit = Mathf.MoveTowards(lit, hovered && button.interactable ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            Show();
        }

        // 글자 한 칸과 빛의 가장자리를 모두 화면 픽셀에 맞춰서, 창 크기가 달라도 또렷하게 한다.
        private void Show()
        {
            var scale = canvas.scaleFactor;
            var cell = Mathf.Max(1, Mathf.RoundToInt(NormalCell * scale));
            if (hovered && button.interactable) cell = Mathf.Max(cell + 1, Mathf.RoundToInt(HoverCell * scale));
            var size = word.sprite.rect.size * cell;
            Place(word.rectTransform, size, scale);
            // 방을 만드는 중에는 누를 수 없다는 것을 흐리게 보여 준다.
            word.color = button.interactable ? Color.white : Faded;

            glow.enabled = lit > 0f;
            var color = Gold;
            color.a *= lit;
            glow.color = color;
            var edge = Edge * scale;
            Place(glow.rectTransform, size + new Vector2(Mathf.Round(edge.x), Mathf.Round(edge.y)) * 2f, scale);
        }

        // 가운데는 고르고 양 끝으로 갈수록 투명해지는 한 줄짜리 그림. 세로로 늘려서 쓴다.
        private static Sprite GlowSprite
        {
            get
            {
                if (glowSprite != null) return glowSprite;
                var pixels = new Color32[GlowWidth];
                for (var x = 0; x < GlowWidth; x++)
                {
                    var side = Mathf.Min(x + 0.5f, GlowWidth - x - 0.5f) / GlowWidth;
                    pixels[x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.SmoothStep(0f, 1f, side / FadePart)));
                }
                var texture = new Texture2D(GlowWidth, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MenuGlow" };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return glowSprite = Sprite.Create(texture, new Rect(0, 0, GlowWidth, 1), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
        }

        // 버튼 가운데에 놓되, 왼쪽 아래 모서리가 화면 픽셀에 딱 맞게 한다. 크기는 화면 픽셀 단위.
        private void Place(RectTransform rect, Vector2 size, float scale)
        {
            var corner = (Vector2)transform.position - size / 2f;
            var snapped = new Vector2(Mathf.Floor(corner.x + 0.5f), Mathf.Floor(corner.y + 0.5f));
            rect.sizeDelta = size / scale;
            rect.anchoredPosition = (snapped - corner) / scale;
        }
    }
}
