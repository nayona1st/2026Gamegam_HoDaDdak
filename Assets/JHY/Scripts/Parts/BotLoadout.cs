using System.Collections.Generic;
using UnityEngine;

namespace JHY
{
    /// <summary>봇의 이름, 뿔, 파츠. 사람과 같은 가격과 효과 횟수 규칙을 지킨다.</summary>
    public static class BotLoadout
    {
        private static readonly string[] Names = { "장수봇", "사슴봇", "말벌봇", "무당봇", "사마귀봇", "매미봇" };

        // 아래쪽이 +y. 뿔은 머리 앞쪽이 (20,-4)인 것으로 보고 잉크 제한(240) 안에서 그렸다.
        private static readonly float[][][] Horns =
        {
            new[] { new float[] { 20, -4, 44, -10, 70, -8, 96, -16 }, new float[] { 78, -28, 96, -16, 80, -2 } },
            new[] { new float[] { 18, -10, 40, -30, 64, -36, 84, -26 }, new float[] { 22, 0, 46, 8, 70, 4, 88, -8 } },
            new[] { new float[] { 20, -4, 36, -18, 52, -2, 68, -18, 84, -4, 98, -14 } },
        };

        private static readonly CraftedPart[] Parts =
        {
            Part(0, new byte[] { EffectDatabase.Tough20, EffectDatabase.Armor, EffectDatabase.Heavy },
                new float[] { -30, -4, -24, -22, -8, -32, 10, -30, 22, -16 }, new float[] { -14, -28, -10, -10 }, new float[] { 4, -30, 6, -12 }),
            Part(5, new byte[] { EffectDatabase.MoveSpeed, EffectDatabase.Jump, EffectDatabase.DashSpeed },
                new float[] { -6, -18, -30, -58, -46, -50, -36, -26, -6, -18 }, new float[] { 2, -20, -8, -62, 8, -58, 10, -34, 2, -20 }),
            Part(2, new byte[] { EffectDatabase.Attack2, EffectDatabase.DashCooldown, EffectDatabase.Push },
                new float[] { -24, 6, -44, 0, -50, -18, -40, -30 }, new float[] { -48, -24, -40, -38, -32, -24 }),
            Part(3, new byte[] { EffectDatabase.Attack5, EffectDatabase.Push, EffectDatabase.DashSpeed },
                new float[] { -20, -16, -26, -40, -10, -22 }, new float[] { -8, -22, -4, -46, 4, -22 }),
            Part(4, new byte[] { EffectDatabase.Electric, EffectDatabase.Attack2, EffectDatabase.Taunt },
                new float[] { -4, -20, -16, -36, -2, -38, -14, -60 }),
            Part(6, new byte[] { EffectDatabase.Poop, EffectDatabase.DashCooldown, EffectDatabase.Jump },
                new float[] { -26, 8, -42, 14, -56, 6, -46, -4, -30, 0 }),
            Part(7, new byte[] { EffectDatabase.Spray, EffectDatabase.Tough20, EffectDatabase.Armor },
                new float[] { -28, -2, -52, -10, -54, -26, -34, -24, -26, -10 }),
            Part(0, new byte[] { EffectDatabase.LifeSteal, EffectDatabase.Attack5, EffectDatabase.Heavy },
                new float[] { -10, 16, -16, 34, -4, 26, 4, 38, 10, 16 }),
            Part(2, new byte[] { EffectDatabase.CounterCharge, EffectDatabase.Tough50, EffectDatabase.MoveSpeed },
                new float[] { -22, -14, -34, -30, -20, -30, -30, -48 }),
        };

        /// <summary>아직 아무도 안 쓰는 이름을 고른다.</summary>
        public static string PickName(ICollection<string> used)
        {
            var free = new List<string>();
            foreach (var name in Names)
                if (!used.Contains(name)) free.Add(name);
            return free.Count > 0 ? free[Random.Range(0, free.Count)] : "봇";
        }

        /// <summary>남은 코스트로 살 수 있는 파츠를 무작위로 더 산다. 처음이면 캐릭터와 뿔을 고른다.</summary>
        public static BugBuild Upgrade(BugBuild build, int budget)
        {
            if (build.Weapon == null || build.Weapon.Length == 0)
            {
                build.Character = (byte)Random.Range(0, CharacterDatabase.Count);
                build.Weapon = DrawHorn(Horns[Random.Range(0, Horns.Length)], CharacterDatabase.Get(build.Character).HornStart);
            }
            // 다른 컴퓨터에서 받은 구성에는 번호가 없다. 가진 파츠는 효과로 알아본다.
            build.Ids = new int[build.PartCount];

            var order = new List<CraftedPart>();
            foreach (var part in Parts) order.Insert(Random.Range(0, order.Count + 1), part);
            foreach (var part in order)
                if (!Owns(build, part) && build.Remaining(budget) >= part.Cost) build = build.With(part);
            return build;
        }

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

        private static bool Owns(BugBuild build, CraftedPart part)
        {
            for (var i = 0; i < build.PartCount; i++)
            {
                var same = true;
                foreach (var effect in part.Effects) same &= build.PartHas(i, effect);
                if (same) return true;
            }
            return false;
        }

        private static CraftedPart Part(byte color, byte[] effects, params float[][] lines) =>
            new CraftedPart { Name = "", Effects = effects, Drawing = PartDrawing.FromLines(color, lines).Encode() };
    }
}
