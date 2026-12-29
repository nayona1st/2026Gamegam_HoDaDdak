using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 메인 메뉴의 커스터마이징 화면. 캐릭터를 고르고 그 위에 바로 그린다. 그리는 대로 저장되고, 경기에서는 보이기만 한다.
    /// 씬에 놓인 창과 그림판을 쓰고, 나머지는 실행할 때 만든다.
    /// </summary>
    public class WorkshopUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;

        [Header("그림판")]
        [SerializeField] private DrawingPad pad;
        [SerializeField] private Button[] colors = new Button[8];
        [SerializeField] private RectTransform inkFill;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button randomButton;
        [SerializeField] private Text message;

        [Header("그림")]
        [SerializeField] private Sprite buttonGreen;
        [SerializeField] private Sprite buttonGray;

        // 씬에 있던 것 가운데 그대로 쓰는 것. 나머지(파츠 목록, 효과 목록, 이름 칸)는 숨긴다.
        private static readonly HashSet<string> Kept = new HashSet<string>
        {
            "Window", "Title", "CloseButton", "Line", "PadFrame", "Paper", "Body", "Pad", "Ink", "UndoButton", "ClearButton", "RandomButton", "Message",
        };

        // 왼쪽은 캐릭터, 가운데는 그림판, 오른쪽은 도구. 그림판은 도트 한 칸이 정확히 6이 되는 크기다.
        private const float CardsX = -728f, CardsTop = 290f, CardStep = 212f, PadX = -150f, PadY = 24f, PadSize = 720f, ToolsX = 586f, ToolsWidth = 616f;
        private static readonly Vector2 CardSize = new Vector2(336f, 200f), CardPaper = new Vector2(304f, 168f);
        private const int CardRows = 4;
        // 1유닛을 카드에서 몇 픽셀로 보여 줄지. 곤충 그림(60)의 두 배다.
        private const float CardScale = 120f;
        private const float ColorSize = 64f, ColorStep = 88f;

        private class Card
        {
            public GameObject Root;
            public Button Button;
            public Image Bug, Skin, NameBack;
            public Text Name;
        }

        private readonly List<Card> cards = new List<Card>();
        private Image body;
        private Text bugName, clearText, photoText;
        private Image photo;
        private int character;
        private bool confirmClear;

        // 창과 버튼 그림(PixelUI)은 다른 화면이 깨어난 다음에 준비된다.
        private void Start()
        {
            var content = pad.transform.parent;
            foreach (Transform item in content) item.gameObject.SetActive(Kept.Contains(item.name));
            content.Find("Title").GetComponent<Text>().text = "커스터마이징";
            BuildPad(content);
            BuildCards(content);
            BuildTools(content);

            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(() => panel.SetActive(false));
            pad.Edited += Save;
        }

        // ---------- 화면 만들기 ----------

        private void BuildPad(Transform content)
        {
            var place = new Vector2(PadX, PadY);
            Move(content.Find("PadFrame"), place, Vector2.one * (PadSize + 24f));
            Move(content.Find("Paper"), place, Vector2.one * PadSize);
            Move(pad.transform, place, Vector2.one * PadSize);
            body = content.Find("Body").GetComponent<Image>();
            body.rectTransform.anchoredPosition = place;
            Move(inkFill.parent, new Vector2(PadX, PadY - PadSize / 2f - 32f), new Vector2(PadSize + 24f, 16f));
            inkFill.sizeDelta = new Vector2(PadSize + 24f, 16f);
            Move(message.transform, new Vector2(PadX, PadY - PadSize / 2f - 76f), new Vector2(PadSize, 32f));
            message.alignment = TextAnchor.MiddleCenter;
        }

        private void BuildCards(Transform content)
        {
            var cells = new Component[CardRows];
            for (var i = 0; i < cells.Length; i++) cells[i] = BuildCard(content, new Vector2(CardsX, CardsTop - i * CardStep));
            var list = new PixelList(cells, 1, WireCard);
            foreach (var cell in cells) WireCard(cell.gameObject);
            list.Show(CharacterDatabase.Count);
            for (var i = 0; i < cards.Count; i++) cards[i].Root.SetActive(i < CharacterDatabase.Count);
        }

        private static Component BuildCard(Transform parent, Vector2 at)
        {
            var root = PixelUI.NewButton(parent, at, CardSize, "", PixelUI.Frame, () => { }).transform;
            root.name = "Card";
            var label = root.Find("Label");
            Move(label, new Vector2(4f, 64f), new Vector2(288f, 32f));
            var bugName = label.GetComponent<Text>();
            bugName.alignment = TextAnchor.MiddleLeft;
            PixelFont.Set(bugName, 24);
            var paper = PixelUI.NewImage("Paper", root, Vector2.zero, CardPaper, null);
            paper.raycastTarget = false;
            paper.gameObject.AddComponent<RectMask2D>();
            foreach (var part in new[] { "Bug", "Skin" }) PixelUI.NewImage(part, paper.transform, Vector2.zero, Vector2.zero, null).raycastTarget = false;
            // 이름은 그림에 가리지 않게 종이 위에 판을 깔고 쓴다.
            var back = PixelUI.NewImage("NameBack", root, Vector2.zero, Vector2.zero, null);
            back.color = new Color32(0xDD, 0xD5, 0xC4, 0xFF);
            back.raycastTarget = false;
            label.SetAsLastSibling();
            return root;
        }

        // 목록이 칸을 복사해서 늘리므로, 칸마다 이름으로 찾아서 연결한다.
        private void WireCard(GameObject cell)
        {
            var index = cards.Count;
            var card = new Card
            {
                Root = cell, Button = cell.GetComponent<Button>(), Name = cell.transform.Find("Label").GetComponent<Text>(),
                Bug = cell.transform.Find("Paper/Bug").GetComponent<Image>(), Skin = cell.transform.Find("Paper/Skin").GetComponent<Image>(),
                NameBack = cell.transform.Find("NameBack").GetComponent<Image>(),
            };
            card.Button.onClick.AddListener(() => Pick(index));
            cards.Add(card);
        }

        private void BuildTools(Transform content)
        {
            bugName = PixelUI.NewText("BugName", content, new Vector2(ToolsX, 352f), new Vector2(ToolsWidth, 72f), "", 60);
            var note = PixelUI.NewText("Note", content, new Vector2(ToolsX, 286f), new Vector2(ToolsWidth, 32f), "그린 그대로 경기에 나옵니다. 능력은 바뀌지 않아요", 24);
            note.color = new Color32(0x50, 0x44, 0x36, 0xFF);

            // 빨강은 뿔 전용이라 고를 수 없다. 남은 색을 한 줄로 놓는다.
            var shown = 0;
            for (byte i = 0; i < colors.Length; i++)
            {
                var index = i;
                colors[i].gameObject.SetActive(i != PartDrawing.HornColor);
                if (i == PartDrawing.HornColor) continue;
                Move(colors[i].transform, new Vector2(ToolsX + (shown++ - (colors.Length - 2) / 2f) * ColorStep, 196f), Vector2.one * ColorSize);
                colors[i].onClick.AddListener(() => SetColor(index));
            }

            PlaceButton(undoButton, buttonGreen, "되돌리기", new Vector2(ToolsX - 158f, 84f), 300f);
            PlaceButton(clearButton, buttonGray, "모두 지우기", new Vector2(ToolsX + 158f, 84f), 300f);
            PlaceButton(randomButton, buttonGray, "랜덤 그림 넣기", new Vector2(ToolsX, -20f), ToolsWidth);
            clearText = clearButton.GetComponentInChildren<Text>(true);
            undoButton.onClick.AddListener(pad.Undo);
            clearButton.onClick.AddListener(Clear);
            randomButton.onClick.AddListener(AddRandom);

            // '줴줴이야' 특성으로 이겼을 때 뜨는 사진
            var box = PixelUI.NewImage("PhotoBox", content, new Vector2(ToolsX, -264f), new Vector2(ToolsWidth, 344f), PixelUI.Frame).transform;
            PixelUI.NewText("Title", box, new Vector2(0f, 128f), new Vector2(560f, 40f), "'줴줴이야' 사진", 36);
            var frame = PixelUI.NewImage("Frame", box, new Vector2(-176f, -24f), Vector2.one * 208f, null);
            frame.color = PickColors.Line;
            PixelUI.NewImage("Back", box, new Vector2(-176f, -24f), Vector2.one * 200f, null);
            photo = PixelUI.NewImage("Photo", box, new Vector2(-176f, -24f), Vector2.one * 192f, null);
            photo.preserveAspect = true;
            PixelUI.NewText("Note", box, new Vector2(112f, 40f), new Vector2(320f, 64f), "이 특성을 끼고 이기면\n모두의 화면에 크게 떠요", 24);
            photoText = PixelUI.NewButton(box, new Vector2(112f, -72f), new Vector2(304f, 88f), "", buttonGreen, ChoosePhoto).GetComponentInChildren<Text>();
        }

        private static void PlaceButton(Button button, Sprite sprite, string label, Vector2 at, float width)
        {
            var text = button.GetComponentInChildren<Text>(true);
            // 씬에서 붙은 자동 크기 조절은 다른 버튼과 글자 크기가 달라져서 뺀다.
            if (text.TryGetComponent<PixelFitText>(out var fit)) Destroy(fit);
            PixelUI.Restyle(button, sprite, label, at, new Vector2(width, 88f));
            PixelFont.Set(text, 48);
        }

        private static void Move(Transform item, Vector2 at, Vector2 size)
        {
            var rect = (RectTransform)item;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
        }

        // ---------- 그리기 ----------

        private void Update()
        {
            if (panel.activeSelf) inkFill.localScale = new Vector3(pad.InkLeft / pad.InkBudget, 1f, 1f);
        }

        private void Open()
        {
            panel.SetActive(true);
            pad.InkBudget = PartDrawing.SkinInkBudget;
            SetColor(4);
            Pick(CharacterDatabase.Saved);
        }

        private void Pick(int index)
        {
            character = index;
            pad.Load(PartDrawing.DecodeSkin(CharacterSkins.Get(character)).Encode());
            Say("곤충 위에 마우스로 그려 보세요. 그리는 대로 저장됩니다");
            Refresh();
        }

        // 선을 하나 긋거나 지울 때마다 저장한다.
        private void Save()
        {
            PartSprites.ForgetSkin(CharacterSkins.Get(character));
            CharacterSkins.Set(character, pad.Drawing.Encode());
            Say("");
            Refresh();
        }

        // 되돌릴 수 없으므로 두 번 눌러야 지운다.
        private void Clear()
        {
            if (pad.Drawing.IsEmpty) return;
            if (confirmClear)
            {
                pad.Clear();
                return;
            }
            Say("한 번 더 누르면 이 캐릭터의 그림을 모두 지웁니다", true);
            confirmClear = true;
            clearText.text = "정말 지우기";
        }

        private void AddRandom()
        {
            var drawing = PartPresets.Random(out var drawingName);
            if (!pad.Add(drawing))
            {
                Say("그림이 꽉 차서 더 넣을 수 없습니다", true);
                return;
            }
            GameSound.Play("Craft");
            Say($"'{drawingName}'을(를) 그렸습니다");
        }

        private void SetColor(byte index)
        {
            pad.Color = index;
            for (var i = 0; i < colors.Length; i++) colors[i].transform.localScale = Vector3.one * (i == index ? 1.2f : 0.9f);
        }

        private void ChoosePhoto()
        {
            if (TauntPhoto.Choose(out var problem)) Say("사진을 바꿨습니다");
            else if (problem.Length > 0) Say(problem, true);
            Refresh();
        }

        private void Say(string text, bool isProblem = false)
        {
            message.text = text;
            message.color = isProblem ? PickColors.Bad : PickColors.Ink;
            confirmClear = false;
            clearText.text = "모두 지우기";
            if (isProblem) GameSound.Play("Ui_Error");
        }

        private void Refresh()
        {
            CharacterCard.Place(body, CharacterSprites.Get(character, 0).Idle[0], PadSize / PartDrawing.WorldSize);
            bugName.text = CharacterDatabase.Get(character).Name;
            for (var i = 0; i < CharacterDatabase.Count; i++)
            {
                var card = cards[i];
                var info = CharacterDatabase.Get(i);
                card.Name.text = info.Name;
                var nameWidth = Mathf.Ceil(card.Name.preferredWidth / 2f) * 2f + 16f;
                Move(card.NameBack.transform, new Vector2(-CardPaper.x / 2f + nameWidth / 2f, 64f), new Vector2(nameWidth, 40f));
                card.Button.image.color = PickColors.Of(i == character);
                // 발이 종이 아래쪽에 오고, 옆으로 긴 그림도 가운데에 오게 한다.
                var at = new Vector2(-12f + info.CardOffset.x * CardScale / 180f, -20f);
                card.Bug.rectTransform.anchoredPosition = card.Skin.rectTransform.anchoredPosition = at;
                CharacterCard.Place(card.Bug, CharacterSprites.Get(i, 0).Idle[0], CardScale);
                CharacterCard.PlaceSkin(card.Skin, CharacterSkins.Get(i), CardScale);
            }
            photo.sprite = TauntPhoto.Preview;
            photo.enabled = photo.sprite != null;
            photoText.text = TauntPhoto.Has ? "사진 바꾸기" : "사진 고르기";
        }
    }
}
