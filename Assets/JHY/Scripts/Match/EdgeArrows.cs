using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>화면 밖으로 날아간 곤충이 어느 쪽에 있는지 화면 끝에 그 플레이어의 색 화살표와 이름으로 알려 준다.</summary>
    public class EdgeArrows : MonoBehaviour
    {
        // 화살표 그림 한 칸의 크기, 화면 끝에서 떨어진 거리. 아래쪽은 잎 표시를 가리지 않게 더 띄운다.
        private const float Pixel = 8f, SideMargin = 72f, TopMargin = 72f, BottomMargin = 232f;
        private const float NameDistance = 64f, NameMargin = 16f, BounceSpeed = 6f;
        // 곤충의 몸이 이만큼(유닛) 화면 밖으로 나가야 안 보이는 것으로 친다.
        private const float BodySize = 0.6f;

        private readonly Image[] arrows = new Image[MatchRules.MaxPlayers];
        private readonly Text[] names = new Text[MatchRules.MaxPlayers];
        private Camera cam;

        public static EdgeArrows Create(Transform parent)
        {
            var area = PixelUI.NewRect("EdgeArrows", parent, Vector2.zero, Vector2.zero);
            PixelUI.Stretch(area);
            var made = area.gameObject.AddComponent<EdgeArrows>();
            made.cam = Camera.main;
            for (var i = 0; i < made.arrows.Length; i++)
            {
                var arrow = made.arrows[i] = PixelUI.NewImage("Arrow", area, Vector2.zero, Vector2.zero, PixelArt.ArrowSide);
                arrow.type = Image.Type.Simple;
                arrow.raycastTarget = false;
                made.names[i] = PixelUI.NewText("Name", area, Vector2.zero, new Vector2(240f, 32f), "", 24);
                made.names[i].gameObject.AddComponent<PixelOutline>();
                made.Hide(i);
            }
            return made;
        }

        public void Hide(int slot) => arrows[slot].enabled = names[slot].enabled = false;

        /// <summary>곤충이 화면 밖에 있으면 화살표를 놓고 true를 돌려준다. 카메라가 움직인 다음에 부른다.</summary>
        public bool Show(int slot, Vector3 bug, string label, Color color)
        {
            Vector2 at = cam.WorldToScreenPoint(bug);
            var body = BodySize * Screen.height / (cam.orthographicSize * 2f);
            var outside = at.x < -body || at.x > Screen.width + body || at.y < -body || at.y > Screen.height + body;
            arrows[slot].enabled = names[slot].enabled = outside;
            if (!outside) return false;

            var unit = transform.lossyScale.x;
            var edge = new Vector2(Mathf.Clamp(at.x, SideMargin * unit, Screen.width - SideMargin * unit), Mathf.Clamp(at.y, BottomMargin * unit, Screen.height - TopMargin * unit));
            // 픽셀 그림이 뭉개지지 않게 여덟 방향으로만 가리킨다.
            var step = Mathf.RoundToInt(Mathf.Atan2(at.y - edge.y, at.x - edge.x) / (Mathf.PI / 4f));
            var way = new Vector2(Mathf.Cos(step * Mathf.PI / 4f), Mathf.Sin(step * Mathf.PI / 4f));
            var slanted = step % 2 != 0;

            var arrow = arrows[slot];
            arrow.sprite = slanted ? PixelArt.ArrowCorner : PixelArt.ArrowSide;
            arrow.rectTransform.sizeDelta = arrow.sprite.rect.size * Pixel;
            // 비스듬한 그림은 오른쪽 위를 보고 그려져 있다.
            arrow.transform.localRotation = Quaternion.Euler(0f, 0f, (slanted ? step - 1 : step) * 45f);
            arrow.color = color;
            var bounce = Mathf.Sin(Time.time * BounceSpeed) > 0f ? Pixel : 0f;
            arrow.transform.position = edge + way * (bounce * unit);

            var text = names[slot];
            text.text = label;
            text.color = color;
            var half = (text.preferredWidth / 2f + NameMargin) * unit;
            text.transform.position = new Vector2(Mathf.Clamp(edge.x, half, Screen.width - half), edge.y + (way.y < -0.1f ? NameDistance : -NameDistance) * unit);
            return true;
        }
    }
}
