using System.Text;
using UnityEngine;

namespace JHY
{
    /// <summary>내 닉네임. 이 컴퓨터에 저장해 두고 다음에도 쓴다.</summary>
    public static class Nickname
    {
        public const int MaxLength = 8;
        private const string Key = "JHY.Nickname";

        public static string Saved
        {
            get => Clean(PlayerPrefs.GetString(Key, ""));
            set
            {
                PlayerPrefs.SetString(Key, Clean(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>화면을 깨뜨릴 수 있는 글자(색 태그의 꺾쇠, 줄바꿈, 이모지)를 빼고 길이를 맞춘다.</summary>
        public static string Clean(string text, int maxLength = MaxLength)
        {
            var result = new StringBuilder();
            foreach (var c in (text ?? "").Trim())
                if (c != '<' && c != '>' && !char.IsControl(c) && !char.IsSurrogate(c) && result.Length < maxLength) result.Append(c);
            return result.ToString().Trim();
        }
    }
}
