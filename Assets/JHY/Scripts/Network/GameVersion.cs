namespace JHY
{
    /// <summary>
    /// 게임의 버전. 서로 다른 실행 파일끼리 만나면 주고받는 데이터를 못 읽어서 오류가 쏟아지고 곤충이 움직이지 않으므로, 방에 들어갈 때 비교한다.
    /// 특성과 캐릭터 목록이 바뀌면 저절로 달라진다.
    /// </summary>
    public static class GameVersion
    {
        /// <summary>통신으로 주고받는 구조(Rpc, BugState, BugBuild, PlayerState)나 맵의 판정을 바꾸면 1을 올린다.</summary>
        private const int Protocol = 7;

        private static string text;

        public static string Text
        {
            get
            {
                if (text != null) return text;
                var hash = 2166136261u;
                Add(ref hash, Protocol.ToString());
                foreach (var trait in EffectDatabase.All) Add(ref hash, trait.Name + trait.Cost + trait.Description);
                for (var i = 0; i < CharacterDatabase.Count; i++) Add(ref hash, CharacterDatabase.Get(i).Name);
                return text = hash.ToString("X8");
            }
        }

        private static void Add(ref uint hash, string value)
        {
            foreach (var letter in value) hash = (hash ^ letter) * 16777619u;
        }
    }
}
