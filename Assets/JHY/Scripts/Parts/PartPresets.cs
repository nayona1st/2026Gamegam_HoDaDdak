using System;
using System.Collections.Generic;
using E = JHY.EffectDatabase;

namespace JHY
{
    /// <summary>
    /// 직접 만들기 귀찮은 사람을 위한 기본 파츠. '랜덤 파츠 만들기'를 누를 때마다 아직 없는 것이 하나씩 나온다.
    /// 만들어진 뒤에는 직접 만든 파츠와 똑같아서 고치거나 파괴할 수 있다.
    /// </summary>
    public static class PartPresets
    {
        private class Line
        {
            public byte Color;
            public float[] Points;
        }

        private class Preset
        {
            public readonly string Name;
            public readonly byte[] Effects;
            private readonly Line[] lines;

            public Preset(string name, byte a, byte b, byte c, params Line[] lines)
            {
                Name = name;
                Effects = new[] { a, b, c };
                this.lines = lines;
            }

            /// <summary>선이 없는 것은 체리다.</summary>
            public byte[] Draw()
            {
                if (lines.Length == 0) return PartLibrary.Cherry();
                var drawing = new PartDrawing();
                foreach (var line in lines) drawing.Strokes.AddRange(PartDrawing.FromLines(line.Color, line.Points).Strokes);
                return drawing.Encode();
            }
        }

