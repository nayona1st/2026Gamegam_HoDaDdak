using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 전투 화면 아래에 있는 한 사람의 표시. 넉백 배율이 오를수록 잎이 시들고 갉아먹히며, 숫자는 색이 변하다가
    /// 100%부터 커지고 떨린다. 이긴 판 수는 도토리로 보여 준다.
    /// </summary>
    public class LeafHud : MonoBehaviour
    {
        // 잎 그림의 수와, 한 장이 넘어가는 배율. 마지막 그림은 150%부터다.
        private const int LeafCount = 11;
        private const float LeafStep = 15f;
        // 그림 한 칸의 크기. 싸우는 곳을 가리지 않게 창 그림(8)보다 작게 한다.
        private const float Pixel = 5f;
        private const float LeafHeight = 100f, NumberHeight = 62f, NameHeight = 22f, AllyHeight = 152f;
        // 숫자가 커지면 이름과 잎을 가리지 않게 숫자와 잎이 이만큼 올라간다.
        private const float NumberRise = 12f, LeafRise = 30f;
        // 이 배율부터 숫자가 커지고 떨린다.
        private const float DangerPercent = 100f;
        private static readonly Color Calm = new Color32(255, 246, 220, 255), Warm = new Color32(255, 214, 70, 255), Hot = new Color32(255, 146, 50, 255), Danger = new Color32(255, 78, 54, 255);
        private static readonly Color Gone = new Color32(170, 160, 146, 255);

        private static Sprite[] leaves;
        private static Sprite acorn, acornEmpty;

        private RectTransform leaf;
        private Image leafImage;
        private Text number, label, ally;
        private readonly Image[] acorns = new Image[MatchRules.RoundsPerPoint];
        private float percent, hitAt = -10f, fallenAt = -1f, rise;
        private int shownLeaf = -1, leafSeed, shownPercent = -1;

        public static LeafHud Create(RectTransform root)
        {
            if (leaves == null || leaves[0] == null)
            {
                leaves = new Sprite[LeafCount];
                for (var i = 0; i < LeafCount; i++) leaves[i] = Resources.Load<Sprite>("Hud/Leaf" + i);
                acorn = Resources.Load<Sprite>("Hud/Acorn");
                acornEmpty = Resources.Load<Sprite>("Hud/AcornEmpty");
            }
            // 예전의 네모 칸은 숨기고 그 자리에 새로 만든다.
            foreach (Transform old in root) old.gameObject.SetActive(false);
            var area = PixelUI.NewRect("LeafHud", root, Vector2.zero, Vector2.zero);
            area.anchorMin = area.anchorMax = new Vector2(0.5f, 0f);
            var hud = area.gameObject.AddComponent<LeafHud>();
            hud.Build(area);
            return hud;
        }

        private void Build(RectTransform area)
        {
            leafImage = PixelUI.NewImage("Leaf", area, new Vector2(0f, LeafHeight), leaves[0].rect.size * Pixel, leaves[0]);
            leafImage.type = Image.Type.Simple;
            leafImage.raycastTarget = false;
            leaf = leafImage.rectTransform;
            // 사람마다 다르게 떨리게 한다.
            leafSeed = Random.Range(0, 30);

            number = PixelUI.NewText("Percent", area, new Vector2(0f, NumberHeight), new Vector2(200f, 60f), "0%", 60);
            number.gameObject.AddComponent<PixelOutline>();
            ally = PixelUI.NewText("Ally", area, new Vector2(0f, AllyHeight), new Vector2(320f, 28f), "", 24);
            ally.gameObject.AddComponent<PixelOutline>();
            label = PixelUI.NewText("Name", area, new Vector2(0f, NameHeight), new Vector2(200f, 28f), "", 24);
            label.gameObject.AddComponent<PixelOutline>();
            for (var i = 0; i < acorns.Length; i++)
            {
                acorns[i] = PixelUI.NewImage("Acorn", area, Vector2.zero, acorn.rect.size * Pixel, acornEmpty);
                acorns[i].type = Image.Type.Simple;
                acorns[i].raycastTarget = false;
            }
        }

        /// <summary>이름과 이긴 판 수를 보여 준다. 이름은 곤충의 테두리와 같은 색이다.</summary>
        public void ShowPlayer(string playerName, Color color, int rounds, bool connected)
        {
            label.text = playerName;
            label.color = connected ? color : Gone;

            // 이름과 도토리를 한 줄로 묶어서 가운데에 놓는다.
            var size = acorns[0].rectTransform.sizeDelta.x + Pixel;
            var width = label.preferredWidth;
            var left = Mathf.Round(-(width + 8f + size * acorns.Length) / 2f);
            label.rectTransform.anchoredPosition = new Vector2(left + Mathf.Round(width / 2f), NameHeight);
            for (var i = 0; i < acorns.Length; i++)
            {
                acorns[i].sprite = i < rounds ? acorn : acornEmpty;
                acorns[i].rectTransform.anchoredPosition = new Vector2(Mathf.Round(left + width + 8f + size * (i + 0.5f)), NameHeight);
            }
        }

        /// <summary>넉백 배율을 보여 준다. 매 프레임 부른다.</summary>
        /// <param name="alive">탈락했으면 false. 잎이 떨어진다.</param>
        public void ShowPercent(float value, bool alive)
        {
            if (value > percent + 1f) hitAt = Time.time;
            percent = value;

            var stage = Mathf.Clamp((int)(value / LeafStep), 0, LeafCount - 1);
            if (stage != shownLeaf)
            {
                shownLeaf = stage;
                leafImage.sprite = leaves[stage];
            }

            if (alive) fallenAt = -1f;
            else if (fallenAt < 0f) fallenAt = Time.time;

            // 숫자가 바뀔 때만 글자를 새로 만든다.
            var shown = alive ? Mathf.RoundToInt(value) : -2;
            if (shown != shownPercent)
            {
                shownPercent = shown;
                number.text = alive ? $"{shown}%" : "탈락";
            }
            number.color = alive ? NumberColor(value) : Gone;
            PixelFont.Set(number, !alive ? 36 : value >= DangerPercent ? 72 : 60);

            Move(alive);
        }

        /// <summary>지금 손잡은 사람을 잎 위에 적는다. 없으면 null.</summary>
        public void ShowAlly(string text, Color color)
        {
            ally.text = text ?? "";
            ally.color = color;
        }

        private void Move(bool alive)
        {
            // 맞으면 숫자가 튀어나왔다가 돌아오고, 잎은 덜컹거린다.
            var hit = Mathf.Exp(-(Time.time - hitAt) * 9f);
            number.transform.localScale = Vector3.one * (1f + 0.45f * hit);

            var danger = alive && percent >= DangerPercent;
            rise = Mathf.MoveTowards(rise, danger ? 1f : 0f, Time.deltaTime * 8f);
            var shake = Vector2.zero;
            if (danger)
            {
                // 배율이 높을수록 자주 떤다.
                var frame = (int)(Time.time * Mathf.Lerp(8f, 20f, (percent - DangerPercent) / 100f)) + leafSeed;
                shake = new Vector2(frame * 7 % 3 - 1, frame * 5 % 3 - 1) * (Pixel / 2f);
            }
            number.rectTransform.anchoredPosition = new Vector2(0f, NumberHeight + NumberRise * rise) + shake;
            // 잎이 올라가면 그 위의 동맹 표시도 비켜난다.
            ally.rectTransform.anchoredPosition = new Vector2(0f, AllyHeight + LeafRise * rise);

            if (!alive)
            {
                // 가지에서 떨어진 잎처럼 흔들리며 화면 아래로 사라진다.
                var t = Time.time - fallenAt;
                leaf.anchoredPosition = new Vector2(Mathf.Sin(t * 5f) * 24f, LeafHeight + LeafRise * rise + 30f * t - 260f * t * t);
                leaf.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 5f) * 24f);
                leafImage.enabled = t < 1.2f;
                return;
            }
            leafImage.enabled = true;
            leaf.anchoredPosition = new Vector2(Mathf.Round(Mathf.Sin((Time.time - hitAt) * 55f) * hit * 3f) * Pixel, LeafHeight + LeafRise * rise);
            leaf.localRotation = Quaternion.identity;
        }

        private static Color NumberColor(float value)
        {
            if (value < 50f) return Color.Lerp(Calm, Warm, value / 50f);
            return value < 100f ? Color.Lerp(Warm, Hot, value / 50f - 1f) : Color.Lerp(Hot, Danger, value / 50f - 2f);
        }
    }
}
