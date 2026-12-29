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

        // 테두리를 두른 그림마다 잔상으로 쓸 하얀 점무늬 그림
        private static readonly Dictionary<Sprite, Sprite> ghosts = new Dictionary<Sprite, Sprite>();

        // 내 곤충 뒤에 깔 하얀 실루엣. 몸보다 사방으로 HaloSize만큼 크다.
        private static readonly Dictionary<Sprite, Sprite> halos = new Dictionary<Sprite, Sprite>();
        private const int HaloSize = 4;

        /// <summary>몸보다 조금 큰 하얀 실루엣. 따로 만들어 둔 것이 없으면 null.</summary>
        public static Sprite HaloOf(Sprite sprite) => sprite != null && halos.TryGetValue(sprite, out var halo) ? halo : null;

        /// <summary>점무늬 잔상 그림. 따로 만들어 둔 것이 없으면 null.</summary>
        public static Sprite GhostOf(Sprite sprite) => sprite != null && ghosts.TryGetValue(sprite, out var ghost) ? ghost : null;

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

        /// <summary>캐릭터 목록에 없는 그림 한 장으로 만든다. 연습장의 더미가 쓴다.</summary>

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

            var dots = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (to[y * w + x].a > 127 && (x / 2 + y / 2) % 2 == 0) dots[y * w + x] = new Color32(255, 255, 255, 255);

            var made = Build(source.name, to, w, h, info);
            ghosts[made] = Build(source.name + " Ghost", dots, w, h, info);
            halos[made] = BuildHalo(source.name + " Halo", to, w, h, info);
            return made;
        }

        private static Sprite BuildHalo(string name, Color32[] body, int w, int h, CharacterInfo info)
        {
            int wide = w + HaloSize * 2, tall = h + HaloSize * 2;
            var pixels = new Color32[wide * tall];
            var white = new Color32(255, 255, 255, 255);
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    if (body[y * w + x].a <= 127) continue;
                    // 모서리가 뾰족하지 않게 귀퉁이를 뺀 네모로 부풀린다.
                    for (var dy = -HaloSize; dy <= HaloSize; dy++)
                        for (var dx = -HaloSize; dx <= HaloSize; dx++)
                            if (Mathf.Abs(dx) + Mathf.Abs(dy) <= HaloSize + 1) pixels[(y + dy + HaloSize) * wide + x + dx + HaloSize] = white;
                }
            // 판이 커진 만큼 기준점을 옮겨야 몸과 겹친다.
            var pivot = new Vector2((info.Pivot.x * w + HaloSize) / wide, (info.Pivot.y * h + HaloSize) / tall);
            return Build(name, pixels, wide, tall, pivot, info.PixelsPerUnit);
        }

        private static Sprite Build(string name, Color32[] pixels, int w, int h, CharacterInfo info) => Build(name, pixels, w, h, info.Pivot, info.PixelsPerUnit);

        private static Sprite Build(string name, Color32[] pixels, int w, int h, Vector2 pivot, float pixelsPerUnit)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, w, h), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
