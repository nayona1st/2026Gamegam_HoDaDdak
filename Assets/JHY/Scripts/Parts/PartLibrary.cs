using System;
using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>플레이어가 만든 파츠 하나.</summary>
    [Serializable]
    public class CraftedPart
    {
        public int Id;
        public string Name;
        public byte[] Effects;
        public byte[] Drawing;

        /// <summary>제작할 수 없고 정해진 그림을 쓰는 파츠.</summary>
        public bool IsSpecial => Id == PartLibrary.SpecialId;

        /// <summary>효과 3개의 가격을 더한 값.</summary>
        public int Cost
        {
            get
            {
                var total = 0;
                foreach (var id in Effects) total += EffectDatabase.Get(id).Cost;
                return total;
            }
        }
    }

    /// <summary>메인 메뉴에서 만든 파츠를 이 컴퓨터에 저장한다. 경기 상점에는 여기 있는 파츠만 나온다.</summary>
    public static class PartLibrary
    {
        public const int MaxNameLength = 10;
        public const int SpecialId = -2;
        private const string Key = "JHY.CraftedParts";

        /// <summary>맹2쌤의 가호. 누구나 상점에서 살 수 있고, 그릴 수 없으며, 곤충에게는 보이지 않는다.</summary>
        public static readonly CraftedPart Special = new CraftedPart
        {
            Id = SpecialId, Name = "맹2쌤의 가호", Effects = new[] { EffectDatabase.Revive, EffectDatabase.Blank, EffectDatabase.Blank }, Drawing = Array.Empty<byte>(),
        };

        /// <summary>'레로레로레로'의 기본 그림. 빨강은 뿔 전용이라 보라색 체리다.</summary>
        public static byte[] Cherry()
        {
            const byte fruit = 6, stem = 4;
            var drawing = new PartDrawing();
            void Add(byte color, params float[] line) => drawing.Strokes.AddRange(PartDrawing.FromLines(color, line).Strokes);
            foreach (var x in new[] { -16f, 14f })
                foreach (var r in new[] { 11f, 6f, 1.5f })
                {
                    var circle = new float[26];
                    for (var i = 0; i < 13; i++)
                    {
                        circle[i * 2] = x + r * Mathf.Cos(i * Mathf.PI / 6f);
                        circle[i * 2 + 1] = -36f + r * Mathf.Sin(i * Mathf.PI / 6f);
                    }
                    Add(fruit, circle);
                }
            Add(stem, -16, -47, -10, -60, 2, -72);
            Add(stem, 14, -47, 11, -60, 2, -72);
            Add(stem, 2, -72, 12, -80, 24, -78, 14, -71, 2, -72);
            return drawing.Encode();
        }

        [Serializable]
        private class SaveData
        {
            public int NextId = 1;
            public List<CraftedPart> Parts = new List<CraftedPart>();
        }

        private static SaveData data;

        private static SaveData Data => data ??= Load();

        public static IReadOnlyList<CraftedPart> Parts => Data.Parts;

        public static CraftedPart Find(int id) => id == SpecialId ? Special : Data.Parts.Find(p => p.Id == id);

        /// <summary>그 효과를 앞으로 몇 개의 파츠에 더 넣을 수 있는지. 고치는 중인 파츠는 빼고 센다.</summary>
        public static int UsesLeft(byte effect, int exceptPart = -1)
        {
            var left = EffectDatabase.UsesPerEffect;
            foreach (var part in Data.Parts)
                if (part.Id != exceptPart && Array.IndexOf(part.Effects, effect) >= 0) left--;
            return left;
        }

        /// <summary>새 파츠를 넣거나, 번호가 있으면 그 파츠를 바꾼다. 저장된 파츠를 돌려준다.</summary>
        public static CraftedPart Save(int id, string name, byte[] effects, byte[] drawing)
        {
            var part = Find(id);
            if (part == null)
            {
                part = new CraftedPart { Id = Data.NextId++ };
                Data.Parts.Add(part);
            }
            part.Name = name;
            part.Effects = effects;
            part.Drawing = drawing;
            Store();
            return part;
        }

        /// <summary>파츠를 없앤다. 넣었던 효과는 다시 쓸 수 있다.</summary>
        public static void Destroy(int id)
        {
            if (Data.Parts.RemoveAll(p => p.Id == id) > 0) Store();
        }

        private static void Store()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        private static SaveData Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (json.Length == 0) return new SaveData();
            try
            {
                var loaded = JsonUtility.FromJson<SaveData>(json);
                // 효과 목록이 바뀌어 읽을 수 없는 파츠는 버린다.
                loaded.Parts.RemoveAll(p => p.Effects == null || p.Effects.Length != EffectDatabase.PerPart || Array.Exists(p.Effects, e => e >= EffectDatabase.Count));
                return loaded;
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("[Part] 저장된 파츠를 읽지 못해 처음 상태로 시작합니다.");
                return new SaveData();
            }
        }
    }
}
