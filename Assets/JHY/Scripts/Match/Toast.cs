using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>화면 가운데에서 살짝 위에 잠깐 떴다가 사라지는 알림. 버튼과 같은 어두운 테두리에 연갈색 바탕이다.</summary>
    public class Toast : MonoBehaviour
    {
        private const float Height = 104f, Y = 250f, SidePad = 56f, Gap = 24f, CoinSize = 44f;
        private const float ShowSeconds = 1.3f, FadeSeconds = 0.3f;
        // 이보다 길면 작은 글자로 쓴다.
        private const float LongWidth = 1100f;

        private RectTransform plate;
        private CanvasGroup group;
        private Text label, number;
        private Image coin;
        private float shownAt = -100f;

        public static Toast Create(Transform parent, Sprite coinSprite)
        {
            var back = PixelUI.NewImage("Toast", parent, new Vector2(0f, Y), new Vector2(400f, Height), PixelUI.Gray);
            var toast = back.gameObject.AddComponent<Toast>();
            toast.plate = back.rectTransform;
            toast.group = back.gameObject.AddComponent<CanvasGroup>();
            toast.group.blocksRaycasts = false;
            toast.group.alpha = 0f;
            toast.label = PixelUI.NewText("Label", back.transform, Vector2.zero, Vector2.zero, "", 48);
            toast.number = PixelUI.NewText("Number", back.transform, Vector2.zero, Vector2.zero, "", 48);
            toast.coin = PixelUI.NewImage("Coin", back.transform, Vector2.zero, Vector2.one * CoinSize, coinSprite);
            toast.coin.type = Image.Type.Simple;
            return toast;
        }

        /// <param name="cost">함께 보여 줄 코스트의 변화. 0이면 글만 보여 준다.</param>
        public void Show(string text, Color color, int cost = 0)
        {
            label.text = text;
            label.color = color;
            number.text = cost == 0 ? "" : cost.ToString("+0;-0");
            number.color = cost < 0 ? PickColors.Bad : PickColors.Good;
            coin.enabled = cost != 0;
            PixelFont.Set(label, 48);
            if (label.preferredWidth > LongWidth) PixelFont.Set(label, 36);

            // 글, 동전, 숫자를 한 줄로 이어 놓는다. 글자가 칸에 걸쳐 흐려지지 않게 짝수로 맞춘다.
            float words = Even(label.preferredWidth), digits = Even(number.preferredWidth);
            var width = words + (cost == 0 ? 0f : Gap + CoinSize + 8f + digits);
            plate.sizeDelta = new Vector2(Mathf.Ceil((width + SidePad * 2f) / 8f) * 8f, Height);
            var x = -width / 2f;
            label.rectTransform.anchoredPosition = new Vector2(x + words / 2f, 0f);
            x += words + Gap;
            coin.rectTransform.anchoredPosition = new Vector2(x + CoinSize / 2f, 0f);
            number.rectTransform.anchoredPosition = new Vector2(x + CoinSize + 8f + digits / 2f, 0f);

            transform.SetAsLastSibling();
            shownAt = Time.unscaledTime;
            Animate();
        }

        private static float Even(float width) => Mathf.Ceil(width / 2f) * 2f;

        private void OnDisable()
        {
            shownAt = -100f;
            group.alpha = 0f;
        }

        private void Update() => Animate();

        private void Animate()
        {
            var age = Time.unscaledTime - shownAt;
            group.alpha = 1f - Mathf.Clamp01((age - ShowSeconds) / FadeSeconds);
            if (group.alpha <= 0f) return;
            plate.localScale = Vector3.one * (1f + 0.18f * Mathf.Exp(-age * 16f));
            plate.anchoredPosition = new Vector2(0f, Y + 24f * Mathf.Clamp01((age - ShowSeconds) / FadeSeconds));
        }
    }
}
