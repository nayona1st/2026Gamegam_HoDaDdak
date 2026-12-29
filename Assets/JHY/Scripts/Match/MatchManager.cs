using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Authentication;
using UnityEngine;

namespace JHY
{
    public enum MatchPhase : byte
    {
        Lobby,     // 대기방. 모드를 고르고 모두 준비하면 방장이 시작
        Build,     // 재정비. 상점에서 사고 뿔을 그린다
        Countdown, // 동시에 시작하기 전 3초
        Fight,
        RoundEnd,
        MatchEnd,  // 모두 준비하면 방장이 새 경기를 시작
        Restoring  // 방장이 나가서, 남은 사람들이 새 방장에게 다시 모이는 중
    }

    /// <summary>
    /// 경기 진행을 방장이 결정하고 모두에게 동기화한다.
    /// 자리 번호(slot)는 Players 목록의 순서이고, 점수는 팀 단위로 올린다(개인전은 한 명이 한 팀).
    /// </summary>
    public class MatchManager : NetworkBehaviour
    {
        private const float RoundEndSeconds = 2.5f;
        // 나란히 시작하는 동맹 사이의 거리(유닛)
        private const float AllyGap = 1.6f;
        // 새 방장이 다른 사람을 기다리는 시간. 지나면 모인 사람끼리 이어서 한다.
        private const float RestoreSeconds = 15f;
        public const string RejectReason = "방이 가득 찼거나 경기 중입니다.";

        public static MatchManager Instance { get; private set; }

        [Tooltip("판마다 스폰할 곤충. NetworkObject와 BugHealth가 필요하다. 팀원의 곤충으로 바꿀 때 이 칸만 교체한다.")]
        [SerializeField] private NetworkObject bugPrefab;
        [SerializeField] private float spawnHeight = -0.9f;
        [Tooltip("두 명일 때와 그보다 많을 때, 가운데에서 가장 먼 시작 위치까지의 거리.")]
        [SerializeField] private Vector2 spawnSpread = new Vector2(5.5f, 7.6f);

        private readonly NetworkVariable<MatchPhase> phase = new NetworkVariable<MatchPhase>();
        private readonly NetworkVariable<MatchMode> mode = new NetworkVariable<MatchMode>();
        private readonly NetworkVariable<int> round = new NetworkVariable<int>();
        private readonly NetworkVariable<int> preparation = new NetworkVariable<int>();
        private readonly NetworkVariable<int> winnerTeam = new NetworkVariable<int>(-1);
        private readonly NetworkVariable<bool> pointScored = new NetworkVariable<bool>();
        private readonly NetworkVariable<double> phaseEndTime = new NetworkVariable<double>();
        // '이번만 임시동맹이다'로 고른 상대. 자리마다 네 비트씩, 상대의 자리 + 1을 적는다. 점수가 날 때까지 그대로다.
        private readonly NetworkVariable<ushort> allies = new NetworkVariable<ushort>();
        private readonly NetworkVariable<bool> allyScene = new NetworkVariable<bool>();
        // 동맹을 이미 골랐는지(방장)
        private bool alliesPicked;

        // '줴줴이야' 사진. 방장은 접속 번호마다 받아 두었다가, 그 효과를 낀 사람의 것만 모두에게 나눠 준다.
        private readonly Dictionary<ulong, byte[]> sentPhotos = new Dictionary<ulong, byte[]>();
        private readonly bool[] photoShared = new bool[MatchRules.MaxPlayers];
        private readonly Sprite[] photos = new Sprite[MatchRules.MaxPlayers];
        // 방장이 나갔을 때 남은 사람들이 모일 방의 번호. 미리 나눠 가져야 연락 없이도 만날 수 있다.
        private readonly NetworkVariable<FixedString64Bytes> nextRoomId = new NetworkVariable<FixedString64Bytes>();
        private NetworkList<PlayerState> players;

        // 이름, 팀, 내 자리는 한 장면에도 수십 번 물어보므로 장면마다 한 번만 읽어 둔다.
        private readonly string[] names = new string[MatchRules.MaxPlayers];
        private readonly FixedString64Bytes[] rawNames = new FixedString64Bytes[MatchRules.MaxPlayers];
        private readonly byte[] teams = new byte[MatchRules.MaxPlayers];
        private int localSlot = -1, readFrame = -1;

        private readonly BugBuild[] loadouts = new BugBuild[MatchRules.MaxPlayers];
        private readonly BugHealth[] bugs = new BugHealth[MatchRules.MaxPlayers];
        // 다음 판을 시작할 때 미리 올라가 있을 배율
        private readonly float[] startPercent = new float[MatchRules.MaxPlayers];
        // 이번 판에 상대에게 준 피해와 상대에게 맞은 피해. 판이 끝나면 PlayerState의 BestDealt, BestTaken에 반영한다.
        private readonly float[] roundDealt = new float[MatchRules.MaxPlayers], roundTaken = new float[MatchRules.MaxPlayers];

        private const float ShareInterval = 0.25f;
        // 아직 알리지 않은, 자리마다 뺏거나 빼앗긴 코스트
        private readonly int[] stolen = new int[MatchRules.MaxPlayers];
        private float nextShare;

        private class Snapshot
        {
            public MatchMode Mode;
            public MatchPhase Phase;
            public int Round, Preparation, WinnerTeam;
            public bool PointScored;
            public PlayerState[] Players;
        }

        private Snapshot saved;
        private string savedRoomId = "";
        private readonly Dictionary<ulong, (string Id, string Name)> identities = new Dictionary<ulong, (string Id, string Name)>();
        private readonly HashSet<ulong> arrived = new HashSet<ulong>();
        private readonly bool[] awaited = new bool[MatchRules.MaxPlayers];
        private double resumeAt;
        // 자리마다 이모티콘을 다시 보낼 수 있는 시각
        private readonly float[] nextEmote = new float[MatchRules.MaxPlayers];

