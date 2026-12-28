using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 메인 메뉴의 파츠 제작 화면. 효과 3개와 외형, 이름을 정해서 파츠를 만든다.
    /// 효과마다 넣을 수 있는 파츠 수가 정해져 있고, 파츠를 파괴하면 그 횟수가 돌아온다.
    /// </summary>
    public class WorkshopUI : MonoBehaviour
    {
        private const int RowsPerTab = 11;

        [SerializeField] private GameObject panel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;

        [Header("내 파츠")]
        [SerializeField] private Text listTitle;
        [SerializeField] private Button newButton;
        [Tooltip("누를 때마다 기본 파츠를 하나씩 만든다.")]
        [SerializeField] private Button randomButton;
        [SerializeField] private Button[] partButtons = new Button[EffectDatabase.MaxParts];
        [SerializeField] private Image[] partIcons = new Image[EffectDatabase.MaxParts];
        [SerializeField] private Text[] partNames = new Text[EffectDatabase.MaxParts];

        [Header("외형과 이름")]
        [SerializeField] private InputField nameInput;
        [SerializeField] private DrawingPad pad;
        [SerializeField] private Button[] colors = new Button[8];
        [SerializeField] private RectTransform inkFill;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button clearButton;

        [Header("효과 (능력 두 쪽과 능력치 탭)")]
        [SerializeField] private Button[] tabs = new Button[3];
        [SerializeField] private Button[] effectRows = new Button[RowsPerTab];
        [SerializeField] private Text[] effectTexts = new Text[RowsPerTab];
        [SerializeField] private Text[] effectCosts = new Text[RowsPerTab];
        [SerializeField] private Text[] effectUses = new Text[RowsPerTab];
        [Tooltip("고른 효과. 누르면 뺀다.")]
        [SerializeField] private Button[] slots = new Button[EffectDatabase.PerPart];
        [SerializeField] private Text[] slotTexts = new Text[EffectDatabase.PerPart];

        [Header("제작")]
        [SerializeField] private Text price;
        [SerializeField] private Text message;
        [SerializeField] private Button saveButton;
        [SerializeField] private Text saveText;
        [SerializeField] private Button destroyButton;
        [SerializeField] private Text destroyText;

        [Header("그림")]
        [SerializeField] private Sprite tab;
        [SerializeField] private Sprite tabSelected;
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        private static readonly Color Ink = new Color32(0x18, 0x18, 0x18, 0xFF);
        private static readonly Color Faded = new Color32(0x9A, 0x9A, 0x9A, 0xFF);
        private static readonly Color Green = new Color32(0x1C, 0x5C, 0x42, 0xFF);
        private static readonly Color Red = new Color32(0xB2, 0x21, 0x1A, 0xFF);
        private static readonly Color Picked = new Color32(0xBF, 0xE3, 0xD0, 0xFF);

        private readonly List<byte> chosen = new List<byte>();
        private readonly List<EffectInfo> shown = new List<EffectInfo>();
        private int editing = -1;
        private int page;
        private bool confirmDestroy;

        private void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(() => panel.SetActive(false));
            newButton.onClick.AddListener(() => StartNew("효과 3개를 고르고, 모양을 그리고, 이름을 지어 주세요"));
            randomButton.onClick.AddListener(CreateRandom);
            undoButton.onClick.AddListener(pad.Undo);
            clearButton.onClick.AddListener(pad.Clear);
            saveButton.onClick.AddListener(Save);
            destroyButton.onClick.AddListener(DestroyPart);
            nameInput.characterLimit = PartLibrary.MaxNameLength;
            pad.Edited += Refresh;

            for (var i = 0; i < partButtons.Length; i++)
            {
                var index = i;
                partButtons[i].onClick.AddListener(() => Edit(PartLibrary.Parts[index]));
            }
            for (var i = 0; i < tabs.Length; i++)
            {
                var value = i;
                tabs[i].onClick.AddListener(() => ShowTab(value));
            }
            for (var i = 0; i < effectRows.Length; i++)
            {
                var index = i;
                effectRows[i].onClick.AddListener(() => ToggleEffect(shown[index].Id));
            }
            for (var i = 0; i < slots.Length; i++)
            {
                var index = i;
                slots[i].onClick.AddListener(() => { if (index < chosen.Count) ToggleEffect(chosen[index]); });
            }
            // 빨강은 뿔 전용이라 파츠에는 고를 수 없다.
            colors[PartDrawing.HornColor].gameObject.SetActive(false);
            for (byte i = 0; i < colors.Length; i++)
            {
                var index = i;
                colors[i].onClick.AddListener(() => SetColor(index));
            }
        }

        private void Update()
        {
            if (panel.activeSelf) inkFill.localScale = new Vector3(pad.InkLeft / pad.InkBudget, 1f, 1f);
        }

        private void Open()
        {
            panel.SetActive(true);
            pad.InkBudget = PartDrawing.PartInkBudget;
            SetColor(4);
            ShowTab(0);
            StartNew(PartLibrary.Parts.Count > 0 ? "효과 3개를 고르고, 모양을 그리고, 이름을 지어 주세요"
                : "직접 만들기 귀찮으면 왼쪽 위의 '랜덤 파츠 만들기'를 눌러 보세요. 누를 때마다 하나씩 만들어집니다");
        }

        private void CreateRandom()
        {
            // 만들던 것이 있으면 지우지 않고 목록에만 넣는다.
            var working = HasUnsavedWork();
            var part = PartPresets.CreateRandom();
            if (part == null)
            {
                Say($"더 만들 수 없습니다. 파츠는 {EffectDatabase.MaxParts}개까지입니다", Red);
                return;
            }
            if (!working) Edit(part);
            Say($"'{part.Name}' 완성! 코스트 {part.Cost}\n{EffectDatabase.Names(part.Effects, " · ")}", Green);
            Refresh();
        }

        private bool HasUnsavedWork()
        {
            var part = PartLibrary.Find(editing);
            if (part == null) return chosen.Count > 0 || !pad.Drawing.IsEmpty || nameInput.text.Length > 0;
            return nameInput.text != part.Name || !Same(chosen.ToArray(), part.Effects) || !Same(pad.Drawing.Encode(), PartDrawing.DecodePart(part.Drawing).Encode());
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private void StartNew(string guide)
        {
            editing = -1;
            chosen.Clear();
            nameInput.text = "";
            pad.Load(Array.Empty<byte>());
            Say(guide, Ink);
            Refresh();
        }

        private void Edit(CraftedPart part)
        {
            editing = part.Id;
            chosen.Clear();
            chosen.AddRange(part.Effects);
            nameInput.text = part.Name;
            pad.Load(PartDrawing.DecodePart(part.Drawing).Encode());
            Say("고친 뒤 '저장하기'를 누르면 바뀝니다", Ink);
            Refresh();
        }

        // 앞의 탭들은 능력을 나눠 보여 주고, 마지막 탭이 능력치다.
        private void ShowTab(int value)
        {
            page = value;
            shown.Clear();
            var stats = page == tabs.Length - 1;
            var skip = stats ? 0 : page * RowsPerTab;
            foreach (var effect in EffectDatabase.All)
                if (effect.Kind == (stats ? EffectKind.Stat : EffectKind.Ability) && skip-- <= 0 && shown.Count < RowsPerTab) shown.Add(effect);
            Refresh();
        }

        private void ToggleEffect(byte id)
        {
            var effect = EffectDatabase.Get(id);
            if (chosen.Remove(id)) Say($"'{effect.Name}'을(를) 뺐습니다", Ink);
            else if (PartLibrary.UsesLeft(id, editing) <= 0) Say($"'{effect.Name}'은(는) 이미 파츠 {EffectDatabase.UsesPerEffect}개에 넣었습니다. 그 파츠를 파괴하면 다시 쓸 수 있습니다", Red);
            else if (chosen.Count >= EffectDatabase.PerPart) Say($"효과는 {EffectDatabase.PerPart}개까지입니다. 고른 효과를 눌러서 먼저 빼 주세요", Red);
            else
            {
                chosen.Add(id);
                if (id == EffectDatabase.Rero && pad.Drawing.IsEmpty) pad.Load(PartLibrary.Cherry());
                Say(effect.Description, Ink);
            }
            Refresh();
        }

        private void Save()
        {
            if (editing < 0 && PartLibrary.Parts.Count >= EffectDatabase.MaxParts)
            {
                Say($"파츠는 {EffectDatabase.MaxParts}개까지 만들 수 있습니다. 안 쓰는 파츠를 파괴해 주세요", Red);
                return;
            }
            var partName = Nickname.Clean(nameInput.text, PartLibrary.MaxNameLength);
            if (chosen.Count < EffectDatabase.PerPart) Say($"효과를 {EffectDatabase.PerPart - chosen.Count}개 더 골라 주세요", Red);
            else if (pad.Drawing.IsEmpty) Say("파츠의 모양을 그려 주세요", Red);
            else if (partName.Length == 0) Say("파츠의 이름을 지어 주세요", Red);
            else
            {
                var isNew = editing < 0;
                PartLibrary.Save(editing, partName, chosen.ToArray(), pad.Drawing.Encode());
                if (isNew) StartNew("");
                Say(isNew ? $"'{partName}' 제작 완료! 경기 상점에서 살 수 있습니다" : $"'{partName}'을(를) 저장했습니다", Green);
                Refresh();
            }
        }

        // 잘못 누르지 않도록 두 번 눌러야 없어진다.
        private void DestroyPart()
        {
            var part = PartLibrary.Find(editing);
            if (part == null) return;
            if (!confirmDestroy)
            {
                Say($"'{part.Name}'을(를) 정말 파괴할까요? 되돌릴 수 없습니다", Red);
                confirmDestroy = true;
                Refresh();
                return;
            }
            PartLibrary.Destroy(editing);
            StartNew("");
            Say($"'{part.Name}'을(를) 파괴했습니다. 넣었던 효과를 다시 쓸 수 있습니다", Green);
        }

        private void SetColor(byte index)
        {
            pad.Color = index;
            for (var i = 0; i < colors.Length; i++) colors[i].transform.localScale = Vector3.one * (i == index ? 1.25f : 0.9f);
        }

        private void Say(string text, Color color)
        {
            message.text = text;
            message.color = color;
            confirmDestroy = false;
        }

        private void Refresh()
        {
            var parts = PartLibrary.Parts;
            listTitle.text = $"내 파츠 {parts.Count}/{EffectDatabase.MaxParts}";
            for (var i = 0; i < partButtons.Length; i++)
            {
                partButtons[i].gameObject.SetActive(i < parts.Count);
                if (i >= parts.Count) continue;
                partIcons[i].sprite = PartSprites.Icon(parts[i].Drawing);
                partNames[i].text = $"{parts[i].Name}\n<size=16><color=#5a5a5a>코스트 {parts[i].Cost}</color></size>";
                partButtons[i].image.color = parts[i].Id == editing ? Picked : Color.white;
            }

            for (var i = 0; i < tabs.Length; i++) tabs[i].image.sprite = i == page ? tabSelected : tab;
            for (var i = 0; i < effectRows.Length; i++)
            {
                effectRows[i].gameObject.SetActive(i < shown.Count);
                if (i >= shown.Count) continue;
                var effect = shown[i];
                var picked = chosen.Contains(effect.Id);
                var left = PartLibrary.UsesLeft(effect.Id, editing) - (picked ? 1 : 0);
                var usable = picked || left > 0;
                effectRows[i].image.color = picked ? Picked : Color.white;
                effectTexts[i].text = $"{effect.Name}\n<size=14><color=#{(usable ? "5a5a5a" : "9a9a9a")}>{effect.Description}</color></size>";
                effectTexts[i].color = effectCosts[i].color = usable ? Ink : Faded;
                effectCosts[i].text = effect.Cost.ToString();
                effectUses[i].text = $"{left}/{EffectDatabase.UsesPerEffect}";
                effectUses[i].color = left > 0 ? Green : Red;
            }

            var cost = 0;
            for (var i = 0; i < slots.Length; i++)
            {
                var filled = i < chosen.Count;
                slots[i].image.sprite = filled ? buttonGreen : buttonGray;
                slotTexts[i].text = filled ? EffectDatabase.Get(chosen[i]).Short : $"효과 {i + 1}";
                if (filled) cost += EffectDatabase.Get(chosen[i]).Cost;
            }
            price.text = $"코스트 {cost}";

            var ready = chosen.Count == EffectDatabase.PerPart && !pad.Drawing.IsEmpty;
            saveButton.image.sprite = ready ? buttonGreen : buttonGray;
            saveText.text = editing < 0 ? "제작하기" : "저장하기";
            destroyButton.gameObject.SetActive(editing >= 0);
            destroyText.text = confirmDestroy ? "정말 파괴" : "파괴하기";
        }
    }
}
