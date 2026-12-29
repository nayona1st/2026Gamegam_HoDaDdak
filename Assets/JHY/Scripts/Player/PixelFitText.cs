using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>글자가 칸을 넘치면 픽셀이 고른 크기로 한 단계씩 줄인다. PixelFont가 자동 크기 글자에 붙인다.</summary>
    [DefaultExecutionOrder(100)]
    public class PixelFitText : MonoBehaviour
    {
        [field: SerializeField] public int MaxSize { get; set; }

        private Text text;
        private string shown;
        private Vector2 shownSize;

        // 버튼은 양옆 테두리만큼 비워 둔다.
        private const float ButtonEdge = 20f;
        private float edge;

        private void Awake()
        {
            text = GetComponent<Text>();
            edge = transform.parent.TryGetComponent<Button>(out _) ? ButtonEdge : 0f;
        }

        private void LateUpdate()
        {
            var box = text.rectTransform.rect.size;
            if (text.text == shown && box == shownSize) return;
            shown = text.text;
            shownSize = box;
            PixelFont.Set(text, MaxSize);
            while (text.fontSize > PixelFont.Unit * 2 && !Fits(box)) text.fontSize -= PixelFont.Unit;
        }

        private bool Fits(Vector2 box)
        {
            var settings = text.GetGenerationSettings(new Vector2(box.x - edge, 0f));
            return text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text, settings) / text.pixelsPerUnit <= box.y + 1f;
        }
    }
}
