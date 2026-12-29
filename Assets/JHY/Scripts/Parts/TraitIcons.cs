using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>상점과 재정비 목록에서 특성을 나타내는 그림. 분류마다 하나씩이고, 맹2쌤의 가호만 제 그림과 오라가 있다.</summary>
    public static class TraitIcons
    {
        private static readonly string[] Names = { "공격", "방어", "넉백", "이동", "특수" };
        // 그림 뒤에 까는 연한 색. 분류의 순서와 같다.
        private static readonly Color[] Backs =
        {
            new Color32(0xF6, 0xD3, 0xC8, 0xFF), new Color32(0xD0, 0xE4, 0xEE, 0xFF), new Color32(0xF9, 0xDF, 0xB4, 0xFF), new Color32(0xDB, 0xEA, 0xC0, 0xFF), new Color32(0xE2, 0xD4, 0xEE, 0xFF),
        };

        private static Sprite special;

        public static string NameOf(EffectInfo trait) => Names[(int)trait.Group];

        public static Color BackOf(EffectInfo trait) => Backs[(int)trait.Group];

        /// <summary>그림을 넣는다. auraSize는 특별한 특성의 오라가 채울 크기.</summary>
        public static void Set(Image icon, EffectInfo trait, Vector2 auraSize)
        {
            var isSpecial = trait.Kind == EffectKind.Special;
            if (isSpecial && special == null) special = Resources.Load<Sprite>("SpecialPart");
            icon.sprite = isSpecial ? special : PixelArt.TraitIcon(trait.Group);
            AuraIcon.Set(icon, isSpecial, auraSize);
        }
    }
}