        /// <summary>방장이 나가서 새 방장에게 옮겨 가는 중인지.</summary>
        public bool IsRecovering { get; private set; }
        /// <summary>혼자 하는 연습장인지. 판이 끝나지 않고, 떨어지면 제자리에서 되살아난다.</summary>
        public bool IsPractice { get; private set; }

        /// <summary>화면을 다시 그려야 할 때 호출된다.</summary>
        public event Action Changed;
        /// <summary>해당 자리의 특성과 그림이 도착했을 때 호출된다.</summary>
        public event Action<int> LoadoutChanged;
        /// <summary>누가(자리) 이모티콘(번호)을 보냈을 때 호출된다.</summary>
        public event Action<int, int> EmoteShown;

        public MatchPhase Phase => phase.Value;
        public MatchMode Mode => mode.Value;
        public int Round => round.Value;
        /// <summary>0은 경기 시작, 1부터 몇 번째 재정비인지.</summary>
        public int Preparation => preparation.Value;
        public int WinnerTeam => winnerTeam.Value;
        /// <summary>방금 끝난 판으로 점수가 났는지.</summary>
        public bool PointScored => pointScored.Value;

        /// <summary>누군가 끝낼 점수에 닿아서 이 판으로 경기가 끝나는지.</summary>
        public bool IsDecided
        {
            get
            {
                for (var i = 0; i < PlayerCount; i++)
                    if (GetPlayer(i).Points >= MatchRules.PointsToFinish) return true;
                return false;
            }
        }
        /// <summary>이번 판을 시작하기 전에 동맹 연출(AllyScene)이 나오는지.</summary>
        public bool HasAllyScene => allyScene.Value;

        /// <summary>둘 중 하나가 상대를 임시동맹으로 골랐는지.</summary>
        public bool ArePicked(int a, int b) => a != b && (AllyOf(a) == b || AllyOf(b) == a);

        private int AllyOf(int slot) => slot < 0 || slot >= MatchRules.MaxPlayers ? -1 : (allies.Value >> (slot * 4) & 15) - 1;

        /// <summary>임시동맹을 맺은 쌍을 모두 돌려준다. 나간 사람과 맺은 것은 뺀다.</summary>
        public List<Vector2Int> AllyPairs()
        {
            var pairs = new List<Vector2Int>();
            for (var a = 0; a < players.Count; a++)
                for (var b = a + 1; b < players.Count; b++)
                    if (ArePicked(a, b) && players[a].Connected && players[b].Connected) pairs.Add(new Vector2Int(a, b));
            return pairs;
        }

        public float PhaseTimeLeft => IsSpawned ? Mathf.Max(0f, (float)(phaseEndTime.Value - NetworkManager.ServerTime.Time)) : 0f;

        public int PlayerCount => IsSpawned ? players.Count : 0;
        public PlayerState GetPlayer(int slot) => players[slot];
        /// <summary>화면에 보여 줄 이름.</summary>
        public string NameOf(int slot)
        {
            ReadPlayers();
            return names[slot];
        }

        public int LocalSlot
        {
            get
            {
                if (!IsSpawned) return -1;
                ReadPlayers();
                return localSlot;
            }
        }

        public int LocalTeam => LocalSlot >= 0 ? teams[LocalSlot] : -1;
        public BugBuild GetLoadout(int slot) => loadouts[slot];
        public BugStats GetStats(int slot) => BugStats.From(loadouts[slot]);
        public BugHealth GetBug(int slot) => bugs[slot];
        /// <summary>그 자리의 사람이 고른 '줴줴이야' 사진. 없으면 null.</summary>
        public Sprite GetPhoto(int slot) => photos[slot];

        /// <summary>내가 꾸미는 중인 곤충. 완료를 누를 때 방장에게 보낸다.</summary>
        public BugBuild MyBuild { get; set; } = BugBuild.Empty;
        /// <summary>지금 상점에 나와 있는 특성의 번호. null이면 상점이 새로 뽑는다. 정비할 때마다 비운다.</summary>
        public List<byte> ShopStock { get; set; }
        public int MyBudget => LocalSlot >= 0 ? players[LocalSlot].Budget : 0;

        public int SlotOf(ulong clientId)
        {
            for (var i = 0; i < players.Count; i++)
                if (players[i].ClientId == clientId) return i;
            return -1;
        }

        /// <summary>같은 팀인지. 팀끼리는 피해를 주지 않는다.</summary>
        public bool SameTeam(int a, int b)
        {
            ReadPlayers();
            return teams[a] == teams[b];
        }

        private void ReadPlayers()
        {
            if (readFrame == Time.frameCount) return;
            readFrame = Time.frameCount;
            localSlot = IsSpawned ? SlotOf(NetworkManager.LocalClientId) : -1;
            for (var i = 0; i < players.Count && i < teams.Length; i++)
            {
                var player = players[i];
                teams[i] = player.Team;
                if (names[i] != null && rawNames[i] == player.Name) continue;
                rawNames[i] = player.Name;
                names[i] = player.Name.Length > 0 ? player.Name.ToString() : $"{i + 1}P";
            }
        }

