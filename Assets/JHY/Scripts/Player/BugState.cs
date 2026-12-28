using Unity.Netcode;

namespace JHY
{
    /// <summary>방장이 1초에 60번 보내는 곤충의 상태. 손님은 이것으로 남의 곤충을 그리고, 내 곤충의 예측을 바로잡는다.</summary>
    public struct BugState : INetworkSerializeByMemcpy
    {
        /// <summary>방장의 시각.</summary>
        public float Time;
        /// <summary>여기까지의 입력이 계산에 들어갔다(보낸 사람의 시계).</summary>
        public float InputTime;
        public float X, Y, Vx, Vy, Rot;
        public float Dash, DashCooldown, AirCooldown, Stagger, Hop, ShockTimer, BoostTimer, ReviveTimer;
        public byte AirDashes;
        /// <summary>마지막으로 받은 돌진의 번호.</summary>
        public byte DashSeen;
        public bool FacingRight, Grounded;
    }
}
