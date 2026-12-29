using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>특별한 특성의 아이콘 뒤에 깔리는 반투명한 오라. 빛살이 돌고 색이 천천히 바뀐다.</summary>
    public class AuraIcon : MonoBehaviour
    {
        private const int Size = 128;
        private const int Sparkles = 6;

        private static Sprite glowSprite, raySprite;

        private Image glow, rays, counterRays;
        private readonly RectTransform[] sparkles = new RectTransform[Sparkles];

        /// <summary>아이콘 바로 뒤에 오라를 켜거나 끈다. size는 오라가 채울 크기.</summary>
        public static void Set(Image icon, bool on, Vector2 size)
        {
            var parent = icon.transform.parent;
            var found = parent.Find("Aura");
            if (found == null)
            {
                if (!on) return;
                var made = new GameObject("Aura", typeof(RectTransform), typeof(RectMask2D), typeof(AuraIcon));
                made.transform.SetParent(parent, false);
                made.transform.SetSiblingIndex(icon.transform.GetSiblingIndex());
                var rect = (RectTransform)made.transform;
                rect.anchorMin = icon.rectTransform.anchorMin;
                rect.anchorMax = icon.rectTransform.anchorMax;
                rect.anchoredPosition = icon.rectTransform.anchoredPosition;
                rect.sizeDelta = size;
                made.GetComponent<AuraIcon>().Build(size);
                found = made.transform;
            }
            found.gameObject.SetActive(on);
        }

        private void Build(Vector2 size)
        {
            if (glowSprite == null)
            {
                glowSprite = Paint((r, _) => Mathf.Clamp01(1.05f - r) * 0.95f);
                raySprite = Paint((r, angle) => Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * 5f)), 3f) * Mathf.Clamp01(1f - r) * 0.9f);
            }
            var span = Mathf.Max(size.x, size.y);
            glow = Layer("Glow", glowSprite, span * 1.35f);
            rays = Layer("Rays", raySprite, span * 1.7f);
            counterRays = Layer("CounterRays", raySprite, span * 1.4f);
            for (var i = 0; i < Sparkles; i++) sparkles[i] = Layer("Sparkle", glowSprite, span * 0.09f).rectTransform;
        }

        private void Update()
        {
            var t = Time.unscaledTime;
            var main = Color.HSVToRGB(Mathf.Repeat(0.78f + 0.09f * Mathf.Sin(t * 0.9f), 1f), 0.55f, 1f);
            var gold = Color.HSVToRGB(0.13f + 0.03f * Mathf.Sin(t * 1.3f), 0.5f, 1f);
            glow.color = Fade(main, 0.62f + 0.14f * Mathf.Sin(t * 2.4f));
            rays.color = Fade(gold, 0.6f);
            counterRays.color = Fade(main, 0.55f);
            rays.transform.localRotation = Quaternion.Euler(0f, 0f, t * 22f);
            counterRays.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 34f);

            var area = ((RectTransform)transform).rect.size;
            for (var i = 0; i < Sparkles; i++)
            {
                // 아래에서 위로 떠오르며 깜빡인다.
                var life = Mathf.Repeat(t * 0.45f + i / (float)Sparkles, 1f);
                var x = Mathf.Repeat(i * 0.381f + 0.12f, 1f) - 0.5f + 0.04f * Mathf.Sin(t * 2f + i);
                sparkles[i].anchoredPosition = new Vector2(x * area.x * 0.9f, (life - 0.5f) * area.y);
                sparkles[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, Mathf.Sin(life * Mathf.PI));
            }
        }

        private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private Image Layer(string label, Sprite sprite, float size)
        {
            var image = new GameObject(label, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(transform, false);
            image.rectTransform.sizeDelta = Vector2.one * size;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // 가운데에서의 거리(0~1)와 각도로 투명도를 정해 하얀 그림을 만든다.
        private static Sprite Paint(System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Size * Size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = new Vector2(i % Size + 0.5f, i / Size + 0.5f) / (Size * 0.5f) - Vector2.one;
                pixels[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alpha(p.magnitude, Mathf.Atan2(p.y, p.x)))));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f));
        }
    }
}