        // 처음부터 다시 만들어도 막히지 않도록, 같은 효과는 전체에서 두 번까지만 쓴다.
        // 색 번호는 PartDrawing.Palette, 좌표는 곤충 중심이 (0,0)이고 아래쪽이 +y.
        private static readonly Preset[] All =
        {
            new Preset("단단한 등딱지", E.Tough20, E.Armor, E.Heavy,
                L(4, -40, -14, -38.8f, -21.8f, -35.2f, -29, -29.5f, -35.2f, -22, -40, -13.3f, -43, -4, -44, 5.3f, -43, 14, -40, 21.5f, -35.2f, 27.2f, -29, 30.8f, -21.8f, 32, -14),
                L(4, -32, -14, -31, -19.7f, -28.2f, -25, -23.8f, -29.6f, -18, -33.1f, -11.2f, -35.3f, -4, -36, 3.2f, -35.3f, 10, -33.1f, 15.8f, -29.6f, 20.2f, -25, 23, -19.7f, 24, -14),
                L(4, -24, -14, -23.3f, -17.6f, -21.3f, -21, -18.1f, -23.9f, -14, -26.1f, -9.2f, -27.5f, -4, -28, 1.2f, -27.5f, 6, -26.1f, 10.1f, -23.9f, 13.3f, -21, 15.3f, -17.6f, 16, -14),
                L(4, -15, -14, -14.6f, -15.8f, -13.5f, -17.5f, -11.8f, -18.9f, -9.5f, -20.1f, -6.8f, -20.8f, -4, -21, -1.2f, -20.8f, 1.5f, -20.1f, 3.8f, -18.9f, 5.5f, -17.5f, 6.6f, -15.8f, 7, -14),
                L(0, -22, -32, -14, -16),
                L(0, -4, -43, -4, -17),
                L(0, 14, -32, 6, -16)),
            new Preset("날쌘 날개", E.MoveSpeed, E.Jump, E.DashSpeed,
                L(5, -6, -18, -30, -58, -46, -50, -36, -26, -6, -18),
                L(5, -14, -26, -34, -48),
                L(5, 2, -20, -8, -64, 10, -58, 12, -34, 2, -20),
                L(5, 3, -30, 1, -54)),
            new Preset("매운 꼬리", E.Attack2, E.DashCooldown, E.Push,
                L(2, -24, 4, -44, 0, -52, -18, -42, -32),
                L(2, -24, -2, -40, -6, -45, -18, -38, -28),
                L(3, -54, -26, -42, -44, -30, -26, -42, -32, -54, -26)),
            new Preset("잔소리 체리", E.Rero, E.Taunt, E.Attack5),
            new Preset("회피 망토", E.Dodge, E.MoveSpeed, E.DashSpeed,
                L(6, 2, -22, -18, -30, -46, -22, -62, 4),
                L(6, 2, -16, -20, -22, -42, -12, -54, 10),
                L(6, 0, -10, -20, -12, -36, -2, -44, 14),
                L(6, -62, 4, -54, 10, -50, 2, -44, 14, -38, 6, -32, 14),
                L(3, -4, -24, 6, -18)),
            new Preset("하늘 발톱", E.Justice, E.Jump, E.Taunt,
                L(5, -24, 14, -34, 28, -28, 42),
                L(5, -6, 18, -8, 34, 2, 46),
                L(5, 12, 16, 18, 32, 30, 40),
                L(7, -28, 42, -20, 50),
                L(7, 2, 46, 12, 50),
                L(7, 30, 40, 40, 40)),
            new Preset("번개 더듬이", E.Electric, E.Attack2, E.Rero,
                L(3, -6, -20, -22, -40, -6, -42, -22, -66),
                L(3, 8, -20, 2, -44, 16, -44, 10, -70)),
            new Preset("모기 주둥이", E.LifeSteal, E.Tough50, E.Heavy,
                L(0, 24, 2, 52, 14, 82, 30),
                L(0, 24, 8, 50, 20, 82, 30),
                L(7, 2, -34, -0.1f, -29.5f, -6, -26.2f, -14, -25, -22, -26.2f, -27.9f, -29.5f, -30, -34, -27.9f, -38.5f, -22, -41.8f, -14, -43, -6, -41.8f, -0.1f, -38.5f, 2, -34),
                L(7, -24, -34, -4, -34),
                L(7, 22, -40, 20.1f, -36, 15, -33.1f, 8, -32, 1, -33.1f, -4.1f, -36, -6, -40, -4.1f, -44, 1, -46.9f, 8, -48, 15, -46.9f, 20.1f, -44, 22, -40),
                L(7, 0, -40, 16, -40)),
            new Preset("뒤끝 가시", E.Poop, E.Attack5, E.LifeForBattle,
                L(0, -24, -12, -46, -26, -30, -2),
                L(0, -28, -2, -58, -4, -30, 8),
                L(0, -24, 8, -46, 24, -18, 14),
                L(2, -32, -12, -40, -20),
                L(2, -34, 2, -48, 0),
                L(2, -30, 12, -38, 18)),
            new Preset("진짜 죽창", E.BambooSpear, E.DashCooldown, E.Dodge,
                L(4, -40, -10, -10, -22, 24, -36, 56, -50),
                L(4, -38, -4, -8, -16, 26, -30, 58, -44),
                L(0, -18, -24, -12, -10),
                L(0, 8, -34, 14, -20),
                L(0, 34, -46, 40, -30),
                L(7, 56, -54, 78, -58, 60, -42)),
            new Preset("거북 방패", E.BestDefense, E.Tough50, E.Armor,
                L(4, 22, -24, 19, -14.5f, 10.7f, -6.8f, -1.3f, -2.6f, -14.7f, -2.6f, -26.7f, -6.8f, -35, -14.5f, -38, -24, -35, -33.5f, -26.7f, -41.2f, -14.7f, -45.4f, -1.3f, -45.4f, 10.7f, -41.2f, 19, -33.5f, 22, -24),
                L(4, 15, -24, 12.7f, -17.5f, 6.3f, -12.3f, -2.9f, -9.4f, -13.1f, -9.4f, -22.3f, -12.3f, -28.7f, -17.5f, -31, -24, -28.7f, -30.5f, -22.3f, -35.7f, -13.1f, -38.6f, -2.9f, -38.6f, 6.3f, -35.7f, 12.7f, -30.5f, 15, -24),
                L(4, 8, -24, 6.4f, -20.5f, 2, -17.7f, -4.4f, -16.2f, -11.6f, -16.2f, -18, -17.7f, -22.4f, -20.5f, -24, -24, -22.4f, -27.5f, -18, -30.3f, -11.6f, -31.8f, -4.4f, -31.8f, 2, -30.3f, 6.4f, -27.5f, 8, -24),
                L(3, 9, -24, 0.5f, -14.5f, -16.5f, -14.5f, -25, -24, -16.5f, -33.5f, 0.5f, -33.5f, 9, -24),
                L(3, -34, -34, -24, -29),
                L(3, 18, -34, 8, -29),
                L(3, -8, -44, -8, -36)),
            new Preset("모기약 통", E.Spray, E.Tough20, E.Electric,
                L(5, -32, -24, -6, -24, -6, -60, -32, -60, -32, -24),
                L(5, -25, -30, -25, -54),
                L(5, -18, -30, -18, -54),
                L(5, -12, -30, -12, -54),
                L(7, -28, -42, -10, -42),
                L(0, -24, -66, -14, -66),
                L(2, -14, -70, 0, -72)),
            new Preset("천사 날개", E.Wings, E.CounterCharge, E.Justice,
                L(7, -4, -16, -26, -46, -60, -58, -52, -40, -58, -36, -46, -26, -50, -20, -28, -12, -4, -16),
                L(7, -12, -20, -30, -38, -48, -48),
                L(7, -14, -16, -30, -26, -44, -32),
                L(3, 26, -52, 24.4f, -49.8f, 20, -48.1f, 13.6f, -47.1f, 6.4f, -47.1f, 0, -48.1f, -4.4f, -49.8f, -6, -52, -4.4f, -54.2f, 0, -55.9f, 6.4f, -56.9f, 13.6f, -56.9f, 20, -55.9f, 24.4f, -54.2f, 26, -52)),
            new Preset("비비탄 총", E.Gun, E.LifeSteal, E.Wings,
                L(0, -26, -32, 34, -32),
                L(0, -26, -25, 30, -25),
                L(0, -18, -20, -24, -6),
                L(0, -11, -20, -16, -5),
                L(0, 2, -19, 0, -12, -8, -12),
                L(2, 34, -32, 42, -32),
                L(7, -20, -40, -6, -40)),
            new Preset("낡은 겉날개", E.Elytra, E.Poop, E.LifeForBattle,
                L(6, -2, -22, -24, -50, -42, -46, -50, -14, -34, 2, -20, -10, -2, -22),
                L(6, -10, -24, -26, -40, -38, -36, -42, -14, -32, -8),
                L(6, -14, -20, -28, -30, -34, -16),
                L(0, -8, -22, -40, -40),
                L(0, -12, -18, -42, -12)),
            new Preset("무릎 로켓", E.Kneel, E.BambooSpear, E.Push,
                L(7, -34, 8, -10, 8, -10, 26, -34, 26, -34, 8),
                L(7, -28, 14, -16, 14, -16, 20, -28, 20),
                L(2, -8, 8, 4, 17, -8, 26),
                L(2, -6, 13, -6, 21),
                L(3, -38, 10, -56, 6),
                L(3, -38, 17, -66, 17),
                L(3, -38, 24, -56, 28)),
            new Preset("황금 나선", E.Golden, E.Gun, E.IceLegs,
                L(3, -7, -34, -6.6f, -32.5f, -7, -30.7f, -8.4f, -29.1f, -10.5f, -28.2f, -13.2f, -28.3f, -15.8f, -29.6f, -17.7f, -32.2f, -18.5f, -35.6f, -17.7f, -39.3f, -15.3f, -42.6f, -11.5f, -44.7f, -6.9f, -45, -2.2f, -43.4f, 1.5f, -39.7f, 3.6f, -34.6f, 3.3f, -28.8f, 0.6f, -23.4f, -4.3f, -19.4f, -10.8f, -17.6f, -17.6f, -18.7f, -23.7f, -22.6f, -27.8f, -28.9f, -29.1f, -36.7f, -27, -44.5f, -21.7f, -51, -13.9f, -55, -4.9f, -55.5f, 3.7f, -52.2f, 10.5f, -45.4f, 14.1f, -36.2f, 13.6f, -26.1f, 8.9f, -16.8f, 0.6f, -9.9f, -10, -7)),
            new Preset("우리팀 대포", E.TeamPang, E.BestDefense, E.CounterCharge,
                L(0, -34, -36, 22, -44),
                L(0, -34, -29, 22, -37),
                L(0, -34, -22, 22, -30),
                L(0, 24, -50, 26, -24),
                L(0, -4, -14, -5.3f, -9, -9, -5.3f, -14, -4, -19, -5.3f, -22.7f, -9, -24, -14, -22.7f, -19, -19, -22.7f, -14, -24, -9, -22.7f, -5.3f, -19, -4, -14),
                L(2, -36, -34, -46, -42, -42, -50),
                L(3, -42, -54, -38, -58)),
            new Preset("수상한 알", E.Infested, E.IceLegs, E.Elytra,
                L(6, 6, -38, 4.2f, -27.6f, -0.8f, -19.2f, -8, -14.6f, -16, -14.6f, -23.2f, -19.2f, -28.2f, -27.6f, -30, -38, -28.2f, -48.4f, -23.2f, -56.8f, -16, -61.4f, -8, -61.4f, -0.8f, -56.8f, 4.2f, -48.4f, 6, -38),
                L(6, -1, -38, -2.1f, -30.6f, -5.1f, -24.7f, -9.6f, -21.4f, -14.4f, -21.4f, -18.9f, -24.7f, -21.9f, -30.6f, -23, -38, -21.9f, -45.4f, -18.9f, -51.3f, -14.4f, -54.6f, -9.6f, -54.6f, -5.1f, -51.3f, -2.1f, -45.4f, -1, -38),
                L(6, -8, -38, -8.4f, -33.7f, -9.5f, -30.2f, -11.1f, -28.3f, -12.9f, -28.3f, -14.5f, -30.2f, -15.6f, -33.7f, -16, -38, -15.6f, -42.3f, -14.5f, -45.8f, -12.9f, -47.7f, -11.1f, -47.7f, -9.5f, -45.8f, -8.4f, -42.3f, -8, -38),
                L(4, -14, -46, -15.2f, -43.2f, -18, -42, -20.8f, -43.2f, -22, -46, -20.8f, -48.8f, -18, -50, -15.2f, -48.8f, -14, -46),
                L(4, -2, -36, -3.2f, -33.2f, -6, -32, -8.8f, -33.2f, -10, -36, -8.8f, -38.8f, -6, -40, -3.2f, -38.8f, -2, -36),
                L(4, -13, -26, -13.9f, -23.9f, -16, -23, -18.1f, -23.9f, -19, -26, -18.1f, -28.1f, -16, -29, -13.9f, -28.1f, -13, -26),
                L(4, -30, -16, -38, -8),
                L(4, 4, -18, 12, -10)),
        };

