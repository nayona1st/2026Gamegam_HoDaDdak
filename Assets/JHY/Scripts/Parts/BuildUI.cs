using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>재정비 화면: 첫 정비의 캐릭터 선택, 상점 열기, 뿔 그리기, 산 특성 끼고 빼기. 연습장에서는 모든 특성이 든 인벤토리로 쓴다.</summary>
    public class BuildUI : MonoBehaviour
    {
        [Tooltip("첫 정비에서만 열린다. 닫으면 상점으로 넘어간다.")]
        [SerializeField] private GameObject characterPanel;
        [SerializeField] private Button characterButton;
        [SerializeField] private GameObject shop;
        [SerializeField] private Button shopButton;
        [SerializeField] private Text coins;

        [Header("그림판")]
        [SerializeField] private DrawingPad pad;
        [SerializeField] private Image body;
        [Tooltip("예전에 곤충 위에 붙이던 파츠. 지금은 숨긴다.")]
        [SerializeField] private PartHandle[] placedParts = new PartHandle[0];
        [SerializeField] private Button drawModeButton;
        [Tooltip("예전의 '파츠 붙이기' 탭. 지금은 숨긴다.")]
        [SerializeField] private Button placeModeButton;
        [SerializeField] private Text padHint;
        [SerializeField] private RectTransform inkFill;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button clearButton;

        [Header("산 특성")]
        [Tooltip("목록의 칸.")]
        [SerializeField] private PartHandle[] partRows = new PartHandle[0];
        [SerializeField] private Image[] partIcons = new Image[0];
        [SerializeField] private Text[] partTexts = new Text[0];
        [SerializeField] private Text[] partEffects = new Text[0];
        [Tooltip("누르면 특성을 끼거나 뺀다.")]
        [SerializeField] private Button[] cancelButtons = new Button[0];
        [SerializeField] private Text[] cancelTexts = new Text[0];
        [SerializeField] private Text emptyText;

        [Header("그 밖")]
        [SerializeField] private Text title;
        [SerializeField] private Text score;
        [Tooltip("지금 낀 특성으로 정해지는 능력치.")]
        [SerializeField] private Text statsText;
        [Tooltip("안내가 있을 때만 능력치 자리에 대신 보인다.")]
        [SerializeField] private Text message;
        [SerializeField] private Button doneButton;
        [SerializeField] private Text doneText;

        [Header("그림")]
        [SerializeField] private Sprite tab;
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        private MatchManager match;
        private bool confirmEmpty, wasReady;
        // 완료를 두 번 눌렀을 때 바로 취소되지 않게, 누른 때를 적어 둔다.
        private const float CancelDelay = 0.6f;
        private float doneAt = -10f;
        private Image skin;
        // 이름 한 줄과 설명 네 줄이 들어가는 높이. 테두리를 뺀 만큼이 글자 자리다.
        private const float RowHeight = 142f, RowRoom = 126f;
        // 줄 안에서 그림과 글자의 자리
        private const float IconX = -230f, IconSize = 48f, TextX = -20f, TextWidth = 348f;
        private PixelList list;
        // '줴줴이야'를 산 줄에만 붙는 사진 버튼. 그 줄은 글자를 버튼만큼 좁힌다.
        private const float PhotoX = 105f, PhotoWidth = 102f;
        private Button[] photoButtons = new Button[0];
        // 낀 특성과 빼 둔 특성의 줄. 빼 둔 것은 흐리게 보인다.
        private static readonly Color Name = new Color32(0x33, 0x26, 0x1A, 0xFF), Detail = new Color32(0x50, 0x44, 0x36, 0xFF), Faded = new Color32(0x7D, 0x70, 0x5E, 0xFF);
        private static readonly Color OffRow = new Color32(0xE2, 0xDC, 0xD0, 0xFF), OffIcon = new Color(1f, 1f, 1f, 0.4f);
        private RectTransform sheet;
        private bool shopWasOpen, choosing, shopNext;

        // 연습장의 인벤토리: 상점과 코스트 자리에 분류 버튼을 놓는다. 전체, 특성의 분류(EffectGroup) 순서.
        private const float FilterX = -108f, FilterY = 362f, FilterStep = 144f;
        private static readonly string[] FilterNames = { "전체", "공격", "방어", "넉백", "이동", "특수" };
        private readonly Button[] filters = new Button[FilterNames.Length];
        private GameObject filterBar;
        private int filter;
        // 목록의 줄마다 몇 번째 특성을 보여 주는지
        private readonly List<int> shown = new List<int>();

        private bool IsReady => !match.IsPractice && (match.LocalSlot < 0 || match.GetPlayer(match.LocalSlot).Ready);

        private void Awake()
        {
            match = MatchManager.Instance;
            sheet = (RectTransform)pad.transform;
            foreach (var placed in placedParts) placed.gameObject.SetActive(false);
            // 커스터마이징에서 그린 그림을 곤충과 뿔 사이에 보여 준다.
            skin = PixelUI.NewImage("Skin", sheet.parent, sheet.anchoredPosition, Vector2.zero, null);
            skin.raycastTarget = false;
            skin.transform.SetSiblingIndex(body.transform.GetSiblingIndex() + 1);

            // 두 개였던 탭은 종이의 제목 하나로 쓴다.
            placeModeButton.gameObject.SetActive(false);
            drawModeButton.enabled = false;
            drawModeButton.image.sprite = tab;
            drawModeButton.image.color = PickColors.Of(true);
            PixelUI.Widen(drawModeButton, -556f, 664f);
            PixelUI.Widen(characterButton, -760f, 272f);
            for (var i = 0; i < partRows.Length; i++) LayOutRow(partIcons[i], partTexts[i], partEffects[i], (RectTransform)cancelButtons[i].transform);
            list = new PixelList(partRows, 2, AddRow, RowHeight);
            for (var i = 0; i < cancelButtons.Length; i++) Listen(i);
            foreach (var row in partRows) AddPhotoButton(row.transform);
            characterButton.onClick.AddListener(() => characterPanel.SetActive(true));
            shopButton.onClick.AddListener(() => ScreenFade.Through(OpenShop));
            undoButton.onClick.AddListener(pad.Undo);
            clearButton.onClick.AddListener(pad.Clear);
            doneButton.onClick.AddListener(Done);
            pad.Edited += SaveWeapon;
            BuildFilters();
        }

        private void BuildFilters()
        {
            var bar = PixelUI.NewRect("Filters", shopButton.transform.parent, Vector2.zero, Vector2.zero);
            filterBar = bar.gameObject;
            for (var i = 0; i < filters.Length; i++)
            {
                var index = i;
                filters[i] = PixelUI.NewButton(bar, new Vector2(FilterX + FilterStep * i, FilterY), new Vector2(136f, 80f), FilterNames[i], buttonGray, () => SetFilter(index));
                PixelFont.Set(filters[i].GetComponentInChildren<Text>(true), 36);
            }
            var all = PixelUI.NewButton(bar, new Vector2(802f, FilterY), new Vector2(220f, 80f), "모두 해제", buttonGray, TakeOffAll);
            PixelFont.Set(all.GetComponentInChildren<Text>(true), 36);
        }

        private void SetFilter(int index)
        {
            filter = index;
            Refresh();
            list.ShowFirst();
        }

        private void TakeOffAll()
        {
            var build = match.MyBuild;
            var off = new byte[build.Count];
            for (var i = 0; i < off.Length; i++) off[i] = 1;
            build.Off = off;
            match.MyBuild = build;
            GameSound.Play("Attach", 1f, 0.75f);
            Refresh();
        }

        private static void LayOutRow(Image icon, Text traitName, Text detail, RectTransform cancel)
        {
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.rectTransform.anchoredPosition = Vector2.right * IconX;
            icon.rectTransform.sizeDelta = Vector2.one * IconSize;
            foreach (var text in new[] { traitName, detail })
            {
                text.alignment = TextAnchor.UpperLeft;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.resizeTextForBestFit = false;
                text.rectTransform.anchoredPosition = Vector2.right * TextX;
                text.rectTransform.sizeDelta = new Vector2(TextWidth, 28f);
            }
            cancel.sizeDelta = new Vector2(cancel.sizeDelta.x, 78f);
        }

        // 어두워지는 사이에 준비를 마쳤거나 판이 시작됐으면 열지 않는다.
        private void OpenShop()
        {
            if (this != null && isActiveAndEnabled && !IsReady) shop.SetActive(true);
        }

        // 목록의 칸을 하나 늘린다.
        private void AddRow(GameObject cell)
        {
            var root = cell.transform;
            PixelList.Add(ref partRows, cell.GetComponent<PartHandle>());
            PixelList.Add(ref partIcons, root.Find("Icon").GetComponent<Image>());
            PixelList.Add(ref partTexts, root.Find("Name").GetComponent<Text>());
            PixelList.Add(ref partEffects, root.Find("Effects").GetComponent<Text>());
            PixelList.Add(ref cancelButtons, root.Find("Cancel").GetComponent<Button>());
            PixelList.Add(ref cancelTexts, root.Find("Cancel/Label").GetComponent<Text>());
            Listen(cancelButtons.Length - 1);
            AddPhotoButton(root);
        }

        private void AddPhotoButton(Transform row)
        {
            var button = PixelUI.NewButton(row, Vector2.right * PhotoX, new Vector2(94f, 78f), "", buttonGray, () => PhotoPopup.Open(transform, Refresh));
            PixelFont.Set(button.GetComponentInChildren<Text>(true), 24);
            PixelList.Add(ref photoButtons, button);
        }

        private void Listen(int index) => cancelButtons[index].onClick.AddListener(() => ToggleWear(index));

        private void OnEnable()
        {
            match.Changed += Refresh;
            confirmEmpty = wasReady = false;
            PhotoPopup.Reset(transform);
            Say("");
            pad.Color = PartDrawing.HornColor;
            pad.Load(PartDrawing.DecodeHorn(match.MyBuild.Weapon).Encode());
            var practice = match.IsPractice;
            choosing = shopNext = match.Preparation == 0 && !practice;
            characterPanel.SetActive(choosing);
            shopWasOpen = !choosing && !practice;
            shop.SetActive(shopWasOpen);
            Refresh();
        }

        private void OnDisable()
        {
            match.Changed -= Refresh;
            characterPanel.SetActive(false);
            shop.SetActive(false);
        }

        private void Update()
        {
            inkFill.localScale = new Vector3(pad.InkLeft / pad.InkBudget, 1f, 1f);
            if (choosing && !characterPanel.activeSelf)
            {
                // 처음 한 번은 캐릭터를 고른 뒤에 상점이 이어서 열린다.
                if (shopNext)
                {
                    shop.SetActive(true);
                    ScreenFade.FromBlack();
                }
                shopNext = false;
                Refresh();
            }
            choosing = characterPanel.activeSelf;
            if (shopWasOpen && !shop.activeSelf) Refresh();
            shopWasOpen = shop.activeSelf;
        }

        private void Refresh()
        {
            if (match.LocalSlot < 0) return;
            var build = match.MyBuild;
            var ready = IsReady;
            var left = build.Remaining(match.MyBudget);

            var scale = sheet.rect.width / PartDrawing.WorldSize;
            CharacterCard.Place(body, CharacterSprites.Get(build.Character, match.LocalSlot).Idle[0], scale);
            CharacterCard.PlaceSkin(skin, build.Skin, scale);
            ShowTraits(build);
            coins.text = left.ToString();
            var stats = BugStats.From(build);
            statsText.text = $"맷집 {stats.Toughness:0.#}   ·   공격력 {stats.Attack:0.#}   ·   돌진속도 {stats.DashSpeed * 100f:0}%";

            var shape = new DrawingShape(PartDrawing.Decode(build.Weapon));
            padHint.text = stats.BombBranch ? "'폭탄달린 가지'를 껴서 그린 뿔 대신 폭탄 가지로 싸웁니다"
                : shape.Points.Count == 0 ? "뿔을 그리세요. 그린 선이 닿으면 공격합니다 (오른쪽이 앞)"
                : $"뿔 위력 {shape.Damage:0.#} · 길이 {Mathf.Max(0f, shape.Reach):0}";
            pad.Locked = ready;
            foreach (var button in new[] { undoButton, clearButton, shopButton, characterButton })
            {
                button.interactable = !ready;
                PickColors.SetButton(button, ready || button == characterButton ? buttonGray : buttonGreen);
            }

            PickColors.SetButton(doneButton, ready ? buttonGray : buttonGreen);
            if (ready != wasReady) Say(ready ? "다른 사람을 기다리는 중입니다. 더 고치려면 준비를 취소하세요" : "");
            wasReady = ready;

            var practice = match.IsPractice;
            filterBar.SetActive(practice);
            shopButton.gameObject.SetActive(!practice);
            foreach (var item in new[] { "CoinBox", "Coin", "Coins" }) shopButton.transform.parent.Find(item).gameObject.SetActive(!practice);
            characterButton.gameObject.SetActive(match.Preparation == 0);
            if (practice)
            {
                for (var i = 0; i < filters.Length; i++) PickColors.SetButton(filters[i], i == filter ? buttonGreen : buttonGray);
                title.text = "인벤토리";
                score.text = "";
                doneText.text = "닫기";
                return;
            }
            title.text = match.Preparation == 0 ? "경기 준비" : $"{match.Preparation}번째 재정비";
            score.text = match.Preparation == 0 ? "" : $"내 점수  {match.GetPlayer(match.LocalSlot).Points}점";
            doneText.text = ready ? $"준비 취소 ({ReadyCount()}/{match.PlayerCount} 준비)" : $"완료 ({ReadyCount()}/{match.PlayerCount} 준비)";
        }

        private int ReadyCount()
        {
            var count = 0;
            for (var i = 0; i < match.PlayerCount; i++)
                if (match.GetPlayer(i).Ready) count++;
            return count;
        }

        private void ShowTraits(BugBuild build)
        {
            emptyText.enabled = build.Count == 0;
            emptyText.text = "아직 산 특성이 없습니다. 상점에서 특성을 사 보세요";
            shown.Clear();
            for (var i = 0; i < build.Count; i++)
                if (!match.IsPractice || filter == 0 || (int)EffectDatabase.Get(build.Traits[i]).Group == filter - 1) shown.Add(i);
            list.Show(shown.Count);
            for (var i = 0; i < partRows.Length; i++)
            {
                partRows[i].gameObject.SetActive(i < shown.Count);
                if (i >= shown.Count) continue;
                var trait = EffectDatabase.Get(build.Traits[shown[i]]);
                var on = build.IsOn(shown[i]);
                TraitIcons.Set(partIcons[i], trait, Vector2.one * 64f);
                partTexts[i].text = trait.Short;
                partEffects[i].text = trait.Description;
                var hasPhoto = trait.Id == EffectDatabase.Taunt;
                foreach (var text in new[] { partTexts[i], partEffects[i] })
                {
                    text.rectTransform.anchoredPosition = Vector2.right * (hasPhoto ? TextX - PhotoWidth / 2f : TextX);
                    text.rectTransform.sizeDelta = new Vector2(hasPhoto ? TextWidth - PhotoWidth : TextWidth, 28f);
                }
                photoButtons[i].gameObject.SetActive(hasPhoto);
                if (hasPhoto) ShowPhotoButton(photoButtons[i]);
                PixelUI.Stack(partTexts[i], partEffects[i], RowRoom);
                // 재정비에서는 빼 둔 것을 흐리게 하고, 대부분 빼 둔 채로 보는 인벤토리에서는 낀 것을 나무색으로 칠한다.
                var bright = on || match.IsPractice;
                partTexts[i].color = bright ? Name : Faded;
                partEffects[i].color = bright ? Detail : Faded;
                partIcons[i].color = bright ? Color.white : OffIcon;
                partRows[i].GetComponent<Image>().color = !bright ? OffRow : on && match.IsPractice ? PickColors.Card : Color.white;
                PickColors.SetButton(cancelButtons[i], on ? buttonGray : buttonGreen);
                cancelButtons[i].interactable = !IsReady;
                cancelTexts[i].text = on ? "장착\n해제" : "장착";
            }
        }

        private void ShowPhotoButton(Button button)
        {
            button.interactable = !IsReady;
            button.GetComponentInChildren<Text>(true).text = TauntPhoto.Has ? "사진\n바꾸기" : "사진\n고르기";
            // 아직 안 골랐으면 눈에 띄게 한다.
            PickColors.SetButton(button, TauntPhoto.Has ? buttonGray : buttonGreen);
        }

        // 끼거나 뺀다. 빼도 내 것으로 남고, 파는 것은 상점에서만 한다.
        private void ToggleWear(int index)
        {
            var build = match.MyBuild;
            if (IsReady || index >= shown.Count) return;
            var trait = shown[index];
            var on = !build.IsOn(trait);
            match.MyBuild = build.Wear(trait, on);
            GameSound.Play("Attach", 1f, on ? 1f : 0.75f);
            Refresh();
        }

        // ---------- 뿔과 완료 ----------

        private void SaveWeapon()
        {
            var build = match.MyBuild;
            build.Weapon = pad.Drawing.Encode();
            match.MyBuild = build;
            confirmEmpty = false;
            Say("");
            Refresh();
        }

        private void Done()
        {
            if (match.LocalSlot < 0 || Time.unscaledTime - doneAt < CancelDelay) return;
            if (IsReady)
            {
                match.SetReady(false);
                GameSound.Play("Ui_Open", 0.7f, 0.85f);
                return;
            }
            if (pad.Drawing.IsEmpty && !confirmEmpty && !BugStats.From(match.MyBuild).BombBranch)
            {
                Say("뿔을 안 그렸어요. 한 번 더 누르면 맨몸으로 싸웁니다.");
                confirmEmpty = true;
                GameSound.Play("Ui_Error");
                return;
            }
            Say("");
            doneAt = Time.unscaledTime;
            if (match.IsPractice)
            {
                PracticeRoom.CloseInventory();
                return;
            }
            match.SubmitBuild();
            GameSound.Play("Ready");
        }

        private void Say(string text)
        {
            message.text = text;
            statsText.enabled = text.Length == 0;
        }
    }
}
