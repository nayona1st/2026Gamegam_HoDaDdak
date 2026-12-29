using UnityEngine;

namespace JHY
{
    /// <summary>이 컴퓨터에 저장하는 설정: 소리 크기와 전체 화면.</summary>
    public static class GameSettings
    {
        public const int MaxVolume = 10;
        private const string VolumeKey = "JHY.Volume";

        /// <summary>소리 크기(0~10).</summary>
        public static int Volume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, MaxVolume), 0, MaxVolume);
            set
            {
                PlayerPrefs.SetInt(VolumeKey, Mathf.Clamp(value, 0, MaxVolume));
                Apply();
            }
        }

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
        private static void Apply() => AudioListener.volume = Volume / (float)MaxVolume;
    }
}
