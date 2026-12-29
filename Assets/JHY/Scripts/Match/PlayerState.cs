using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace JHY
{
    public enum MatchMode : byte { FreeForAll, Teams }

    /// <summary>대기방과 경기에서 한 자리를 차지한 플레이어. 방장이 쓰고 모두에게 동기화된다.</summary>
    public struct PlayerState : INetworkSerializable, IEquatable<PlayerState>
    {
        public ulong ClientId;
        /// <summary>계정 번호. 방장이 바뀌면 ClientId는 달라지므로 이것으로 자리를 찾아 준다.</summary>
        public FixedString64Bytes PlayerId;
        public FixedString64Bytes Name;
        public byte Team;
        public bool Ready;
        /// <summary>사람 대신 방장의 컴퓨터가 조종하는 자리.</summary>
        public bool IsBot;
        /// <summary>경기 중에 나가면 false. 자리 번호가 바뀌지 않도록 경기가 끝날 때까지 남겨 둔다.</summary>
        public bool Connected;
        /// <summary>이번 점수를 놓고 이긴 판 수.</summary>
        public byte Rounds;
        public byte Points;
        /// <summary>지금까지 받은 코스트의 합.</summary>
        public int Budget;
        /// <summary>이번 점수를 놓고 싸운 판들에서 한 판에 가장 많이 준 피해와 한 판에 가장 많이 맞은 피해(%). 서로 다른 판이어도 된다.</summary>
        public float BestDealt, BestTaken;
        /// <summary>이번 점수를 놓고 싸우는 동안 상대를 떨어뜨린 횟수.</summary>
        public byte Kills;
        /// <summary>지난번 점수가 났을 때 받은 코스트.</summary>
        public int Reward;
        /// <summary>이번 정비에서 상점을 재입고한 횟수.</summary>
        public byte Restocks;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref Ready);
            serializer.SerializeValue(ref IsBot);
            serializer.SerializeValue(ref Connected);
            serializer.SerializeValue(ref Rounds);
            serializer.SerializeValue(ref Points);
            serializer.SerializeValue(ref Budget);
            serializer.SerializeValue(ref BestDealt);
            serializer.SerializeValue(ref BestTaken);
            serializer.SerializeValue(ref Kills);
            serializer.SerializeValue(ref Reward);
            serializer.SerializeValue(ref Restocks);
        }

        public bool Equals(PlayerState other) =>
            ClientId == other.ClientId && PlayerId == other.PlayerId && Name == other.Name && Team == other.Team && Ready == other.Ready && IsBot == other.IsBot && Connected == other.Connected &&
            Rounds == other.Rounds && Points == other.Points && Budget == other.Budget && BestDealt == other.BestDealt && BestTaken == other.BestTaken && Kills == other.Kills && Reward == other.Reward && Restocks == other.Restocks;

        public override bool Equals(object obj) => obj is PlayerState other && Equals(other);
        public override int GetHashCode() => ClientId.GetHashCode();
    }

    /// <summary>모드별 인원, 승리 조건, 코스트 규칙. 조정할 숫자는 여기에 모아 두었다.</summary>
    public static class MatchRules
    {
        public const int MaxPlayers = 4;
        /// <summary>한 점을 얻는 데 필요한 판 수(3판 2선).</summary>
        public const int RoundsPerPoint = 2;

        /// <summary>경기를 시작할 때 받는 코스트.</summary>
        public const int StartCost = 100;
        // 점수가 날 때마다 주고받은 피해에서 이만큼을 코스트로 받고, 상대를 떨어뜨릴 때마다 더 받는다.
        private const float WinnerShare = 0.5f, LoserShare = 0.9f;
        private const int KillReward = 70;
        // 위에서 정한 것을 모두 더한 뒤 이만큼만 준다.
        private const float PayRate = 0.75f;
        // 상점을 처음 재입고하는 값. 같은 정비에서 다시 할 때마다 두 배가 된다.
        private const int RestockCost = 50;

        /// <summary>싸우기 전에 3, 2, 1을 세는 시간.</summary>
        public const float CountSeconds = 3f;

        /// <summary>셈에 앞서 동맹 연출을 보여 주는 시간. 여러 쌍이어도 너무 길어지지 않게 한다.</summary>
        public static float AllySceneSeconds(int pairs) => Mathf.Min(2.6f * pairs, 4.4f);

        public static int MinPlayers(MatchMode mode) => mode == MatchMode.Teams ? 4 : 2;

        /// <summary>이만큼 점수를 얻으면 경기에서 이긴다. 모든 모드가 같다.</summary>
        public const int PointsToFinish = 4;

        /// <summary>이번 정비에서 이미 restocks번 재입고했을 때, 다음 재입고의 값.</summary>
        public static int RestockPrice(int restocks) => RestockCost << Mathf.Min(restocks, 10);

        /// <summary>점수가 났을 때 받는 코스트.</summary>
        /// <param name="damage">한 판에 가장 많이 준 피해와 가장 많이 맞은 피해의 합(%).</param>
        public static int Reward(float damage, bool won, int kills) => Mathf.FloorToInt((damage * (won ? WinnerShare : LoserShare) + KillReward * kills) * PayRate + 0.5f);

        public static string Name(MatchMode mode) => mode == MatchMode.Teams ? "2대2" : "개인전";
    }

    /// <summary>자리별 색. 빨강은 뿔 전용이라 쓰지 않는다.</summary>
    public static class PlayerColors
    {
        private static readonly Color[] Slots =
        {
            new Color(0.96f, 0.76f, 0.2f), new Color(0.35f, 0.66f, 0.95f), new Color(0.42f, 0.78f, 0.42f), new Color(0.72f, 0.5f, 0.92f),
        };

        public static Color Get(int slot) => Slots[Mathf.Clamp(slot, 0, Slots.Length - 1)];
    }
}
