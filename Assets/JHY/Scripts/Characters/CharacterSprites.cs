using System;
using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 캐릭터 그림에 자리 색 테두리를 두른 것. 같은 캐릭터끼리 싸워도 누가 누구인지 구분된다.
    /// 캐릭터와 자리마다 한 번만 만들어서 계속 쓴다.
    /// </summary>
    public class CharacterSprites
    {
        public Sprite[] Idle, Jump;

        private static readonly Dictionary<int, CharacterSprites> cache = new Dictionary<int, CharacterSprites>();

        public static CharacterSprites Get(int character, int slot)
        {
            slot = Mathf.Clamp(slot, 0, MatchRules.MaxPlayers - 1);
            var key = character * MatchRules.MaxPlayers + slot;
            if (cache.TryGetValue(key, out var found) && found.Idle[0] != null) return found;

            var info = CharacterDatabase.Get(character);
            var color = PlayerColors.Get(slot);
            var made = info.SlotSprites.Length > 0
                ? new CharacterSprites { Idle = new[] { info.SlotSprites[Mathf.Min(slot, info.SlotSprites.Length - 1)] }, Jump = Array.Empty<Sprite>() }
                : new CharacterSprites { Idle = Array.ConvertAll(info.Idle, s => Outline(s, info, color)), Jump = Array.ConvertAll(info.Jump, s => Outline(s, info, color)) };
            cache[key] = made;
            return made;
        }

        private static Sprite Outline(Sprite source, CharacterInfo info, Color32 color)
        {
            var area = source.rect;
            int w = (int)area.width, h = (int)area.height;
            Color32[] pixels = source.texture.GetPixels32();
            var from = new Color32[w * h];
            for (var y = 0; y < h; y++) Array.Copy(pixels, ((int)area.y + y) * source.texture.width + (int)area.x, from, y * w, w);

            var to = (Color32[])from.Clone();
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (from[y * w + x].a > 127) continue;
                    if (x > 0 && from[y * w + x - 1].a > 127 || x < w - 1 && from[y * w + x + 1].a > 127 ||
                        y > 0 && from[(y - 1) * w + x].a > 127 || y < h - 1 && from[(y + 1) * w + x].a > 127) to[y * w + x] = color;
                }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = source.name };
            texture.SetPixels32(to);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), info.Pivot, info.PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
