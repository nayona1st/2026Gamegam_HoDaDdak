using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JHY
{
    /// <summary>
    /// F3을 누르면 왼쪽 위에 렉의 원인을 나눠서 보여 준다. 프레임이 낮으면 컴퓨터, 지연이 크면 인터넷 문제다.
    /// 씬에 놓지 않아도 게임을 켜면 저절로 생긴다.
    /// </summary>
    public class PerfMeter : MonoBehaviour
    {
        private const float RefreshSeconds = 0.5f;

        // 이번 구간에 쓴 시간의 합(밀리초)
        private static double effects, arena;

        private Canvas canvas;
        private Text text;
        private int frames;
        private float elapsed, longest;

        /// <summary>이펙트를 그리는 데 걸린 시간을 더한다.</summary>
        internal static void AddEffects(double milliseconds) => effects += milliseconds;

        /// <summary>전투를 계산하는 데 걸린 시간을 더한다.</summary>
        internal static void AddArena(double milliseconds) => arena += milliseconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("PerfMeter", typeof(PerfMeter)));

        private void Awake()
        {
            canvas = new GameObject("Canvas").AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            text = PixelUI.NewText("Text", canvas.transform, Vector2.zero, new Vector2(700f, 200f), "", 24);
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0f, 1f);
            text.rectTransform.anchoredPosition = new Vector2(16f, -16f);
            text.gameObject.AddComponent<PixelOutline>();
            canvas.enabled = false;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) canvas.enabled = !canvas.enabled;
            frames++;
            elapsed += Time.unscaledDeltaTime;
            longest = Mathf.Max(longest, Time.unscaledDeltaTime);
            if (elapsed < RefreshSeconds) return;
            if (canvas.enabled)
                text.text = $"프레임 {frames / elapsed:0}   가장 길게 멈춘 시간 {longest * 1000f:0}ms\n{Network()}\n한 장면에  이펙트 {effects / frames:0.0}ms   전투 계산 {arena / frames:0.0}ms";
            frames = 0;
            elapsed = longest = 0f;
            effects = arena = 0;
        }

        private static string Network()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening) return "방에 들어가지 않음";
            if (manager.IsServer) return $"방장 (접속 {manager.ConnectedClientsIds.Count}명)";
            return $"방장까지 지연 {manager.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId)}ms";
        }
    }
}
