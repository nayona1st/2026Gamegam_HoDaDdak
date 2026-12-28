using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 봇의 조작. 사람과 똑같이 마우스 위치(Aim)와 돌진만 정하고, 방장의 컴퓨터에서만 돌아간다.
    /// 좌표는 TestArena의 픽셀 좌표(아래쪽이 +y)를 쓴다.
    /// </summary>
    public class BotBrain
    {
        // 숫자를 줄이면 반응이 빨라져서 강해진다.
        private const float ReactMin = 0.12f, ReactMax = 0.28f;
        private const float DashGapMin = 0.15f, DashGapMax = 0.7f;
        // 조준이 빗나가는 정도(픽셀).
        private const float AimError = 32f;
        private const float DashRange = 300f, DashTravel = 320f;
        private const float EdgeMargin = 70f;

        private readonly TestBug bug;
        private TestBug target;
        private Vector2 error, goal;
        private float thinkAt, dashAt, retreatUntil;

        public BotBrain(TestBug owner)
        {
            bug = owner;
            dashAt = Time.time + Random.Range(0.2f, 0.8f);
        }

        /// <summary>전투 중 매 프레임 한 번 부른다.</summary>
        public void Think()
        {
            var island = TestArena.Instance.Island;
            var outside = Mathf.Max(island.xMin - bug.X, bug.X - island.xMax);
            if (outside > -8f || bug.Y > island.yMin + 6f)
            {
                Recover(island, outside);
                return;
            }

            if (Time.time >= thinkAt)
            {
                thinkAt = Time.time + Random.Range(ReactMin, ReactMax);
                target = FindTarget();
                error = Random.insideUnitCircle * AimError;
                goal = Decide(island);
            }
            bug.Aim = TestArena.ToWorld(goal.x, goal.y);
            if (target != null && Time.time >= retreatUntil) TryAttack(island);
        }

        // 섬 밖으로 날아갔으면 가까운 끝으로 돌아온다. 돌진은 떨어지기 시작했을 때 아껴서 쓴다.
        private void Recover(Rect island, float outside)
        {
            var right = bug.X > island.center.x;
            // 통나무 옆면이나 밑에 있으면 먼저 바깥으로 빠져나와서 올라가야 막히지 않는다.
            var under = outside < 60f && bug.Y > island.yMin + 20f;
            var x = right ? island.xMax : island.xMin;
            x += (right ? 1f : -1f) * (under ? 70f : -EdgeMargin);
            var y = under ? island.yMin - 160f : island.yMin - 90f - Mathf.Max(0f, outside) * 0.45f;
            bug.Aim = TestArena.ToWorld(x, y);

            var falling = bug.Vy > 0f && bug.Y > island.yMin - 50f;
            if (Time.time < dashAt || !CanDash || !falling && outside < 260f) return;
            bug.RequestDash(TestArena.ToWorld(x, y));
            dashAt = Time.time + 0.3f;
        }

        // 가까운 상대를 고르되, 많이 맞아서 날리기 쉬운 상대를 조금 더 노린다.
        private TestBug FindTarget()
        {
            TestBug best = null;
            var bestScore = float.MaxValue;
            foreach (var other in TestBug.BySlot)
            {
                if (other == null || other == bug || !other.IsSpawned || !other.Health.IsAlive || other.IsReviving) continue;
                if (MatchManager.Instance.SameTeam(bug.Slot, other.Slot)) continue;
                var score = Distance(other) - other.Health.Percent.Value * 1.5f - (other == target ? 80f : 0f);
                if (score >= bestScore) continue;
                bestScore = score;
                best = other;
            }
            return best;
        }

        private Vector2 Decide(Rect island)
        {
            if (target == null) return new Vector2(island.center.x, island.yMin - 60f);

            // 상대가 섬 밖이면 쫓아 나가지 않고 끝에서 기다린다.
            var edge = Mathf.Clamp(target.X, island.xMin + EdgeMargin, island.xMax - EdgeMargin);
            if (Mathf.Abs(edge - target.X) > EdgeMargin + 10f) return new Vector2(edge, Mathf.Min(target.Y, island.yMin - 40f));

            // 돌진을 못 쓰는 동안 가까이 있으면 가끔 물러난다.
            if (Time.time >= retreatUntil && bug.DashCooldown > 0.35f && Distance(target) < 170f && Random.value < 0.3f)
                retreatUntil = Time.time + Random.Range(0.25f, 0.5f);
            if (Time.time < retreatUntil)
            {
                var away = bug.X < target.X ? -1f : 1f;
                // 끝에 몰렸으면 물러나지 않고 상대 위로 넘어간다.
                if (bug.X + away * 220f < island.xMin || bug.X + away * 220f > island.xMax) return new Vector2(bug.X - away * 260f, target.Y - 160f);
                return new Vector2(bug.X + away * 240f, bug.Y - 40f);
            }
            return Lead() + error;
        }

        private void TryAttack(Rect island)
        {
            if (Time.time < dashAt || !CanDash || Distance(target) > DashRange) return;
            var at = Lead() + error;
            var direction = (at - new Vector2(bug.X, bug.Y)).normalized;
            var end = bug.X + direction.x * DashTravel;
            // 빗나갔을 때 섬 밖으로 나가는 돌진은 하지 않는다.
            if (end < island.xMin - 40f || end > island.xMax + 40f) return;
            bug.RequestDash(TestArena.ToWorld(at.x, at.y));
            dashAt = Time.time + Random.Range(DashGapMin, DashGapMax);
        }

        // 도착할 때쯤 상대가 있을 자리
        private Vector2 Lead()
        {
            var seconds = Mathf.Clamp(Distance(target) / 860f, 0f, 0.3f) * 0.7f;
            return new Vector2(target.X + target.Vx * seconds, target.Y + target.Vy * seconds);
        }

        private float Distance(TestBug other) => Vector2.Distance(new Vector2(bug.X, bug.Y), new Vector2(other.X, other.Y));

        private bool CanDash => bug.Stagger <= 0f && (bug.Grounded ? bug.DashCooldown <= 0f : bug.AirDashes > 0 && bug.AirCooldown <= 0f);
    }
}
