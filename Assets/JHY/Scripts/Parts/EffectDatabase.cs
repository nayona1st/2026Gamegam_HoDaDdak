using System.Collections.Generic;

namespace JHY
{
    /// <summary>능력 효과는 싸우는 방식을 바꾸고, 능력치 효과는 수치만 올린다. 특별 효과는 제작할 수 없다.</summary>
    public enum EffectKind : byte { Ability, Stat, Special }

    public class EffectInfo
    {
        public byte Id;
        public EffectKind Kind;
        public string Name;
        /// <summary>카드처럼 좁은 곳에 쓰는 짧은 이름.</summary>
        public string Short;
        public string Description;
        public int Cost;
    }

    /// <summary>
    /// 파츠에 넣을 수 있는 효과 목록. 이름과 수치는 기획서를 따르고 가격은 기획서의 2배다.
    /// 수치는 BugStats, 행동은 TestArena에 있다. 저장된 파츠가 번호를 쓰므로 순서를 바꾸지 말고 뒤에 추가한다.
    /// </summary>
    public static class EffectDatabase
    {
        /// <summary>파츠 하나에 넣는 효과 수.</summary>
        public const int PerPart = 3;
        /// <summary>효과 하나를 넣을 수 있는 파츠 수. 파츠를 파괴하면 돌아온다.</summary>
        public const int UsesPerEffect = 2;
        public const int Count = 33;
        /// <summary>만들 수 있는 파츠와, 한 번에 낄 수 있는 파츠의 최대 수.</summary>
        public const int MaxParts = 14;

        public const byte Spray = 0, Electric = 1, Taunt = 2, Dodge = 3, BestDefense = 4, Justice = 5,
            LifeForBattle = 6, BambooSpear = 7, Poop = 8, IceLegs = 9, LifeSteal = 10,
            Tough20 = 11, Tough50 = 12, Attack2 = 13, Attack5 = 14, DashSpeed = 15, DashCooldown = 16,
            MoveSpeed = 17, Jump = 18, Armor = 19, Heavy = 20, Push = 21,
            Rero = 22, Gun = 23, TeamPang = 24, Golden = 25, Infested = 26, CounterCharge = 27,
            Kneel = 28, Wings = 29, Elytra = 30, Revive = 31, Blank = 32;

