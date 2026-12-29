using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// '이번만 임시동맹이다'로 누가 누구와 손잡았는지 모두에게 보여 준다.
    /// 맺거나 풀릴 때 위쪽에 이름을 띄우고, 맺어져 있는 동안 아래쪽 잎 위에 상대를 적는다.
    /// </summary>
    public class AllyMarks : MonoBehaviour
    {
        private const int Players = MatchRules.MaxPlayers;
        // '싸워!' 글자가 사라진 뒤에 알린다.
        private const float NoticeDelay = 0.8f, NoticeSeconds = 3.5f, NoticeTop = 168f, NoticeStep = 64f;

        private class Pair
        {
            public int A, B;
            public bool On;
            public float ChangedAt = -100f;
            public Text Notice;
        }

        private readonly List<Pair> pairs = new List<Pair>();
        private MatchManager match;
        private LeafHud[] huds;
        private bool wasFighting;

        /// <param name="huds">자리 순서대로 놓인, 아래쪽의 배율 표시.</param>
        public static AllyMarks Create(Transform hud, LeafHud[] huds)
        {
            var area = PixelUI.NewRect("AllyMarks", hud, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            var made = area.gameObject.AddComponent<AllyMarks>();
            made.huds = huds;
            for (var a = 0; a < Players; a++)
                for (var b = a + 1; b < Players; b++) made.pairs.Add(new Pair { A = a, B = b });
            return made;
        }

        private void Start() => match = MatchManager.Instance;

        private void OnDisable()
        {
            foreach (var pair in pairs) Clear(pair);
            wasFighting = false;
        }

        private void LateUpdate()
        {
            var fighting = match.Phase == MatchPhase.Fight;
            if (!fighting)
            {
                if (wasFighting)
                {
                    foreach (var pair in pairs) Clear(pair);
                    foreach (var hud in huds) hud.ShowAlly(null, Color.white);
                }
                wasFighting = false;
                return;
            }
            wasFighting = true;

            var row = 0;
            var changed = false;
            foreach (var pair in pairs)
            {
                var on = pair.B < match.PlayerCount && TestArena.Allied(pair.A, pair.B);
                if (on != pair.On)
                {
                    pair.On = on;
                    pair.ChangedAt = Time.time;
                    changed = true;
                    Write(pair);
                }
                ShowNotice(pair, ref row);
            }
            if (!changed) return;
            for (var i = 0; i < huds.Length; i++) huds[i].ShowAlly(AllyNames(i, out var color), color);
        }

        // 그 자리와 손잡은 사람의 이름. 없으면 null.
        private string AllyNames(int slot, out Color color)
        {
            string names = null;
            color = Color.white;
            foreach (var pair in pairs)
            {
                if (!pair.On || pair.A != slot && pair.B != slot) continue;
                var other = pair.A == slot ? pair.B : pair.A;
                names = names == null ? "동맹 " + Name(other) : names + ", " + Name(other);
                color = PlayerColors.Get(other);
            }
            return names;
        }

        private string Name(int slot) => slot == match.LocalSlot ? "나" : match.NameOf(slot);

        // ---------- 위쪽의 알림 ----------

        private void Write(Pair pair)
        {
            if (pair.Notice == null)
            {
                pair.Notice = PixelUI.NewText("Notice", transform, Vector2.zero, new Vector2(1200f, 60f), "", 60);
                pair.Notice.rectTransform.anchorMin = pair.Notice.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                pair.Notice.color = PickColors.Cream;
                pair.Notice.gameObject.AddComponent<PixelOutline>();
            }
            pair.Notice.text = $"{Colored(pair.A)} + {Colored(pair.B)}  {(pair.On ? "임시 동맹!" : "동맹 끝!")}";
        }

        private string Colored(int slot) => $"<color=#{ColorUtility.ToHtmlStringRGB(PlayerColors.Get(slot))}>{Name(slot)}</color>";

        private void ShowNotice(Pair pair, ref int row)
        {
            if (pair.Notice == null) return;
            var age = Time.time - pair.ChangedAt - (pair.On ? NoticeDelay : 0f);
            // '시간 초과' 안내와 같은 자리라서, 그 안내가 떠 있으면 아래로 비켜난다.
            // 연출(AllyScene)로 이미 알려 준 판에서는 맺은 것을 다시 알리지 않는다.
            var show = age >= 0f && age < NoticeSeconds && !(pair.On && match.HasAllyScene);
            pair.Notice.enabled = show;
            if (!show) return;
            var top = NoticeTop + (TestEffects.Instance != null && TestEffects.Instance.ShowsOvertime ? 128f : 0f) + NoticeStep * row++;
            pair.Notice.rectTransform.anchoredPosition = new Vector2(0f, -top);
            pair.Notice.transform.localScale = Vector3.one * (1f + 0.5f * Mathf.Exp(-age * 11f));
        }

        private static void Clear(Pair pair)
        {
            pair.On = false;
            pair.ChangedAt = -100f;
            if (pair.Notice != null) pair.Notice.enabled = false;
        }
    }
}
