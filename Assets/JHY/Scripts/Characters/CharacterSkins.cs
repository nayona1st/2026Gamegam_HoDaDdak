using System;
using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>커스터마이징에서 캐릭터마다 그린 그림. 이 컴퓨터에 한 장씩 저장하고, 경기에서 그 캐릭터를 고르면 자동으로 입는다.</summary>
    public static class CharacterSkins
    {
        private const string Key = "JHY.Skin.";
        // 한 번 읽은 그림. 화면을 새로 고칠 때마다 저장된 글자를 다시 풀지 않게 한다.
        private static readonly Dictionary<int, byte[]> loaded = new Dictionary<int, byte[]>();

        /// <summary>그 캐릭터의 그림. 그린 적이 없으면 빈 배열.</summary>
        public static byte[] Get(int character) => loaded.TryGetValue(character, out var data) ? data : loaded[character] = Load(character);

        private static byte[] Load(int character)
        {
            try
            {
                var data = Convert.FromBase64String(PlayerPrefs.GetString(Key + character, ""));
                return data.Length <= PartDrawing.MaxBytes ? data : Array.Empty<byte>();
            }
            catch (FormatException)
            {
                Debug.LogWarning($"[Skin] {character}번 캐릭터의 그림을 읽지 못해 비워 둡니다.");
                return Array.Empty<byte>();
            }
        }

        public static void Set(int character, byte[] drawing)
        {
            loaded[character] = drawing;
            PlayerPrefs.SetString(Key + character, Convert.ToBase64String(drawing));
            PlayerPrefs.Save();
        }
    }
}
