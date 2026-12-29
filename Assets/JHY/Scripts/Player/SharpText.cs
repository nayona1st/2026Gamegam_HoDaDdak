using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 글자를 메인 메뉴 버튼과 같은 모양으로 그린다. 글꼴 한 칸을 화면 픽셀에 딱 맞춰 창 크기가 달라도 또렷하고, 한 칸 아래에 그림자가 붙는다.
    /// 화면에 바로 그리는(Overlay) 캔버스에서만 쓴다.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class SharpText : BaseMeshEffect
    {
        private static readonly Color32 ShadowColor = PickColors.Ink;
        private static readonly UIVertex[] quad = new UIVertex[4];

        private TextGenerator generator;
        private Text text;
        // 마지막으로 그렸을 때의 위치와 화면 배율. 달라지면 픽셀에 다시 맞춘다.
        private Vector3 drawnAt;
        private float drawnScale;

        private void LateUpdate()
        {
            if (text == null || text.canvas == null) return;
            if (transform.position != drawnAt || text.canvas.scaleFactor != drawnScale) text.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            if (text == null) text = GetComponent<Text>();
            if (text.canvas == null || text.font == null) return;
            drawnAt = transform.position;
            drawnScale = text.canvas.scaleFactor;

            // 크기와 자리를 모두 화면 픽셀로 계산하고, 마지막에 캔버스 단위로 되돌린다.
            var cell = Mathf.Max(1, Mathf.RoundToInt((float)text.fontSize / PixelFont.Unit * drawnScale));
            var settings = text.GetGenerationSettings(text.rectTransform.rect.size * drawnScale);
            settings.scaleFactor = 1f;
            settings.fontSize = cell * PixelFont.Unit;
            // 글꼴 그림이 새로 만들어졌을 수 있으므로 늘 다시 계산한다.
            generator ??= new TextGenerator();
            generator.Invalidate();
            generator.PopulateWithErrors(text.text, settings, gameObject);

            mesh.Clear();
            var points = generator.verts;
            Draw(mesh, points, cell);
            Draw(mesh, points, 0);
        }

        // down이 0보다 크면 그만큼 아래에 그림자로 그린다.
        private void Draw(VertexHelper mesh, IList<UIVertex> points, int down)
        {
            for (var i = 0; i + 3 < points.Count; i += 4)
            {
                // 글자마다 왼쪽 아래 모서리를 화면 픽셀에 맞춘다.
                var corner = (Vector2)drawnAt + (Vector2)points[i + 3].position;
                var move = new Vector3(Mathf.Floor(corner.x + 0.5f) - corner.x, Mathf.Floor(corner.y + 0.5f) - corner.y - down);
                for (var j = 0; j < 4; j++)
                {
                    quad[j] = points[i + j];
                    quad[j].position = (quad[j].position + move) / drawnScale;
                    if (down > 0) quad[j].color = new Color32(ShadowColor.r, ShadowColor.g, ShadowColor.b, quad[j].color.a);
                }
                mesh.AddUIVertexQuad(quad);
            }
        }
    }
}
