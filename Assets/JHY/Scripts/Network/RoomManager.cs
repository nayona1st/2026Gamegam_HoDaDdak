using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace JHY
{
    /// <summary>방 만들기, 코드로 참가, 나가기를 담당한다. 방장의 게임이 서버 역할을 겸한다.</summary>
    public class RoomManager : MonoBehaviour
    {
        public static RoomManager Instance { get; private set; }

        public ISession Session { get; private set; }
        public bool IsBusy { get; private set; }
        public string Status { get; private set; } = "";
        /// <summary>방장이 나가서 새 방으로 옮겨 가는 중인지.</summary>
        public bool IsRecovering { get; private set; }
        /// <summary>혼자 하는 연습장에 있는지. 인터넷을 쓰지 않으므로 Session이 없다.</summary>
        public bool IsPractice { get; private set; }
        /// <summary>방이나 연습장에 들어와 있는지. 아니면 메인 메뉴다.</summary>
        public bool IsPlaying => Session != null || IsRecovering || IsPractice;

        // 연습장에 있는 동안 떼어 둔, 온라인에서 쓰는 통신 장치
        private NetworkTransport online;

        /// <summary>방 상태나 안내 문구가 바뀔 때마다 호출된다.</summary>
        public event Action Changed;

        // 연결 번호 → 방에서 쓰는 플레이어 번호. 끊긴 사람의 자리를 비울 때 쓴다.
        private const string VersionKey = "version";
        private readonly Dictionary<ulong, string> playerIds = new Dictionary<ulong, string>();
        private bool wantLocked, isLocked, savingLock, stopRecovering;

        public void Identify(ulong clientId, string playerId) => playerIds[clientId] = playerId;

        /// <summary>새로 들어오는 것을 막거나 푼다. 방장만 부른다.</summary>
        public async void SetLocked(bool locked)
        {
            wantLocked = locked;
            if (savingLock) return;
            savingLock = true;
            try
            {
                // 저장하는 동안 값이 또 바뀌면 이어서 맞춘다.
                while (Session != null && Session.IsHost && isLocked != wantLocked)
                {
                    var target = wantLocked;
                    var host = Session.AsHost();
                    host.IsLocked = target;
                    await host.SavePropertiesAsync();
                    isLocked = target;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Room] 방 잠금을 바꾸지 못했습니다: {e.Message}");
            }
            finally
            {
                savingLock = false;
            }
        }

        private void Awake()
        {
            Instance = this;
            // 창이 뒤로 가도 방장의 게임이 멈추지 않아야 상대가 끊기지 않는다.
            Application.runInBackground = true;
            // 화면 주사율에 맞춰 그려야 움직임이 고르고, 그래픽카드를 쓸데없이 100% 쓰지 않는다.
            QualitySettings.vSyncCount = 1;
        }

        private void OnDestroy()
        {
            Unbind();
            if (Instance == this) Instance = null;
        }

        public Task CreateRoomAsync()
        {
            return RunAsync("방을 만드는 중...", async () =>
            {
                Bind(await MultiplayerService.Instance.CreateSessionAsync(RoomOptions()));
            });
        }

        private static SessionOptions RoomOptions(string type = null)
        {
            var options = new SessionOptions
            {
                MaxPlayers = MatchRules.MaxPlayers, IsPrivate = true,
                SessionProperties = new Dictionary<string, SessionProperty> { { VersionKey, new SessionProperty(GameVersion.Text, VisibilityPropertyOptions.Member) } },
            };
            if (type != null) options.Type = type;
            return options.WithRelayNetwork();
        }

        public Task JoinRoomAsync(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                SetStatus("방 코드를 입력해 주세요.");
                return Task.CompletedTask;
            }

            return RunAsync("참가하는 중...", async () =>
            {
                var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                if (session.Properties.TryGetValue(VersionKey, out var version) && version.Value == GameVersion.Text)
                {
                    Bind(session);
                    return;
                }
                // 다른 버전끼리 싸우면 서로의 데이터를 못 읽는다. 들어가기 전에 나온다.
                await LeaveQuietlyAsync(session);
                if (MatchManager.Instance != null) MatchManager.Instance.CancelRecovery();
                Status = "방장과 게임 버전이 달라요. 같은 실행 파일을 써 주세요";
            });
        }

        // ---------- 연습장 ----------

        /// <summary>연습장을 연다. 밖으로 나가지 않는 통신 장치로 바꿔서, 인터넷이 없어도 된다.</summary>
        public async Task StartPracticeAsync()
        {
            if (IsBusy || IsPlaying) return;
            IsBusy = true;
            SetStatus("연습장으로 가는 중...");
            var network = NetworkManager.Singleton;
            await WaitUntilAsync(() => !network.IsListening && !network.ShutdownInProgress, 5f);
            if (this == null) return;
            try
            {
                if (!network.TryGetComponent<SinglePlayerTransport>(out var alone)) alone = network.gameObject.AddComponent<SinglePlayerTransport>();
                online = network.NetworkConfig.NetworkTransport;
                network.NetworkConfig.NetworkTransport = alone;
                IsPractice = true;
                Status = "";
                if (!network.StartHost()) EndPractice("연습장을 열지 못했습니다.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EndPractice("연습장을 열지 못했습니다.");
            }
            finally
            {
                IsBusy = false;
                Changed?.Invoke();
            }
        }

        private async Task LeavePracticeAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            var network = NetworkManager.Singleton;
            network.Shutdown();
            await WaitUntilAsync(() => !network.IsListening && !network.ShutdownInProgress, 5f);
            if (this == null) return;
            IsBusy = false;
            EndPractice("");
            if (MatchManager.Instance != null) MatchManager.Instance.CancelRecovery();
        }

        private void EndPractice(string message)
        {
            if (online != null) NetworkManager.Singleton.NetworkConfig.NetworkTransport = online;
            online = null;
            IsPractice = false;
            SetStatus(message);
        }

        public Task LeaveRoomAsync()
        {
            if (IsPractice) return LeavePracticeAsync();
            if (IsRecovering)
            {
                stopRecovering = true;
                SetStatus("나가는 중...");
                return Task.CompletedTask;
            }
            var session = Session;
            if (session == null) return Task.CompletedTask;

            return RunAsync("나가는 중...", async () =>
            {
                Unbind();
                await session.LeaveAsync();
                if (MatchManager.Instance != null) MatchManager.Instance.CancelRecovery();
                Status = "방에서 나왔습니다.";
            });
        }

        private async Task RunAsync(string message, Func<Task> action)
        {
            if (IsBusy) return;
            IsBusy = true;
            SetStatus(message);
            try
            {
                await SignInAsync();
                await action();
            }
            catch (SessionException e)
            {
                Debug.LogWarning($"[Room] {e.Error}: {e.Message}");
                Status = e.Message.Contains("full") || e.Message.Contains("locked") ? "정원이 찼거나 이미 경기 중인 방입니다." : ToMessage(e.Error);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Status = "연결에 실패했습니다. 인터넷 연결을 확인해 주세요.";
            }
            finally
            {
                IsBusy = false;
                Changed?.Invoke();
            }
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
#if !UNITY_EDITOR
                // 한 PC에서 게임을 두 개 켜도 서로 다른 플레이어로 로그인되게 한다.
                options.SetProfile("p" + Guid.NewGuid().ToString("N").Substring(0, 12));
#endif
                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private void Bind(ISession session)
        {
            Session = session;
            session.Changed += RefreshStatus;
            session.RemovedFromSession += OnSessionClosed;
            session.Deleted += OnSessionClosed;
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientStopped += OnNetworkStopped;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            }
            isLocked = false;
            if (session.IsHost) SetLocked(wantLocked);
            RefreshStatus();
        }

        private void Unbind()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientStopped -= OnNetworkStopped;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
            if (Session == null) return;
            Session.Changed -= RefreshStatus;
            Session.RemovedFromSession -= OnSessionClosed;
            Session.Deleted -= OnSessionClosed;
            Session = null;
            playerIds.Clear();
        }

        private void OnSessionClosed() => OnRoomLost(false, "방이 닫혔습니다.");

        // 상대 게임이 강제 종료되면 방에 자리가 남아 아무도 못 들어온다. 방장이 그 자리를 비운다.
        private async void OnClientDisconnected(ulong clientId)
        {
            var session = Session;
            var network = NetworkManager.Singleton;
            if (session == null || !session.IsHost || network.ShutdownInProgress || clientId == NetworkManager.ServerClientId) return;

            if (!playerIds.Remove(clientId, out var guestId)) return;

            // 스스로 나간 경우에는 잠시 뒤 자리가 저절로 비워진다.
            await Task.Delay(1500);
            if (Session != session || !session.HasPlayer(guestId)) return;
            try
            {
                await session.AsHost().RemovePlayerAsync(guestId);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Room] 끊긴 상대를 내보내지 못했습니다: {e.Message}");
            }
        }

        private void OnNetworkStopped(bool wasHost) => OnRoomLost(wasHost, "연결이 끊겼습니다.");

        // 방장이 사라졌거나 연결이 끊겼다. 이어받을 경기가 있으면 새 방으로 옮겨 간다.
        private async void OnRoomLost(bool wasHost, string message)
        {
            var session = Session;
            if (session == null) return;
            Unbind();

            var network = NetworkManager.Singleton;
            var match = MatchManager.Instance;
            var rejected = network.DisconnectReason != null && network.DisconnectReason.Contains(MatchManager.RejectReason);
            if (wasHost || rejected || match == null || !match.BeginRecovery(out var roomId, out var order))
            {
                if (match != null) match.CancelRecovery();
                SetStatus(rejected ? MatchManager.RejectReason : message);
                await LeaveQuietlyAsync(session);
                return;
            }

            IsRecovering = true;
            stopRecovering = wantLocked = false;
            SetStatus("");
            await LeaveQuietlyAsync(session);
            await WaitUntilAsync(() => !network.IsListening && !network.ShutdownInProgress, 5f);
            var moved = await MoveToAsync(roomId, order, match);
            if (this == null) return;

            IsRecovering = false;
            if (moved)
            {
                Changed?.Invoke();
                return;
            }
            match.CancelRecovery();
            SetStatus(stopRecovering ? "방에서 나왔습니다." : "방장이 나갔고, 새 방에 연결하지 못했습니다.");
        }

        // 모두 같은 번호로 '없으면 만들고 있으면 참가'를 하므로, 누가 먼저 열든 한 방에 모인다.
        private async Task<bool> MoveToAsync(string roomId, int order, MatchManager match)
        {
            // 동시에 만들려고 부딪히지 않게 순서대로 시도한다.
            await WaitUntilAsync(() => stopRecovering, order * 1.5f);
            var deadline = Time.realtimeSinceStartup + 40f;
            while (this != null && !stopRecovering && Time.realtimeSinceStartup < deadline)
            {
                try
                {
                    var session = await MultiplayerService.Instance.CreateOrJoinSessionAsync(roomId, RoomOptions(roomId));
                    // 새 방장이 연결을 여는 중일 수 있어서 실제로 이어질 때까지 기다린다.
                    // 그 사람마저 나가면 방만 내게 넘어오므로(IsHost), 나와서 처음부터 다시 연다.
                    await WaitUntilAsync(() => stopRecovering || match.IsSpawned || session.IsHost, 12f);
                    if (match.IsSpawned && !stopRecovering)
                    {
                        Bind(session);
                        return true;
                    }
                    await LeaveQuietlyAsync(session);
                }
                catch (Exception e)
                {
                    Debug.Log($"[Room] 새 방으로 옮기기를 다시 시도합니다: {e.Message}");
                }
                await WaitUntilAsync(() => stopRecovering, 1.5f);
            }
            return false;
        }

        // 이미 사라진 방이면 실패하는 것이 정상이다. 응답이 없어도 오래 기다리지 않는다.
        private static async Task LeaveQuietlyAsync(ISession session)
        {
            try
            {
                await Task.WhenAny(session.LeaveAsync(), Task.Delay(3000));
            }
            catch (Exception e)
            {
                Debug.Log($"[Room] 이미 닫힌 방: {e.Message}");
            }
        }

        private async Task<bool> WaitUntilAsync(Func<bool> condition, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (this != null && !condition())
            {
                if (Time.realtimeSinceStartup >= end) return false;
                await Task.Yield();
            }
            return this != null;
        }

        private void RefreshStatus()
        {
            if (Session == null) return;
            SetStatus("");
        }

        private void SetStatus(string message)
        {
            Status = message;
            Changed?.Invoke();
        }

        private static string ToMessage(SessionError error)
        {
            switch (error)
            {
                case SessionError.SessionNotFound:
                case SessionError.InvalidSessionIdentifier:
                case SessionError.InvalidParameter:
                    return "방을 찾을 수 없습니다. 코드를 확인해 주세요.";
                case SessionError.RateLimitExceeded:
                    return "요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.";
                default:
                    return $"연결에 실패했습니다. ({error})";
            }
        }
    }
}
