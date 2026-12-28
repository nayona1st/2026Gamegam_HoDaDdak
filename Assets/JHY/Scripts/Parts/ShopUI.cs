using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 재정비 시간의 상점. 메인 메뉴에서 내가 만든 파츠를 코스트로 사고판다.
    /// 코스트만 있으면 몇 개든 살 수 있고, 산 것을 다시 누르면 전액 돌려받는다.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        [SerializeField] private Text coins;
        [SerializeField] private Text income;
        [SerializeField] private Text bonus;
        [SerializeField] private Text count;
        [SerializeField] private Text message;
        [SerializeField] private Button closeButton;

        // 맨 앞은 특별 파츠이고, 그 뒤로 내가 만든 파츠가 보관함 순서로 놓인다.
        private const int Slots = EffectDatabase.MaxParts + 1;

        [Header("상품")]
        [SerializeField] private Button[] items = new Button[Slots];
        [SerializeField] private Image[] frames = new Image[Slots];
        [SerializeField] private Image[] icons = new Image[Slots];
        [SerializeField] private Image[] priceCoins = new Image[Slots];
        [SerializeField] private Text[] prices = new Text[Slots];
        [SerializeField] private Image[] nameBoxes = new Image[Slots];
        [SerializeField] private Text[] names = new Text[Slots];
        [SerializeField] private Text[] effects = new Text[Slots];

        private static readonly Color Ink = new Color32(0x18, 0x18, 0x18, 0xFF);
        private static readonly Color Sub = new Color32(0x5A, 0x5A, 0x5A, 0xFF);
        private static readonly Color Line = new Color32(0x51, 0x51, 0x51, 0xFF);
        private static readonly Color Green = new Color32(0x1C, 0x5C, 0x42, 0xFF);
        private static readonly Color Red = new Color32(0xB2, 0x21, 0x1A, 0xFF);
        private static readonly Color Dim = new Color32(0xA0, 0xA0, 0xA0, 0xFF);
        private static readonly Color DimName = new Color32(0x87, 0x87, 0x87, 0xFF);
        private static readonly Color Faint = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color OwnedCard = new Color32(0xBE, 0xE4, 0xD0, 0xFF);
        private static readonly Color NameBox = new Color32(0xCD, 0xCD, 0xCD, 0xFF);
        private static readonly Color OwnedNameBox = new Color32(0xA0, 0xCD, 0xB6, 0xFF);

        private MatchManager match;

        private void Awake()
        {
            match = MatchManager.Instance;
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            for (var i = 0; i < items.Length; i++)
            {
                var index = i;
                items[i].onClick.AddListener(() => Toggle(PartAt(index)));
            }
        }

        private static CraftedPart PartAt(int slot) => slot == 0 ? PartLibrary.Special : PartLibrary.Parts[slot - 1];

        private void OnEnable()
        {
            match.Changed += Refresh;
            Say(PartLibrary.Parts.Count > 0 ? "누르면 사고, 산 것을 다시 누르면 취소되고 전액 돌려받습니다" : "아직 만든 파츠가 없습니다. 메인 메뉴의 '파츠 제작'에서 만들거나 '랜덤 파츠 만들기'를 누르세요", Ink);
            Refresh();
        }

        private void OnDisable() => match.Changed -= Refresh;

        private void Toggle(CraftedPart part)
        {
            var slot = match.LocalSlot;
            if (slot < 0 || match.GetPlayer(slot).Ready) return;
            var build = match.MyBuild;
            var owned = build.IndexOf(part.Id);
            if (owned >= 0)
            {
                match.MyBuild = build.Without(owned);
                Say($"{part.Name} 취소: 코스트 +{part.Cost}", Ink);
                Refresh();
                return;
            }

            if (build.PartCount >= EffectDatabase.MaxParts)
            {
                Say($"파츠는 {EffectDatabase.MaxParts}개까지 낄 수 있습니다", Red);
                return;
            }

            var left = build.Remaining(match.MyBudget);
            if (left < part.Cost)
            {
                Say($"코스트가 {part.Cost - left} 부족합니다. 다른 파츠를 취소하면 돌려받습니다", Red);
                return;
            }
            match.MyBuild = build.With(part);
            Say($"{part.Name} 구매: 코스트 -{part.Cost}", Green);
            Refresh();
        }

        private void Say(string text, Color color)
        {
            message.text = text;
            message.color = color;
        }

        private void Refresh()
        {
            if (match.LocalSlot < 0) return;
            var build = match.MyBuild;
            var left = build.Remaining(match.MyBudget);
            coins.text = left.ToString();
            count.text = $"산 파츠 {build.PartCount}개";
            income.text = MatchRules.Income(match.Preparation + 1).ToString();
            bonus.text = $"점수를 내주면 +{MatchRules.LoserBonus}";

            for (var i = 0; i < items.Length; i++)
            {
                items[i].gameObject.SetActive(i <= PartLibrary.Parts.Count);
                if (i > PartLibrary.Parts.Count) continue;
                var part = PartAt(i);
                var has = build.IndexOf(part.Id) >= 0;
                var affordable = left >= part.Cost;
                var bright = has || affordable;
                icons[i].sprite = PartSprites.IconOf(part);
                AuraIcon.Set(icons[i], part.IsSpecial, new Vector2(172f, 122f));
                icons[i].color = bright ? Color.white : Faint;
                items[i].image.color = has ? OwnedCard : Color.white;
                frames[i].color = has ? Green : affordable ? Line : Dim;
                priceCoins[i].gameObject.SetActive(!has);
                priceCoins[i].color = bright ? Color.white : Faint;
                prices[i].text = has ? "구매함" : part.Cost.ToString();
                prices[i].color = has ? Green : affordable ? Ink : Dim;
                names[i].text = part.Name;
                names[i].color = bright ? Ink : DimName;
                nameBoxes[i].color = has ? OwnedNameBox : NameBox;
                effects[i].text = EffectDatabase.Names(part.Effects, "\n");
                effects[i].color = bright ? Sub : Dim;
            }
        }
    }
}
