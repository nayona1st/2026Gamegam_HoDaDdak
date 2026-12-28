using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 그림 데이터를 스프라이트로 만들어 돌려준다. 만드는 데 시간이 걸리므로 같은 그림은 한 번만 만들어서 판마다 다시 쓴다.
    /// </summary>
    public static class PartSprites
    {
        private class Entry
        {
            public Texture2D Texture;
            public Sprite Full, Icon;
        }

        private static readonly Dictionary<ulong, Entry> entries = new Dictionary<ulong, Entry>();
        private static Sprite special;

        /// <summary>곤충 몸에 그대로 겹쳐서 붙이는, 판 전체 크기의 그림.</summary>
        public static Sprite Full(byte[] drawing) => Find(drawing, false)?.Full;

        /// <summary>빈 공간을 잘라 크게 보여 주는 그림.</summary>
        public static Sprite Icon(byte[] drawing) => Find(drawing, false)?.Icon;

        /// <summary>목록과 상점에 보여 줄 그림. 특별 파츠는 정해진 그림을 쓴다.</summary>
        public static Sprite IconOf(CraftedPart part)
        {
            if (!part.IsSpecial) return Icon(part.Drawing);
            return special != null ? special : special = Resources.Load<Sprite>("SpecialPart");
        }

        /// <summary>뿔 그림. 어떤 색으로 그렸든 빨강이 된다.</summary>
        public static Sprite Horn(byte[] drawing) => Find(drawing, true)?.Full;

        /// <summary>방에서 나갈 때 모두 지운다.</summary>
        public static void Clear()
        {
            foreach (var entry in entries.Values)
            {
                Object.Destroy(entry.Full);
                Object.Destroy(entry.Icon);
                Object.Destroy(entry.Texture);
            }
            entries.Clear();
        }

        private static Entry Find(byte[] data, bool horn)
        {
            if (data == null || data.Length == 0) return null;
            var key = Hash(data, horn);
            if (entries.TryGetValue(key, out var entry) && entry.Texture != null) return entry;

            var drawing = horn ? PartDrawing.DecodeHorn(data) : PartDrawing.DecodePart(data);
            if (drawing.IsEmpty) return null;
            var texture = PartDrawing.CreateTexture();
            drawing.Render(texture);
            var center = new Vector2(0.5f, 0.5f);
            var ppu = PartDrawing.TextureSize / PartDrawing.WorldSize;
            entry = new Entry
            {
                Texture = texture,
                Full = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), center, ppu, 0, SpriteMeshType.FullRect),
                Icon = Sprite.Create(texture, drawing.PixelBounds(), center, ppu, 0, SpriteMeshType.FullRect),
            };
            entries[key] = entry;
            return entry;
        }

        private static ulong Hash(byte[] data, bool horn)
        {
            var hash = horn ? 14695981039346656037UL : 1099511628211UL;
            foreach (var b in data) hash = (hash ^ b) * 1099511628211UL;
            return hash;
        }
    }
}
