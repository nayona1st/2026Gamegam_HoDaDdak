using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// '전파방해'에 걸린 동안 전투 화면을 흐리게 한다. 같은 장면을 아주 작게 한 번 더 찍어서 화면 전체에 늘려 덮는다.
    /// 이름과 배율 같은 글자는 그 위에 그려지므로 또렷하다. TestEffects가 실행 중에 붙인다.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ScreenBlur : MonoBehaviour
    {
        // 작은 화면의 높이(픽셀). 줄이면 더 흐리다.
        private const int Height = 80;

        private struct Order { public int Slot, Round; }

        private readonly List<Order> orders = new List<Order>();
        private Camera main, small;
        private RenderTexture texture;
        private RawImage view;

        /// <summary>slot 자리의 상대가 round번째 판 동안 흐리게 본다.</summary>
        public void Add(int slot, int round) => orders.Add(new Order { Slot = slot, Round = round });

        private void Awake() => main = Camera.main;

        private void OnDestroy()
        {
            if (texture == null) return;
            texture.Release();
            Destroy(texture);
        }

        private void LateUpdate()
        {
            var show = ShouldBlur();
            if (view == null && !show) return;
            if (view == null) Build();
            view.enabled = small.enabled = show;
            if (!show) return;

            // 카메라가 움직인 다음에 똑같이 맞춘다.
            Resize();
            small.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            small.orthographicSize = main.orthographicSize;
        }

        private bool ShouldBlur()
        {
            if (orders.Count == 0) return false;
            var match = MatchManager.Instance;
            if (match == null || !match.IsSpawned || match.LocalSlot < 0 || match.Phase == MatchPhase.Lobby || match.Phase == MatchPhase.MatchEnd)
            {
                orders.Clear();
                return false;
            }
            orders.RemoveAll(x => x.Round < match.Round || x.Slot >= match.PlayerCount);
            if (match.Phase != MatchPhase.Countdown && match.Phase != MatchPhase.Fight) return false;
            return orders.Exists(x => x.Round == match.Round && !match.SameTeam(x.Slot, match.LocalSlot));
        }

        private void Build()
        {
            small = new GameObject("BlurCamera").AddComponent<Camera>();
            small.transform.SetParent(transform, false);
            small.CopyFrom(main);
            small.depth = main.depth - 1f;

            // 점수와 이름이 있는 화면보다 뒤에 놓는다.
            var canvas = new GameObject("Blur").AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            view = new GameObject("View").AddComponent<RawImage>();
            view.transform.SetParent(canvas.transform, false);
            view.raycastTarget = false;
            PixelUI.Stretch(view.rectTransform);
        }

        private void Resize()
        {
            var width = Mathf.Max(1, Mathf.RoundToInt(Height * main.aspect));
            if (texture != null && texture.width == width) return;
            if (texture != null)
            {
                small.targetTexture = null;
                texture.Release();
                Destroy(texture);
            }
            texture = new RenderTexture(width, Height, 16) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Blur" };
            small.targetTexture = texture;
            view.texture = texture;
        }
    }
}