        private void Awake()
        {
            Instance = this;
            players = new NetworkList<PlayerState>();
            for (var i = 0; i < loadouts.Length; i++) loadouts[i] = BugBuild.Empty;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            IsPractice = RoomManager.Instance.IsPractice;
            if (!IsRecovering)
            {
                saved = null;
                var build = BugBuild.Empty;
                build.Character = CharacterDatabase.Saved;
                build.Skin = CharacterSkins.Get(build.Character);
                MyBuild = build;
                for (var i = 0; i < loadouts.Length; i++) loadouts[i] = BugBuild.Empty;
            }

            phase.OnValueChanged += (_, _) => Notify();
            mode.OnValueChanged += (_, _) => Notify();
            round.OnValueChanged += (_, _) => Notify();
            preparation.OnValueChanged += (_, _) =>
            {
                ShopStock = null;
                Notify();
            };
            winnerTeam.OnValueChanged += (_, _) => Notify();
            pointScored.OnValueChanged += (_, _) => Notify();
            nextRoomId.OnValueChanged += (_, _) => Notify();
            players.OnListChanged += OnPlayersChanged;
            readFrame = -1;

            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
                identities.Clear();
                arrived.Clear();
                sentPhotos.Clear();
                Array.Clear(photoShared, 0, photoShared.Length);
                if (IsRecovering)
                {
                    BeginRestore();
                }
                else
                {
                    players.Clear();
                    mode.Value = MatchMode.FreeForAll;
                    ResetToLobby();
                }
                nextRoomId.Value = Guid.NewGuid().ToString("N");
                foreach (var clientId in NetworkManager.ConnectedClientsIds) OnClientConnected(clientId);
            }
            // 연습장은 로그인하지 않고 들어온다.
            IdentifyRpc(IsPractice ? "" : AuthenticationService.Instance.PlayerId, Nickname.Saved);
            SendPhoto();
            Notify();
        }

        public override void OnNetworkDespawn()
        {
            phase.OnValueChanged = null;
            mode.OnValueChanged = null;
            round.OnValueChanged = null;
            preparation.OnValueChanged = null;
            winnerTeam.OnValueChanged = null;
            pointScored.OnValueChanged = null;
            nextRoomId.OnValueChanged = null;
            players.OnListChanged -= OnPlayersChanged;
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            IsPractice = false;
            PartSprites.Clear();
            ClearPhotos();
            Changed?.Invoke();
        }

        private void OnPlayersChanged(NetworkListEvent<PlayerState> e) => Notify();

        private void Notify()
        {
            // 같은 장면에서 다시 물어봐도 바뀐 값을 준다.
            readFrame = -1;
            Save();
            Changed?.Invoke();
        }

        // ---------- 플레이어가 부르는 함수 ----------

        /// <summary>준비 상태를 바꾼다. 대기방과 경기 종료 화면에서 쓰고, 재정비에서는 끝낸 준비를 취소하는 것만 된다.</summary>
        public void SetReady(bool value) => ReadyRpc(value);

        /// <summary>모드를 바꾼다. 방장만 할 수 있다.</summary>
        public void SetMode(MatchMode value)
        {
            if (!IsServer || !IsWaiting) return;
            mode.Value = value;
            ResetToLobby();
        }

        /// <summary>모두 준비했고 인원이 맞아서 시작할 수 있는지.</summary>
        public bool CanStart => IsSpawned && IsWaiting && AllReady() && HasValidTeams();

        /// <summary>경기를 시작한다. 방장만 할 수 있다.</summary>
        public void StartGame()
        {
            if (IsServer && CanStart) StartMatch();
        }

        /// <summary>2대2의 팀을 무작위로 다시 나눈다. 방장만 할 수 있다.</summary>
        public void ShuffleTeams()
        {
            if (!IsServer || !IsWaiting || Mode != MatchMode.Teams) return;
            var order = new List<int>();
            for (var i = 0; i < players.Count; i++) order.Insert(UnityEngine.Random.Range(0, order.Count + 1), i);
            for (var i = 0; i < order.Count; i++)
            {
                var state = players[order[i]];
                state.Team = (byte)(i % 2);
                state.Ready = state.IsBot;
                players[order[i]] = state;
            }
        }

        /// <summary>빈 자리에 봇을 넣는다. 방장만 할 수 있다.</summary>
        public void AddBot()
        {
            if (!IsServer || !IsWaiting || players.Count >= MatchRules.MaxPlayers) return;
            // 실제 접속 번호와 겹치지 않는 번호를 쓴다.
            var id = ulong.MaxValue - 100;
            while (SlotOf(id) >= 0) id--;
            var used = new List<string>();
            for (var i = 0; i < players.Count; i++) used.Add(players[i].Name.ToString());
            players.Add(new PlayerState { ClientId = id, PlayerId = "", Name = BotLoadout.PickName(used), Connected = true, IsBot = true });
            ResetToLobby();
        }

        /// <summary>봇을 뺀다. 방장만 할 수 있다.</summary>
        public void RemoveBot(int slot)
        {
            if (!IsServer || !IsWaiting || slot >= players.Count || !players[slot].IsBot) return;
            players.RemoveAt(slot);
            ResetToLobby();
        }

        /// <summary>대기방과 경기 종료 화면에서 모두에게 이모티콘을 보여 준다.</summary>
        public void SendEmote(byte id)
        {
            if (IsSpawned && IsWaiting) EmoteRpc(id);
        }

        /// <summary>코스트를 내고 상점을 재입고한다. 방장이 확인하면 PlayerState.Restocks가 하나 오른다.</summary>
        public void Restock() => RestockRpc();

        /// <summary>쇼핑과 그림을 끝내고 전투 준비를 완료한다.</summary>
        public void SubmitBuild()
        {
            SubmitRpc(MyBuild);
        }

        // ---------- 전투 코드가 부르는 함수 (방장만) ----------

        /// <summary>곤충이 쓰러졌다. 한 팀만 남으면 판이 끝난다.</summary>
        public void ReportDeath(int slot)
        {
            if (IsServer && Phase == MatchPhase.Fight) CheckRoundOver(players[slot].Team);
        }

        /// <summary>그 자리의 곤충이 다음 판을 이만큼 높은 배율로 시작한다.</summary>
        public void AddStartPercent(int slot, float amount) => startPercent[slot] += amount;

        /// <summary>때린 사람과 맞은 사람 모두에게 그 피해를 더한다. 점수가 나면 이것으로 코스트를 받는다.</summary>
        public void AddDamage(int by, int to, float amount)
        {
            if (!IsServer || amount <= 0f) return;
            roundDealt[by] += amount;
            roundTaken[to] += amount;
        }

