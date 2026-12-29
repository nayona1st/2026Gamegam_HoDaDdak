using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 화면의 모든 글자를 한 가지 픽셀 글꼴(갈무리11)로 맞춘다. 이 글꼴은 한 글자가 12칸이라, 크기를 12의 배수로만 써야
    /// 칸이 고르다. 가장 작은 글자도 한 칸이 2가 되게 24로 해서 받침까지 읽힌다.
    /// 승리, 박멸처럼 아트가 그린 글자는 그림(Lettering)이라 여기서 바꾸지 않는다.
    /// </summary>
    public static class PixelFont
    {
        private const string FontName = "Fonts/Galmuri11";
        /// <summary>글자 크기는 이 값의 배수로만 쓴다.</summary>
        internal const int Unit = 12;
        /// <summary>자리가 모자랄 때의 줄 간격. 원래 14칸인 줄을 12칸으로 좁힌다.</summary>
        internal const float TightSpacing = 12f / 14f;

        // 씬에 적힌 크기가 From 이상이면 To로 바꾼다. 비슷한 크기가 섞이지 않게 다섯 가지로만 정리한다.
        private static readonly int[] From = { 0, 30, 45, 60, 100 };
        private static readonly int[] To = { 24, 36, 48, 84, 120 };

        private static Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Prepare()
        {
            font = Resources.Load<Font>(FontName);
            Font.textureRebuilt -= Sharpen;
            Font.textureRebuilt += Sharpen;
            if (font != null) Sharpen(font);
        }

        // 글자가 뿌옇게 번지지 않게 한다. 글자가 늘어나 글꼴 그림이 새로 만들어질 때마다 다시 정한다.
        private static void Sharpen(Font rebuilt)
        {
            if (rebuilt == font && font.material != null && font.material.mainTexture != null) font.material.mainTexture.filterMode = FilterMode.Point;
        }

        // 켜져 있든 꺼져 있든 씬의 글자를 모두 바꾼다. 나중에 복사해서 만드는 것도 원본이 바뀌어 있다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyToScene()
        {
            foreach (var text in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var written = text.fontSize;
                // 다른 스크립트가 먼저 크기를 정해 둔 글자는 그 크기를 지킨다.
                var isSet = font != null && text.font == font;
                var size = isSet ? written : Tidy(written);
                var fit = text.resizeTextForBestFit;
                // 창 위쪽 좁은 띠에 있는 제목(52)만 조금 작게 한다.
                if (!isSet && text.name == "Title" && written >= 48) size = written == 52 ? 60 : 84;
                // 작은 버튼의 글자는 들어가는 만큼 크게 한다.
                if (!isSet && written >= 26 && written < 30 && text.transform.parent.TryGetComponent<Button>(out _))
                {
                    size = 48;
                    fit = true;
                    text.horizontalOverflow = HorizontalWrapMode.Wrap;
                }
                Set(text, size);
                text.lineSpacing = 1f;
                // 글자가 칸보다 조금 커져도 잘려 사라지지 않게 한다. 입력칸은 스스로 관리한다.
                if (text.GetComponentInParent<InputField>(true) == null) text.verticalOverflow = VerticalWrapMode.Overflow;
                if (!fit) continue;
                text.resizeTextForBestFit = false;
                text.gameObject.AddComponent<PixelFitText>().MaxSize = size;
            }
        }

        private static int Tidy(int written)
        {
            var step = 0;
            while (step + 1 < From.Length && written >= From[step + 1]) step++;
            return To[step];
        }

        /// <summary>글자의 글꼴과 크기를 정한다.</summary>
        public static void Set(Text text, int size)
        {
            // 글꼴 파일을 못 읽었으면 원래 글꼴을 그대로 둔다.
            if (font != null && text.font != font) text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
        }

    }
}
