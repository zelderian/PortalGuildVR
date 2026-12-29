using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Guild
{
    /// <summary>Finds a friend's game in the same local network, so nobody has to type an address in VR.</summary>
    public sealed class LanDiscovery : IDisposable
    {
        const int Port = 47777;
        const string Tag = "PORTALGUILD1|";

        readonly UdpClient socket;

        LanDiscovery(UdpClient socket) => this.socket = socket;

        public static LanDiscovery Announcer() => new LanDiscovery(new UdpClient { EnableBroadcast = true });

        public static LanDiscovery Listener()
        {
            var socket = new UdpClient { ExclusiveAddressUse = false };
            socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            return new LanDiscovery(socket);
        }

        public void Announce(ushort gamePort)
        {
            byte[] packet = Encoding.ASCII.GetBytes(Tag + gamePort);
            Send(packet, IPAddress.Broadcast);
            Send(packet, IPAddress.Loopback); // a second copy on the same computer
        }

        void Send(byte[] packet, IPAddress address)
        {
            try
            {
                socket.Send(packet, packet.Length, new IPEndPoint(address, Port));
            }
            catch (SocketException error)
            {
                Debug.LogWarning($"Game announcement failed: {error.Message}"); // no network, the game itself still works
            }
        }

        /// <summary>Call every frame until it returns true.</summary>
        public bool TryFind(out string address, out ushort gamePort)
        {
            address = null;
            gamePort = 0;
            while (socket.Available > 0)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                string text;
                try
                {
                    text = Encoding.ASCII.GetString(socket.Receive(ref from));
                }
                catch (SocketException)
                {
                    continue;
                }
                if (!text.StartsWith(Tag) || !ushort.TryParse(text.Substring(Tag.Length), out gamePort)) continue;
                address = from.Address.ToString();
                return true;
            }
            return false;
        }

        public void Dispose() => socket.Dispose();
    }
}
