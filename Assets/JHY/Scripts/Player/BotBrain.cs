using UnityEngine;

namespace JHY
{
    /// <summary>
    /// 봇의 조작. 사람과 똑같이 마우스 위치(Aim)와 돌진만 정하고, 방장의 컴퓨터에서만 돌아간다.
    /// 좌표는 TestArena의 픽셀 좌표(아래쪽이 +y)를 쓴다.
    /// </summary>
    public class BotBrain
    {
        // 봇의 실력. 반응과 돌진 간격이 짧고 조준이 덜 빗나갈수록 강하다.
        private class Skill
        {
            public float ReactMin, ReactMax, DashGapMin, DashGapMax;
            /// <summary>조준이 빗나가는 정도(픽셀).</summary>
            public float AimError;
            /// <summary>상대가 움직일 자리를 내다보는 정도(0~1).</summary>
            public float Foresight;
            /// <summary>날아오는 돌진을 보고 피하는지.</summary>
            public bool Dodges;
        }

        private static readonly Skill Normal = new Skill { ReactMin = 0.12f, ReactMax = 0.28f, DashGapMin = 0.15f, DashGapMax = 0.7f, AimError = 32f, Foresight = 0.7f };
        private static readonly Skill Strongest = new Skill { ReactMin = 0.02f, ReactMax = 0.05f, DashGapMin = 0f, DashGapMax = 0.04f, AimError = 3f, Foresight = 1f, Dodges = true };

        private const float DashRange = 300f, DashTravel = 320f;
        // 이 거리 안에서 나를 향해 돌진해 오면 피한다.
        private const float DodgeRange = 240f;
        private const float EdgeMargin = 70f;

        private readonly TestBug bug;
        private readonly Skill skill;
        private TestBug target;
        private Vector2 error, goal;
        private float thinkAt, dashAt, retreatUntil;

        /// <param name="strongest">아주 어려운 봇인지.</param>
        public BotBrain(TestBug owner, bool strongest)
        {
            bug = owner;
            skill = strongest ? Strongest : Normal;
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

            if (skill.Dodges && Dodge(island)) return;
            if (Time.time >= thinkAt)
            {
                thinkAt = Time.time + Random.Range(skill.ReactMin, skill.ReactMax);
                target = FindTarget();
                error = Random.insideUnitCircle * skill.AimError;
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

        // 나를 향해 돌진해 오는 상대가 있으면 섬 가운데 쪽 위로 비켜난다. 피하는 중이면 true.
        private bool Dodge(Rect island)
        {
            foreach (var other in TestBug.BySlot)
            {
                if (other == null || other == bug || !other.IsSpawned || !other.Health.IsAlive || other.Dash <= 0f || TestArena.Friends(bug.Slot, other.Slot)) continue;
                var gap = new Vector2(bug.X - other.X, bug.Y - other.Y);
                var speed = new Vector2(other.Vx, other.Vy);
                if (gap.magnitude > DodgeRange || Vector2.Dot(gap.normalized, speed.normalized) < 0.75f) continue;

                var side = bug.X < island.center.x ? 1f : -1f;
                var away = new Vector2(bug.X + side * 150f, bug.Y - 260f);
                bug.Aim = TestArena.ToWorld(away.x, away.y);
                if (CanDash && gap.magnitude < DodgeRange * 0.7f) bug.RequestDash(TestArena.ToWorld(away.x, away.y));
                return true;
            }
            return false;
        }

        // 가까운 상대를 고르되, 많이 맞아서 날리기 쉬운 상대를 조금 더 노린다.
        private TestBug FindTarget()
        {
            TestBug best = null;
            var bestScore = float.MaxValue;
            foreach (var other in TestBug.BySlot)
            {
                if (other == null || other == bug || !other.IsSpawned || !other.Health.IsAlive || other.IsReviving) continue;
                if (TestArena.Friends(bug.Slot, other.Slot)) continue;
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
            dashAt = Time.time + Random.Range(skill.DashGapMin, skill.DashGapMax);
        }

        // 도착할 때쯤 상대가 있을 자리
        private Vector2 Lead()
        {
            var seconds = Mathf.Clamp(Distance(target) / 860f, 0f, 0.3f) * skill.Foresight;
            return new Vector2(target.X + target.Vx * seconds, target.Y + target.Vy * seconds);
        }

        private float Distance(TestBug other) => Vector2.Distance(new Vector2(bug.X, bug.Y), new Vector2(other.X, other.Y));

        private bool CanDash => bug.Stagger <= 0f && (bug.Grounded ? bug.DashCooldown <= 0f : !bug.Stats.NoAirDash && bug.AirDashes > 0 && bug.AirCooldown <= 0f);
    }
}
