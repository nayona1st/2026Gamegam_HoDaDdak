using Unity.Netcode;
using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 넉백 배율과 탈락 여부의 동기화. 어떤 곤충 프리팹에든 붙여서 쓸 수 있다.
    /// 체력은 없다. 맞을 때마다 배율이 오르고, 배율이 높을수록 멀리 날아가며, 맵 밖으로 떨어지면 탈락한다.
    /// </summary>
    public class BugHealth : NetworkBehaviour
    {
        public const float MaxPercent = 999f;

        /// <summary>0이면 넉백 1배, 100이면 2배, 200이면 3배.</summary>
        public readonly NetworkVariable<float> Percent = new NetworkVariable<float>();
        private readonly NetworkVariable<bool> eliminated = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> slot = new NetworkVariable<byte>();
        private byte assignedSlot;
        private float startPercent;

        /// <summary>몇 번 자리의 곤충인지. 봇의 곤충은 방장 소유라서 주인으로는 구분할 수 없다.</summary>
        public int Slot => IsServer ? assignedSlot : slot.Value;
        public bool IsAlive => !eliminated.Value;

        /// <summary>그 배율일 때 넉백에 곱하는 값.</summary>
        public static float Knockback(float percent) => 1f + percent / 100f;

        /// <summary>자리를 정한다. 방장이 스폰하기 전에 부른다.</summary>
        public void Assign(int value, float percent)
        {
            assignedSlot = (byte)value;
            startPercent = percent;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                slot.Value = assignedSlot;
                Percent.Value = startPercent;
            }
            MatchManager.Instance.RegisterBug(this);
        }

        public override void OnNetworkDespawn()
        {
            if (MatchManager.Instance != null) MatchManager.Instance.UnregisterBug(this);
        }

        /// <summary>배율을 올린다. 음수면 내린다. 방장만, 전투 중에만 적용된다.</summary>
        public void AddPercent(float amount)
        {
            if (!CanChange) return;
            Percent.Value = Mathf.Clamp(Percent.Value + amount, 0f, MaxPercent);
        }

        /// <summary>이번 판에서 탈락시킨다. 방장만, 전투 중에만 적용된다.</summary>
        public void Eliminate()
        {
            if (!CanChange) return;
            eliminated.Value = true;
            MatchManager.Instance.ReportDeath(Slot);
        }

        private bool CanChange => IsServer && IsAlive && MatchManager.Instance.Phase == MatchPhase.Fight;
    }
}