        // 함께 넣으면 서로 쓸모없어지는 효과
        private static readonly byte[][] Conflicts =
        {
            new[] { E.Gun, E.Kneel }, new[] { E.Gun, E.TeamPang }, new[] { E.Gun, E.CounterCharge }, new[] { E.Gun, E.Poop }, new[] { E.Gun, E.Justice },
            new[] { E.Gun, E.DashSpeed }, new[] { E.Gun, E.DashCooldown }, new[] { E.Wings, E.Elytra },
        };

        /// <summary>기본 파츠를 하나 만들어 보관함에 넣는다. 더 만들 수 없으면 null.</summary>
        public static CraftedPart CreateRandom()
        {
            if (PartLibrary.Parts.Count >= E.MaxParts) return null;

            var names = new HashSet<string>();
            var cheap = 0;
            foreach (var part in PartLibrary.Parts)
            {
                names.Add(part.Name);
                if (part.Cost <= MatchRules.Income(0)) cheap++;
            }
            var unused = new List<Preset>();
            foreach (var preset in All)
                if (!names.Contains(preset.Name)) unused.Add(preset);
            if (unused.Count == 0) unused.AddRange(All);

            // 효과 횟수가 남아 있어서 그대로 만들 수 있는 것부터 고른다.
            var ready = unused.FindAll(p => Array.TrueForAll(p.Effects, e => PartLibrary.UsesLeft(e) > 0));
            // 첫 정비 때 살 수 있는 값싼 파츠가 두 개는 있게 한다.
            if (cheap < 2)
            {
                var affordable = ready.FindAll(p => CostOf(p.Effects) <= MatchRules.Income(0));
                if (affordable.Count > 0) ready = affordable;
            }
            var chosen = ready.Count > 0 ? Pick(ready) : Pick(unused);
            var effects = ready.Count > 0 ? chosen.Effects : Replace(chosen.Effects);
            return effects == null ? null : PartLibrary.Save(-1, chosen.Name, (byte[])effects.Clone(), chosen.Draw());
        }

