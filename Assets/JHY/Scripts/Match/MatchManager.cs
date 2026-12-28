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
        private const float CountdownSeconds = 3f;
        private const float RoundEndSeconds = 2.5f;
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
        // 방장이 나갔을 때 남은 사람들이 모일 방의 번호. 미리 나눠 가져야 연락 없이도 만날 수 있다.
        private readonly NetworkVariable<FixedString64Bytes> nextRoomId = new NetworkVariable<FixedString64Bytes>();
        private NetworkList<PlayerState> players;

        private readonly BugBuild[] loadouts = new BugBuild[MatchRules.MaxPlayers];
        private readonly BugHealth[] bugs = new BugHealth[MatchRules.MaxPlayers];
        // 다음 판을 시작할 때 미리 올라가 있을 배율
        private readonly float[] startPercent = new float[MatchRules.MaxPlayers];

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

        /// <summary>방장이 나가서 새 방장에게 옮겨 가는 중인지.</summary>
        public bool IsRecovering { get; private set; }

        /// <summary>화면을 다시 그려야 할 때 호출된다.</summary>
        public event Action Changed;
        /// <summary>해당 자리의 파츠와 그림이 도착했을 때 호출된다.</summary>
        public event Action<int> LoadoutChanged;

        public MatchPhase Phase => phase.Value;
        public MatchMode Mode => mode.Value;
        public int Round => round.Value;
        /// <summary>0은 경기 시작, 1부터 몇 번째 재정비인지.</summary>
        public int Preparation => preparation.Value;
        public int WinnerTeam => winnerTeam.Value;
        /// <summary>방금 끝난 판으로 점수가 났는지.</summary>
        public bool PointScored => pointScored.Value;
        public float PhaseTimeLeft => IsSpawned ? Mathf.Max(0f, (float)(phaseEndTime.Value - NetworkManager.ServerTime.Time)) : 0f;

        public int PlayerCount => IsSpawned ? players.Count : 0;
        public PlayerState GetPlayer(int slot) => players[slot];
        /// <summary>화면에 보여 줄 이름.</summary>
        public string NameOf(int slot) => players[slot].Name.Length > 0 ? players[slot].Name.ToString() : $"{slot + 1}P";
        public int LocalSlot => IsSpawned ? SlotOf(NetworkManager.LocalClientId) : -1;
        public int LocalTeam => LocalSlot >= 0 ? players[LocalSlot].Team : -1;
        public BugBuild GetLoadout(int slot) => loadouts[slot];
        public BugStats GetStats(int slot) => BugStats.From(loadouts[slot]);
        public BugHealth GetBug(int slot) => bugs[slot];

        /// <summary>내가 꾸미는 중인 곤충. 완료를 누를 때 방장에게 보낸다.</summary>
        public BugBuild MyBuild { get; set; } = BugBuild.Empty;
        public int MyBudget => LocalSlot >= 0 ? players[LocalSlot].Budget : 0;

        public int SlotOf(ulong clientId)
        {
            for (var i = 0; i < players.Count; i++)
                if (players[i].ClientId == clientId) return i;
            return -1;
        }

        /// <summary>같은 팀인지. 팀끼리는 피해를 주지 않는다.</summary>
        public bool SameTeam(int a, int b) => players[a].Team == players[b].Team;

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
            if (!IsRecovering)
            {
                saved = null;
                var build = BugBuild.Empty;
                build.Character = CharacterDatabase.Saved;
                MyBuild = build;
                for (var i = 0; i < loadouts.Length; i++) loadouts[i] = BugBuild.Empty;
            }

            phase.OnValueChanged += (_, _) => Notify();
            mode.OnValueChanged += (_, _) => Notify();
            round.OnValueChanged += (_, _) => Notify();
            preparation.OnValueChanged += (_, _) => Notify();
            winnerTeam.OnValueChanged += (_, _) => Notify();
            pointScored.OnValueChanged += (_, _) => Notify();
            nextRoomId.OnValueChanged += (_, _) => Notify();
            players.OnListChanged += OnPlayersChanged;

            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += OnClientConnected;
                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
                identities.Clear();
                arrived.Clear();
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
            IdentifyRpc(AuthenticationService.Instance.PlayerId, Nickname.Saved);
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
            PartSprites.Clear();
            Changed?.Invoke();
        }

        private void OnPlayersChanged(NetworkListEvent<PlayerState> e) => Notify();

        private void Notify()
        {
            Save();
            Changed?.Invoke();
        }

        // ---------- 플레이어가 부르는 함수 ----------

        /// <summary>준비 상태를 바꾼다. 대기방과 경기 종료 화면에서만 동작한다.</summary>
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
            if (Phase == MatchPhase.Restoring) UpdateRestore();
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
            var people = 0;
            for (var i = 0; i < players.Count; i++)
                if (!players[i].IsBot) people++;
            if (RoomManager.Instance != null) RoomManager.Instance.SetLocked(!IsWaiting || people >= MatchRules.MaxPlayers);
        }

        private void StartMatch()
        {
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
                state.Ready = state.IsBot;
                state.Rounds = state.Points = 0;
                state.Budget = MatchRules.Income(0);
                players[i] = state;
                if (state.IsBot) loadouts[i] = BugBuild.Empty;
            }
            winnerTeam.Value = -1;
            pointScored.Value = false;
            preparation.Value = 0;
            round.Value = 1;
            Array.Clear(startPercent, 0, startPercent.Length);
            PrepareBots();
            NewMatchRpc();
            phase.Value = MatchPhase.Build;
            UpdateRoomLock();
        }

        // 봇은 받은 코스트로 바로 파츠를 사고 준비를 끝낸다.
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
            if (winner < 0) return;

            var scored = false;
            for (var i = 0; i < players.Count; i++)
            {
                var state = players[i];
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
                finished |= state.Points >= MatchRules.PointsToFinish(Mode, players.Count);
                state.Rounds = 0;
                state.Ready = !state.Connected || state.IsBot;
                state.Budget += MatchRules.Income(next) + (state.Team == winnerTeam.Value ? 0 : MatchRules.LoserBonus);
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
            SetTimer(CountdownSeconds);
            phase.Value = MatchPhase.Countdown;

            // 팀끼리 모여서 시작하도록 팀 순서로 왼쪽부터 세운다.
            var order = new List<int>();
            for (var i = 0; i < players.Count; i++)
                if (players[i].Connected) order.Add(i);
            order.Sort((a, b) => players[a].Team != players[b].Team ? players[a].Team.CompareTo(players[b].Team) : a.CompareTo(b));
            var spread = order.Count <= 2 ? spawnSpread.x : spawnSpread.y;
            for (var i = 0; i < order.Count; i++)
            {
                var x = order.Count > 1 ? Mathf.Lerp(-spread, spread, i / (order.Count - 1f)) : 0f;
                var bug = Instantiate(bugPrefab, new Vector3(x, spawnHeight), Quaternion.identity);
                bug.GetComponent<BugHealth>().Assign(order[i], startPercent[order[i]]);
                startPercent[order[i]] = 0f;
                if (players[order[i]].IsBot) bug.Spawn(true);
                else bug.SpawnWithOwnership(players[order[i]].ClientId, true);
            }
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
            if (!IsWaiting || slot < 0) return;
            SetReadyValue(slot, value);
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

        // 캐릭터와 그린 뿔은 남기고, 산 파츠만 처음으로 되돌린다.
        [Rpc(SendTo.ClientsAndHost)]
        private void NewMatchRpc()
        {
            var build = BugBuild.Empty;
            build.Weapon = MyBuild.Weapon;
            build.Character = MyBuild.Character;
            MyBuild = build;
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
