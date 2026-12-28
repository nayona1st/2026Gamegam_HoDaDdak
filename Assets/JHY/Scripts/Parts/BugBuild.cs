using System;
using Unity.Netcode;

namespace JHY
{
    /// <summary>곤충 한 마리의 구성. 산 파츠(효과와 그림)와 직접 그린 뿔을 함께 전송한다.</summary>
    public struct BugBuild : INetworkSerializable
    {
        /// <summary>고른 캐릭터(CharacterDatabase의 순서).</summary>
        public byte Character;
        /// <summary>파츠마다 효과 3개씩 이어 붙인 목록.</summary>
        public byte[] Effects;
        /// <summary>파츠마다의 그림.</summary>
        public byte[][] Drawings;
        /// <summary>파츠마다 붙인 위치(x, y). 해석은 PartPlacement가 한다.</summary>
        public byte[] Positions;
        /// <summary>재정비 때 직접 그린 뿔. 그린 선이 그대로 무기가 된다.</summary>
        public byte[] Weapon;
        /// <summary>파츠마다의 보관함 번호. 내 화면에서만 쓰고 전송하지 않는다.</summary>
        public int[] Ids;

        public static BugBuild Empty => new BugBuild
        {
            Effects = Array.Empty<byte>(), Drawings = Array.Empty<byte[]>(), Positions = Array.Empty<byte>(), Weapon = Array.Empty<byte>(), Ids = Array.Empty<int>(),
        };

        public int PartCount => Effects == null ? 0 : Effects.Length / EffectDatabase.PerPart;

        /// <summary>보관함의 그 파츠를 몇 번째로 꼈는지. 없으면 -1.</summary>
        public int IndexOf(int partId) => Ids == null ? -1 : Array.IndexOf(Ids, partId);

        /// <summary>그 효과가 든 첫 파츠의 순서. 없으면 -1.</summary>
        public int IndexWith(byte effect)
        {
            var index = Effects == null ? -1 : Array.IndexOf(Effects, effect);
            return index < 0 ? -1 : index / EffectDatabase.PerPart;
        }

        public bool PartHas(int index, byte effect) => Array.IndexOf(Effects, effect, index * EffectDatabase.PerPart, EffectDatabase.PerPart) >= 0;

        /// <summary>산 파츠의 값을 모두 더한 코스트.</summary>
        public int Spent
        {
            get
            {
                var total = 0;
                foreach (var id in Effects) total += EffectDatabase.Get(id).Cost;
                return total;
            }
        }

        public int Remaining(int budget) => budget - Spent;

        /// <summary>파츠를 하나 산 구성. 새 파츠는 그림을 그린 자리에 붙는다.</summary>
        public BugBuild With(CraftedPart part)
        {
            var build = this;
            build.Effects = Join(Effects, part.Effects);
            build.Drawings = Join(Drawings, new[] { part.Drawing });
            build.Positions = Join(Positions, new byte[2]);
            build.Ids = Join(Ids, new[] { part.Id });
            return build;
        }

        /// <summary>파츠를 하나 뺀 구성. 나머지 파츠의 위치는 그대로다.</summary>
        public BugBuild Without(int index)
        {
            var build = this;
            build.Effects = Cut(Effects, index * EffectDatabase.PerPart, EffectDatabase.PerPart);
            build.Drawings = Cut(Drawings, index, 1);
            build.Positions = Cut(Positions, index * 2, 2);
            build.Ids = Cut(Ids, index, 1);
            return build;
        }

        /// <summary>받은 구성이 규칙과 가진 코스트에 맞는지. 방장이 확인한다.</summary>
        public bool IsValid(int budget)
        {
            if (Effects == null || Weapon == null || Positions == null || Drawings == null || Character >= CharacterDatabase.Count) return false;
            var count = PartCount;
            if (count > EffectDatabase.MaxParts || Effects.Length != count * EffectDatabase.PerPart) return false;
            if (Positions.Length != count * 2 || Drawings.Length != count) return false;

            // 한 파츠에 같은 효과를 두 번 넣거나, 효과를 정해진 횟수보다 많이 쓸 수 없다.
            var uses = new int[EffectDatabase.Count];
            for (var i = 0; i < Effects.Length; i++)
            {
                // 특별 파츠는 정해진 구성 그대로 하나만 낄 수 있다.
                if (i % EffectDatabase.PerPart == 0 && Effects[i] == EffectDatabase.Revive)
                {
                    if (++uses[EffectDatabase.Revive] > 1 || Effects[i + 1] != EffectDatabase.Blank || Effects[i + 2] != EffectDatabase.Blank) return false;
                    i += EffectDatabase.PerPart - 1;
                    continue;
                }
                if (Effects[i] >= EffectDatabase.Revive) return false;
                if (Effects[i] >= EffectDatabase.Count || ++uses[Effects[i]] > EffectDatabase.UsesPerEffect) return false;
                for (var k = i - i % EffectDatabase.PerPart; k < i; k++)
                    if (Effects[k] == Effects[i]) return false;
            }
            foreach (var drawing in Drawings)
                if (drawing == null || drawing.Length > PartDrawing.MaxBytes) return false;
            if (Remaining(budget) < 0) return false;
            // 좌표를 반올림하면서 생기는 오차는 봐준다.
            return Weapon.Length <= PartDrawing.MaxBytes && PartDrawing.Decode(Weapon).Length <= PartDrawing.InkBudget + 40f;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
            {
                Effects ??= Array.Empty<byte>();
                Weapon ??= Array.Empty<byte>();
                Positions ??= Array.Empty<byte>();
            }
            serializer.SerializeValue(ref Character);
            serializer.SerializeValue(ref Effects);
            serializer.SerializeValue(ref Weapon);
            serializer.SerializeValue(ref Positions);

            // 파츠 수만큼만 주고받는다.
            if (serializer.IsReader || Drawings == null || Drawings.Length != PartCount) Array.Resize(ref Drawings, PartCount);
            for (var i = 0; i < Drawings.Length; i++)
            {
                Drawings[i] ??= Array.Empty<byte>();
                serializer.SerializeValue(ref Drawings[i]);
            }
        }

        private static T[] Join<T>(T[] a, T[] b)
        {
            var result = new T[a.Length + b.Length];
            a.CopyTo(result, 0);
            b.CopyTo(result, a.Length);
            return result;
        }

        private static T[] Cut<T>(T[] source, int start, int count)
        {
            var result = new T[source.Length - count];
            Array.Copy(source, 0, result, 0, start);
            Array.Copy(source, start + count, result, start, result.Length - start);
            return result;
        }
    }
}
