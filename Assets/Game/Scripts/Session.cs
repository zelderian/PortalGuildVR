using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Guild
{
    /// <summary>
    /// Connection flow. The game always starts as a private host visible to nobody.
    /// "Open" lets friends in, "Find" joins a game in the local network, "Join" connects to an address.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public class Session : MonoBehaviour
    {
        const int MaxPlayers = 3;
        const ushort FirstPort = 7777;
        const ushort Version = 4; // raise when the network data changes: different versions must not connect
        const float SearchTime = 5f, JoinTimeout = 10f;

        [SerializeField] World worldPrefab;

        NetworkManager network;
        UnityTransport transport;
        LanDiscovery announcer;
        ushort port;
        float announceAt;
        bool busy, open;

        public static Session Instance { get; private set; }
        public string Status { get; private set; } = "";
        public bool IsOpen => announcer != null;

        /// <summary>Addresses of this computer for friends, including virtual networks.</summary>
        public string Address { get; private set; } = "";

        void Awake()
        {
            Instance = this;
            network = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
        }

        void Start()
        {
            network.NetworkConfig.ProtocolVersion = Version;
            network.ConnectionApprovalCallback = (request, response) =>
            {
                bool own = request.ClientNetworkId == NetworkManager.ServerClientId;
                response.Approved = own || (open && network.ConnectedClientsIds.Count < MaxPlayers);
                response.CreatePlayerObject = response.Approved;
                response.Reason = response.Approved ? "" : open ? "Мест нет" : "Игра закрыта";
            };
            network.OnServerStarted += () => Instantiate(worldPrefab).NetworkObject.Spawn();
            network.OnClientStopped += wasHost =>
            {
                // The host left or the connection broke: go back to the own settlement.
                if (!wasHost && !busy && this != null && isActiveAndEnabled) Run(Host(false, "Связь с другом потеряна"));
            };

            string[] arguments = Environment.GetCommandLineArgs();
            if (arguments.Contains("-guild-open")) OpenGame();
            else if (arguments.Contains("-guild-join")) FindGame();
            else if (Array.IndexOf(arguments, "-guild-address") is var at and >= 0 && at + 1 < arguments.Length) Join(arguments[at + 1]);
            else Run(Host(false, ""));
        }

        void OnDestroy()
        {
            announcer?.Dispose();
            if (Instance == this) Instance = null;
        }

        public void OpenGame() => Run(Host(true, ""));
        public void FindGame() => Run(Find());

        public void Join(string text)
        {
            if (TryParse(text, out string address, out ushort gamePort)) Run(Connect(address, gamePort));
        }

        /// <summary>Reads "1.2.3.4" or "1.2.3.4:7777".</summary>
        public static bool TryParse(string text, out string address, out ushort gamePort)
        {
            string[] parts = text.Split(':');
            address = parts[0];
            gamePort = FirstPort;
            return address.Split('.').Length == 4 && IPAddress.TryParse(address, out _)
                && (parts.Length == 1 || (parts.Length == 2 && ushort.TryParse(parts[1], out gamePort) && gamePort > 0));
        }

        void Run(IEnumerator flow)
        {
            if (!busy) StartCoroutine(Guarded(flow));
        }

        IEnumerator Guarded(IEnumerator flow)
        {
            busy = true;
            yield return flow;
            busy = false;
        }

        IEnumerator Stop()
        {
            announcer?.Dispose();
            announcer = null;
            if (PlayerBody.Local != null) PlayerBody.Local.LeaveDungeon();
            if (network.IsListening) network.Shutdown();
            while (network.IsListening || network.ShutdownInProgress) yield return null;
        }

        IEnumerator Host(bool forFriends, string note)
        {
            yield return Stop();
            open = forFriends;
            port = FreePort();
            transport.SetConnectionData(true, "127.0.0.1", port, open ? "0.0.0.0" : "127.0.0.1");
            if (!network.StartHost())
            {
                Status = "Не удалось запустить игру";
                yield break;
            }
            Status = open ? "Игра открыта для друзей" : note;
            if (!open) yield break;
            announcer = LanDiscovery.Announcer();
            Address = string.Join(" или ", Dns.GetHostAddresses(Dns.GetHostName())
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork).Take(3).Select(a => port == FirstPort ? a.ToString() : $"{a}:{port}"));
        }

        IEnumerator Find()
        {
            Status = "Ищу игру рядом...";
            string address = null;
            ushort gamePort = 0;
            LanDiscovery listener = null;
            try
            {
                listener = LanDiscovery.Listener();
            }
            catch (SocketException error)
            {
                Debug.LogWarning($"Search is not possible: {error.Message}");
            }

            // The own settlement keeps running until a game is actually found.
            bool wasOpen = announcer != null;
            announcer?.Dispose();
            announcer = null;
            if (listener != null)
            {
                float until = Time.realtimeSinceStartup + SearchTime;
                while (address == null && Time.realtimeSinceStartup < until)
                {
                    if (listener.TryFind(out string foundAddress, out ushort foundPort) && !(wasOpen && foundPort == port))
                    {
                        address = foundAddress;
                        gamePort = foundPort;
                    }
                    yield return null;
                }
                listener.Dispose();
            }
            if (address == null)
            {
                if (!network.IsListening || wasOpen) yield return Host(wasOpen, "");
                Status = "Игра рядом не найдена";
                yield break;
            }

            yield return Connect(address, gamePort);
        }

        IEnumerator Connect(string address, ushort gamePort)
        {
            Status = "Подключаюсь...";
            yield return Stop();
            transport.SetConnectionData(true, address, gamePort);
            bool started = network.StartClient();
            float deadline = Time.realtimeSinceStartup + JoinTimeout;
            while (started && network.IsListening && !network.IsConnectedClient && Time.realtimeSinceStartup < deadline) yield return null;
            if (network.IsConnectedClient) Status = "Ты в гостях у друга";
            else yield return Host(false, "Не удалось подключиться");
        }

        void Update()
        {
            if (announcer == null || Time.realtimeSinceStartup < announceAt) return;
            announceAt = Time.realtimeSinceStartup + 1f;
            announcer.Announce(port);
        }

        /// <summary>Several copies may run on one computer during tests.</summary>
        static ushort FreePort()
        {
            for (ushort candidate = FirstPort; candidate < FirstPort + 20; candidate++)
            {
                try
                {
                    // A private game takes only the loopback address, so both must be free.
                    using var probe = new UdpClient(new IPEndPoint(IPAddress.Any, candidate));
                    using var local = new UdpClient(new IPEndPoint(IPAddress.Loopback, candidate));
                    return candidate;
                }
                catch (SocketException)
                {
                    // taken, try the next one
                }
            }
            return FirstPort;
        }
    }
}