        /// <summary>상대를 떨어뜨렸다. 점수가 날 때 킬마다 코스트를 더 받는다.</summary>
        public void AddKill(int slot)
        {
            if (!IsServer || IsPractice || Phase != MatchPhase.Fight || slot < 0 || slot >= players.Count) return;
            var state = players[slot];
            state.Kills++;
            players[slot] = state;
        }

        /// <summary>상대의 코스트를 뺏는다. 이미 다 썼으면 다음에 받을 코스트에서 빠진다.</summary>
        public void StealCost(int to, int from, int amount)
        {
            if (!IsServer || IsPractice || Phase != MatchPhase.Fight) return;
            stolen[from] -= amount;
            stolen[to] += amount;
        }

        // 아주 빠르게 때리면 한 대마다 모두의 화면을 다시 그리게 되므로, 뺏은 코스트는 모아서 알린다.
        private void ShareStolen()
        {
            if (Time.time < nextShare) return;
            nextShare = Time.time + ShareInterval;
            for (var i = 0; i < stolen.Length; i++)
            {
                if (stolen[i] == 0) continue;
                if (i < players.Count && (Phase == MatchPhase.Fight || Phase == MatchPhase.RoundEnd)) AddBudget(i, stolen[i]);
                stolen[i] = 0;
            }
        }

        private void AddBudget(int slot, int amount)
        {
            var state = players[slot];
            state.Budget += amount;
            players[slot] = state;
        }

