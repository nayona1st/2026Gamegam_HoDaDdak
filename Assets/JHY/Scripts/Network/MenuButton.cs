using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 메인 메뉴의 글자만 있는 버튼. 마우스를 올리면 글자가 한 단계 커지고, 글자를 중심으로 바깥으로 갈수록 옅어지는 빛이 켜진다.
    /// </summary>
    public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // 글자 크기는 글꼴 칸(12)의 배수
        private const int NormalSize = 72, HoverSize = 84;
        // 빛 그림의 칸 수와, 화면에서 한 칸의 크기
        private const int GlowWidth = 240, GlowHeight = 56;
        private const float GlowPixel = 4f, FadeSeconds = 0.12f;
        private static readonly Color GlowColor = new Color32(255, 216, 110, 217), Faded = new Color(1f, 1f, 1f, 0.45f);

        private static Sprite glowSprite;

        private Button button;
        private Text label;
        private Shadow shadow;
        private Image glow;
        private bool hovered;
        private float lit;

        /// <summary>씬에 있던 버튼을 글자만 있는 버튼으로 바꾼다.</summary>
        /// <param name="y">화면 아래에서 버튼 가운데까지의 높이.</param>
        public static void Restyle(Button button, string text, float y, Vector2 size)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = size;
            // 바탕은 보이지 않지만 마우스를 받는다.
            button.image.sprite = null;
            button.image.color = Color.clear;

            var made = button.gameObject.AddComponent<MenuButton>();
            made.button = button;
            made.label = button.GetComponentInChildren<Text>(true);
            made.Build(text, size);
        }

        private void Build(string text, Vector2 size)
        {
            // 크기를 여기서 정하므로 칸에 맞춰 줄이는 것은 끈다.
            if (label.TryGetComponent<PixelFitText>(out var fit))
            {
                fit.enabled = false;
                Destroy(fit);
            }
            label.text = text;
            label.color = PickColors.Paper;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.anchoredPosition = Vector2.zero;
            label.rectTransform.sizeDelta = size;
            shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = PickColors.Ink;
            PixelFont.Set(label, NormalSize);

            glow = PixelUI.NewImage("Glow", transform, Vector2.zero, new Vector2(GlowWidth, GlowHeight) * GlowPixel, null);
            glow.sprite = GlowSprite;
            glow.type = Image.Type.Simple;
            glow.raycastTarget = false;
            glow.enabled = false;
            glow.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
        }

        public void OnPointerEnter(PointerEventData e) => hovered = true;

        public void OnPointerExit(PointerEventData e) => hovered = false;

        // 방에 들어가면서 화면이 꺼질 때 켜진 채로 남지 않게 한다.
        private void OnDisable()
        {
            hovered = false;
            lit = 0f;
            Show();
        }

        private void Update()
        {
            var target = hovered && button.interactable ? 1f : 0f;
            lit = Mathf.MoveTowards(lit, target, Time.unscaledDeltaTime / FadeSeconds);
            Show();
        }

        private void Show()
        {
            glow.enabled = lit > 0f;
            var color = GlowColor;
            color.a *= lit;
            glow.color = color;
            PixelFont.Set(label, hovered && button.interactable ? HoverSize : NormalSize);
            // 그림자는 글자의 픽셀 한 칸만큼 아래에 놓는다.
            shadow.effectDistance = Vector2.down * ((float)label.fontSize / PixelFont.Unit);
            // 방을 만드는 중에는 누를 수 없다는 것을 흐리게 보여 준다.
            label.color = button.interactable ? PickColors.Paper : PickColors.Paper * Faded;
        }

        // 가운데가 가장 진하고 바깥으로 갈수록 투명해지는 납작한 빛
        private static Sprite GlowSprite
        {
            get
            {
                if (glowSprite != null) return glowSprite;
                var pixels = new Color32[GlowWidth * GlowHeight];
                for (var i = 0; i < pixels.Length; i++)
                {
                    float x = (i % GlowWidth + 0.5f) / GlowWidth * 2f - 1f, y = (i / GlowWidth + 0.5f) / GlowHeight * 2f - 1f;
                    var strength = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Sqrt(x * x + y * y));
                    pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * strength));
                }
                var texture = new Texture2D(GlowWidth, GlowHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MenuGlow" };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return glowSprite = Sprite.Create(texture, new Rect(0, 0, GlowWidth, GlowHeight), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
        }
    }
}
