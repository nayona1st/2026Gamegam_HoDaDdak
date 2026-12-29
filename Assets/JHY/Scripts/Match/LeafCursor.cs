using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 메뉴, 대기방, 재정비, 상점처럼 싸우지 않는 화면에서 마우스 커서를 나뭇잎으로 바꾼다. 싸우는 동안에는 원래 커서를 쓴다.
    /// </summary>
    public class LeafCursor : MonoBehaviour
    {
        // 윈도우는 커서를 32칸으로 맞춰서 보여 주므로, 같은 크기의 판에 꽉 차게 그려 둔다. 이보다 크면 도트가 번지거나 커서가 늦게 따라온다.
        private const int Size = 32;
        // 누르는 자리: 잎의 뾰족한 끝
        private static readonly Vector2 Tip = new Vector2(6f, 1f);

        private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            { 'a', new Color32(71, 53, 36, 255) },
            { 'b', new Color32(70, 110, 45, 255) },
            { 'c', new Color32(71, 109, 47, 255) },
            { 'd', new Color32(79, 119, 54, 255) },
            { 'e', new Color32(90, 132, 65, 255) },
            { 'f', new Color32(105, 148, 79, 255) },
            { 'g', new Color32(114, 167, 82, 255) },
        };

        private static readonly string[] Rows =
        {
            "......aa....................",
            ".....addaa..................",
            "....adddddaa................",
            "...addffddddaa..............",
            "..addfffffddddaa............",
            "..adffffffffddddaa..........",
            ".addffffffffffddddaa........",
            "addffffffgggffffdddda.......",
            "addfffffffgggfffffddda......",
            "addfffffffffggffffffdda.....",
            "addffffefffffggffffffdda....",
            "addffffeeffffffffggfffdda...",
            "addffffeeffffffffgggfffdda..",
            "addfffffeeffffffffggffffdda.",
            "addffffffefffffffffffffffdda",
            "addffffffeeffffffffffffffdda",
            "addfffffffeefffffffffffffdda",
            "accefffffffeeffffffffffffdda",
            "acceffffffffeefffffffffffdda",
            ".aeeeffffffffeeffffffffffda.",
            ".aedeeffffffffeeffffffffda..",
            "..aceeeffffffffeeefffffdda..",
            "..aeeeeffffffffffeeeebbba...",
            "...adeeefffffffffffebebbba..",
            "...acceeeeffffffffffbeeedda.",
            "....acceeeeeefffffcceeefddda",
            ".....acceeeeeeefcccdeefffdda",
            "......acddeeeeeccacdeffffdda",
            ".......aadcccdcca.addfffdda.",
            ".........aacccaa...addddda..",
            "...........aaa......addda...",
            ".....................aaa....",
        };

        private Texture2D leaf;
        private bool shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => DontDestroyOnLoad(new GameObject("LeafCursor", typeof(LeafCursor)));

        private void Awake()
        {
            var pixels = new Color32[Size * Size];
            for (var y = 0; y < Rows.Length; y++)
                for (var x = 0; x < Rows[y].Length; x++)
                    if (Palette.TryGetValue(Rows[y][x], out var color)) pixels[(Size - 1 - y) * Size + x] = color;
            // 커서로 쓰려면 읽을 수 있어야 하므로 그림을 메모리에 남겨 둔다.
            leaf = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "LeafCursor" };
            leaf.SetPixels32(pixels);
            leaf.Apply(false, false);
        }

        private void Update()
        {
            // 싸우다가 연 메뉴 창에서는 나뭇잎을 쓴다.
            var wanted = !GameSound.IsFighting() || PauseMenu.IsOpen;
            if (wanted == shown) return;
            shown = wanted;
            if (shown) Cursor.SetCursor(leaf, Tip, CursorMode.Auto);
            else Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        private void OnDestroy()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            Destroy(leaf);
        }
    }
}
