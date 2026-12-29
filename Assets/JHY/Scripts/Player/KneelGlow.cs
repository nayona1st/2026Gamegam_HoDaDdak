using UnityEngine;

namespace JHY
{
    /// <summary>'추진력을 얻기 위함'을 낀 곤충이 힘을 모으는 모습을 모두의 화면에 보여 준다. TestBug가 실행 중에 붙인다.</summary>
    public class KneelGlow : MonoBehaviour
    {
        private const float BlinkSeconds = 0.09f;

        private TestBug bug;
        private PixelEffects.Item flame;
        private bool wasFull;

        private void Awake() => bug = GetComponent<TestBug>();

        private void OnDisable() => Drop();

        private void LateUpdate()
        {
            var match = MatchManager.Instance;
            var power = bug.KneelPower;
            var active = power > 0f && bug.IsSpawned && bug.Stats.Kneel > 0 && bug.Health.IsAlive && !bug.IsReviving && match != null && match.Phase == MatchPhase.Fight && TestEffects.Instance != null;
            if (!active)
            {
                Drop();
                return;
            }

            if (flame == null) flame = TestEffects.Instance.HoldFlame();
            flame.At = transform.position;
            flame.Power = power;
            TestEffects.Instance.Rumble(4f * power);
            var full = power >= 1f;
            if (full && !wasFull) TestEffects.Instance.KneelFull(transform.position, bug.IsMine);
            if (full && (int)(Time.time / BlinkSeconds) % 2 == 0) bug.Visual.Shine(0.05f);
            wasFull = full;
        }

        private void Drop()
        {
            wasFull = false;
            if (flame == null) return;
            if (TestEffects.Instance != null) TestEffects.Instance.DropOrb(flame);
            flame = null;
        }
    }
}
