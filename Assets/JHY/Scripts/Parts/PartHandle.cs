using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JHY
{
    /// <summary>끌 수 있는 파츠. 목록의 칸과 곤충 위의 그림에 함께 쓴다.</summary>
    public class PartHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public event Action<PointerEventData> Begin;
        public event Action<PointerEventData> Move;
        public event Action<PointerEventData> End;

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Begin?.Invoke(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Move?.Invoke(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) End?.Invoke(e);
        }
    }
}
