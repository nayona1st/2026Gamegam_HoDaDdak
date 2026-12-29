using System;
using UnityEngine;

namespace JHY
{
    /// <summary>고를 수 있는 캐릭터 하나. 모양만 다르고 능력치와 판정 크기는 모두 같다.</summary>
    [Serializable]
    public class CharacterInfo
    {
        public string Name;

        [Header("그림 (오른쪽을 보고 있어야 하고, Read/Write가 켜져 있어야 한다)")]
        public Sprite[] Idle = new Sprite[0];
        public Sprite[] Jump = new Sprite[0];
        [Tooltip("자리마다 색이 다른 그림이 따로 있을 때만 넣는다. 비우면 Idle에 자리 색 테두리를 두른다.")]
        public Sprite[] SlotSprites = new Sprite[0];
        public float IdleFps = 2.5f;
        public float JumpFps = 20f;
        [Tooltip("돌진할 때 점프 그림의 몇 번째부터 보여 줄지(0부터).")]
        public int DashFrame;
        [Tooltip("점프 그림이 끝나면 여기부터 되풀이한다(0부터). -1이면 마지막 그림에서 멈춘다.")]
        public int AirLoopFrom = -1;

        [Header("크기와 위치")]
        [Tooltip("그림 몇 픽셀이 1유닛인지. 작을수록 크게 보인다.")]
        public float PixelsPerUnit = 60f;
        [Tooltip("그림에서 판정의 중심이 놓일 곳(0~1, 왼쪽 아래가 0). 발이 중심에서 0.46유닛 아래에 오게 맞춘다.")]
        public Vector2 Pivot = new Vector2(0.5f, 0.5f);
        [Tooltip("봇이 뿔을 그리기 시작하는 머리 앞쪽 위치(아래쪽이 +y).")]
        public Vector2 HornStart = new Vector2(20f, -4f);
        [Tooltip("선택 카드에서 그림을 옮길 거리(화면 픽셀). 옆으로 긴 그림이 칸에서 삐져나올 때 쓴다.")]
        public Vector2 CardOffset;
    }

    /// <summary>캐릭터 목록. Resources/Characters 에셋에 칸을 추가하면 선택 화면에도 늘어난다.</summary>
    [CreateAssetMenu(menuName = "JHY/Characters", fileName = "Characters")]
    public class CharacterDatabase : ScriptableObject
    {
        private const string SaveKey = "JHY.Character";

        [Tooltip("저장과 통신에 순서를 쓰므로 새 캐릭터는 뒤에 추가한다. 맨 위가 처음 켰을 때의 캐릭터다.")]
        [SerializeField] private CharacterInfo[] characters = new CharacterInfo[0];

        private static CharacterDatabase instance;

        private static CharacterDatabase Instance => instance != null ? instance : instance = Resources.Load<CharacterDatabase>("Characters");

        public static int Count => Instance.characters.Length;

        public static CharacterInfo Get(int id) => Instance.characters[Mathf.Clamp(id, 0, Count - 1)];

        /// <summary>지난번에 고른 캐릭터.</summary>
        public static byte Saved
        {
            get => (byte)Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, Count - 1);
            set
            {
                PlayerPrefs.SetInt(SaveKey, value);
                PlayerPrefs.Save();
            }
        }
    }
}
