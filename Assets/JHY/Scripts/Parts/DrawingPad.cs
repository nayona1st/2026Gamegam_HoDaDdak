using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>마우스로 선을 그리는 그림판.</summary>
    [RequireComponent(typeof(RawImage))]
    public class DrawingPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        // 프로토타입과 같은 5픽셀 간격. 뾰족함 계산이 이 간격을 기준으로 한다.
        private const float MinStep = 5.8f;

        /// <summary>선 하나를 다 그리거나 지웠을 때 호출된다.</summary>
        public event Action Edited;

        public PartDrawing Drawing { get; private set; } = new PartDrawing();
        public byte Color { get; set; }
        public bool Locked { get; set; }
        public float InkBudget { get; set; } = PartDrawing.InkBudget;
        public float InkLeft => Mathf.Max(0f, InkBudget - Drawing.Length);

        private RawImage image;
        private Texture2D texture;
        private PartDrawing.Stroke current;
        private bool dirty = true;

        private void Awake()
        {
            image = GetComponent<RawImage>();
            texture = PartDrawing.CreateTexture();
            image.texture = texture;
        }

        private void OnDestroy() => Destroy(texture);

        private void OnDisable() => current = null;

        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            Drawing.Render(texture);
        }

        public void Load(byte[] data)
        {
            Drawing = PartDrawing.Decode(data);
            current = null;
            dirty = true;
        }

        public void Undo()
        {
            if (Locked || Drawing.IsEmpty) return;
            Drawing.Strokes.RemoveAt(Drawing.Strokes.Count - 1);
            Commit();
        }

        public void Clear()
        {
            if (Locked || Drawing.IsEmpty) return;
            Drawing.Strokes.Clear();
            Commit();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Locked || current != null || e.button != PointerEventData.InputButton.Left) return;
            if (Drawing.Strokes.Count >= PartDrawing.MaxStrokes || Drawing.PointCount >= PartDrawing.MaxPoints || InkLeft < 8f) return;
            current = new PartDrawing.Stroke { Color = Color };
            Drawing.Strokes.Add(current);
            AddPoint(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (current != null) AddPoint(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (current == null || e.button != PointerEventData.InputButton.Left) return;
            Commit();
        }

        private void Commit()
        {
            current = null;
            dirty = true;
            Edited?.Invoke();
        }

        private void AddPoint(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            var n = Rect.PointToNormalized(rt.rect, local);
            var p = new Vector2(Mathf.Round(n.x * 255f), Mathf.Round(n.y * 255f));

            var xy = current.Xy;
            if (xy.Count >= 2 && Vector2.Distance(p, new Vector2(xy[xy.Count - 2], xy[xy.Count - 1])) < MinStep) return;
            if (Drawing.PointCount >= PartDrawing.MaxPoints) return;
            if (xy.Count >= 2)
            {
                // 잉크가 모자라면 남은 만큼만 그린다.
                var ink = InkLeft;
                if (ink <= 1f) return;
                var from = new Vector2(xy[xy.Count - 2], xy[xy.Count - 1]);
                var need = Vector2.Distance(from, p) * PartDrawing.LocalSize / 255f;
                if (need > ink) p = Vector2.Lerp(from, p, ink / need);
            }
            xy.Add((byte)p.x);
            xy.Add((byte)p.y);
            dirty = true;
        }
    }
}