        public static readonly EffectInfo[] All =
        {
            Ability(Spray, "에프킬라", 170, "10초마다 마우스 방향으로 분사. 2씩 10회 피해, 이번 판 내내 공격력 25% 감소"),
            Ability(Electric, "전기지짐이", 80, "맞은 상대의 돌진속도 20% 감소(3초)"),
            Ability(Taunt, "줴줴이야", 2, "이기면 이 파츠의 그림이 화면에 크게 뜸"),
            Ability(Dodge, "산셴부", 30, "50% 확률로 회피, 받는 피해 2배"),
            Ability(BestDefense, "최고의 공격은 방어", 50, "받는 피해 50% 감소, 돌진속도 50% 감소"),
            Ability(Justice, "내가 하늘에 서겠다", 60, "공중 돌진 피해 25% 증가, 돌진 후 착지마다 받는 피해 4% 증가"),
            Ability(LifeForBattle, "내 목숨을 아이어에", 70, "공격력 100% 증가, 돌진할 때마다 내 넉백 배율 +15%"),
            Ability(BambooSpear, "죽창", 90, "공격력 200% 증가, 맷집 75% 감소(배율이 4배 빨리 오름)"),
            Ability(Poop, "나 똥쌋다고…!", 90, "뿔이 뒤에도 달려서 뒤로도 공격함 (2개를 껴도 같음)"),
            Ability(IceLegs, "아오키지", 70, "주는 피해 20% 증가, 돌진속도 50% 감소"),
            Ability(LifeSteal, "엄청 커다란 ㅁㅗ기(오타 아님)", 100, "때려서 올린 배율의 10%만큼 내 배율이 내려감", "엄청 커다란 ㅁㅗ기"),
            Stat(Tough20, "맷집 +20", 20, "맞을 때 넉백 배율이 덜 오름 (기본 맷집 100)"),
            Stat(Tough50, "맷집 +50", 45, "맞을 때 넉백 배율이 훨씬 덜 오름 (기본 맷집 100)"),
            Stat(Attack2, "공격력 +2", 20, "기본 공격력 10에 2를 더함"),
            Stat(Attack5, "공격력 +5", 45, "기본 공격력 10에 5를 더함"),
            Stat(DashSpeed, "고구마 100개", 20, "돌진속도 10% 증가"),
            Stat(DashCooldown, "돌진 대기 -15%", 40, "더 자주 돌진할 수 있음"),
            Stat(MoveSpeed, "이동속도 +15%", 25, "마우스를 더 빨리 따라감"),
            Stat(Jump, "점프력 +10%", 20, "더 높이 뛰어오름"),
            Stat(Armor, "받는 피해 -10%", 35, "맞을 때 넉백 배율이 10% 덜 오름"),
            Stat(Heavy, "밀려남 -25%", 25, "맞아도 덜 날아감"),
            Stat(Push, "밀쳐내기 +25%", 25, "상대를 더 멀리 날림"),
            Ability(Rero, "레로레로레로", 2, "맞히면 레로 소리가 남 (그림을 안 그렸으면 체리를 그려 줌)"),
            Ability(Gun, "비비탄", 130, "1초마다 마우스 방향으로 피해 20짜리 탄 발사. 뿔 공격과 돌진을 못 함"),
            Ability(TeamPang, "우리팀 팽", 240, "돌진속도 250% 증가, 돌진 대기시간 300% 증가"),
            Ability(Golden, "황금장방형", 150, "공격력 80% 증가. 몸이 계속 빠르게 돌고, 보고 있는 쪽으로 돌진함"),
            Ability(Infested, "인페스티드 테란", 320, "떨어지면 폭발해서 상대 모두 배율 +25% (판이 끝났으면 다음 판 시작에 적용)"),
            Ability(CounterCharge, "역돌격", 100, "맞은 뒤 1초 동안 돌진속도 25% 증가"),
            Ability(Kneel, "내가 무릎을 꿇었던 건 추진력을 얻기 위함이었다", 170, "클릭을 누르고 있으면(최대 1초) 힘을 모아 돌진속도가 100%까지 증가", "추진력을 얻기 위함"),
            Ability(Wings, "힘세고 강한 날개", 60, "중력을 받지 않고 마우스를 따라 날아다님"),
            Ability(Elytra, "겉날개", 90, "공중에서 활공함(내려가면 빨라지고, 그 힘으로 올라감). 공중 돌진을 못 함"),
            new EffectInfo { Id = Revive, Kind = EffectKind.Special, Name = "맹2쌤의 가호", Short = "떨어지면 한 번\n발판 위로 부활", Description = "떨어지면 한 번 발판 위로 부활(판마다 1회)", Cost = 400 },
            new EffectInfo { Id = Blank, Kind = EffectKind.Special, Name = "", Short = "", Description = "", Cost = 0 },
        };

        public static EffectInfo Get(byte id) => id < All.Length ? All[id] : null;

        /// <summary>파츠에 든 효과들의 짧은 이름. 빈칸은 뺀다.</summary>
        public static string Names(byte[] effects, string separator)
        {
            var names = new List<string>();
            foreach (var id in effects)
                if (id != Blank) names.Add(Get(id).Short);
            return string.Join(separator, names);
        }

        private static EffectInfo Ability(byte id, string name, int cost, string description, string shortName = null) =>
            new EffectInfo { Id = id, Kind = EffectKind.Ability, Name = name, Short = shortName ?? name, Cost = cost, Description = description };

        private static EffectInfo Stat(byte id, string name, int cost, string description) =>
            new EffectInfo { Id = id, Kind = EffectKind.Stat, Name = name, Short = name, Cost = cost, Description = description };
    }
}
