using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 씬에 바둑판처럼 놓인 칸들을 스크롤되는 목록으로 바꾼다. 칸이 모자라면 똑같은 칸을 더 만들어서 개수 제한이 없다.
    /// 원래 칸들이 차지하던 자리만 보이고, 넘치면 휠이나 오른쪽 막대로 내려 본다.
    /// </summary>
    public class PixelList
    {
        private const float WheelSpeed = 24f, BarWidth = 8f;

        private readonly RectTransform content;
        private readonly GameObject template;
        private readonly ScrollRect scroll;
        private readonly Vector2 step, size;
        private readonly int columns;
        private readonly float left;
        private readonly Action<GameObject> made;
        private int count;

        /// <param name="cells">씬에 있는 칸들. 왼쪽 위부터 오른쪽으로 순서대로 놓여 있어야 한다.</param>
        /// <param name="made">칸을 새로 만들 때마다 부른다. 순서는 씬의 칸 다음부터다.</param>
        /// <param name="cellHeight">칸의 높이를 바꾼다. 목록이 차지하는 자리는 그대로라서 한 번에 보이는 줄 수가 달라진다. 0이면 씬 그대로.</param>
        public PixelList(Component[] cells, int columns, Action<GameObject> made, float cellHeight = 0f)
        {
            this.columns = columns;
            this.made = made;
            var rects = Array.ConvertAll(cells, c => (RectTransform)c.transform);
            var parent = rects[0].parent;
            size = rects[0].sizeDelta;
            step = new Vector2(rects[1].anchoredPosition.x - rects[0].anchoredPosition.x, rects[0].anchoredPosition.y - rects[columns].anchoredPosition.y);

            Vector2 min = rects[0].anchoredPosition, max = min;
            foreach (var rect in rects)
            {
                min = Vector2.Min(min, rect.anchoredPosition);
                max = Vector2.Max(max, rect.anchoredPosition);
            }
            var center = (min + max) / 2f;
            left = min.x - center.x;

            var view = PixelUI.NewRect("List", parent, center, max - min + size);
            if (cellHeight > 0f)
            {
                step.y += cellHeight - size.y;
                size.y = cellHeight;
                foreach (var rect in rects) rect.sizeDelta = size;
            }
            view.SetSiblingIndex(rects[0].GetSiblingIndex());
            view.gameObject.AddComponent<RectMask2D>();
            // 칸 사이에서도 휠이 먹게 하는 투명한 바닥
            view.gameObject.AddComponent<Image>().color = Color.clear;
            content = PixelUI.NewRect("Content", view, Vector2.zero, Vector2.zero);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);

            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = WheelSpeed;
            AddBar(parent, center + new Vector2(view.sizeDelta.x / 2f + BarWidth, 0f), view.sizeDelta.y);

            template = UnityEngine.Object.Instantiate(rects[0].gameObject, content);
            template.name = "Template";
            template.SetActive(false);
            foreach (var rect in rects) Place(rect);
            Show(0);
        }

        private void AddBar(Transform parent, Vector2 at, float height)
        {
            var track = PixelUI.NewImage("ListBar", parent, at, new Vector2(BarWidth, height), null);
            track.color = PickColors.Cream * new Color(0.85f, 0.82f, 0.75f, 1f);
            var handle = PixelUI.NewImage("Handle", track.transform, Vector2.zero, Vector2.zero, null);
            handle.color = PickColors.Line;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            // 다 보이면 막대를 숨긴다.
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void Place(RectTransform rect)
        {
            rect.SetParent(content, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(left + count % columns * step.x, -size.y / 2f - count / columns * step.y);
            count++;
        }

        /// <summary>앞에서부터 used칸을 쓸 수 있게 한다. 모자라면 만들고, 스크롤 길이를 맞춘다.</summary>
        public void Show(int used)
        {
            while (count < used)
            {
                var cell = UnityEngine.Object.Instantiate(template, content);
                cell.name = "Cell" + count;
                Place((RectTransform)cell.transform);
                cell.SetActive(true);
                made(cell);
            }
            var rows = Mathf.Max(1, (used + columns - 1) / columns);
            content.sizeDelta = new Vector2(0f, (rows - 1) * step.y + size.y);
        }

        /// <summary>맨 위로 올린다. 다른 목록으로 바꿀 때 쓴다.</summary>
        public void ShowFirst() => scroll.verticalNormalizedPosition = 1f;

        /// <summary>맨 아래로 내린다. 새로 생긴 칸을 보여 줄 때 쓴다.</summary>
        public void ShowLast() => scroll.verticalNormalizedPosition = 0f;

        /// <summary>배열 뒤에 하나를 붙인다.</summary>
        public static void Add<T>(ref T[] array, T item)
        {
            Array.Resize(ref array, array.Length + 1);
            array[array.Length - 1] = item;
        }
    }
}
