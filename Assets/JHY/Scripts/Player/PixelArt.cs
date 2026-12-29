using System;
using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>글자로 찍어 둔 작은 픽셀 그림. 처음 쓸 때 한 번만 만든다.</summary>
    public static class PixelArt
    {
        /// <summary>사마귀 그림과 같은 픽셀 크기.</summary>
        public const float BugPixels = 60f;

        private const float LeafPixels = 20f;
        // UI에 쓰는 그림은 크기를 직접 정하므로 이 값은 상관없다.
        private const float CellSize = 10f;

        private static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();
        private static readonly Dictionary<char, Color32> palette = new Dictionary<char, Color32>
        {
            { '#', new Color32(255, 255, 255, 255) }, { 'y', new Color32(255, 245, 170, 255) }, { 'o', new Color32(250, 195, 60, 255) }, { 'g', new Color32(190, 205, 215, 255) },
            { 'l', new Color32(166, 214, 104, 255) }, { 'm', new Color32(92, 150, 70, 255) }, { 's', new Color32(96, 66, 38, 255) },
            { 'k', new Color32(42, 26, 16, 255) }, { 'w', new Color32(230, 212, 164, 255) }, { 'b', new Color32(150, 104, 58, 255) },
            { 'r', new Color32(217, 47, 39, 255) }, { 'd', new Color32(158, 30, 28, 255) }, { 'c', new Color32(110, 190, 230, 255) }, { 'n', new Color32(62, 130, 190, 255) },
            { 'a', new Color32(240, 134, 29, 255) }, { 'v', new Color32(150, 90, 200, 255) },
            { 'A', new Color32(156, 148, 143, 255) }, { 'B', new Color32(230, 219, 211, 255) }, { 'C', new Color32(243, 233, 226, 255) }, { 'D', new Color32(249, 238, 231, 255) },
        };

        /// <summary>아래를 가리키는 화살표. 하얀색이라 원하는 색을 입힌다.</summary>
        public static Sprite Arrow => Get("Arrow", BugPixels, () => new[] { "..###..", "..###..", "..###..", "#######", ".#####.", "..###..", "...#..." });

        /// <summary>통나무에서 튀는 나무 조각.</summary>
        public static Sprite Splinter => Get("Splinter", LeafPixels, () => new[] { "....www", "wwwwwb.", ".bbbb.." });

        /// <summary>오른쪽을 가리키는 큰 화살표. 하얀색이라 원하는 색을 입힌다.</summary>
        public static Sprite ArrowSide => Get("ArrowSide", CellSize, () => new[] {
            "....kk....",
            "....k#k...",
            "kkkkk##k..",
            "k#######k.",
            "k########k",
            "k#######k.",
            "kkkkk##k..",
            "....k#k...",
            "....kk...." });

        /// <summary>오른쪽 위를 가리키는 큰 화살표.</summary>
        public static Sprite ArrowCorner => Get("ArrowCorner", CellSize, () => new[] {
            ".kkkkkkkk",
            ".k######k",
            ".kkk####k",
            "..k#####k",
            ".k###k##k",
            "k###k.k#k",
            "k##k..k#k",
            ".kk...kkk" });

        public static Sprite Spark => Get("Spark", BugPixels, () => new[] { "yy", "oo" });

        /// <summary>설정 버튼의 톱니바퀴. 하얀색이라 원하는 색을 입힌다.</summary>
        public static Sprite Gear => Get("Gear", CellSize, () => new[]
        {
            "......####......", "......####......", "..###.####.###..", "..############..", "..############..", "...##########...", "######....######", "#####......#####",
            "#####......#####", "######....######", "...##########...", "..############..", "..############..", "..###.####.###..", "......####......", "......####......",
        });

        /// <summary>하얀 한 칸.</summary>
        public static Sprite Cell => Get("Cell", PixelCanvas.CellsPerUnit, () => new[] { "#" });
        /// <summary>비비탄. 한 칸의 크기는 곤충 그림과 같다.</summary>
        public static Sprite Bullet => Get("Bullet", BugPixels, () => new[]
        {
            "........AAAA........", "......AABBBBAA......", ".....ABBCCCCBBA.....", "....ABCCDDDDCCBA....", "...ABCDDDDDDDDCBA...",
            "..ABCDDDDDDDDDDCBA..", ".ABCDDDDDDDDDDDDCBA.", ".ABCDDDDDDDDDDDDCBA.", "ABCDDDDDDDDDDDDDDCBA", "ABCDDDDDDDDDDDDDDCBA",
            "ABCDDDDDDDDDDDDDDCBA", "ABCDDDDDDDDDDDDDDCBA", ".ABCDDDDDDDDDDDDCBA.", ".ABCDDDDDDDDDDDDCBA.", "..ABCDDDDDDDDDDCBA..",
            "...ABCDDDDDDDDCBA...", "....ABCCDDDDCCBA....", ".....ABBCCCCBBA.....", "......AABBBBAA......", "........AAAA........",
        });

        /// <summary>특성의 분류를 나타내는 그림: 공격은 뿔, 방어는 방패, 넉백은 불꽃, 이동은 날개, 특수는 별.</summary>
        public static Sprite TraitIcon(EffectGroup group) => group switch
        {
            EffectGroup.Attack => Get("TraitAttack", CellSize, () => new[] {
                "............kk..", "...........krrk.", ".kk........krrk.", "krrk......krrk..",
                "krrrk....krrdk..", ".krrrkkkkrrdk...", "..krrrrrrrrdk...", "...kdrrrrrdk....",
                "....kkkrrrk.....", ".....krrrdk.....", "....krrrdk......", "...krrrdk.......",
                "..krrrdk........", ".krrrdk.........", ".krrdk..........", "..kkk..........." }),
            EffectGroup.Defense => Get("TraitDefense", CellSize, () => new[] {
                "................", ".kkkkkkkkkkkkk..", ".kccccccnnnnnk..", ".kc#cccnnnnnnk..",
                ".kc#cccnnnnnnk..", ".kc#cccnnnnnnk..", ".kc#cccnnnnnnk..", ".kccccccnnnnnk..",
                ".kccccccnnnnnk..", "..kcccccnnnnk...", "..kcccccnnnnk...", "...kccccnnnk....",
                "....kcccnnk.....", ".....kccnk......", "......kkk.......", "................" }),
            EffectGroup.Knockback => Get("TraitKnockback", CellSize, () => new[] {
                ".......kk.......", "......kaak......", ".kk...kaak...kk.", ".kakk.kaak.kkak.",
                "..kaakaooakaak..", "...kaaoyyoaak...", "..kkaoyyyyoakk..", "kkaaoyy##yyoaakk",
                "kkaaoyy##yyoaakk", "..kkaoyyyyoakk..", "...kaaoyyoaak...", "..kaakaooakaak..",
                ".kakk.kaak.kkak.", ".kk...kaak...kk.", "......kaak......", ".......kk......." }),
            EffectGroup.Move => Get("TraitMove", CellSize, () => new[] {
                "................", "..........kkkk..", "........kklllmk.", "......kklllllmk.",
                ".....klllllllmk.", "....kllllkklmk..", "...kllllkllmk...", "..kllllkllkmk...",
                "..klllkllkmmk...", ".klllkllkmmk....", ".kllkllkmmk.....", "kllkmmkmkk......",
                "klkmmkkk........", "kkmmk...........", ".kkk............", "................" }),
            _ => Get("TraitSpecial", CellSize, () => new[] {
                ".......kk.......", ".......kk.......", "......kvvk......", "......kvvk......",
                ".....kvvvvk.....", "kkkkkkvvvvkkkkkk", "kvvvvvv##vvvvvvk", ".kvvvvv##vvvvvk.",
                "..kvvvvvvvvvvk..", "...kvvvvvvvvk...", "...kvvvvvvvvk...", "..kvvvvvvvvvvk..",
                "..kvvvkkkkvvvk..", "..kvkk....kkvk..", "..kk........kk..", "................" }),
        };

        /// <summary>이름을 적는 비스듬한 판. 하얀색이라 원하는 색을 입히고, 가운데만 늘어난다.</summary>
        public static Sprite Plate
        {
            get
            {
                if (made.TryGetValue("Plate", out var found) && found != null) return found;
                const int height = 15, slant = 5, width = slant + 9, line = 1;
                var pixels = new Color32[width * height];
                for (var y = 0; y < height; y++)
                {
                    var from = y * slant / (height - 1);
                    for (var x = from; x < width - slant + from; x++)
                    {
                        var edge = y < line || y >= height - line || x < from + line || x >= width - slant + from - line;
                        pixels[y * width + x] = edge ? palette['k'] : palette['#'];
                    }
                }
                // UI의 한 칸이 8이 되는 크기
                return made["Plate"] = Build("Plate", pixels, width, height, 12.5f, new Vector4(slant + line, line, slant + line, line));
            }
        }

        private static readonly string[] SeedLarge = { "...n...", "..ncn..", ".nc#cn.", "nc###cn", ".nc#cn.", "..ncn..", "...n..." }, SeedSmall = { ".......", "...n...", "..n#n..", ".n###n.", "..n#n..", "...n...", "......." };

        /// <summary>에네르기파를 쓸 수 있을 때 뿔 앞에 떠 있는 작은 구슬.</summary>
        public static Sprite LaserSeed(int frame) => frame == 0 ? Get("LaserSeed0", PixelCanvas.CellsPerUnit, () => SeedLarge) : Get("LaserSeed1", PixelCanvas.CellsPerUnit, () => SeedSmall);

        public static Sprite Square => Get("Square", PixelCanvas.CellsPerUnit, () => new[] { "#" });

        /// <summary>흩날리는 작은 나뭇잎 세 가지.</summary>
        public static Sprite[] Leaves => new[]
        {
            Get("Leaf0", LeafPixels, () => new[] { "...lll..", ".llllmm.", "sllmmmm.", "..mmm..." }),
            Get("Leaf1", LeafPixels, () => new[] { ".ll.", "lllm", "llmm", ".mmm", "..s." }),
            Get("Leaf2", LeafPixels, () => new[] { "ll...", "llmm.", ".mmms" }),
        };

        private static Sprite[] zaps;

        /// <summary>찌릿거리는 번개 몇 가지.</summary>
        public static Sprite[] Zaps
        {
            get
            {
                if (zaps != null && zaps[0] != null) return zaps;
                zaps = new[]
                {
                    Zigzag("Zap0", 4, 4, 3, 5, 3), Zigzag("Zap1", 3, 5, 4, 3, 4), Zigzag("Zap2", 5, 3, 5, 4, 3), Zigzag("Zap3", 3, 4, 3, 4, 5),
                };
                return zaps;
            }
        }

        // 글자 배열은 처음 만들 때만 필요하다. 매 프레임 부르는 곳이 있어서 함수로 받는다.
        private static Sprite Get(string name, float pixelsPerUnit, Func<string[]> draw)
        {
            if (made.TryGetValue(name, out var found) && found != null) return found;
            var rows = draw();
            int w = rows[0].Length, h = rows.Length;
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (palette.TryGetValue(rows[y][x], out var color)) pixels[(h - 1 - y) * w + x] = color;
            return made[name] = Build(name, pixels, w, h, pixelsPerUnit);
        }

        // 위아래로 번갈아 꺾이는 선. 윗줄은 밝고 아랫줄은 어둡다.
        private static Sprite Zigzag(string name, params int[] steps)
        {
            var heights = new List<int>();
            int y = 0, way = 1, low = 0, high = 0;
            foreach (var step in steps)
            {
                for (var i = 0; i < step; i++)
                {
                    heights.Add(y);
                    low = Mathf.Min(low, y);
                    high = Mathf.Max(high, y);
                    y += way;
                }
                way = -way;
            }
            int w = heights.Count, h = high - low + 2;
            var pixels = new Color32[w * h];
            for (var x = 0; x < w; x++) pixels[(heights[x] - low) * w + x] = palette['o'];
            for (var x = 0; x < w; x++) pixels[(heights[x] - low + 1) * w + x] = palette['y'];
            return Build(name, pixels, w, h, BugPixels);
        }

        private static Sprite Build(string name, Color32[] pixels, int w, int h, float pixelsPerUnit, Vector4 border = default)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }
    }
}
