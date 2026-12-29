namespace JHY
{
    /// <summary>낀 특성을 모두 반영한 전투 수치.</summary>
    public struct BugStats
    {
        public const float BaseToughness = 100f, BaseAttack = 10f;

        /// <summary>맷집. 높을수록 맞을 때 넉백 배율이 덜 오른다. 200이면 절반만 오른다.</summary>
        public float Toughness;
        public float Attack;
        public float DashSpeed;
        /// <summary>돌진 대기시간 배율.</summary>
        public float DashCooldown;
        public float MoveSpeed;
        public float Jump;
        /// <summary>주는 피해 배율.</summary>
        public float DamageDealt;
        /// <summary>받는 피해 배율.</summary>
        public float DamageTaken;
        public float KnockbackDealt;
        public float KnockbackTaken;
        public float DodgeChance;
        public float LifeSteal;
        /// <summary>돌진할 때마다 오르는 내 넉백 배율.</summary>
        public float DashSelfPercent;
        /// <summary>돌진 대기와, 다시 때리기까지 걸리는 시간의 배율.</summary>
        public float AttackInterval;
        /// <summary>뿔의 크기 배율.</summary>
        public float HornSize;
        /// <summary>해당 효과를 낀 개수.</summary>
        public int Spray, Electric, Justice, Rero, Gun, Infested, CounterCharge, Kneel, Revive,
            SweetPotato, Comrade, Beggar, Shockwave, Laser, Trouble, Lucky, Melona, Stun;
        /// <summary>켜지거나 꺼지기만 하는 효과.</summary>
        public bool BackHorn, Spinning, Wings, Elytra, BombBranch, FreeDash, Alliance, Ger, Suplex, Jam, SixSeven, Drunk, Jackpot;

        /// <summary>공중에서는 돌진할 수 없는지.</summary>
        public bool NoAirDash => Elytra;

        public static BugStats From(BugBuild build)
        {
            var stats = new BugStats
            {
                Toughness = BaseToughness, Attack = BaseAttack, DashSpeed = 1f, DashCooldown = 1f, MoveSpeed = 1f, Jump = 1f,
                DamageDealt = 1f, DamageTaken = 1f, KnockbackDealt = 1f, KnockbackTaken = 1f, AttackInterval = 1f, HornSize = 1f,
            };
            if (build.Traits == null) return stats;

            // 더하는 능력치를 먼저 모두 더하고, 배율은 나중에 곱한다. 공격력 증가율끼리는 더한다.
            float attackBonus = 1f, toughnessScale = 1f;
            for (var i = 0; i < build.Traits.Length; i++)
            {
                // 빼 둔 특성의 효과는 나오지 않는다.
                if (!build.IsOn(i)) continue;
                switch (build.Traits[i])
                {
                    case EffectDatabase.Spray: stats.Spray++; break;
                    case EffectDatabase.Electric: stats.Electric++; break;
                    case EffectDatabase.Justice: stats.Justice++; break;
                    case EffectDatabase.Dodge:
                        stats.DodgeChance = 1f - (1f - stats.DodgeChance) * 0.75f;
                        stats.DamageTaken *= 1.3f;
                        break;
                    case EffectDatabase.BestDefense:
                        stats.DamageTaken *= 0.5f;
                        stats.DashSpeed *= 0.5f;
                        break;
                    case EffectDatabase.LifeForBattle:
                        attackBonus += 1f;
                        stats.DashSelfPercent += 15f;
                        break;
                    case EffectDatabase.BambooSpear:
                        attackBonus += 2f;
                        toughnessScale *= 0.5f;
                        break;
                    case EffectDatabase.IceLegs:
                        stats.DamageDealt *= 1.2f;
                        stats.DashSpeed *= 0.5f;
                        break;
                    case EffectDatabase.Poop: stats.BackHorn = true; break;
                    case EffectDatabase.Rero: stats.Rero++; break;
                    case EffectDatabase.Gun: stats.Gun++; break;
                    case EffectDatabase.TeamPang:
                        stats.DashSpeed *= 3.5f;
                        stats.DashCooldown *= 4f;
                        break;
                    case EffectDatabase.Golden:
                        attackBonus += 0.8f;
                        stats.Spinning = true;
                        break;
                    case EffectDatabase.Infested: stats.Infested++; break;
                    case EffectDatabase.CounterCharge: stats.CounterCharge++; break;
                    case EffectDatabase.Kneel: stats.Kneel++; break;
                    case EffectDatabase.Wings:
                        stats.Wings = true;
                        stats.KnockbackTaken *= 1.15f;
                        break;
                    case EffectDatabase.Elytra: stats.Elytra = true; break;
                    case EffectDatabase.Revive: stats.Revive++; break;
                    case EffectDatabase.LifeSteal: stats.LifeSteal += 0.25f; break;
                    case EffectDatabase.Tough20: stats.Toughness += 20f; break;
                    case EffectDatabase.Tough50: stats.Toughness += 50f; break;
                    case EffectDatabase.Attack2: stats.Attack += 2f; break;
                    case EffectDatabase.Attack5: stats.Attack += 5f; break;
                    case EffectDatabase.SweetPotato:
                        stats.DashSpeed *= 1.5f;
                        stats.SweetPotato++;
                        break;
                    case EffectDatabase.DashCooldown: stats.DashCooldown *= 0.85f; break;
                    case EffectDatabase.MoveSpeed: stats.MoveSpeed *= 1.15f; break;
                    case EffectDatabase.Jump: stats.Jump *= 1.1f; break;
                    case EffectDatabase.Armor: stats.DamageTaken *= 0.9f; break;
                    case EffectDatabase.Heavy: stats.KnockbackTaken *= 0.75f; break;
                    case EffectDatabase.Push: stats.KnockbackDealt *= 1.25f; break;
                    case EffectDatabase.Fat:
                        stats.DashSpeed *= 0.5f;
                        stats.KnockbackTaken *= 0.5f;
                        break;
                    case EffectDatabase.Swift: stats.MoveSpeed *= 1.3f; break;
                    case EffectDatabase.Comrade: stats.Comrade++; break;
                    case EffectDatabase.Beggar: stats.Beggar++; break;
                    case EffectDatabase.Fast: stats.AttackInterval *= 0.5f; break;
                    case EffectDatabase.Shockwave: stats.Shockwave++; break;
                    case EffectDatabase.Stun:
                        stats.Stun++;
                        stats.DamageDealt *= 0.9f;
                        break;
                    case EffectDatabase.Jackpot: stats.Jackpot = true; break;
                    case EffectDatabase.Laser: stats.Laser++; break;
                    case EffectDatabase.Trouble: stats.Trouble++; break;
                    case EffectDatabase.Lucky: stats.Lucky++; break;
                    case EffectDatabase.Alliance: stats.Alliance = true; break;
                    case EffectDatabase.BigHorn: stats.HornSize *= 1.25f; break;
                    case EffectDatabase.Talk:
                        stats.AttackInterval *= 0.1f;
                        stats.DamageDealt *= 0.15f;
                        stats.KnockbackDealt *= 0.25f;
                        break;
                    case EffectDatabase.BombBranch: stats.BombBranch = true; break;
                    case EffectDatabase.FreeDash:
                        stats.DashSpeed *= 0.8f;
                        stats.FreeDash = true;
                        break;
                    case EffectDatabase.SmallHorn:
                        stats.HornSize *= 0.5f;
                        stats.DamageDealt *= 1.25f;
                        stats.KnockbackDealt *= 1.25f;
                        break;
                    case EffectDatabase.Ger:
                        stats.Ger = true;
                        stats.KnockbackTaken *= 1.5f;
                        break;
                    case EffectDatabase.Diet:
                        stats.DashSpeed *= 1.5f;
                        stats.KnockbackTaken *= 1.5f;
                        break;
                    case EffectDatabase.Suplex: stats.Suplex = true; break;
                    case EffectDatabase.Jam: stats.Jam = true; break;
                    case EffectDatabase.SixSeven: stats.SixSeven = true; break;
                    case EffectDatabase.Drunk:
                        attackBonus += 0.2f;
                        stats.KnockbackDealt *= 1.2f;
                        stats.DamageTaken *= 0.8f;
                        stats.Drunk = true;
                        break;
                    case EffectDatabase.Melona: stats.Melona++; break;
                }
            }
            stats.Toughness *= toughnessScale;
            stats.Attack *= attackBonus;
            return stats;
        }
    }
}
