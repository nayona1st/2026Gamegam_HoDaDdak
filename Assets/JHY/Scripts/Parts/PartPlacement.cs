using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 파츠를 곤충의 어디에 붙였는지 계산한다. 위치는 파츠 그림의 가운데이고,
    /// 곤충 중심이 (0,0), 아래쪽이 +y인 픽셀 좌표를 쓴다.
    /// </summary>
    public static class PartPlacement
    {
        // 조금 겹치게 붙여야 떨어져 보이지 않는다.
        private const float Overlap = 0.75f;

        /// <summary>전송할 0~255 값으로 바꾼다. (0, 0)은 '아직 안 옮김'이라 쓰지 않는다.</summary>
        public static void Write(byte[] positions, int index, Vector2 center)
        {
            positions[index * 2] = (byte)Mathf.Clamp(Mathf.Round((center.x / PartDrawing.LocalSize + 0.5f) * 255f), 1f, 255f);
            positions[index * 2 + 1] = (byte)Mathf.Clamp(Mathf.Round((0.5f - center.y / PartDrawing.LocalSize) * 255f), 1f, 255f);
        }

        /// <summary>파츠의 최종 위치. 옮긴 적이 없으면 그릴 때의 자리를 쓴다.</summary>
        public static Vector2 Resolve(BugBuild build, int index)
        {
            GetShape(build.Drawings[index], out var center, out var half);
            var positions = build.Positions;
            if (positions != null && positions.Length > index * 2 + 1 && (positions[index * 2] != 0 || positions[index * 2 + 1] != 0))
                center = PartDrawing.ToLocal(positions[index * 2], positions[index * 2 + 1]);
            return Attach(center, half, build.Character);
        }

        /// <summary>멀리 놓아도 몸에 닿도록 가까운 자리로 당긴다.</summary>
        public static Vector2 Attach(Vector2 center, Vector2 half, int character)
        {
            var distance = center.magnitude;
            if (distance < 0.01f) return center;
            var direction = center / distance;
            return direction * Mathf.Min(distance, EdgeDistance(CharacterDatabase.Get(character).BodyHalf, direction) + EdgeDistance(half, direction) * Overlap);
        }

        // 타원의 중심에서 해당 방향의 가장자리까지 거리
        private static float EdgeDistance(Vector2 half, Vector2 direction)
        {
            var x = direction.x / Mathf.Max(1f, half.x);
            var y = direction.y / Mathf.Max(1f, half.y);
            return 1f / Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>그림이 그려진 부분의 가운데와 절반 크기.</summary>
        public static void GetShape(byte[] data, out Vector2 center, out Vector2 half)
        {
            var drawing = PartDrawing.Decode(data);
            if (drawing.IsEmpty)
            {
                center = half = Vector2.zero;
                return;
            }
            var bounds = drawing.PixelBounds();
            var n = bounds.center / PartDrawing.TextureSize;
            center = new Vector2(n.x - 0.5f, 0.5f - n.y) * PartDrawing.LocalSize;
            half = bounds.size * (PartDrawing.LocalSize / PartDrawing.TextureSize / 2f);
        }
    }
}