        // 횟수를 다 쓴 효과는 남아 있는 다른 효과로 바꾼다.
        private static byte[] Replace(byte[] source)
        {
            var result = new List<byte>();
            foreach (var effect in source)
                if (PartLibrary.UsesLeft(effect) > 0) result.Add(effect);
            while (result.Count < E.PerPart)
            {
                var options = new List<byte>();
                foreach (var info in E.All)
                    if (info.Kind != EffectKind.Special && !result.Contains(info.Id) && PartLibrary.UsesLeft(info.Id) > 0 && !HasConflict(result, info.Id)) options.Add(info.Id);
                if (options.Count == 0) return null;
                result.Add(Pick(options));
            }
            return result.ToArray();
        }

        private static bool HasConflict(List<byte> effects, byte added)
        {
            foreach (var pair in Conflicts)
                if (pair[0] == added && effects.Contains(pair[1]) || pair[1] == added && effects.Contains(pair[0])) return true;
            return false;
        }

        private static int CostOf(byte[] effects)
        {
            var total = 0;
            foreach (var effect in effects) total += E.Get(effect).Cost;
            return total;
        }

        private static T Pick<T>(List<T> list) => list[UnityEngine.Random.Range(0, list.Count)];

        private static Line L(byte color, params float[] points) => new Line { Color = color, Points = points };
    }
}
