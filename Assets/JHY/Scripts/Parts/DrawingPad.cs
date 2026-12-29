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
        public float InkLeft => Mathf.Max(0f, InkBudget - used);

        private RawImage image;
        private Texture2D texture;
        private PartDrawing.Stroke current;
        // 화면에 보이는 그림. 선을 긋는 동안에는 늘어난 부분만 여기에 더 찍는다.
        private readonly Color32[] pixels = new Color32[PartDrawing.TextureSize * PartDrawing.TextureSize];
        // 처음부터 다시 찍어야 하는지, 텍스처에 올릴 것이 있는지
        private bool stale = true, changed;
        // 쓴 잉크와 점의 수. 매번 모든 점을 세지 않게 기억해 둔다.
        private float used;
        private int points;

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
            if (!stale && !changed) return;
            if (stale) Drawing.Rasterize().CopyTo(pixels, 0);
            stale = changed = false;
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        public void Load(byte[] data)
        {
            Drawing = PartDrawing.Decode(data);
            current = null;
            Measure();
            stale = true;
        }

        private void Measure()
        {
            used = Drawing.Length;
            points = Drawing.PointCount;
        }

        /// <summary>그림에 다른 그림을 더한다. 자리가 모자라면 더하지 않고 false를 돌려준다.</summary>
        public bool Add(PartDrawing other)
        {
            if (Locked || points + other.PointCount > PartDrawing.MaxPoints || Drawing.Strokes.Count + other.Strokes.Count > PartDrawing.MaxStrokes || other.Length > InkLeft) return false;
            Drawing.Strokes.AddRange(other.Strokes);
            Commit();
            return true;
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
            if (Drawing.Strokes.Count >= PartDrawing.MaxStrokes || points >= PartDrawing.MaxPoints || InkLeft < 8f) return;
            current = new PartDrawing.Stroke { Color = Color };
            Drawing.Strokes.Add(current);
            used = Drawing.Length;
            AddPoint(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (current != null) AddPoint(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (current == null || e.button != PointerEventData.InputButton.Left) return;
            Finish();
        }

        // 이미 그려 둔 선을 넣거나 뺐을 때. 처음부터 다시 찍는다.
        private void Commit()
        {
            stale = true;
            Finish();
        }

        private void Finish()
        {
            current = null;
            Measure();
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
            if (points >= PartDrawing.MaxPoints) return;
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
            points++;
            if (xy.Count >= 4) used += Vector2.Distance(PartDrawing.ToLocal(xy[xy.Count - 4], xy[xy.Count - 3]), PartDrawing.ToLocal(xy[xy.Count - 2], xy[xy.Count - 1]));
            if (!stale) PartDrawing.RenderTail(pixels, current);
            changed = true;
            GameSound.Hold("Draw", 0.12f);
        }
    }
}