        /// <summary>그 자리의 팀이 바로 1점을 얻고 판을 이긴다.</summary>
        public void WinPoint(int slot)
        {
            if (!IsServer || IsPractice || Phase != MatchPhase.Fight) return;
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                if (state.Team != players[slot].Team) continue;
                state.Rounds = MatchRules.RoundsPerPoint - 1;
                players[i] = state;
            }
            EndRound(players[slot].Team);
        }

        public void RegisterBug(BugHealth bug)
        {
            bugs[bug.Slot] = bug;
            Notify();
        }

        public void UnregisterBug(BugHealth bug)
        {
            for (var i = 0; i < bugs.Length; i++)
                if (bugs[i] == bug) bugs[i] = null;
        }

        // ---------- 방장의 경기 진행 ----------

        private bool IsWaiting => Phase == MatchPhase.Lobby || Phase == MatchPhase.MatchEnd;

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;
            if (IsPractice)
            {
                // 카메라가 맵에 도착한 다음에 시작한다.
                if (Phase == MatchPhase.Lobby && TestCamera.AtArena) StartPractice();
                return;
            }
            if (Phase == MatchPhase.Restoring) UpdateRestore();
            ShareStolen();
            if (NetworkManager.ServerTime.Time < phaseEndTime.Value) return;
            if (Phase == MatchPhase.Countdown) phase.Value = MatchPhase.Fight;
            else if (Phase == MatchPhase.RoundEnd) FinishRound();
        }

        private void OnClientConnected(ulong clientId)
        {
            if (SlotOf(clientId) >= 0) return;
            if (Phase == MatchPhase.Restoring)
            {
                arrived.Add(clientId);
                ReturnToSeat(clientId);
                return;
            }
            // 자리가 없어도 봇이 있으면 사람에게 양보한다.
            if (IsWaiting && players.Count >= MatchRules.MaxPlayers)
                for (var i = players.Count - 1; i >= 0; i--)
                {
                    if (!players[i].IsBot) continue;
                    players.RemoveAt(i);
                    break;
                }
            if (!IsWaiting || players.Count >= MatchRules.MaxPlayers)
            {
                if (clientId != NetworkManager.ServerClientId) NetworkManager.DisconnectClient(clientId, RejectReason);
                return;
            }
            identities.TryGetValue(clientId, out var who);
            players.Add(new PlayerState { ClientId = clientId, PlayerId = who.Id ?? "", Name = who.Name ?? "", Connected = true });
            ResetToLobby();
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (!IsSpawned || NetworkManager.ShutdownInProgress || clientId == NetworkManager.ServerClientId) return;
            var slot = SlotOf(clientId);
            if (slot < 0) return;

            var state = players[slot];
            state.Connected = false;
            state.Ready = true;
            players[slot] = state;
            if (Phase == MatchPhase.Restoring) return;

            // 상대가 더 없으면 대기방으로, 남아 있으면 그대로 이어서 진행한다.
            if (IsWaiting || CountTeams(i => true) < 2) ResetToLobby();
            else if (Phase == MatchPhase.Fight) CheckRoundOver(state.Team);
            else if (Phase == MatchPhase.Build) TryStartRound();
        }

        private void ResetToLobby()
        {
            DespawnBugs();
            for (var i = players.Count - 1; i >= 0; i--)
                if (!players[i].Connected) players.RemoveAt(i);
            for (var i = 0; i < players.Count; i++)
                players[i] = new PlayerState { ClientId = players[i].ClientId, PlayerId = players[i].PlayerId, Name = players[i].Name, Connected = true, IsBot = players[i].IsBot, Ready = players[i].IsBot, Team = (byte)(Mode == MatchMode.Teams ? i % 2 : i) };
            Array.Clear(startPercent, 0, startPercent.Length);
            round.Value = 0;
            preparation.Value = 0;
            winnerTeam.Value = -1;
            pointScored.Value = false;
            phase.Value = MatchPhase.Lobby;
            UpdateRoomLock();
        }

        // 사람으로 정원이 찼거나 경기 중이면 새로 들어오지 못하게 방을 잠근다.
        private void UpdateRoomLock()
        {
            if (IsPractice) return;
            var people = 0;
            for (var i = 0; i < players.Count; i++)
                if (!players[i].IsBot) people++;
            if (RoomManager.Instance != null) RoomManager.Instance.SetLocked(!IsWaiting || people >= MatchRules.MaxPlayers);
        }

        // ---------- 연습장 ----------

        /// <summary>연습장의 더미가 앉는 자리.</summary>
        public const int DummySlot = 1;

        // 나와 더미를 세우고 바로 싸움을 시작한다. 이 싸움은 나갈 때까지 끝나지 않는다.
        private void StartPractice()
        {
            players.Add(new PlayerState { ClientId = ulong.MaxValue - 100, PlayerId = "", Name = "더미", Connected = true, IsBot = true, Team = DummySlot });
            round.Value = 1;

            // 모든 특성을 가지고 있지만 처음에는 모두 빼 둔다. 뿔은 바로 싸울 수 있게 하나 그려 준다.
            var build = MyBuild;
            var traits = new List<byte>();
            foreach (var trait in EffectDatabase.All)
                if (EffectDatabase.IsForSale(trait.Id)) traits.Add(trait.Id);
            build.Traits = traits.ToArray();
            build.Off = new byte[traits.Count];
            for (var i = 0; i < build.Off.Length; i++) build.Off[i] = 1;
            build.Weapon = BotLoadout.StarterHorn(build.Character);
            MyBuild = build;
            LoadoutRpc((byte)LocalSlot, build);
            // 더미는 들어올 때마다 다른 곤충이다. 뿔도 특성도 없다.
            var dummy = BugBuild.Empty;
            dummy.Character = (byte)UnityEngine.Random.Range(0, CharacterDatabase.Count);
            LoadoutRpc(DummySlot, dummy);

            for (var i = 0; i < players.Count; i++)
            {
                var bug = Instantiate(bugPrefab, new Vector3(i == DummySlot ? PracticeRoom.DummyX : PracticeRoom.PlayerX, spawnHeight), Quaternion.identity);
                bug.GetComponent<BugHealth>().Assign(i, 0f);
                bug.Spawn(true);
            }
            phase.Value = MatchPhase.Fight;
        }

        /// <summary>연습장의 인벤토리에서 고른 대로 바로 갈아입는다.</summary>
        public void WearPractice()
        {
            if (!IsPractice || !IsServer || LocalSlot < 0) return;
            LoadoutRpc((byte)LocalSlot, MyBuild);
            if (TestArena.Instance != null) TestArena.Instance.RestartClock();
        }

        /// <summary>연습장의 인벤토리를 여닫을 때처럼 경기 상태는 그대로인데 화면만 바뀔 때 부른다.</summary>
        public void Redraw() => Changed?.Invoke();

        private void StartMatch()
        {
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                state.Ready = state.IsBot;
                state.Rounds = state.Points = 0;
                state.Budget = MatchRules.StartCost;
                state.BestDealt = state.BestTaken = state.Reward = state.Restocks = state.Kills = 0;
                players[i] = state;
                if (state.IsBot) loadouts[i] = BugBuild.Empty;
            }
            winnerTeam.Value = -1;
            pointScored.Value = false;
            preparation.Value = 0;
            alliesPicked = false;
            Array.Clear(photoShared, 0, photoShared.Length);
            round.Value = 1;
            Array.Clear(startPercent, 0, startPercent.Length);
            PrepareBots();
            NewMatchRpc();
            phase.Value = MatchPhase.Build;
            UpdateRoomLock();
        }

        // 봇은 받은 코스트로 바로 특성을 사고 준비를 끝낸다.
        private void PrepareBots()
        {
            for (var i = 0; i < players.Count; i++)
                if (players[i].IsBot) loadouts[i] = BotLoadout.Upgrade(loadouts[i], players[i].Budget);
        }

        private int CountTeams(Predicate<int> include)
        {
            var teams = new HashSet<byte>();
            for (var i = 0; i < players.Count; i++)
                if (players[i].Connected && include(i)) teams.Add(players[i].Team);
            return teams.Count;
        }

        private bool IsAlive(int slot) => bugs[slot] != null && bugs[slot].IsSpawned && bugs[slot].IsAlive;

        private void CheckRoundOver(byte fallenTeam)
        {
            if (CountTeams(IsAlive) > 1) return;

            // 남은 팀이 이긴다. 동시에 모두 쓰러졌으면 마지막에 쓰러진 팀을 뺀 아무 팀이다.
            var winner = -1;
            for (var i = 0; i < players.Count; i++)
                if (players[i].Connected && IsAlive(i)) winner = players[i].Team;
            for (var i = 0; i < players.Count && winner < 0; i++)
                if (players[i].Connected && players[i].Team != fallenTeam) winner = players[i].Team;
            if (winner >= 0) EndRound(winner);
        }

        private void EndRound(int winner)
        {
            var scored = false;
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                state.BestDealt = Mathf.Max(state.BestDealt, roundDealt[i]);
                state.BestTaken = Mathf.Max(state.BestTaken, roundTaken[i]);
                roundDealt[i] = roundTaken[i] = 0f;
                players[i] = state;
                if (state.Team != winner) continue;
                state.Rounds++;
                if (state.Rounds >= MatchRules.RoundsPerPoint)
                {
                    state.Points++;
                    scored = true;
                }
                players[i] = state;
            }
            winnerTeam.Value = winner;
            pointScored.Value = scored;
            SetTimer(RoundEndSeconds);
            phase.Value = MatchPhase.RoundEnd;
        }

        private void FinishRound()
        {
            DespawnBugs();

            // 아직 점수가 나지 않았으면 재정비 없이 바로 다음 판을 한다.
            if (!PointScored)
            {
                round.Value++;
                StartCountdown();
                return;
            }

            var finished = false;
            var next = preparation.Value + 1;
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                finished |= state.Points >= MatchRules.PointsToFinish;
                state.Rounds = 0;
                state.Ready = !state.Connected || state.IsBot;
                state.Reward = MatchRules.Reward(state.BestDealt + state.BestTaken, state.Team == winnerTeam.Value, state.Kills);
                state.Kills = 0;
                state.BestDealt = state.BestTaken = 0f;
                state.Restocks = 0;
                // 뺏긴 코스트가 받은 것보다 많아도, 이미 산 특성을 못 끼게 되지는 않는다.
                state.Budget = Mathf.Max(state.Budget + state.Reward, loadouts[i].Spent);
                players[i] = state;
            }
            if (finished)
            {
                for (var i = players.Count - 1; i >= 0; i--)
                    if (!players[i].Connected) players.RemoveAt(i);
                phase.Value = MatchPhase.MatchEnd;
                UpdateRoomLock();
                return;
            }

            round.Value++;
            alliesPicked = false;
            preparation.Value = next;
            PrepareBots();
            phase.Value = MatchPhase.Build;
        }

        private void SetTimer(float seconds) => phaseEndTime.Value = NetworkManager.ServerTime.Time + seconds;

        private bool AllReady()
        {
            for (var i = 0; i < players.Count; i++)
                if (!players[i].Ready) return false;
            return true;
        }

        private void TryStartRound()
        {
            if (!AllReady()) return;
            for (var i = 0; i < players.Count; i++) LoadoutRpc((byte)i, loadouts[i]);
            StartCountdown();
        }

        private void StartCountdown()
        {
            // 정비하고 처음 하는 판에서만 동맹을 고르고, 누구인지 보여 준다.
            allyScene.Value = PickAllies();
            SetTimer(MatchRules.CountSeconds + (allyScene.Value ? MatchRules.AllySceneSeconds(AllyPairs().Count) : 0f));
            Array.Clear(roundDealt, 0, roundDealt.Length);
            Array.Clear(roundTaken, 0, roundTaken.Length);
            SharePhotos();
            phase.Value = MatchPhase.Countdown;

            // 팀끼리 모여서 시작하도록 팀 순서로 왼쪽부터 세운다.
            var order = new List<int>();
            for (var i = 0; i < players.Count; i++)
                if (players[i].Connected) order.Add(i);
            order.Sort((a, b) => players[a].Team != players[b].Team ? players[a].Team.CompareTo(players[b].Team) : a.CompareTo(b));
            var places = PlaceBugs(order);
            for (var i = 0; i < order.Count; i++)
            {
                var x = places[i];
                var bug = Instantiate(bugPrefab, new Vector3(x, spawnHeight), Quaternion.identity);
                bug.GetComponent<BugHealth>().Assign(order[i], startPercent[order[i]]);
                startPercent[order[i]] = 0f;
                if (players[order[i]].IsBot) bug.Spawn(true);
                else bug.SpawnWithOwnership(players[order[i]].ClientId, true);
            }
            if (!allyScene.Value) return;
            // 동맹 연출(AllyScene)은 등을 맞대고 끝난다. 싸움이 시작될 때까지 그대로 서로 바깥을 보고 있는다.
            foreach (var pair in AllyPairs())
            {
                TestBug a = TestBug.BySlot[pair.x], b = TestBug.BySlot[pair.y];
                if (a == null || b == null) continue;
                var isLeft = a.transform.position.x <= b.transform.position.x;
                a.Face = isLeft ? -1 : 1;
                b.Face = -a.Face;
            }
        }

        // 한 경기에 한 번씩, 사진을 바꾸면 한 번 더 보낸다.
        private void SharePhotos()
        {
            for (var i = 0; i < players.Count; i++)
            {
                if (photoShared[i] || !loadouts[i].Wears(EffectDatabase.Taunt) || !sentPhotos.TryGetValue(players[i].ClientId, out var photo)) continue;
                photoShared[i] = true;
                PhotoRpc((byte)i, photo);
            }
        }

        // 임시동맹은 개인전에서 셋 이상일 때만 맺을 수 있다.
        private bool CanAlly
        {
            get
            {
                var count = 0;
                foreach (var player in players)
                    if (player.Connected) count++;
                return Mode == MatchMode.FreeForAll && count > 2;
            }
        }

        /// <summary>지금 이 방의 상점에 나올 수 있는 특성인지. 쓸 수 없는 임시동맹은 뺀다.</summary>
        public bool CanOffer(byte trait) => EffectDatabase.IsForSale(trait) && (trait != EffectDatabase.Alliance || CanAlly);

        // 동맹을 새로 골랐으면 true. 한 사람은 한 명하고만 맺으므로, 넷이 모두 끼고 있으면 둘씩 두 쌍이 된다.
        private bool PickAllies()
        {
            if (alliesPicked) return false;
            alliesPicked = true;
            allies.Value = 0;
            if (!CanAlly) return false;
            // 앞 번호가 늘 먼저 고르지 않게 순서를 섞는다.
            var single = new List<int>();
            for (var i = 0; i < players.Count; i++)
                if (players[i].Connected) single.Insert(UnityEngine.Random.Range(0, single.Count + 1), i);
            allies.Value = PairUp(single, slot => GetStats(slot).Alliance);
            return allies.Value != 0;
        }

        // 특성을 낀 사람이 차례로, 아직 동맹이 없는 사람 가운데 하나를 고른다. 섞인 순서에서 맨 앞의 남을 고르면 무작위다.
        private static ushort PairUp(List<int> single, Predicate<int> wants)
        {
            var picked = 0;
            while (single.Count > 1)
            {
                var index = single.FindIndex(wants);
                if (index < 0) break;
                var slot = single[index];
                single.RemoveAt(index);
                var other = single[0];
                single.RemoveAt(0);
                picked |= (other + 1) << (slot * 4);
            }
            return (ushort)picked;
        }

        // 시작 위치를 정한다. 동맹끼리는 한데 모아 나란히 세우고, 가장 큰 무리를 가운데에 둔다. order도 왼쪽부터의 순서로 바뀐다.
        private List<float> PlaceBugs(List<int> order)
        {
            var groups = new List<List<int>>();
            var left = new List<int>(order);
            while (left.Count > 0)
            {
                // 이어진 사람이 적은 쪽 끝에서 시작해야 한 줄로 늘어설 수 있다.
                var next = left[0];
                foreach (var slot in left)
                    if (Links(slot, left) < Links(next, left)) next = slot;
                var group = new List<int>();
                while (next >= 0)
                {
                    group.Add(next);
                    left.Remove(next);
                    var last = next;
                    next = left.FindIndex(x => ArePicked(last, x)) is var found && found >= 0 ? left[found] : -1;
                }
                groups.Add(group);
            }
            if (groups.Count == 3)
            {
                var biggest = groups.FindIndex(x => x.Count > 1);
                if (biggest >= 0) (groups[1], groups[biggest]) = (groups[biggest], groups[1]);
            }

            order.Clear();
            var places = new List<float>();
            var spread = groups.Count <= 2 ? spawnSpread.x : spawnSpread.y;
            for (var i = 0; i < groups.Count; i++)
            {
                var center = groups.Count > 1 ? Mathf.Lerp(-spread, spread, i / (groups.Count - 1f)) : 0f;
                for (var k = 0; k < groups[i].Count; k++)
                {
                    order.Add(groups[i][k]);
                    places.Add(center + (k - (groups[i].Count - 1) / 2f) * AllyGap);
                }
            }
            return places;
        }

        private int Links(int slot, List<int> others)
        {
            var count = 0;
            foreach (var other in others)
                if (ArePicked(slot, other)) count++;
            return count;
        }

        private void DespawnBugs()
        {
            foreach (var bug in bugs)
                if (bug != null && bug.IsSpawned) bug.NetworkObject.Despawn();
        }

        // ---------- 방장 이어받기 ----------

        // 방장은 언제든 갑자기 사라질 수 있으므로, 바뀔 때마다 각자 최신 상태를 적어 둔다.
        private void Save()
        {
            if (!IsSpawned) return;
            if (nextRoomId.Value.Length > 0) savedRoomId = nextRoomId.Value.ToString();
            if (Phase == MatchPhase.Restoring || LocalSlot < 0) return;

            IsRecovering = false;
            saved = new Snapshot
            {
                Mode = Mode, Phase = Phase, Round = Round, Preparation = Preparation, WinnerTeam = WinnerTeam, PointScored = PointScored,
                Players = new PlayerState[players.Count],
            };
            for (var i = 0; i < players.Count; i++) saved.Players[i] = players[i];
        }

        /// <summary>
        /// 방장이 사라졌을 때 이어받기를 시작한다. 이어받을 경기가 없으면 false.
        /// order는 새 방을 열 차례로, 0번이 먼저 열고 실패하면 다음 사람이 연다.
        /// </summary>
        public bool BeginRecovery(out string roomId, out int order)
        {
            roomId = savedRoomId;
            order = 0;
            if (saved == null || string.IsNullOrEmpty(roomId)) return false;

            var me = AuthenticationService.Instance.PlayerId;
            foreach (var player in saved.Players)
            {
                if (player.PlayerId == me)
                {
                    IsRecovering = true;
                    Changed?.Invoke();
                    return true;
                }
                if (player.Connected && !player.IsBot && player.ClientId != NetworkManager.ServerClientId) order++;
            }
            return false;
        }

        public void CancelRecovery()
        {
            IsRecovering = false;
            saved = null;
            Changed?.Invoke();
        }

        // 새 방장: 적어 둔 상태를 되살리고 모두 돌아오기를 기다린다.
        private void BeginRestore()
        {
            phase.Value = MatchPhase.Restoring;
            players.Clear();
            mode.Value = saved.Mode;
            round.Value = saved.Round;
            preparation.Value = saved.Preparation;
            winnerTeam.Value = saved.WinnerTeam;
            pointScored.Value = saved.PointScored;
            for (var i = 0; i < saved.Players.Length; i++)
            {
                var state = saved.Players[i];
                awaited[i] = state.Connected && !state.IsBot && state.ClientId != NetworkManager.ServerClientId;
                // 연결 번호가 새로 매겨지므로, 돌아올 때까지 겹치지 않는 번호를 넣어 둔다.
                state.ClientId = ulong.MaxValue - (ulong)i;
                state.Connected = state.IsBot;
                players.Add(state);
            }
            resumeAt = 0;
            SetTimer(RestoreSeconds);
        }

        private void ReturnToSeat(ulong clientId)
        {
            if (!arrived.Contains(clientId) || !identities.TryGetValue(clientId, out var who)) return;
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                if (state.Connected || state.PlayerId != who.Id) continue;
                state.ClientId = clientId;
                state.Connected = true;
                players[i] = state;
                return;
            }
        }

        private void UpdateRestore()
        {
            var now = NetworkManager.ServerTime.Time;
            var everyone = true;
            for (var i = 0; i < players.Count; i++) everyone &= !awaited[i] || players[i].Connected;

            // 바뀐 자리 번호가 모두에게 전달된 다음에 곤충을 내보내야 한다.
            if (!everyone) resumeAt = 0;
            else if (resumeAt <= 0) resumeAt = now + 0.5;
            if (everyone ? now >= resumeAt : now >= phaseEndTime.Value) FinishRestore();
        }

        private void FinishRestore()
        {
            var before = saved.Phase;
            for (var i = 0; i < players.Count; i++) SetReadyValue(i, !players[i].Connected || players[i].IsBot);

            if (CountTeams(i => true) < 2 || before == MatchPhase.Lobby || before == MatchPhase.MatchEnd)
            {
                ResetToLobby();
            }
            else
            {
                for (var i = 0; i < players.Count; i++) LoadoutRpc((byte)i, loadouts[i]);
                if (before == MatchPhase.RoundEnd) FinishRound();         // 이미 난 결과는 그대로 두고 다음으로
                else if (before == MatchPhase.Build)                       // 각자 꾸미던 것부터 이어서
                {
                    PrepareBots();
                    phase.Value = before;
                }
                else StartCountdown();                                     // 싸우던 판은 처음부터 다시
                UpdateRoomLock();
            }

            // 자리를 찾지 못한 사람은 평소처럼 처리한다.
            foreach (var clientId in new List<ulong>(NetworkManager.ConnectedClientsIds)) OnClientConnected(clientId);
        }

        // ---------- 통신 ----------

        /// <summary>내 '줴줴이야' 사진을 방장에게 보낸다. 방에 들어올 때와 재정비에서 사진을 바꿨을 때 부른다.</summary>
        public void SendPhoto()
        {
            if (IsSpawned && TauntPhoto.Has) SendPhotoRpc(TauntPhoto.Data);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SendPhotoRpc(byte[] photo, RpcParams rpc = default)
        {
            if (photo == null || photo.Length == 0 || photo.Length > TauntPhoto.MaxBytes) return;
            var sender = rpc.Receive.SenderClientId;
            sentPhotos[sender] = photo;
            // 이미 나눠 준 사진이 있으면 다음 판을 시작할 때 새 사진으로 다시 나눠 준다.
            var slot = SlotOf(sender);
            if (slot >= 0) photoShared[slot] = false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PhotoRpc(byte slot, byte[] photo)
        {
            if (slot >= photos.Length) return;
            TauntPhoto.Release(photos[slot]);
            photos[slot] = TauntPhoto.ToSprite(photo);
        }

        private void ClearPhotos()
        {
            for (var i = 0; i < photos.Length; i++)
            {
                TauntPhoto.Release(photos[i]);
                photos[i] = null;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void IdentifyRpc(string playerId, string nickname, RpcParams rpc = default)
        {
            var clientId = rpc.Receive.SenderClientId;
            nickname = Nickname.Clean(nickname);
            identities[clientId] = (playerId, nickname);
            if (RoomManager.Instance != null) RoomManager.Instance.Identify(clientId, playerId);

            var slot = SlotOf(clientId);
            if (slot >= 0)
            {
                var state = players[slot];
                state.PlayerId = playerId;
                state.Name = nickname;
                players[slot] = state;
            }
            else if (Phase == MatchPhase.Restoring)
            {
                ReturnToSeat(clientId);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReadyRpc(bool value, RpcParams rpc = default)
        {
            var slot = SlotOf(rpc.Receive.SenderClientId);
            // 재정비를 끝내는 것은 구성을 함께 보내야 하므로 SubmitRpc가 한다.
            if (slot < 0 || !IsWaiting && (value || Phase != MatchPhase.Build)) return;
            SetReadyValue(slot, value);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void EmoteRpc(byte id, RpcParams rpc = default)
        {
            var slot = SlotOf(rpc.Receive.SenderClientId);
            // 보내는 쪽에서도 막지만, 도배하지 못하게 방장이 한 번 더 확인한다. 도착 간격이 흔들리는 만큼은 봐준다.
            if (!IsWaiting || slot < 0 || Time.unscaledTime < nextEmote[slot]) return;
            nextEmote[slot] = Time.unscaledTime + EmoteBar.Cooldown * 0.7f;
            ShowEmoteRpc((byte)slot, id);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShowEmoteRpc(byte slot, byte id)
        {
            if (slot < MatchRules.MaxPlayers) EmoteShown?.Invoke(slot, id);
        }

        private bool HasValidTeams()
        {
            if (players.Count < MatchRules.MinPlayers(Mode)) return false;
            if (Mode != MatchMode.Teams) return true;
            var first = 0;
            for (var i = 0; i < players.Count; i++)
                if (players[i].Team == 0) first++;
            return first == 2;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitRpc(BugBuild build, RpcParams rpc = default)
        {
            var slot = SlotOf(rpc.Receive.SenderClientId);
            if (Phase != MatchPhase.Build || slot < 0 || players[slot].Ready) return;
            if (!build.IsValid(players[slot].Budget))
            {
                Debug.LogWarning($"[Match] {slot}번 자리의 구성이 규칙과 맞지 않아 거절했습니다.");
                return;
            }
            // 캐릭터는 첫 정비에서만 고를 수 있다.
            if (Preparation > 0) build.Character = loadouts[slot].Character;
            loadouts[slot] = build;
            SetReadyValue(slot, true);
            TryStartRound();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RestockRpc(RpcParams rpc = default)
        {
            var slot = SlotOf(rpc.Receive.SenderClientId);
            if (Phase != MatchPhase.Build || slot < 0 || players[slot].Ready) return;
            var state = players[slot];
            var price = MatchRules.RestockPrice(state.Restocks);
            if (state.Budget < price) return;
            state.Budget -= price;
            state.Restocks++;
            players[slot] = state;
        }

        // 캐릭터와 그린 뿔은 남기고, 산 특성만 처음으로 되돌린다.
        [Rpc(SendTo.ClientsAndHost)]
        private void NewMatchRpc()
        {
            var build = BugBuild.Empty;
            build.Weapon = MyBuild.Weapon;
            build.Character = MyBuild.Character;
            build.Skin = MyBuild.Skin;
            MyBuild = build;
            ShopStock = null;
            ClearPhotos();
            Notify();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void LoadoutRpc(byte slot, BugBuild build)
        {
            loadouts[slot] = build;
            LoadoutChanged?.Invoke(slot);
        }

        private void SetReadyValue(int slot, bool value)
        {
            var state = players[slot];
            state.Ready = value;
            players[slot] = state;
        }
    }
}
