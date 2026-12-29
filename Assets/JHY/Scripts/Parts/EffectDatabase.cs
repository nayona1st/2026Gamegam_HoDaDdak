namespace JHY
{
    /// <summary>능력 효과는 싸우는 방식을 바꾸고, 능력치 효과는 수치만 올린다. 특별 효과는 정해진 그림을 쓴다.</summary>
    public enum EffectKind : byte { Ability, Stat, Special }

    /// <summary>상점 카드의 그림과 색을 정하는 분류. 여러 가지를 바꾸는 효과는 가장 눈에 띄는 쪽에 넣는다.</summary>
    public enum EffectGroup : byte { Attack, Defense, Knockback, Move, Special }

    public class EffectInfo
    {
        public byte Id;
        public EffectKind Kind;
        public EffectGroup Group;
        public string Name;
        /// <summary>카드처럼 좁은 곳에 쓰는 짧은 이름.</summary>
        public string Short;
        public string Description;
        public int Cost;
    }

    /// <summary>
    /// 상점에서 하나씩 사는 특성 목록. 이름과 수치는 기획서를 따른다. 가격은 능력이 기획서의 2/3이고, 능력치는 따로 정했다.
    /// 수치는 BugStats, 행동은 TestArena에 있다. 번호로 주고받으므로 순서를 바꾸지 말고 뒤에 추가한다.
    /// </summary>
    public static class EffectDatabase
    {
        public const int Count = 57;

        public const byte Spray = 0, Electric = 1, Taunt = 2, Dodge = 3, BestDefense = 4, Justice = 5,
            LifeForBattle = 6, BambooSpear = 7, Poop = 8, IceLegs = 9, LifeSteal = 10,
            Tough20 = 11, Tough50 = 12, Attack2 = 13, Attack5 = 14, SweetPotato = 15, DashCooldown = 16,
            MoveSpeed = 17, Jump = 18, Armor = 19, Heavy = 20, Push = 21,
            Rero = 22, Gun = 23, TeamPang = 24, Golden = 25, Infested = 26, CounterCharge = 27,
            Kneel = 28, Wings = 29, Elytra = 30, Revive = 31, Blank = 32,
            Fat = 33, Swift = 34, Comrade = 35, Beggar = 36, Fast = 37, Shockwave = 38, Stun = 39, Laser = 40,
            Trouble = 41, Lucky = 42, Alliance = 43, BigHorn = 44, Talk = 45, BombBranch = 46, Jackpot = 47, FreeDash = 48,
            SmallHorn = 49, Ger = 50, Diet = 51, Suplex = 52, Jam = 53, SixSeven = 54, Drunk = 55, Melona = 56;

        public static readonly EffectInfo[] All =
        {
            Ability(Spray, EffectGroup.Attack, "에프킬라", 57, "10초마다 마우스 방향으로 분사. 2씩 10번 피해, 5초간 공격력 -25%"),
            Ability(Electric, EffectGroup.Special, "전기지짐이", 60, "맞은 상대의 돌진속도 20% 감소(3초)"),
            Ability(Taunt, EffectGroup.Special, "줴줴이야", 1, "이기면 고른 사진이 모두에게 크게 뜸"),
            Ability(Dodge, EffectGroup.Defense, "산셴부", 50, "25% 확률로 회피, 받는 피해 1.3배"),
            Ability(BestDefense, EffectGroup.Defense, "최고의 공격은 방어", 33, "받는 피해 50% 감소, 돌진속도 50% 감소"),
            Ability(Justice, EffectGroup.Attack, "내가 하늘에 서겠다", 40, "공중 돌진 피해 25% 증가, 돌진 후 착지마다 받는 피해 4% 증가"),
            Ability(LifeForBattle, EffectGroup.Attack, "내 목숨을 아이어에", 30, "공격력 100% 증가, 돌진할 때마다 내 넉백 배율 +15%"),
            Ability(BambooSpear, EffectGroup.Attack, "죽창", 43, "공격력 200% 증가, 맷집 50% 감소(배율이 2배 빨리 오름)"),
            Ability(Poop, EffectGroup.Attack, "나 똥쌋다고…!", 73, "뿔이 뒤에도 달려서 뒤로도 공격함"),
            Ability(IceLegs, EffectGroup.Attack, "아오키지", 23, "주는 피해 20% 증가, 돌진속도 50% 감소"),
            Ability(LifeSteal, EffectGroup.Defense, "엄청 커다란 ㅁㅗ기(오타 아님)", 67, "때려서 올린 배율의 25%만큼 내 배율이 내려감", "엄청 커다란 ㅁㅗ기"),
            Stat(Tough20, EffectGroup.Defense, "맷집 +20", 20, "맞을 때 넉백 배율이 덜 오름 (기본 맷집 100)"),
            Stat(Tough50, EffectGroup.Defense, "맷집 +50", 45, "맞을 때 넉백 배율이 훨씬 덜 오름 (기본 맷집 100)"),
            Stat(Attack2, EffectGroup.Attack, "공격력 +2", 20, "기본 공격력 10에 2를 더함"),
            Stat(Attack5, EffectGroup.Attack, "공격력 +5", 45, "기본 공격력 10에 5를 더함"),
            Ability(SweetPotato, EffectGroup.Move, "고구마 100개", 60, "돌진속도 +50%. 돌진할 때 50% 확률로 가스를 뿜고 더 빨라짐(+125%)"),
            Stat(DashCooldown, EffectGroup.Move, "돌진 대기 -15%", 40, "더 자주 돌진할 수 있음"),
            Stat(MoveSpeed, EffectGroup.Move, "이동속도 +15%", 25, "마우스를 더 빨리 따라감"),
            Stat(Jump, EffectGroup.Move, "점프력 +10%", 20, "더 높이 뛰어오름"),
            Stat(Armor, EffectGroup.Defense, "받는 피해 -10%", 35, "맞을 때 넉백 배율이 10% 덜 오름"),
            Stat(Heavy, EffectGroup.Knockback, "밀려남 -25%", 25, "맞아도 덜 날아감"),
            Stat(Push, EffectGroup.Knockback, "밀쳐내기 +25%", 25, "상대를 더 멀리 날림"),
            Ability(Rero, EffectGroup.Attack, "레로레로레로", 1, "맞히면 레로 소리가 나고 추가 피해 1"),
            Ability(Gun, EffectGroup.Attack, "비비탄", 43, "1초마다 마우스 방향으로 피해 20짜리 탄 발사. 뿔 공격과 돌진을 못 함"),
            Ability(TeamPang, EffectGroup.Move, "우리팀 팽", 80, "돌진속도 250% 증가, 돌진 대기시간 300% 증가"),
            Ability(Golden, EffectGroup.Attack, "황금장방형", 50, "공격력 80% 증가. 몸이 1초에 3바퀴 돌고, 보고 있는 쪽으로 돌진함"),
            Ability(Infested, EffectGroup.Attack, "인페스티드 테란", 107, "떨어지면 폭발해서 상대 모두 배율 +25% (판이 끝났으면 다음 판에 적용)"),
            Ability(CounterCharge, EffectGroup.Move, "역돌격", 33, "맞은 뒤 1초 동안 돌진속도 25% 증가"),
            Ability(Kneel, EffectGroup.Move, "내가 무릎을 꿇었던 건 추진력을 얻기 위함이었다", 57, "클릭을 누르고 있으면(최대 1초) 힘을 모아 돌진속도가 100%까지 증가", "추진력을 얻기 위함"),
            Ability(Wings, EffectGroup.Move, "힘세고 강한 날개", 73, "중력을 받지 않고 마우스를 따라 날아다님. 맞으면 15% 더 날아감"),
            Ability(Elytra, EffectGroup.Move, "겉날개", 20, "공중에서 활공함(내려가면 빨라지고, 그 힘으로 올라감). 공중 돌진을 못 함"),
            new EffectInfo { Id = Revive, Kind = EffectKind.Special, Name = "맹2쌤의 가호", Short = "맹2쌤의 가호", Description = "떨어지면 한 번 발판 위로 부활(판마다 1회). 배율은 절반이 되고 3초간 무적", Cost = 133 },
            new EffectInfo { Id = Blank, Kind = EffectKind.Special, Name = "", Short = "", Description = "", Cost = 0 },
            Ability(Fat, EffectGroup.Knockback, "비만", 57, "돌진속도 50% 감소, 맞아도 50% 덜 날아감"),
            Stat(Swift, EffectGroup.Move, "신속 II", 50, "이동속도 30% 증가"),
            Ability(Comrade, EffectGroup.Knockback, "길동무", 50, "내 배율이 200% 이상이면 주는 넉백과 받는 넉백이 모두 50% 증가"),
            Ability(Beggar, EffectGroup.Special, "한푼줍쇼", 50, "맞힐 때마다 상대의 코스트를 1 뺏어 옴"),
            Ability(Fast, EffectGroup.Attack, "그누구보다빠르게난남들과는다르게색다르게리듬을타는비트위의나그네", 80, "돌진 대기와 다시 때리는 시간 50% 감소", "비트 위의 나그네"),
            Ability(Shockwave, EffectGroup.Attack, "터질듯한 뿔???", 53, "맞히면 충격파가 퍼져 주변 상대에게 그 피해의 50%를 더 줌"),
            Ability(Stun, EffectGroup.Special, "내가 고자라니", 57, "맞은 상대가 0.1초 동안 더 못 움직임(스턴). 대신 내가 주는 피해 10% 감소"),
            Ability(Laser, EffectGroup.Attack, "에네르기파", 200, "오른쪽 클릭을 6초 누르고 떼면 빛줄기 발사(피해 300). 모으는 동안 받는 피해 2배, 넉백 4배"),
            Ability(Trouble, EffectGroup.Attack, "트러블메이커", 80, "몸이 닿아 있는 상대에게 1초에 5씩 피해"),
            Ability(Lucky, EffectGroup.Special, "운수 좋은날", 7, "맞히면 0.05% 확률로 바로 점수를 얻고 판을 이김"),
            Ability(Alliance, EffectGroup.Special, "이번만 임시동맹이다", 133, "개인전에서 무작위 한 명과 동맹. 둘만 남으면 풀림(셋 이상일 때만)", "이번만 임시동맹"),
            Ability(BigHorn, EffectGroup.Attack, "크고 우람한…", 67, "뿔 크기 25% 증가"),
            Ability(Talk, EffectGroup.Attack, "훌룡한 대화수단", 62, "공격 간격 90% 감소, 공격력 85% 감소, 주는 넉백 75% 감소"),
            Ability(BombBranch, EffectGroup.Attack, "폭탄달린 가지", 50, "뿔이 폭탄 가지로 바뀜(피해·넉백 -90%). 2% 확률로 범위 폭발(12배)"),
            Ability(Jackpot, EffectGroup.Attack, "잭팟", 103, "내가 준 피해가 3번 연속 7의 배수면 다음 피해가 7배"),
            Ability(FreeDash, EffectGroup.Move, "개쌉고수;;;", 60, "돌진하는 동안 마우스로 방향을 바꿈, 돌진속도 20% 감소"),
            Ability(SmallHorn, EffectGroup.Attack, "작은 고추가 맵다", 60, "뿔 크기 50% 감소, 주는 피해와 넉백 25% 증가"),
            Ability(Ger, EffectGroup.Defense, "G.E.R", 200, "시작하고 10초 동안 공격을 무효로 함. 맞으면 50% 더 날아감"),
            Ability(Diet, EffectGroup.Move, "다이어트", 57, "돌진속도 50% 증가, 맞으면 50% 더 날아감"),
            Ability(Suplex, EffectGroup.Knockback, "보충제 수플렉스", 50, "맞은 상대를 앞이 아니라 내 뒤로 날림"),
            Ability(Jam, EffectGroup.Special, "전파방해", 70, "탈락하면 상대의 화면이 흐려짐 (판이 끝났으면 다음 판에 적용)"),
            Ability(SixSeven, EffectGroup.Special, "67", 45, "준 피해가 6이나 7의 배수면 67 소리가 남"),
            Ability(Drunk, EffectGroup.Special, "주정뱅이", 80, "마우스의 좌우가 반대로 움직임. 공격력과 주는 넉백 +20%, 받는 피해 -20%"),
            Ability(Melona, EffectGroup.Special, "메로나-19", 100, "1초마다 내 배율 +2. 맞히면 5% 확률로 옮기고, 그 뒤로 나는 +1"),
        };

        /// <summary>상점에서 살 수 있는 특성인지. 빈칸만 뺀다.</summary>
        public static bool IsForSale(byte id) => id < Count && id != Blank;

        public static EffectInfo Get(byte id) => id < All.Length ? All[id] : null;

        private static EffectInfo Ability(byte id, EffectGroup group, string name, int cost, string description, string shortName = null) =>
            new EffectInfo { Id = id, Kind = EffectKind.Ability, Group = group, Name = name, Short = shortName ?? name, Cost = cost, Description = description };

        private static EffectInfo Stat(byte id, EffectGroup group, string name, int cost, string description) =>
            new EffectInfo { Id = id, Kind = EffectKind.Stat, Group = group, Name = name, Short = name, Cost = cost, Description = description };
    }
}
