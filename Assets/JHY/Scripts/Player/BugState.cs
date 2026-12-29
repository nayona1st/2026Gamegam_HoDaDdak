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
        /// <summary>타격 멈춤과 슬로모션으로 방장이 멈춘 시간의 합(지금 멈춘 것이 끝날 때까지). 손님도 이만큼 같이 멈춘다.</summary>
        public float Paused;
        public float X, Y, Vx, Vy, Rot;
        public float Dash, DashCooldown, AirCooldown, Stagger, Hop, ShockTimer, BoostTimer, ReviveTimer, WeakTimer;
        /// <summary>에네르기파를 모은 시간과, 다시 쓸 때까지 남은 시간.</summary>
        public float LaserCharge, LaserWait;
        public byte AirDashes;
        /// <summary>마지막으로 받은 돌진의 번호.</summary>
        public byte DashSeen;
        /// <summary>이번 판에 돌진한 횟수(256에서 다시 0). '고구마 100개'의 확률을 방장과 똑같이 정하는 데 쓴다.</summary>
        public byte Dashes;
        /// <summary>'추진력을 얻기 위함'으로 모으고 있는 힘(0~100). 모두의 화면에 불꽃을 보여 주는 데만 쓴다.</summary>
        public byte KneelPower;
        public bool FacingRight, Grounded;
    }
}
