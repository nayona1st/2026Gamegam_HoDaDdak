using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 메인 메뉴가 있는 숲 위쪽에 흩날리는 작은 나뭇잎과, 카메라가 맵으로 내려갈 때 스치는 바람 줄기.
    /// 카메라가 그 사이를 지나가므로 정말로 내려가는 것처럼 보인다. 맵에 도착하면 모두 숨긴다.
    /// </summary>
    public class MenuDrop : MonoBehaviour
    {
        private const int LeafCount = 18, LineCount = 46;
        // 화면의 반 너비보다 조금 넓게 흩뜨린다.
        private const float HalfWidth = 12f;
        // 이보다 빠를 때부터 바람 줄기가 보이고, 이만큼 더 빨라지면 가장 진하다(초당 유닛).
        private const float LineSpeed = 9f, LineFull = 20f;
        private static readonly Color LineColor = new Color(0.88f, 1f, 0.8f, 0.4f);

        private class Leaf
        {
            public SpriteRenderer View;
            public float X, Y, Fall, Sway, Phase;
        }

        private readonly List<Leaf> leaves = new List<Leaf>();
        private readonly List<SpriteRenderer> lines = new List<SpriteRenderer>();
        private float bottom, height;

        /// <param name="menu">메뉴 카메라의 자리.</param>
        /// <param name="home">맵을 보는 카메라의 자리.</param>
        /// <param name="viewSize">화면 높이의 절반.</param>
        internal static MenuDrop Create(Vector2 menu, Vector2 home, float viewSize)
        {
            var drop = new GameObject("MenuDrop").AddComponent<MenuDrop>();
            // 맵을 볼 때 화면에 걸리는 잎이 없어야 숨길 때 티가 나지 않는다.
            drop.bottom = home.y + viewSize + 1f;
            drop.height = menu.y + viewSize + 1f - drop.bottom;
            for (var i = 0; i < LeafCount; i++)
                drop.leaves.Add(new Leaf
                {
                    View = drop.Add(PixelArt.Leaves[i % PixelArt.Leaves.Length], -7),
                    // 황금비로 나누면 좌우로 뭉치지 않는다.
                    X = home.x + Mathf.Lerp(-HalfWidth, HalfWidth, Mathf.Repeat(0.2f + i * 0.618f, 1f)), Y = drop.height * (i + Random.value * 0.5f) / LeafCount,
                    Fall = Random.Range(0.45f, 0.65f), Sway = Random.Range(0.5f, 1f), Phase = Random.Range(0f, 6.28f),
                });

            for (var i = 0; i < LineCount; i++)
            {
                var line = drop.Add(PixelArt.Square, 23);
                // 위아래로 고르게 나누고 그 안에서만 흩뜨려서, 뭉치거나 비는 곳이 없게 한다.
                line.transform.position = new Vector3(home.x + Random.Range(-HalfWidth, HalfWidth), Mathf.Lerp(home.y + 3f, menu.y - 2f, (i + Random.value) / LineCount));
                var size = line.sprite.bounds.size;
                line.transform.localScale = new Vector3(0.075f / size.x, Random.Range(2f, 5f) / size.y, 1f);
                drop.lines.Add(line);
            }
            return drop;
        }

        private SpriteRenderer Add(Sprite sprite, int order)
        {
            var item = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            item.transform.SetParent(transform, false);
            item.sprite = sprite;
            item.sortingOrder = order;
            return item;
        }

        /// <summary>카메라가 메뉴에 있거나 오가는 동안만 보인다.</summary>
        internal void Show(bool visible, float speed)
        {
            foreach (var leaf in leaves)
            {
                leaf.View.enabled = visible;
                if (!visible) continue;
                // 좌우로 흔들리며 천천히 떨어지고, 맨 아래까지 가면 위에서 다시 내려온다.
                var swing = Time.time * 1.6f + leaf.Phase;
                leaf.View.flipX = Mathf.Cos(swing) < 0f;
                leaf.View.transform.position = new Vector3(leaf.X + Mathf.Sin(swing) * leaf.Sway, bottom + Mathf.Repeat(leaf.Y - Time.time * leaf.Fall, height));
            }

            var color = LineColor;
            color.a *= visible ? Mathf.Clamp01((speed - LineSpeed) / LineFull) : 0f;
            foreach (var line in lines)
            {
                line.enabled = color.a > 0.01f;
                line.color = color;
            }
        }
    }
}
