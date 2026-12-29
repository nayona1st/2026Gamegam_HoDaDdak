using System;
using UnityEngine;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// 화면을 까맣게 덮었다가 걷는 전환. 점수가 나서 재정비로 넘어갈 때는 결과가 끝나기 직전에 스스로 어두워지고,
    /// 상점이 준비되면 밝아진다.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        private const float OutSeconds = 0.35f, InSeconds = 0.5f, HoldSeconds = 0.12f;
        // 버튼으로 화면을 옮길 때는 짧게 한다.
        private const float QuickSeconds = 0.16f;
        // 일시정지 창보다 위, 성능 표시(PerfMeter)보다 아래
        private const int Order = 500;
        private static readonly Color Black = new Color32(0x10, 0x0A, 0x07, 0xFF);

        private static ScreenFade instance;

        private Image cover;
        private float alpha, holdUntil;
        private bool quick;
        private Action middle;
        private MatchPhase lastPhase;

        /// <summary>덮개가 다 걷혀서 화면이 보이는지.</summary>
        public static bool IsClear => instance == null || instance.alpha <= 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("ScreenFade", typeof(ScreenFade)));

        /// <summary>어두워진 다음에 action을 하고 다시 밝아진다.</summary>
        public static void Through(Action action)
        {
            if (instance == null)
            {
                action();
                return;
            }
            instance.middle = action;
            instance.quick = true;
        }

        /// <summary>바로 덮고 밝아지기 시작한다. 이미 화면이 바뀐 뒤에 부른다.</summary>
        public static void FromBlack()
        {
            if (instance != null) instance.Cover();
        }

        private void Awake()
        {
            instance = this;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Order;
            // 덮여 있는 동안에는 뒤의 버튼이 눌리지 않게 한다.
            gameObject.AddComponent<GraphicRaycaster>();
            cover = PixelUI.NewImage("Cover", transform, Vector2.zero, Vector2.zero, null);
            PixelUI.Stretch(cover.rectTransform);
            Show();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Cover()
        {
            alpha = 1f;
            quick = false;
            holdUntil = Time.unscaledTime + HoldSeconds;
            Show();
        }

        private void Update()
        {
            var match = MatchManager.Instance;
            var playing = match != null && match.IsSpawned && !match.IsRecovering && match.LocalSlot >= 0;
            var phase = playing ? match.Phase : MatchPhase.Lobby;
            if (phase != lastPhase)
            {
                if (phase == MatchPhase.Build) Cover();
                lastPhase = phase;
            }

            // 화면을 새로 만드느라 한 번 멈칫해도 전환을 건너뛰지 않는다.
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.034f);
            // 경기를 끝내는 점수면 상점이 아니라 대기방으로 가므로 덮지 않는다.
            var leaving = phase == MatchPhase.RoundEnd && match.PointScored && !match.IsDecided && match.PhaseTimeLeft < OutSeconds;
            if (leaving || middle != null)
            {
                alpha = Mathf.Min(1f, alpha + dt / (leaving ? OutSeconds : QuickSeconds));
                if (alpha >= 1f && middle != null)
                {
                    var action = middle;
                    middle = null;
                    holdUntil = Time.unscaledTime + 0.05f;
                    action();
                }
            }
            else if (alpha > 0f && Time.unscaledTime >= holdUntil) alpha = Mathf.Max(0f, alpha - dt / (quick ? QuickSeconds * 1.5f : InSeconds));
            Show();
        }

        private void Show()
        {
            cover.enabled = alpha > 0f;
            cover.color = new Color(Black.r, Black.g, Black.b, alpha);
        }
    }
}
