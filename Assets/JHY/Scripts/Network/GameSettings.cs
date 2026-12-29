using UnityEngine;

namespace JHY
{
    /// <summary>따로 조절하는 소리: 전체, 효과음, 배경음악.</summary>
    public enum SoundKind { Master, Sfx, Bgm }

    /// <summary>이 컴퓨터에 저장하는 설정: 소리 크기와 전체 화면.</summary>
    public static class GameSettings
    {
        public const int MaxVolume = 10;
        // SoundKind의 순서. 전체 소리는 나누기 전에 저장해 둔 크기를 이어서 쓴다.
        private static readonly string[] VolumeKeys = { "JHY.Volume", "JHY.Volume.Sfx", "JHY.Volume.Bgm" };

        // 매 프레임 물어보므로 한 번 읽은 값을 기억한다.
        private static int[] volumes;

        /// <summary>소리 크기(0~10).</summary>
        public static int GetVolume(SoundKind kind)
        {
            if (volumes == null)
            {
                volumes = new int[VolumeKeys.Length];
                for (var i = 0; i < volumes.Length; i++) volumes[i] = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKeys[i], MaxVolume), 0, MaxVolume);
            }
            return volumes[(int)kind];
        }

        public static void SetVolume(SoundKind kind, int value)
        {
            if (GetVolume(kind) == Mathf.Clamp(value, 0, MaxVolume)) return;
            volumes[(int)kind] = Mathf.Clamp(value, 0, MaxVolume);
            PlayerPrefs.SetInt(VolumeKeys[(int)kind], volumes[(int)kind]);
            Apply();
        }

        /// <summary>효과음과 배경음악의 크기에 곱하는 값(0~1). 전체 소리는 듣는 쪽에서 한꺼번에 줄인다.</summary>
        internal static float Sfx => GetVolume(SoundKind.Sfx) / (float)MaxVolume;
        internal static float Bgm => GetVolume(SoundKind.Bgm) / (float)MaxVolume;

        /// <summary>전체 화면인지. 다음에 켤 때도 유니티가 기억한다. 에디터에서는 바뀌지 않는다.</summary>
        public static bool FullScreen
        {
            get => Screen.fullScreen;
            set
            {
                int width = Display.main.systemWidth, height = Display.main.systemHeight;
                if (value)
                {
                    Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
                    return;
                }
                height = height * 3 / 4;
                Screen.SetResolution(Mathf.Min(width, height * 16 / 9), height, FullScreenMode.Windowed);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply() => AudioListener.volume = GetVolume(SoundKind.Master) / (float)MaxVolume;
    }
}
