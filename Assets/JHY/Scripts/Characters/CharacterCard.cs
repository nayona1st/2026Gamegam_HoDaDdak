using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>캐릭터 선택 화면의 카드 한 장. 서 있는 모습과 꾸민 그림을 보여 주고, 고르면 한 번 뛴다.</summary>
    public class CharacterCard : MonoBehaviour
    {
        // 1유닛을 화면에서 몇 픽셀로 보여 줄지. 사마귀 그림(60)의 정수배라야 도트가 고르다.
        private const float PixelsPerUnit = 180f;
        // 카드 안의 흰 종이. 꾸민 그림이 이 밖으로 나가지 않게 한다.
        private static readonly Vector2 PaperPlace = new Vector2(0f, 70f), PaperSize = new Vector2(316f, 316f);

        [SerializeField] private Button button;
        [SerializeField] private Image frame;
        [SerializeField] private Image preview;
        [SerializeField] private Image nameBox;
        [SerializeField] private Text label;
        [SerializeField] private Text state;

        private static readonly Color Line = new Color32(0x69, 0x5D, 0x4F, 0xFF);
        private static readonly Color Sub = new Color32(0x50, 0x44, 0x36, 0xFF);
        private static readonly Color NameBox = new Color32(0xDD, 0xD5, 0xC4, 0xFF);

        private CharacterInfo info;
        private CharacterSprites sprites;
        private Image skin;
        private float jumpAt = -100f;

        public void SetUp(int character, Action pick)
        {
            info = CharacterDatabase.Get(character);
            label.text = info.Name;
            preview.rectTransform.anchoredPosition += info.CardOffset;
            var paper = PixelUI.NewRect("SkinPaper", preview.transform.parent, PaperPlace, PaperSize);
            paper.gameObject.AddComponent<RectMask2D>();
            paper.SetSiblingIndex(preview.transform.GetSiblingIndex() + 1);
            skin = PixelUI.NewImage("Skin", paper, preview.rectTransform.anchoredPosition - PaperPlace, Vector2.zero, null);
            skin.raycastTarget = false;
            button.onClick.AddListener(() =>
            {
                jumpAt = Time.time;
                pick();
            });
        }

        public void Show(int character, int slot, bool picked)
        {
            sprites = CharacterSprites.Get(character, slot);
            PlaceSkin(skin, CharacterSkins.Get(character), PixelsPerUnit);
            button.image.color = PickColors.Of(picked);
            frame.color = picked ? PickColors.Line : Line;
            nameBox.color = picked ? PickColors.Box : NameBox;
            state.text = picked ? "선택됨" : "누르면 선택";
            state.color = picked ? PickColors.Line : Sub;
            Update();
        }

        private void Update()
        {
            if (sprites == null) return;
            var frameIndex = (int)((Time.time - jumpAt) * info.JumpFps);
            Place(preview, frameIndex < sprites.Jump.Length ? sprites.Jump[frameIndex] : sprites.Idle[(int)(Time.time * info.IdleFps) % sprites.Idle.Length], PixelsPerUnit);
        }

        /// <summary>꾸민 그림을 곤충과 같은 비율로 놓는다. 곤충 그림과 같은 자리에 두면 전투에서처럼 겹친다.</summary>
        public static void PlaceSkin(Image image, byte[] drawing, float pixelsPerUnit)
        {
            image.sprite = PartSprites.Skin(drawing);
            image.enabled = image.sprite != null;
            image.type = Image.Type.Simple;
            image.rectTransform.sizeDelta = Vector2.one * (PartDrawing.WorldSize * pixelsPerUnit);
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
