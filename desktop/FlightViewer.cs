using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

public static class FlightViewer
{
    public static void Run(string stopFile, int port)
    {
        using (var socket = new UdpClient(AddressFamily.InterNetwork))
        using (var viewer = new LidarViewer(true))
        using (var shutdown = new Timer { Interval = 250 })
        {
            socket.Connect(IPAddress.Loopback, port);
            viewer.Text += " - Flight experiment";
            var packet = new byte[3 * sizeof(double)];
            viewer.MarkerPositionAvailable += delegate(double x, double y, double z)
            {
                Buffer.BlockCopy(BitConverter.GetBytes(x), 0, packet, 0, 8);
                Buffer.BlockCopy(BitConverter.GetBytes(y), 0, packet, 8, 8);
                Buffer.BlockCopy(BitConverter.GetBytes(z), 0, packet, 16, 8);
                try { socket.Send(packet, packet.Length); }
                catch (SocketException) { } // A stopped bridge must not interrupt the viewer or recording.
            };
            shutdown.Tick += delegate { if (File.Exists(stopFile)) viewer.Close(); };
            shutdown.Start();
            Application.Run(viewer);
        }
    }
}
