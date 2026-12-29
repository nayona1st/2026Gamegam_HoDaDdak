using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 재정비 시간의 상점. 아직 없는 특성이 무작위로 네 개 나온다. 같은 특성은 하나만 살 수 있다.
    /// 재입고하면 네 칸을 비우고 다시 뽑으며, 누를 때마다 값이 두 배가 된다. 산 특성은 오른쪽 목록에서 바로 팔 수 있고, 전액 돌려받는다.
    /// 점수가 나서 들어오면 이번에 번 코스트가 올라가는 것을 먼저 보여 준다.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        private const int Slots = 4;

        [SerializeField] private Text coins;
        [Tooltip("예전에 받은 코스트, 규칙, 산 개수를 적던 글자. 지금은 숨긴다.")]
        [SerializeField] private Text income;
        [SerializeField] private Text bonus;
        [SerializeField] private Text count;
        [SerializeField] private Text message;
        [SerializeField] private Button closeButton;
        [Tooltip("예전에 모든 상품을 늘어놓던 칸. 지금은 숨긴다.")]
        [SerializeField] private Button[] items = new Button[0];

        // 창은 화면 가장자리에서 떨어뜨린다. 카드는 왼쪽에 나란히, 파는 목록과 버튼은 오른쪽에 세로로, 가진 코스트는 오른쪽 위에 놓는다.
        private static readonly Vector2 WindowSize = new Vector2(1744f, 968f), CardSize = new Vector2(300f, 784f);
        private const float CardsLeft = -832f, CardGap = 20f, CardY = -48f;
        private const float SideX = 646f, SideWidth = 372f, TitleY = 426f, CoinsRight = 824f;
        private const float CoinSize = 56f, RestockY = -284f, CloseY = -396f;
        // 번 코스트: 화면이 밝아진 뒤 숫자가 뜨고, 잠깐 있다가 가진 코스트가 올라간다.
        private const float GainWait = 0.6f, GainSeconds = 0.9f, GainLeave = 0.5f;
        private static readonly Color Gold = new Color32(0xFF, 0xD6, 0x46, 0xFF);
        // 재입고 신호가 돌아오지 않을 때 다시 누를 수 있게 되기까지의 시간
        private const float RestockTimeout = 3f;

        private static readonly Color Ink = new Color32(0x33, 0x26, 0x1A, 0xFF);
        private static readonly Color Sub = new Color32(0x50, 0x44, 0x36, 0xFF);
        private static readonly Color Line = new Color32(0x69, 0x5D, 0x4F, 0xFF);
        private static readonly Color Red = new Color32(0xB2, 0x21, 0x1A, 0xFF);
        private static readonly Color Dim = new Color32(0xB3, 0xA9, 0x99, 0xFF);
        private static readonly Color Faint = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color OwnedCard = new Color32(0xF1, 0xDD, 0xB8, 0xFF);
        private static readonly Color NameBox = new Color32(0xDD, 0xD5, 0xC4, 0xFF);
        private static readonly Color OwnedNameBox = new Color32(0xDE, 0xBE, 0x8E, 0xFF);

        private class Card
        {
            public Button Button;
            public GameObject Content;
            public Image Frame, Back, Icon, NameBack, Buy, Coin;
            public Text Group, Name, Detail, Price, Empty;
        }

        private readonly Card[] cards = new Card[Slots];
        private MatchManager match;
        private Sprite coinSprite;
        private Button restock;
        private Image restockCoin;
        private Text restockLabel, restockPrice;
        // 산 특성을 파는 목록
        private class Row
        {
            public GameObject Root;
            public Image Icon;
            public Text Name, Price;
            public Button Sell;
        }

        private const int SellRows = 5;
        private const float SellStep = 92f;
        private readonly List<Row> rows = new List<Row>();
        private PixelList sellList;
        private Text nothing;
        private Toast toast;
        // 번 코스트를 보여 준 재정비의 순서, 보여 주기 시작한 때와 받은 만큼
        private int gainShownFor;
        private float gainAt = -1f;
        private int gain, shownCoins = -1;
        private Text gainText;
        private Image coin;
        // 방장의 확인을 기다리는 재입고의 순서. 기다리는 것이 없으면 -1.
        private int waiting = -1;
        private float waitingUntil;

        private PlayerState Me => match.GetPlayer(match.LocalSlot);
        private bool IsWaiting => waiting >= 0 && Time.unscaledTime < waitingUntil;

        private void Awake()
        {
            match = MatchManager.Instance;
            closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            var content = coins.transform.parent;
            coinSprite = content.Find("Coin").GetComponent<Image>().sprite;
            foreach (var item in items) item.gameObject.SetActive(false);
            BuildWindow(content);
            for (var i = 0; i < cards.Length; i++) cards[i] = BuildCard(content, i);
            BuildSide(content);
            toast = Toast.Create(transform, coinSprite);
        }

        // ---------- 화면 만들기 ----------

        private void BuildWindow(Transform content)
        {
            Move(content.Find("Window"), Vector2.zero, WindowSize);
            Move(content.Find("Line"), new Vector2(0f, 372f), new Vector2(WindowSize.x - 16f, 8f));
            var title = content.Find("Title").GetComponent<Text>();
            Move(title.transform, new Vector2(0f, TitleY), new Vector2(480f, 72f));
            PixelFont.Set(title, 60);

            coin = content.Find("Coin").GetComponent<Image>();
            Move(coins.transform, new Vector2(CoinsRight - 150f, TitleY), new Vector2(300f, 72f));
            coins.alignment = TextAnchor.MiddleRight;
            PixelFont.Set(coins, 60);
            gainText = PixelUI.NewText("Gain", content, new Vector2(0f, TitleY), new Vector2(200f, 72f), "", 60);
            gainText.alignment = TextAnchor.MiddleRight;
            gainText.color = Gold;
            gainText.gameObject.AddComponent<PixelOutline>();
            gainText.enabled = false;

            // 예전에 산 개수, 받은 코스트, 안내를 적던 칸. 안내는 잠깐 떴다가 사라지는 알림(Toast)으로 한다.
            foreach (var old in new[] { content.Find("InfoRow"), content.Find("IncomeLabel"), content.Find("IncomeCoin"), content.Find("MessageRow"), count.transform, income.transform, bonus.transform, message.transform })
                old.gameObject.SetActive(false);
        }

        private Card BuildCard(Transform parent, int index)
        {
            var at = new Vector2(CardsLeft + CardSize.x / 2f + index * (CardSize.x + CardGap), CardY);
            var card = new Card { Button = PixelUI.NewButton(parent, at, CardSize, "", PixelUI.Frame, () => Press(index)) };
            card.Empty = card.Button.GetComponentInChildren<Text>();
            card.Empty.text = "품절";
            card.Empty.color = Dim;

            var root = PixelUI.NewRect("Content", card.Button.transform, Vector2.zero, CardSize);
            card.Content = root.gameObject;
            card.Frame = NewImage(root, new Vector2(0f, 280f), new Vector2(260f, 184f), null);
            card.Back = NewImage(root, new Vector2(0f, 280f), new Vector2(252f, 176f), null);
            card.Icon = NewImage(root, new Vector2(0f, 280f), Vector2.one * 128f, null);
            card.Icon.type = Image.Type.Simple;
            card.Icon.preserveAspect = true;
            card.Group = PixelUI.NewText("Group", root, new Vector2(-90f, 346f), new Vector2(56f, 28f), "", 24);
            card.NameBack = NewImage(root, new Vector2(0f, 126f), new Vector2(260f, 100f), null);
            card.Name = NewFitText(root, new Vector2(0f, 126f), new Vector2(248f, 92f), 48, TextAnchor.MiddleCenter);
            card.Detail = NewFitText(root, new Vector2(0f, -118f), new Vector2(256f, 350f), 36, TextAnchor.UpperLeft);

            card.Buy = NewImage(root, new Vector2(0f, -338f), new Vector2(260f, 76f), PixelUI.Green);
            card.Coin = NewImage(card.Buy.transform, Vector2.zero, Vector2.one * 40f, coinSprite);
            card.Coin.type = Image.Type.Simple;
            card.Price = PixelUI.NewText("Price", card.Buy.transform, Vector2.zero, new Vector2(248f, 72f), "", 48);
            return card;
        }

        private static Image NewImage(Transform parent, Vector2 at, Vector2 size, Sprite sprite)
        {
            var image = PixelUI.NewImage("Image", parent, at, size, sprite);
            image.raycastTarget = false;
            return image;
        }

        // 칸에 들어가는 만큼 크게 쓰는 글자
        private static Text NewFitText(Transform parent, Vector2 at, Vector2 size, int maxSize, TextAnchor alignment)
        {
            var text = PixelUI.NewText("Text", parent, at, size, "", maxSize);
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.gameObject.AddComponent<PixelFitText>().MaxSize = maxSize;
            return text;
        }

        private void BuildSide(Transform content)
        {
            restock = PixelUI.NewButton(content, new Vector2(SideX, RestockY), new Vector2(SideWidth, 96f), "재입고", PixelUI.Green, Restock);
            restockLabel = restock.GetComponentInChildren<Text>();
            restockCoin = NewImage(restock.transform, Vector2.zero, Vector2.one * 40f, coinSprite);
            restockCoin.type = Image.Type.Simple;
            restockPrice = PixelUI.NewText("Price", restock.transform, Vector2.zero, new Vector2(SideWidth, 48f), "", 48);

            // 산 특성을 바로 팔 수 있는 칸
            NewImage(content, new Vector2(SideX, 66f), new Vector2(SideWidth, 556f), PixelUI.Frame);
            PixelUI.NewText("SellTitle", content, new Vector2(SideX, 308f), new Vector2(340f, 40f), "특성 판매", 36);
            nothing = PixelUI.NewText("Nothing", content, new Vector2(SideX, 48f), new Vector2(340f, 64f), "산 특성이 없음", 24);
            nothing.color = Dim;
            var cells = new Component[SellRows];
            for (var i = 0; i < cells.Length; i++) cells[i] = BuildRow(content, new Vector2(SideX, 232f - i * SellStep));
            sellList = new PixelList(cells, 1, WireRow);
            foreach (var cell in cells) WireRow(cell.gameObject);

            Move(closeButton.transform, new Vector2(SideX, CloseY), new Vector2(SideWidth, 96f));
            PixelUI.Widen(closeButton, SideX, SideWidth);
            closeButton.GetComponentInChildren<Text>(true).text = "뿔 그리러 가기";
        }

        private static Component BuildRow(Transform parent, Vector2 at)
        {
            var root = PixelUI.NewRect("Row", parent, at, new Vector2(332f, 84f));
            NewImage(root, Vector2.zero, new Vector2(332f, 84f), null).color = NameBox;
            NewImage(root, new Vector2(-130f, 0f), Vector2.one * 48f, null).name = "Icon";
            var traitName = PixelUI.NewText("Name", root, new Vector2(-22f, 0f), new Vector2(146f, 56f), "", 24);
            traitName.alignment = TextAnchor.MiddleLeft;
            traitName.horizontalOverflow = HorizontalWrapMode.Wrap;
            var sell = PixelUI.NewButton(root, new Vector2(106f, 0f), new Vector2(108f, 76f), "", PixelUI.Gray, () => { });
            sell.name = "Sell";
            PixelFont.Set(sell.GetComponentInChildren<Text>(), 24);
            return root;
        }

        // 목록이 칸을 복사해서 늘리므로, 칸마다 이름으로 찾아서 연결한다.
        private void WireRow(GameObject cell)
        {
            var root = cell.transform;
            var row = new Row
            {
                Root = cell, Icon = root.Find("Icon").GetComponent<Image>(), Name = root.Find("Name").GetComponent<Text>(),
                Sell = root.Find("Sell").GetComponent<Button>(),
            };
            row.Icon.type = Image.Type.Simple;
            row.Icon.preserveAspect = true;
            row.Price = row.Sell.GetComponentInChildren<Text>();
            var index = rows.Count;
            row.Sell.onClick.AddListener(() => Sell(index));
            rows.Add(row);
        }

        private void Sell(int index)
        {
            var build = match.MyBuild;
            if (match.LocalSlot < 0 || Me.Ready || IsWaiting || index >= build.Count) return;
            var trait = EffectDatabase.Get(build.Traits[index]);
            SellPopup.Ask(transform, trait, () => SellTrait(trait));
        }

        private void SellTrait(EffectInfo trait)
        {
            var build = match.MyBuild;
            var index = build.IndexOf(trait.Id);
            if (match.LocalSlot < 0 || Me.Ready || IsWaiting || index < 0) return;
            match.MyBuild = build.Without(index);
            toast.Show($"{trait.Short} 판매", Ink, trait.Cost);
            GameSound.Play("Sell");
            Refresh();
        }

        private void ShowRows(BugBuild build)
        {
            nothing.enabled = build.Count == 0;
            sellList.Show(build.Count);
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Root.SetActive(i < build.Count);
                if (i >= build.Count) continue;
                var trait = EffectDatabase.Get(build.Traits[i]);
                TraitIcons.Set(row.Icon, trait, Vector2.one * 56f);
                row.Name.text = trait.Short;
                row.Price.text = $"판매\n+{trait.Cost}";
            }
        }

        private static void Move(Transform item, Vector2 at, Vector2 size)
        {
            var rect = (RectTransform)item;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }

        // 동전과 숫자를 나란히 붙여서 가운데에 놓는다.
        private static void CenterPrice(Image coin, Text price, float y)
        {
            const float gap = 8f;
            var width = price.preferredWidth;
            var coinWidth = coin.rectTransform.sizeDelta.x;
            coin.rectTransform.anchoredPosition = new Vector2(-(width + gap) / 2f, y);
            price.rectTransform.anchoredPosition = new Vector2((coinWidth + gap) / 2f, y);
        }

        // ---------- 상품 ----------

        private void OnEnable()
        {
            match.Changed += Refresh;
            // 첫 재정비에서는 번 것이 없다. 이 경기에서 보여 준 적이 있는 재정비도 건너뛴다.
            if (match.Preparation < gainShownFor || match.Preparation == 0) gainShownFor = 0;
            gainAt = -1f;
            gainText.enabled = false;
            Refresh();
        }

        private void OnDisable()
        {
            match.Changed -= Refresh;
            gainText.enabled = false;
        }

        // ---------- 가진 코스트 ----------

        // 이번 재정비에서 번 코스트를 아직 보여 주지 않았는지
        private bool HasGain => match.Preparation > gainShownFor && Me.Reward > 0;

        private void Update()
        {
            if (match.LocalSlot < 0) return;
            // 화면이 다 밝아진 다음에 시작한다.
            if (HasGain && ScreenFade.IsClear)
            {
                gainShownFor = match.Preparation;
                gain = Me.Reward;
                gainAt = Time.unscaledTime;
                gainText.text = $"+{gain}";
                GameSound.Play("Buy");
            }
            if (gainAt < 0f && !HasGain) return;
            ShowCoins();
        }

        // 번 코스트가 아직 다 올라가지 않았으면 그만큼 빼고 보여 준다.
        private void ShowCoins()
        {
            var left = match.MyBuild.Remaining(match.MyBudget);
            var age = gainAt < 0f ? 0f : Time.unscaledTime - gainAt;
            var hidden = HasGain ? Me.Reward : gainAt < 0f ? 0 : Mathf.RoundToInt(gain * (1f - Mathf.Clamp01((age - GainWait) / GainSeconds)));
            var value = Mathf.Max(0, left - hidden);
            var counting = gainAt >= 0f && age > GainWait && hidden > 0;
            if (counting && value != shownCoins) GameSound.Play("Coin", 0.7f, 0.9f + 0.4f * (1f - (float)hidden / gain), 0.07f);
            shownCoins = value;
            coins.text = value.ToString();
            var coinX = CoinsRight - Mathf.Ceil(coins.preferredWidth / 2f) * 2f - 10f - CoinSize / 2f;
            coin.rectTransform.anchoredPosition = new Vector2(coinX, TitleY);
            // 올라가는 동안 동전이 통통 튄다.
            coin.rectTransform.sizeDelta = Vector2.one * (CoinSize + (counting ? 8f * Mathf.Abs(Mathf.Sin(age * 18f)) : 0f));

            var leave = Mathf.Clamp01((age - GainWait - GainSeconds) / GainLeave);
            gainText.enabled = gainAt >= 0f && leave < 1f;
            if (!gainText.enabled)
            {
                gainAt = -1f;
                return;
            }
            // 동전의 왼쪽에 튀어나와 있다가, 다 올라가면 위로 뜨면서 사라진다.
            gainText.rectTransform.anchoredPosition = new Vector2(coinX - CoinSize / 2f - 28f - 100f, TitleY + 20f * leave);
            gainText.transform.localScale = Vector3.one * (1f + 0.8f * Mathf.Exp(-age * 12f));
            gainText.canvasRenderer.SetAlpha(1f - leave);
        }

        // 아직 없는 특성에서 네 개를 뽑는다.
        private void Roll()
        {
            var build = match.MyBuild;
            var pool = new List<byte>();
            foreach (var trait in EffectDatabase.All)
                if (EffectDatabase.IsForSale(trait.Id) && build.IndexOf(trait.Id) < 0) pool.Add(trait.Id);

            for (var i = 0; i < pool.Count; i++)
            {
                var other = Random.Range(i, pool.Count);
                (pool[i], pool[other]) = (pool[other], pool[i]);
            }
            // 살 수 있는 것이 있는데도 네 개가 모두 비싸면 하나를 바꿔 준다.
            var left = build.Remaining(match.MyBudget);
            var cheap = pool.FindIndex(id => EffectDatabase.Get(id).Cost <= left);
            if (cheap >= Slots) (pool[Slots - 1], pool[cheap]) = (pool[cheap], pool[Slots - 1]);
            if (pool.Count > Slots) pool.RemoveRange(Slots, pool.Count - Slots);
            match.ShopStock = pool;
        }

        private void Restock()
        {
            if (match.LocalSlot < 0 || Me.Ready || IsWaiting) return;
            var price = MatchRules.RestockPrice(Me.Restocks);
            var left = match.MyBuild.Remaining(match.MyBudget);
            if (left < price)
            {
                Warn($"재입고하려면 코스트가 {price - left} 부족합니다");
                return;
            }
            waiting = Me.Restocks + 1;
            waitingUntil = Time.unscaledTime + RestockTimeout;
            match.Restock();
        }

        private void Press(int index)
        {
            if (match.LocalSlot < 0 || Me.Ready || IsWaiting || match.ShopStock == null || index >= match.ShopStock.Count) return;
            var trait = EffectDatabase.Get(match.ShopStock[index]);
            var build = match.MyBuild;
            if (build.IndexOf(trait.Id) >= 0)
            {
                SellTrait(trait);
                return;
            }

            var left = build.Remaining(match.MyBudget);
            if (left < trait.Cost)
            {
                Warn($"코스트가 {trait.Cost - left} 부족합니다. 다른 특성을 팔면 돌려받습니다");
                return;
            }
            match.MyBuild = build.With(trait.Id);
            GameSound.Play("Buy");
            toast.Show($"{trait.Short} 구매", Ink, -trait.Cost);
            Refresh();
            sellList.ShowLast();
        }

        private void Warn(string text)
        {
            toast.Show(text, Red);
            GameSound.Play("Ui_Error");
        }

        private void Refresh()
        {
            if (match.LocalSlot < 0) return;
            // 방장이 값을 받아 간 것을 확인한 뒤에 새로 뽑는다.
            if (waiting >= 0 && Me.Restocks == waiting)
            {
                waiting = -1;
                Roll();
                GameSound.Play("Restock");
            }
            if (match.ShopStock == null) Roll();

            var build = match.MyBuild;
            var left = build.Remaining(match.MyBudget);
            ShowCoins();
            ShowRows(build);

            var price = MatchRules.RestockPrice(Me.Restocks);
            PickColors.SetButton(restock, left >= price ? PixelUI.Green : PixelUI.Gray);
            restockPrice.text = price.ToString();
            restockPrice.color = left >= price ? restockLabel.color : Red;
            // 글, 동전, 값을 한 줄로 이어 가운데에 놓는다.
            float words = restockLabel.preferredWidth, digits = restockPrice.preferredWidth;
            var at = -(words + 16f + 40f + 6f + digits) / 2f;
            restockLabel.rectTransform.anchoredPosition = new Vector2(Mathf.Round(at + words / 2f), 0f);
            restockCoin.rectTransform.anchoredPosition = new Vector2(Mathf.Round(at + words + 36f), 0f);
            restockPrice.rectTransform.anchoredPosition = new Vector2(Mathf.Round(at + words + 62f + digits / 2f), 0f);

            for (var i = 0; i < cards.Length; i++) Show(cards[i], i < match.ShopStock.Count ? EffectDatabase.Get(match.ShopStock[i]) : null, build, left);
        }

        private static void Show(Card card, EffectInfo trait, BugBuild build, int left)
        {
            card.Content.SetActive(trait != null);
            card.Empty.enabled = trait == null;
            card.Button.interactable = trait != null;
            card.Button.image.color = Color.white;
            if (trait == null) return;

            var has = build.IndexOf(trait.Id) >= 0;
            var bright = has || left >= trait.Cost;
            card.Button.image.color = has ? OwnedCard : Color.white;
            card.Frame.color = has ? PickColors.Line : bright ? Line : Dim;
            card.Back.color = TraitIcons.BackOf(trait);
            TraitIcons.Set(card.Icon, trait, new Vector2(252f, 176f));
            card.Icon.color = bright ? Color.white : Faint;
            card.Group.text = TraitIcons.NameOf(trait);
            card.NameBack.color = has ? OwnedNameBox : NameBox;
            card.Name.text = trait.Short;
            card.Detail.text = trait.Description;
            card.Name.color = card.Detail.color = card.Group.color = bright ? Ink : Sub;

            card.Buy.sprite = bright && !has ? PixelUI.Green : PixelUI.Gray;
            card.Coin.enabled = !has;
            card.Price.text = has ? "구매함" : trait.Cost.ToString();
            card.Price.color = has ? PickColors.Line : bright ? PickColors.Paper : Red;
            if (has) card.Price.rectTransform.anchoredPosition = Vector2.zero;
            else CenterPrice(card.Coin, card.Price, 0f);
        }
    }
}
