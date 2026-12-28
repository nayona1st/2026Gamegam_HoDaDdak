using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>캐릭터 선택 화면의 카드 한 장. 서 있는 모습을 보여 주고, 고르면 한 번 뛴다.</summary>
    public class CharacterCard : MonoBehaviour
    {
        // 1유닛을 화면에서 몇 픽셀로 보여 줄지. 사마귀 그림(60)의 정수배라야 도트가 고르다.
        private const float PixelsPerUnit = 180f;

        [SerializeField] private Button button;
        [SerializeField] private Image frame;
        [SerializeField] private Image preview;
        [SerializeField] private Image nameBox;
        [SerializeField] private Text label;
        [SerializeField] private Text state;

        private static readonly Color Line = new Color32(0x51, 0x51, 0x51, 0xFF);
        private static readonly Color Green = new Color32(0x1C, 0x5C, 0x42, 0xFF);
        private static readonly Color Sub = new Color32(0x5A, 0x5A, 0x5A, 0xFF);
        private static readonly Color PickedCard = new Color32(0xBE, 0xE4, 0xD0, 0xFF);
        private static readonly Color NameBox = new Color32(0xCD, 0xCD, 0xCD, 0xFF);
        private static readonly Color PickedNameBox = new Color32(0xA0, 0xCD, 0xB6, 0xFF);

        private CharacterInfo info;
        private CharacterSprites sprites;
        private float jumpAt = -100f;

        public void SetUp(int character, Action pick)
        {
            info = CharacterDatabase.Get(character);
            label.text = info.Name;
            button.onClick.AddListener(() =>
            {
                jumpAt = Time.time;
                pick();
            });
        }

        public void Show(int character, int slot, bool picked)
        {
            sprites = CharacterSprites.Get(character, slot);
            button.image.color = picked ? PickedCard : Color.white;
            frame.color = picked ? Green : Line;
            nameBox.color = picked ? PickedNameBox : NameBox;
            state.text = picked ? "선택됨" : "누르면 선택";
            state.color = picked ? Green : Sub;
            Update();
        }

        private void Update()
        {
            if (sprites == null) return;
            var frameIndex = (int)((Time.time - jumpAt) * info.JumpFps);
            Place(preview, frameIndex < sprites.Jump.Length ? sprites.Jump[frameIndex] : sprites.Idle[(int)(Time.time * info.IdleFps) % sprites.Idle.Length], PixelsPerUnit);
        }

        /// <summary>전투에서와 같은 비율과 기준점으로 UI에 그림을 놓는다.</summary>
        public static void Place(Image image, Sprite sprite, float pixelsPerUnit)
        {
            image.sprite = sprite;
            image.rectTransform.pivot = sprite.pivot / sprite.rect.size;
            image.rectTransform.sizeDelta = sprite.rect.size * (pixelsPerUnit / sprite.pixelsPerUnit);
        }
    }
}
