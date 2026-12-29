using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 대기방의 이모티콘. 오른쪽 위의 얼굴 버튼을 누르면 옆으로 쫘라락 펼쳐지고, 하나를 고르거나 숫자 키를 누르면 모두의 화면에서 내 줄 왼쪽에 크게 튀어나온다.
    /// 그림은 Resources/Emotes.png에 16칸씩 옆으로 이어져 있어서, 옆에 더 그리면 개수가 늘어난다.
    /// </summary>
    public class EmoteBar : MonoBehaviour
    {
        /// <summary>이 시간 안에는 다시 보낼 수 없다.</summary>
        public const float Cooldown = 0.6f;

        private const int Cell = 16;
        // 고르는 그림의 크기, 튀어나온 그림의 크기, 창의 왼쪽 테두리에 걸치는 자리. 더 바깥에 두면 세로로 긴 화면에서 잘린다
        private const float ButtonSize = 64f, PopSize = 128f, PopX = -784f;
        // 얼굴 버튼, 그리고 그 왼쪽으로 펼쳐지는 띠
        private const float ToggleSize = 88f, ToggleX = 676f, BarRight = 624f, BarY = 416f, BarHeight = 88f, BarPadding = 16f, ButtonGap = 4f;
        // 하나씩 늦게 나오는 간격, 하나가 제자리까지 가는 시간, 접는 데 걸리는 시간
        private const float FanGap = 0.045f, FanSeconds = 0.2f, FoldSeconds = 0.14f, Lift = 8f, TitleGap = 24f;
        private const float ShowSeconds = 2.4f, PopSeconds = 0.18f, FrameSeconds = 0.12f;

        private static Sprite[] sprites;

        private MatchManager match;
        private readonly Image[] pops = new Image[MatchRules.MaxPlayers];
        private readonly float[] shownAt = new float[MatchRules.MaxPlayers];
        private float[] rowY;
        private float nextSend;

        private Button toggle;
        private RectTransform bar;
        private Image barImage;
        private Text title;
        private float titleHome;
        private Image[] choices;
        private EmoteHover[] hovers;
        private bool open;
        // 펼친 뒤로 흐른 시간. 접을 때는 거꾸로 흐른다.
        private float fan;

        private float FanLength => (choices.Length - 1) * FanGap + FanSeconds;
        private float BarWidth => choices.Length * (ButtonSize + ButtonGap) - ButtonGap + BarPadding * 2f;

        /// <summary>이모티콘 그림들. 파일이 없으면 비어 있다.</summary>
        private static Sprite[] Sprites
        {
            get
            {
                if (sprites != null && (sprites.Length == 0 || sprites[0] != null)) return sprites;
                var sheet = Resources.Load<Sprite>("Emotes");
                sprites = new Sprite[sheet != null ? sheet.texture.width / Cell : 0];
                for (var i = 0; i < sprites.Length; i++)
                    sprites[i] = Sprite.Create(sheet.texture, new Rect(i * Cell, 0, Cell, Cell), new Vector2(0.5f, 0.5f), Cell, 0, SpriteMeshType.FullRect);
                return sprites;
            }
        }

        /// <param name="parent">대기방 창의 내용이 놓인 곳.</param>
        /// <param name="frame">줄을 두르는 그림.</param>
        /// <param name="title">창의 제목. 펼친 띠와 겹치면 옆으로 비켜난다.</param>
        /// <param name="rows">플레이어 줄마다의 글자. 높이를 맞추는 데 쓴다.</param>
        public static void Create(Transform parent, Sprite frame, Text title, Text[] rows)
        {
            var bar = PixelUI.NewRect("Emotes", parent, Vector2.zero, Vector2.zero).gameObject.AddComponent<EmoteBar>();
            bar.match = MatchManager.Instance;
            bar.rowY = System.Array.ConvertAll(rows, r => r.rectTransform.anchoredPosition.y);
            bar.title = title;
            bar.titleHome = title.rectTransform.anchoredPosition.x;
            bar.Build(frame);
            bar.match.EmoteShown += bar.Show;
        }

        private void OnDestroy()
        {
            if (match != null) match.EmoteShown -= Show;
        }

        private void Build(Sprite frame)
        {
            barImage = PixelUI.NewImage("Bar", transform, Vector2.zero, new Vector2(0f, BarHeight), frame);
            barImage.raycastTarget = false;
            bar = barImage.rectTransform;
            bar.pivot = new Vector2(1f, 0.5f);
            bar.anchoredPosition = new Vector2(BarRight, BarY);

            choices = new Image[Sprites.Length];
            hovers = new EmoteHover[Sprites.Length];
            for (var i = 0; i < Sprites.Length; i++)
            {
                var id = i;
                var image = choices[i] = PixelUI.NewImage("Emote" + i, transform, Vector2.zero, Vector2.one * ButtonSize, Sprites[i]);
                image.type = Image.Type.Simple;
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => Send(id));
                hovers[i] = image.gameObject.AddComponent<EmoteHover>();
            }

            // 튀어나오는 것들이 버튼 뒤에서 나오는 것처럼 보이게 버튼을 위에 둔다.
            toggle = PixelUI.NewButton(transform, new Vector2(ToggleX, BarY), Vector2.one * ToggleSize, "", PixelUI.Gray, Toggle);
            toggle.gameObject.SetActive(Sprites.Length > 0);
            if (Sprites.Length > 0)
            {
                var face = PixelUI.NewImage("Face", toggle.transform, Vector2.zero, Vector2.one * ButtonSize, Sprites[0]);
                face.type = Image.Type.Simple;
                face.raycastTarget = false;
            }
            PlaceFan();
            for (var i = 0; i < pops.Length; i++)
            {
                pops[i] = PixelUI.NewImage("Pop" + i, transform, new Vector2(PopX, rowY[i]), Vector2.one * PopSize, null);
                pops[i].raycastTarget = false;
                pops[i].enabled = false;
            }
        }

        private void Toggle()
        {
            open = !open;
            toggle.image.color = PickColors.Of(open);
        }

        private void UpdateFan()
        {
            if (open ? fan >= FanLength : fan <= 0f)
            {
                // 다 펼쳐진 뒤에는 마우스를 올린 것만 띄운다.
                if (open) PlaceFan();
                return;
            }
            var before = fan;
            // 화면이 잠깐 멈췄다가 이어져도 한 번에 다 나와 버리지 않게 한다.
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.034f);
            fan = Mathf.Clamp(fan + (open ? dt : -dt * FanLength / FoldSeconds), 0f, FanLength);
            if (open && TestEffects.Instance != null)
                for (var i = 0; i < choices.Length; i++)
                    if (before <= i * FanGap && fan > i * FanGap) TestEffects.Instance.Flick(i);
            PlaceFan();
        }

        // 버튼에서 가까운 것부터 하나씩, 제자리를 살짝 지나쳤다가 돌아온다. 띠는 가장 멀리 나간 것을 따라 늘어난다.
        private void PlaceFan()
        {
            var reach = 0f;
            for (var i = 0; i < choices.Length; i++)
            {
                var order = choices.Length - 1 - i;
                var t = Mathf.Clamp01((fan - order * FanGap) / FanSeconds);
                var image = choices[i];
                // 창이 닫히는 중에도 부르므로 켜고 끄는 대신 그림만 숨긴다. 숨은 그림은 눌리지도 않는다.
                image.enabled = t > 0f;
                if (t <= 0f) continue;
                var target = BarRight - BarPadding - ButtonSize / 2f - order * (ButtonSize + ButtonGap);
                var x = Mathf.LerpUnclamped(ToggleX, target, Overshoot(t));
                image.rectTransform.anchoredPosition = new Vector2(x, BarY + (hovers[i].IsOver && t >= 1f ? Lift : 0f));
                image.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, t);
                reach = Mathf.Max(reach, BarRight - Mathf.Max(x, target) + ButtonSize / 2f + BarPadding);
            }
            var shown = reach > BarPadding * 2f;
            barImage.enabled = shown;
            bar.sizeDelta = new Vector2(Mathf.Min(reach, BarWidth), BarHeight);

            // 긴 제목이 띠에 가려지면 그만큼 왼쪽으로 비켜난다.
            var hidden = titleHome + title.preferredWidth / 2f + TitleGap - (BarRight - bar.sizeDelta.x);
            title.rectTransform.anchoredPosition = new Vector2(titleHome - (shown ? Mathf.Max(0f, hidden) : 0f), title.rectTransform.anchoredPosition.y);
        }

        private static float Overshoot(float t)
        {
            const float back = 1.4f;
            t -= 1f;
            return 1f + t * t * ((back + 1f) * t + back);
        }

        private void Send(int id)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + Cooldown;
            match.SendEmote((byte)id);
        }

        private void Show(int slot, int id)
        {
            if (id >= Sprites.Length || !isActiveAndEnabled) return;
            pops[slot].sprite = Sprites[id];
            shownAt[slot] = Time.unscaledTime;
            if (TestEffects.Instance != null) TestEffects.Instance.Emote(id);
        }

        private void OnDisable()
        {
            foreach (var pop in pops)
                if (pop != null) pop.enabled = false;
            // 다시 열면 접힌 채로 시작한다.
            if (toggle == null) return;
            fan = 0f;
            if (open) Toggle();
            PlaceFan();
        }

        private void Update()
        {
            ReadKeys();
            UpdateFan();
            for (var i = 0; i < pops.Length; i++)
            {
                var age = Time.unscaledTime - shownAt[i];
                var pop = pops[i];
                pop.enabled = pop.sprite != null && age < ShowSeconds && i < match.PlayerCount;
                if (!pop.enabled) continue;
                // 확 커졌다가 제 크기로 돌아온 뒤, 픽셀 그림답게 뚝뚝 끊어서 위아래로 까딱인다.
                var size = age < PopSeconds ? 1.25f : 1f;
                var nod = age >= PopSeconds && age < 1.4f && (int)(age / FrameSeconds) % 2 == 0 ? 8f : 0f;
                pop.rectTransform.localScale = Vector3.one * size;
                pop.rectTransform.anchoredPosition = new Vector2(PopX, rowY[i] + nod);
            }
        }

        // 숫자 키 1, 2, 3...으로도 보낸다.
        private void ReadKeys()
        {
            if (Keyboard.current == null || PauseMenu.IsOpen) return;
            for (var i = 0; i < Sprites.Length && i < 9; i++)
                if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame || Keyboard.current[Key.Numpad1 + i].wasPressedThisFrame) Send(i);
        }
    }

    /// <summary>마우스가 올라와 있는지 알려 준다.</summary>
    public class EmoteHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsOver { get; private set; }

        public void OnPointerEnter(PointerEventData e) => IsOver = true;

        public void OnPointerExit(PointerEventData e) => IsOver = false;

        private void OnDisable() => IsOver = false;
    }
}
