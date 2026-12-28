using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 전투 중에 떠오르는 글자. 여럿이 겹쳐 싸워도 읽히도록, 연속으로 맞은 숫자는 한 사람당 하나로 합치고
    /// 나와 상관있는 것만 크게 보여 준다. 겹치는 글자는 덜 중요한 쪽을 위로 밀어 올린다.
    /// </summary>
    public class BattleText : MonoBehaviour
    {
        private const float LifeSeconds = 0.9f;
        // 이 시간 안에 다시 맞으면 떠 있는 숫자에 더한다.
        private const float MergeSeconds = 0.7f;
        // 계속 맞고 있어도 이만큼 모았으면 새 숫자로 시작한다.
        private const float MergeLimit = 1.3f;
        private const float RiseSpeed = 1.27f, TallyRiseSpeed = 0.5f;
        // 숫자를 띄울 자리: 싸우는 상대의 반대쪽 옆, 조금 위
        private static readonly Vector2 Side = new Vector2(1.3f, 0.5f);
        private const float CrowdRange = 4f;

        private static readonly Color Dealt = new Color(1f, 0.87f, 0.24f), Taken = new Color(1f, 0.36f, 0.29f), Others = new Color(1f, 1f, 1f, 0.7f);
        private const int OthersSize = 28, SmallestSize = 50, BiggestSize = 78;
        // 이만큼 쌓이면 가장 큰 글자가 된다(%).
        private const float BiggestAt = 40f;

        [SerializeField] private RectTransform root;
        [SerializeField] private Font font;

        private class Item
        {
            public Text Text;
            public Vector2 World, Target;
            public float Life, Age, StartedAt, Pop, Shift, Total;
            /// <summary>누구의 글자인지. 정해지지 않았으면 -1.</summary>
            public int Slot;
            public bool IsTally, Important;
        }

        private readonly List<Item> items = new List<Item>();
        private readonly List<Rect> placed = new List<Rect>();
        private readonly Stack<Text> pool = new Stack<Text>();
        private Camera cam;

        private void Awake() => cam = Camera.main;

        /// <summary>추락, 부활처럼 드물고 중요한 글자.</summary>
        public void Show(Vector2 world, string message, Color color, int size)
        {
            var item = Add(world, -1);
            item.Important = true;
            Style(item, message, color, size);
        }

        /// <summary>한 사람에게 같은 글자가 아직 떠 있으면 또 띄우지 않는다.</summary>
        public void ShowOnce(int slot, Vector2 world, string message, Color color, int size)
        {
            if (items.Exists(x => x.Slot == slot && !x.IsTally && x.Text.text == message)) return;
            Show(world, message, color, size);
            items[items.Count - 1].Slot = slot;
        }

        /// <summary>오른 배율을 보여 준다.</summary>
        /// <param name="slot">맞은 사람.</param>
        /// <param name="by">때린 사람. 없으면 -1.</param>
        /// <param name="light">분사처럼 조금씩 자주 맞는 피해인지.</param>
        public void Damage(int slot, int by, float amount, Vector2 at, bool light)
        {
            var item = items.Find(x => x.IsTally && x.Slot == slot && x.Age < MergeSeconds);
            if (item != null && Time.time - item.StartedAt > MergeLimit)
            {
                item.Age = MergeSeconds;
                item.Life = Mathf.Min(item.Life, 0.15f);
                item = null;
            }
            var spot = Spot(slot, by, at);
            if (item == null)
            {
                item = Add(spot, slot);
                item.IsTally = true;
                item.Pop = 0.8f;
            }
            else
            {
                item.Pop = light ? 0.15f : 0.6f;
            }
            item.Target = spot;
            item.Total += amount;
            item.Age = 0f;
            item.Life = LifeSeconds;

            var local = MatchManager.Instance.LocalSlot;
            item.Important |= slot == local || by == local;
            var size = item.Important ? (int)Mathf.Lerp(SmallestSize, BiggestSize, item.Total / BiggestAt) : OthersSize;
            Style(item, $"+{Mathf.Max(1, Mathf.RoundToInt(item.Total))}%", slot == local ? Taken : item.Important ? Dealt : Others, size);
        }

        // 몸과 상대를 가리지 않게, 모여 있는 곳의 바깥쪽 옆을 고른다.
        private static Vector2 Spot(int slot, int by, Vector2 at)
        {
            var bug = TestBug.BySlot[slot];
            var center = bug != null ? (Vector2)bug.transform.position : at;
            var lean = 0f;
            foreach (var other in TestBug.BySlot)
            {
                if (other == null || other == bug || !other.IsSpawned || !other.Health.IsAlive || other.IsReviving) continue;
                var gap = center - (Vector2)other.transform.position;
                if (gap.magnitude > CrowdRange && other.Slot != by) continue;
                // 가까운 사람일수록, 그리고 때린 사람이면 더 피한다.
                lean += Mathf.Sign(gap.x) * (other.Slot == by ? 2f : 1f) / (1f + gap.magnitude);
            }
            return center + new Vector2(lean < 0f ? -Side.x : Side.x, Side.y);
        }

        private Item Add(Vector2 world, int slot)
        {
            var text = pool.Count > 0 ? pool.Pop() : CreateText();
            text.gameObject.SetActive(true);
            var item = new Item { Text = text, World = world, Target = world, Life = LifeSeconds, Pop = 0.8f, Slot = slot, StartedAt = Time.time };
            items.Add(item);
            return item;
        }

        private static void Style(Item item, string message, Color color, int size)
        {
            item.Text.text = message;
            item.Text.color = color;
            item.Text.fontSize = size;
        }

        private void LateUpdate()
        {
            var dt = Time.deltaTime;
            for (var i = items.Count - 1; i >= 0; i--)
            {
                var item = items[i];
                item.Life -= dt;
                item.Age += dt;
                if (item.Life > 0f) continue;
                item.Text.gameObject.SetActive(false);
                pool.Push(item.Text);
                items.RemoveAt(i);
            }

            // 중요한 글자부터 자리를 잡는다.
            placed.Clear();
            // 내 이름은 어디 있는지 알려 주는 표시라 가리지 않는다.
            if (MatchUI.MyTagArea.width > 0f) placed.Add(MatchUI.MyTagArea);
            foreach (var item in items)
                if (item.Important) Place(item, dt);
            foreach (var item in items)
                if (!item.Important) Place(item, dt);
        }

        private void Place(Item item, float dt)
        {
            var rise = Vector2.up * ((item.IsTally ? TallyRiseSpeed : RiseSpeed) * dt);
            item.Target += rise;
            item.World = Vector2.Lerp(item.World + rise, item.Target, 1f - Mathf.Exp(-14f * dt));

            var unit = root.lossyScale.x;
            var size = new Vector2(item.Text.preferredWidth, item.Text.fontSize * 1.05f) * unit;
            Vector2 at = cam.WorldToScreenPoint(item.World);
            if (item.IsTally)
            {
                // 멀리 날아간 사람의 숫자도 화면 끝에 남긴다.
                at.x = Mathf.Clamp(at.x, size.x * 0.6f, Screen.width - size.x * 0.6f);
                at.y = Mathf.Clamp(at.y, Screen.height * 0.14f, Screen.height * 0.93f);
            }

            // 먼저 자리 잡은 글자와 겹치면 그 위로 올라간다.
            var rect = new Rect(at - size / 2f, size);
            for (var tries = 0; tries < 5; tries++)
            {
                var hit = placed.FindIndex(x => x.Overlaps(rect));
                if (hit < 0) break;
                rect.y = placed[hit].yMax + 1f;
            }
            placed.Add(rect);
            var wanted = (rect.center.y - at.y) / unit;
            item.Shift = item.Life > LifeSeconds - dt * 1.5f && item.Age < dt * 1.5f && item.Shift == 0f ? wanted : Mathf.Lerp(item.Shift, wanted, 1f - Mathf.Exp(-18f * dt));

            item.Text.transform.position = at + Vector2.up * (item.Shift * unit);
            // 크게 튀어나왔다가 제 크기로 돌아온다.
            item.Text.transform.localScale = Vector3.one * (1f + item.Pop * Mathf.Exp(-item.Age * 14f));
            item.Text.canvasRenderer.SetAlpha(Mathf.Clamp01(item.Life * 3f));
        }

        private Text CreateText()
        {
            var text = new GameObject("Popup").AddComponent<Text>();
            text.transform.SetParent(root, false);
            text.font = font;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.16f, 0.1f, 0.06f);
            outline.effectDistance = new Vector2(3f, -3f);
            return text;
        }
    }
}
