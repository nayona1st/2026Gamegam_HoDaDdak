using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>연습장에만 나오는 인벤토리 상자의 그림.</summary>
    internal static class PracticeArt
    {
        private const float PixelsPerUnit = 60f;

        private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            { 'a', new Color32(58, 36, 20, 255) },
            { 'q', new Color32(82, 54, 32, 255) },
            { 'r', new Color32(117, 80, 47, 255) },
            { 's', new Color32(141, 103, 69, 255) },
            { 't', new Color32(196, 138, 36, 255) },
            { 'u', new Color32(250, 200, 70, 255) },
            { 'v', new Color32(172, 130, 90, 255) },
            { 'w', new Color32(110, 170, 80, 255) },
            { 'x', new Color32(66, 120, 56, 255) },
            { 'y', new Color32(40, 26, 16, 255) },
            { 'z', new Color32(206, 58, 42, 255) },
            { 'A', new Color32(90, 180, 235, 255) },
            { 'B', new Color32(255, 255, 255, 255) },
        };

        private static Sprite closed, open;

        internal static Sprite Chest(bool opened)
        {
            if (closed == null) closed = Draw("Chest", ClosedRows, new Vector2(0.5f, 0.04f));
            if (open == null) open = Draw("ChestOpen", OpenRows, new Vector2(0.5f, 0.04f));
            return opened ? open : closed;
        }

        private static Sprite Draw(string name, string[] rows, Vector2 pivot)
        {
            int w = rows[0].Length, h = rows.Length;
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (Palette.TryGetValue(rows[y][x], out var color)) pixels[(h - 1 - y) * w + x] = color;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        private static readonly string[] ClosedRows =
        {
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............................................................................",
            ".............aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.............",
            "...........aassssssssssssssssssssssssssssssssssssssssssssssssssaa...........",
            ".........aassssssssssssssssssssssssssssssssssssssssssssssssssssssaa.........",
            "......aaassssssssssssssssssssssssssssssssssssssssssssssssssssssssssaaa......",
            ".....atuuuutttttvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvtuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrtuuuuuuuuuuuutttrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrtuuuuuuuuuuwutttrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrtuuuuuuuuwxwutttrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrtuuuuuuwwxwwutttrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuwwwwxwuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttvvvvvvvvvvvvvvtuuuuwwwxwwuutttvvvvvvvvvvvvvvtuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuwwxwwwuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuwwxwwwuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuwwxwwuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuwxwuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuwxuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuxuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssstuuuuuuuuuuuutttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrttttttttttttttttrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttssssssssssssssttttttttttttttttsssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            "......aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa......",
            "............................................................................",
            "............................................................................",
        };

        private static readonly string[] OpenRows =
        {
            "............................................................................",
            "............................................................................",
            "............................................................................",
            "............aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa............",
            "...........aqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqa...........",
            "..........aqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqa..........",
            ".........aqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqa.........",
            "........aqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqqa........",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......aqqqyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyqqqa.......",
            ".......arrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrra.......",
            ".......arrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrra.......",
            ".......arrrrrrrrrrrwwwrrrrrrrrrzzzrrrrrrrrruuurrrrrrrrrAAArrrrrrrrrra.......",
            ".......arrrrrrrrrrwwwwwrrrrrrrzzzzzrrrrrrruuuuurrrrrrrAAAAArrrrrrrrra.......",
            ".......arryyyyyyywwwwwwwyyyyyzzzzzzzyyyyyuuuuuuuyyyyyAAAAAAAyyyyyyrra.......",
            "........aayyyyyywwBwwwwwwyyyzzBzzzzzzyyyuuBuuuuuuyyyAABAAAAAAyyyyyaa........",
            ".........ayyyyyywwwwwwwwwyyyzzzzzzzzzyyyuuuuuuuuuyyyAAAAAAAAAyyyyya.........",
            ".........ayyyyyywwwwwwwwwyyyzzzzzzzzzyyyuuuuuuuuuyyyAAAAAAAAAyyyyya.........",
            ".........ayyyyyywwwwwwwwwyyyzzzzzzzzzyyyuuuuuuuuuyyyAAAAAAAAAyyyyya.........",
            ".........ayyyyyywwwwwwwwwyyyzzzzzzzzzyyyuuuuuuuuuyyyAAAAAAAAAyyyyya.........",
            ".........ayyyyyyywwwwwwwyyyyyzzzzzzzyyyyyuuuuuuuyyyyyAAAAAAAyyyyyya.........",
            "......aaaayyyyyyyywwwwwyyyyyyyzzzzzyyyyyyyuuuuuyyyyyyyAAAAAyyyyyyyaaaa......",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvvtuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuuuuuuuuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuuuuuuuwuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuuuuwwwwuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuwwwwwwwuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuwwwwwwuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuuwwwwwwuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuwwwwwwwuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuwwwwuuuuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttssssssssssssssstuuwuuuuuuuuttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrtuuuuuuuuuuuttrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssttttttttttttttssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttsssssssssssssssssssssssssssssssssssssssssssstuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            ".....atuuuutttttrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrtuuuuttttta.....",
            "......aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa......",
            "............................................................................",
            "............................................................................",
        };
    }
}
