using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>재정비 화면: 첫 정비의 캐릭터 선택, 상점 열기, 뿔 그리기, 산 파츠 붙이기.</summary>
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
        [Tooltip("곤충 위에 붙은 파츠. 끌어서 옮긴다.")]
        [SerializeField] private PartHandle[] placedParts = new PartHandle[EffectDatabase.MaxParts];
        [SerializeField] private Button drawModeButton;
        [SerializeField] private Button placeModeButton;
        [SerializeField] private Text padHint;
        [SerializeField] private RectTransform inkFill;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button clearButton;

        [Header("산 파츠")]
        [Tooltip("목록의 칸. 곤충 쪽으로 끌면 그 자리에 붙는다.")]
        [SerializeField] private PartHandle[] partRows = new PartHandle[EffectDatabase.MaxParts];
        [SerializeField] private Image[] partIcons = new Image[EffectDatabase.MaxParts];
        [SerializeField] private Text[] partTexts = new Text[EffectDatabase.MaxParts];
        [SerializeField] private Text[] partEffects = new Text[EffectDatabase.MaxParts];
        [Tooltip("누르면 파츠를 떼고 코스트를 돌려받는다.")]
        [SerializeField] private Button[] cancelButtons = new Button[EffectDatabase.MaxParts];
        [SerializeField] private Text[] cancelTexts = new Text[EffectDatabase.MaxParts];
        [SerializeField] private Text emptyText;

        [Header("그 밖")]
        [SerializeField] private Text title;
        [SerializeField] private Text score;
        [Tooltip("지금 낀 파츠로 정해지는 능력치.")]
        [SerializeField] private Text statsText;
        [Tooltip("안내가 있을 때만 능력치 자리에 대신 보인다.")]
        [SerializeField] private Text message;
        [SerializeField] private Button doneButton;
        [SerializeField] private Text doneText;

        [Header("그림")]
        [SerializeField] private Sprite tab;
        [SerializeField] private Sprite tabSelected;
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        private MatchManager match;
        private bool confirmEmpty;
        private Image[] placedImages;
        private RawImage padImage;
        private RectTransform sheet;
        private RectMask2D sheetMask;
        private bool placing;
        private int knownParts;
        private int dragging = -1;
        private Vector2 grabOffset;
        private bool shopWasOpen, choosing, shopNext;

        private bool IsReady => match.LocalSlot < 0 || match.GetPlayer(match.LocalSlot).Ready;

        private void Awake()
        {
            match = MatchManager.Instance;
            placedImages = Array.ConvertAll(placedParts, h => h.GetComponent<Image>());
            padImage = pad.GetComponent<RawImage>();
            sheet = (RectTransform)pad.transform;
            sheetMask = sheet.parent.GetComponent<RectMask2D>();
            for (var i = 0; i < placedParts.Length; i++)
            {
                var index = i;
                cancelButtons[i].onClick.AddListener(() => CancelPart(index));
                partRows[i].Begin += e => BeginDrag(index, e, false);
                placedParts[i].Begin += e => BeginDrag(index, e, true);
                partRows[i].Move += Drag;
                placedParts[i].Move += Drag;
                partRows[i].End += Drop;
                placedParts[i].End += Drop;
            }
            characterButton.onClick.AddListener(() => characterPanel.SetActive(true));
            shopButton.onClick.AddListener(() => shop.SetActive(true));
            drawModeButton.onClick.AddListener(() => SetPlacing(false));
            placeModeButton.onClick.AddListener(() => SetPlacing(true));
            undoButton.onClick.AddListener(pad.Undo);
            clearButton.onClick.AddListener(pad.Clear);
            doneButton.onClick.AddListener(Done);
            pad.Edited += SaveWeapon;
        }

        private void OnEnable()
        {
            match.Changed += Refresh;
            confirmEmpty = false;
            Say("");
            pad.Color = PartDrawing.HornColor;
            pad.Load(PartDrawing.DecodeHorn(match.MyBuild.Weapon).Encode());
            dragging = -1;
            placing = false;
            choosing = shopNext = match.Preparation == 0;
            characterPanel.SetActive(choosing);
            shop.SetActive(!choosing);
            shopWasOpen = !choosing;
            knownParts = match.MyBuild.PartCount;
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
                if (shopNext) shop.SetActive(true);
                shopNext = false;
                Refresh();
            }
            choosing = characterPanel.activeSelf;
            if (shopWasOpen && !shop.activeSelf)
            {
                // 상점에서 새로 산 것이 있으면 바로 붙일 수 있게 한다.
                if (match.MyBuild.PartCount > knownParts) placing = true;
                knownParts = match.MyBuild.PartCount;
                Refresh();
            }
            shopWasOpen = shop.activeSelf;
            // 큰 파츠가 다른 버튼을 덮지 않게 종이 밖을 가린다. 목록에서 끌어오는 동안은 보여야 하므로 푼다.
            sheetMask.enabled = dragging < 0;
        }

        private void Refresh()
        {
            if (match.LocalSlot < 0) return;
            var build = match.MyBuild;
            var ready = IsReady;
            var left = build.Remaining(match.MyBudget);

            CharacterCard.Place(body, CharacterSprites.Get(build.Character, match.LocalSlot).Idle[0], sheet.rect.width / PartDrawing.WorldSize);
            ShowParts(build);
            coins.text = left.ToString();
            var stats = BugStats.From(build);
            statsText.text = $"맷집 {stats.Toughness:0.#}   ·   공격력 {stats.Attack:0.#}   ·   돌진속도 {stats.DashSpeed * 100f:0}%";

            var shape = new DrawingShape(PartDrawing.Decode(build.Weapon));
            padHint.text = placing ? "파츠를 끌어서 원하는 곳에 붙이세요"
                : shape.Points.Count == 0 ? "뿔을 그리세요. 그린 선이 닿으면 공격합니다 (오른쪽이 앞)"
                : $"뿔 위력 {shape.Damage:0.#} · 길이 {Mathf.Max(0f, shape.Reach):0}";
            padImage.raycastTarget = !placing;
            drawModeButton.image.sprite = placing ? tab : tabSelected;
            placeModeButton.image.sprite = placing ? tabSelected : tab;
            pad.Locked = ready;
            foreach (var button in new[] { undoButton, clearButton, shopButton, doneButton, characterButton })
            {
                button.interactable = !ready;
                button.image.sprite = ready || button == characterButton ? buttonGray : buttonGreen;
            }

            characterButton.gameObject.SetActive(match.Preparation == 0);
            title.text = match.Preparation == 0 ? "경기 준비" : $"{match.Preparation}번째 재정비";
            score.text = match.Preparation == 0 ? "" : $"내 점수  {match.GetPlayer(match.LocalSlot).Points}점";
            doneText.text = ready ? $"다른 사람을 기다리는 중... ({ReadyCount()}/{match.PlayerCount})" : $"완료 ({ReadyCount()}/{match.PlayerCount} 준비)";
        }

        private int ReadyCount()
        {
            var count = 0;
            for (var i = 0; i < match.PlayerCount; i++)
                if (match.GetPlayer(i).Ready) count++;
            return count;
        }

        private void ShowParts(BugBuild build)
        {
            emptyText.enabled = build.PartCount == 0;
            for (var i = 0; i < partIcons.Length; i++)
            {
                var used = i < build.PartCount;
                partRows[i].gameObject.SetActive(used);
                var part = used ? PartLibrary.Find(build.Ids[i]) : null;
                // 특별 파츠는 곤충에게 보이지 않는다.
                placedImages[i].enabled = used && !part.IsSpecial;
                if (!used) continue;

                var icon = PartSprites.IconOf(part);
                AuraIcon.Set(partIcons[i], part.IsSpecial, new Vector2(78f, 62f));
                partIcons[i].sprite = icon;
                partTexts[i].text = part.Name;
                partEffects[i].text = EffectDatabase.Names(part.Effects, "·").Replace('\n', '\u00A0').Replace(' ', '\u00A0').Replace("·", " · ");
                cancelButtons[i].interactable = !IsReady;
                cancelTexts[i].text = $"취소\n<size=15>+{part.Cost}</size>";

                placedImages[i].sprite = icon;
                placedImages[i].raycastTarget = placing;
                placedImages[i].rectTransform.sizeDelta = icon.rect.size * (sheet.rect.width / PartDrawing.TextureSize);
                if (i != dragging) MovePlaced(i, PartPlacement.Resolve(build, i));
            }
        }

        // ---------- 파츠 붙이기 ----------

        private bool CanPlace(int index) => index < match.MyBuild.PartCount && match.MyBuild.Drawings[index].Length > 0;

        private void CancelPart(int index)
        {
            var build = match.MyBuild;
            if (IsReady || dragging >= 0 || index >= build.PartCount) return;
            match.MyBuild = build.Without(index);
            Refresh();
        }

        private void SetPlacing(bool value)
        {
            placing = value;
            Refresh();
        }

        private void MovePlaced(int index, Vector2 center)
        {
            placedImages[index].rectTransform.anchoredPosition = new Vector2(center.x, -center.y) * (sheet.rect.width / PartDrawing.LocalSize);
        }

        private Vector2 PointerOnSheet(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet, e.position, e.pressEventCamera, out var local);
            return new Vector2(local.x, -local.y) * (PartDrawing.LocalSize / sheet.rect.width);
        }

        private void BeginDrag(int index, PointerEventData e, bool keepOffset)
        {
            if (dragging >= 0 || !CanPlace(index) || IsReady) return;
            dragging = index;
            grabOffset = keepOffset ? PartPlacement.Resolve(match.MyBuild, index) - PointerOnSheet(e) : Vector2.zero;
            SetPlacing(true);
            Drag(e);
        }

        private void Drag(PointerEventData e)
        {
            if (dragging >= 0) MovePlaced(dragging, PointerOnSheet(e) + grabOffset);
        }

        private void Drop(PointerEventData e)
        {
            if (dragging < 0) return;
            var index = dragging;
            dragging = -1;

            // 종이 밖에 놓으면 원래 자리로 돌아간다. 안에 놓으면 몸에 닿는 곳에 붙는다.
            if (CanPlace(index) && !IsReady && RectTransformUtility.RectangleContainsScreenPoint(sheet, e.position, e.pressEventCamera))
            {
                var build = match.MyBuild;
                PartPlacement.GetShape(build.Drawings[index], out _, out var half);
                build.Positions = (byte[])build.Positions.Clone();
                PartPlacement.Write(build.Positions, index, PartPlacement.Attach(PointerOnSheet(e) + grabOffset, half, build.Character));
                match.MyBuild = build;
            }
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
            if (pad.Drawing.IsEmpty && !confirmEmpty)
            {
                Say("뿔을 안 그렸어요. 한 번 더 누르면 맨몸으로 싸웁니다.");
                confirmEmpty = true;
                return;
            }
            Say("");
            match.SubmitBuild();
        }

        private void Say(string text)
        {
            message.text = text;
            statsText.enabled = text.Length == 0;
        }
    }
}
