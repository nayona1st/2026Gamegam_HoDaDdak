using System;
using Unity.Netcode;

namespace JHY
{
    /// <summary>곤충 한 마리의 구성. 산 특성과 직접 그린 뿔, 캐릭터를 꾸민 그림을 함께 전송한다.</summary>
    public struct BugBuild : INetworkSerializable
    {
        /// <summary>고른 캐릭터(CharacterDatabase의 순서).</summary>
        public byte Character;
        /// <summary>산 특성의 번호(EffectDatabase). 같은 특성은 하나만 가질 수 있다.</summary>
        public byte[] Traits;
        /// <summary>특성마다 빼 두었는지(1이면 뺌). 뺀 특성은 가지고만 있고 효과가 나오지 않는다.</summary>
        public byte[] Off;
        /// <summary>재정비 때 직접 그린 뿔. 그린 선이 그대로 무기가 된다.</summary>
        public byte[] Weapon;
        /// <summary>커스터마이징에서 캐릭터 위에 그린 그림. 보이기만 하고 싸움에는 영향을 주지 않는다.</summary>
        public byte[] Skin;

        public static BugBuild Empty => new BugBuild { Traits = Array.Empty<byte>(), Off = Array.Empty<byte>(), Weapon = Array.Empty<byte>(), Skin = Array.Empty<byte>() };

        public int Count => Traits == null ? 0 : Traits.Length;

        /// <summary>그 특성을 몇 번째로 샀는지. 없으면 -1.</summary>
        public int IndexOf(byte trait) => Traits == null ? -1 : Array.IndexOf(Traits, trait);

        /// <summary>산 특성을 지금 끼고 있는지.</summary>
        public bool IsOn(int index) => Off == null || index >= Off.Length || Off[index] == 0;

        /// <summary>그 특성을 사서 끼고 있는지.</summary>
        public bool Wears(byte trait)
        {
            var index = IndexOf(trait);
            return index >= 0 && IsOn(index);
        }

        /// <summary>산 특성의 값을 모두 더한 코스트. 빼 둔 특성도 가지고 있으므로 센다.</summary>
        public int Spent
        {
            get
            {
                var total = 0;
                foreach (var trait in Traits) total += EffectDatabase.Get(trait).Cost;
                return total;
            }
        }

        public int Remaining(int budget) => budget - Spent;

        /// <summary>특성 하나를 끼거나 뺀 구성.</summary>
        public BugBuild Wear(int index, bool on)
        {
            var build = this;
            build.Off = (byte[])Off.Clone();
            build.Off[index] = (byte)(on ? 0 : 1);
            return build;
        }

        /// <summary>특성을 하나 산 구성. 새 특성은 바로 낀다.</summary>
        public BugBuild With(byte trait)
        {
            var build = this;
            build.Traits = Add(Traits, trait);
            build.Off = Add(Off, 0);
            return build;
        }

        /// <summary>특성을 하나 판 구성.</summary>
        public BugBuild Without(int index)
        {
            var build = this;
            build.Traits = Cut(Traits, index);
            build.Off = Cut(Off, index);
            return build;
        }

        /// <summary>받은 구성이 규칙과 가진 코스트에 맞는지. 방장이 확인한다.</summary>
        public bool IsValid(int budget)
        {
            if (Traits == null || Off == null || Weapon == null || Skin == null || Character >= CharacterDatabase.Count) return false;
            if (Traits.Length > EffectDatabase.Count || Off.Length != Traits.Length) return false;
            for (var i = 0; i < Traits.Length; i++)
                if (!EffectDatabase.IsForSale(Traits[i]) || Array.IndexOf(Traits, Traits[i]) != i) return false;
            if (Remaining(budget) < 0 || Skin.Length > PartDrawing.MaxBytes) return false;
            // 좌표를 반올림하면서 생기는 오차는 봐준다.
            return Weapon.Length <= PartDrawing.MaxBytes && PartDrawing.Decode(Weapon).Length <= PartDrawing.InkBudget + 40f;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsWriter)
            {
                Traits ??= Array.Empty<byte>();
                Off ??= Array.Empty<byte>();
                Weapon ??= Array.Empty<byte>();
                Skin ??= Array.Empty<byte>();
            }
            serializer.SerializeValue(ref Character);
            serializer.SerializeValue(ref Traits);
            serializer.SerializeValue(ref Off);
            serializer.SerializeValue(ref Weapon);
            serializer.SerializeValue(ref Skin);
        }

        private static byte[] Add(byte[] source, byte value)
        {
            var result = new byte[source.Length + 1];
            source.CopyTo(result, 0);
            result[source.Length] = value;
            return result;
        }

        private static byte[] Cut(byte[] source, int index)
        {
            var result = new byte[source.Length - 1];
            Array.Copy(source, 0, result, 0, index);
            Array.Copy(source, index + 1, result, index, result.Length - index);
            return result;
        }
    }
}
