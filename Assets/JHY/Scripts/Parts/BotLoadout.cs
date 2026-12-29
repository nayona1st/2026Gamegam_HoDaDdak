using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>봇의 이름, 뿔, 그림, 특성. 사람과 같은 가격으로 산다.</summary>
    public static class BotLoadout
    {
        /// <summary>이 이름이 나온 봇은 아주 어렵게 싸운다(BotBrain).</summary>
        public const string StrongestName = "최강의 봇";

        // 노션 기획서의 '봇 이름 목록'
        private static readonly string[] Names =
        {
            "모데카이저", "립버전 1.16.1", "무당벌래", "여행자", "방랑자", "준장님", "선생님", "사령관", "박사", "함장", "탐정", "관리자", "트레이너",
            "지피티", "제미나이", "클로드", StrongestName, "조커", "키위새", "장수풍댕이", "갈구리무늬꽃수레밤나비", "고운점박이푸른부전나비", "메타몽", "늅",
            "봇1", "봇2", "봇3", "호넷", "저글링", "히드라리스크",
        };

        // 아래쪽이 +y. 뿔은 머리 앞쪽이 (20,-4)인 것으로 보고 잉크 제한(240) 안에서 그렸다.
        private static readonly float[][][] Horns =
        {
            new[] { new float[] { 20, -4, 44, -10, 70, -8, 96, -16 }, new float[] { 78, -28, 96, -16, 80, -2 } },
            new[] { new float[] { 18, -10, 40, -30, 64, -36, 84, -26 }, new float[] { 22, 0, 46, 8, 70, 4, 88, -8 } },
            new[] { new float[] { 20, -4, 36, -18, 52, -2, 68, -18, 84, -4, 98, -14 } },
        };

        // 봇이 제대로 쓸 수 있는 특성만 산다.
        private static readonly byte[] Traits =
        {
            EffectDatabase.Tough20, EffectDatabase.Tough50, EffectDatabase.Armor, EffectDatabase.Heavy, EffectDatabase.Fat, EffectDatabase.LifeSteal, EffectDatabase.MoveSpeed,
            EffectDatabase.Jump, EffectDatabase.Swift, EffectDatabase.Attack2, EffectDatabase.Attack5, EffectDatabase.DashCooldown, EffectDatabase.Push, EffectDatabase.Electric,
            EffectDatabase.Taunt, EffectDatabase.Poop, EffectDatabase.Spray, EffectDatabase.CounterCharge, EffectDatabase.Suplex, EffectDatabase.Diet, EffectDatabase.Rero,
            EffectDatabase.Shockwave, EffectDatabase.Comrade, EffectDatabase.SixSeven, EffectDatabase.BigHorn, EffectDatabase.SweetPotato,
        };

        /// <summary>아직 아무도 안 쓰는 이름을 고른다.</summary>
        public static string PickName(ICollection<string> used)
        {
            var free = new List<string>();
            foreach (var name in Names)
                if (!used.Contains(name)) free.Add(name);
            return free.Count > 0 ? free[Random.Range(0, free.Count)] : "봇";
        }

        /// <summary>남은 코스트로 살 수 있는 특성을 무작위로 더 산다. 처음이면 캐릭터와 뿔, 그림을 고른다.</summary>
        public static BugBuild Upgrade(BugBuild build, int budget)
        {
            if (build.Weapon == null || build.Weapon.Length == 0)
            {
                build.Character = (byte)Random.Range(0, CharacterDatabase.Count);
                build.Weapon = DrawHorn(Horns[Random.Range(0, Horns.Length)], CharacterDatabase.Get(build.Character).HornStart);
                var skin = PartPresets.Random(out _);
                skin.Strokes.AddRange(PartPresets.Random(out _).Strokes);
                build.Skin = skin.Encode();
            }

            var order = new List<byte>();
            foreach (var trait in Traits) order.Insert(Random.Range(0, order.Count + 1), trait);
            foreach (var trait in order)
                if (build.IndexOf(trait) < 0 && build.Remaining(budget) >= EffectDatabase.Get(trait).Cost) build = build.With(trait);
            return build;
        }

        /// <summary>뿔을 그리기 전에 쓰는 기본 뿔. 연습장에 처음 들어갈 때 쥐여 준다.</summary>
        internal static byte[] StarterHorn(int character) => DrawHorn(Horns[0], CharacterDatabase.Get(character).HornStart);

        private static byte[] DrawHorn(float[][] lines, Vector2 start)
        {
            // 머리가 앞으로 나온 캐릭터는 종이 밖으로 나가지 않게 짧게 그린다.
            var scale = Mathf.Min(1f, (104f - start.x) / 78f);
            var moved = new float[lines.Length][];
            for (var i = 0; i < lines.Length; i++)
            {
                moved[i] = (float[])lines[i].Clone();
                for (var k = 0; k < moved[i].Length; k += 2)
                {
                    moved[i][k] = start.x + (moved[i][k] - 20f) * scale;
                    moved[i][k + 1] += start.y + 4f;
                }
            }
            return PartDrawing.FromLines(PartDrawing.HornColor, moved).Encode();
        }
    }
}
