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
            public Sprite Full;
        }

        private static readonly Dictionary<ulong, Entry> entries = new Dictionary<ulong, Entry>();
        private static Sprite bombBranch;

        /// <summary>캐릭터를 꾸민 그림. 몸에 그대로 겹쳐서 붙이는, 판 전체 크기다. 그린 것이 없으면 null.</summary>
        public static Sprite Skin(byte[] drawing) => Find(drawing, false)?.Full;

        /// <summary>고치기 전의 그림을 지운다. 그리는 동안 쌓이지 않게 한다.</summary>
        public static void ForgetSkin(byte[] drawing)
        {
            if (drawing == null || !entries.Remove(Hash(drawing, false), out var entry)) return;
            Destroy(entry);
        }

        /// <summary>뿔 그림. 어떤 색으로 그렸든 빨강이 된다.</summary>
        public static Sprite Horn(byte[] drawing) => Find(drawing, true)?.Full;

        /// <summary>내 눈에만 보이는 내 뿔 그림. 상대의 빨간 뿔과 헷갈리지 않게 초록색이다.</summary>
        public static Sprite MyHorn(byte[] drawing) => Find(drawing, true, true)?.Full;

        /// <summary>'폭탄달린 가지'의 뿔 그림.</summary>
        public static Sprite BombBranch => bombBranch != null ? bombBranch : bombBranch = Resources.Load<Sprite>("BombBranch");

        /// <summary>방에서 나갈 때 모두 지운다.</summary>
        public static void Clear()
        {
            foreach (var entry in entries.Values) Destroy(entry);
            entries.Clear();
        }

        private static void Destroy(Entry entry)
        {
            Object.Destroy(entry.Full);
            Object.Destroy(entry.Texture);
        }

        private static Entry Find(byte[] data, bool horn, bool green = false)
        {
            if (data == null || data.Length == 0) return null;
            var key = Hash(data, horn) ^ (green ? 0x9E3779B97F4A7C15UL : 0UL);
            if (entries.TryGetValue(key, out var entry) && entry.Texture != null) return entry;

            var drawing = horn ? PartDrawing.DecodeHorn(data) : PartDrawing.DecodeSkin(data);
            if (drawing.IsEmpty) return null;
            var texture = PartDrawing.CreateTexture();
            drawing.Render(texture);
            if (green) TurnGreen(texture);
            var center = new Vector2(0.5f, 0.5f);
            var ppu = PartDrawing.TextureSize / PartDrawing.WorldSize;
            entry = new Entry
            {
                Texture = texture,
                Full = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), center, ppu, 0, SpriteMeshType.FullRect),
            };
            entries[key] = entry;
            return entry;
        }

        // 빨강과 초록을 맞바꾸면 빨간 뿔이 밝은 초록 뿔이 된다.
        private static void TurnGreen(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            for (var i = 0; i < pixels.Length; i++) (pixels[i].r, pixels[i].g) = (pixels[i].g, pixels[i].r);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private static ulong Hash(byte[] data, bool horn)
        {
            var hash = horn ? 14695981039346656037UL : 1099511628211UL;
            foreach (var b in data) hash = (hash ^ b) * 1099511628211UL;
            return hash;
        }
    }
}
