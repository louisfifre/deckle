using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// D7.11 of the quality rubric: nothing typed in the address field leaves the machine before Enter.
//
// What it reads: the TCP and UDP endpoints (the system's own tables, GetExtendedTcpTable and
// GetExtendedUdpTable, IPv4 and IPv6) owned by this process and by the engine's processes of this data root
// (EngineProcesses, the command lines naming the root). Three readings: before anything; three seconds
// later with nothing typed (the control: what the tree opens by itself in three seconds); and three
// seconds after typing, with no Enter. The typing is the walks' own (BrowserWindow.TypeAddressForReview):
// a long address, then words, then a long address again.
//
// A finding is an endpoint of the tree in the third reading and not in the second, that can reach beyond
// the machine: a TCP connection whose remote address is neither loopback nor unspecified, or a UDP endpoint
// bound to an address that is not loopback (a UDP endpoint has no remote address to read, so one that is not
// bound to loopback is counted as one that could reach out). Only counts and booleans go in the check: never
// an address, a port or what was typed.
internal static class TypingWalk
{
    public const string Slug = "typing";

    private const int WaitMs = 3000;

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;

        HashSet<Endpoint> Read() => Endpoints.OfProcesses(OwnIds());

        // The reading works: a loopback connection of this process, which the first reading must see (and
        // which is never a finding, being on loopback).
        int canarySeen;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
            using TcpClient accepted = await listener.AcceptTcpClientAsync();
            canarySeen = (await Task.Run(Read)).Count(e => e.Tcp && IPAddress.IsLoopback(e.Remote) && e.Pid == Environment.ProcessId);
        }
        finally { listener.Stop(); }
        await Task.Delay(500);

        HashSet<Endpoint> first = await Task.Run(Read);
        await Task.Delay(WaitMs);
        HashSet<Endpoint> control = await Task.Run(Read);
        int controlNew = control.Count(e => !first.Contains(e));
        long requestsBefore = browser.RequestsSeenForReview;

        // The long address and the words, as the walks type, and no Enter.
        string longAddress = "https://typed-before-enter.test/" + string.Concat(Enumerable.Repeat("segment-of-a-long-path/", 12)) + "?q=" + new string('x', 80);
        bool typed = browser.TypeAddressForReview(longAddress);
        await Task.Delay(300);
        typed &= browser.TypeAddressForReview("several words typed in the field as a search");
        await Task.Delay(300);
        typed &= browser.TypeAddressForReview(longAddress);
        await Task.Delay(WaitMs);
        HashSet<Endpoint> after = await Task.Run(Read);
        long requestsAfter = browser.RequestsSeenForReview;
        browser.PressEscapeInAddressForReview();

        Endpoint[] added = [.. after.Where(e => !control.Contains(e))];
        int tcpOut = added.Count(e => e.Tcp && e.CanReachOut);
        int udpOut = added.Count(e => !e.Tcp && e.CanReachOut);
        int loopbackOnly = added.Count(e => !e.CanReachOut);
        WalkChecks.Write(folder, "d7.11-nothing-leaves-before-enter", canarySeen > 0 && typed && tcpOut == 0 && udpOut == 0,
            string.Create(CultureInfo.InvariantCulture,
                $"reading works={canarySeen > 0} ({canarySeen} loopback endpoints of this process seen on a connection made for the test); typed={typed}; endpoints of the tree before typing={control.Count} (control: {controlNew} new in {WaitMs} ms with nothing typed); new after typing: tcp reaching out={tcpOut}, udp not on loopback={udpOut}, loopback or unspecified only={loopbackOnly}; engine requests seen while typing={requestsAfter - requestsBefore}; engine processes read={EngineProcessCount}"));

        if (context.TargetView == Slug)
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", Slug, "The window after the typing", true, 0));
    }

    private static int EngineProcessCount;

    // This process and the engine's processes of this data root.
    private static int[] OwnIds()
    {
        IReadOnlyList<EngineProcess> engine = EngineProcesses.OfThisRoot();
        EngineProcessCount = engine.Count;
        return [Environment.ProcessId, .. engine.Select(p => p.Id)];
    }

    private readonly record struct Endpoint(bool Tcp, bool Listening, IPAddress Local, int LocalPort, IPAddress Remote, int RemotePort, int Pid)
    {
        // Whether the endpoint can talk beyond the machine: a connection to a remote address that is not
        // loopback nor unspecified, or a UDP endpoint not bound to loopback.
        public bool CanReachOut => Tcp
            ? !Listening && !IPAddress.IsLoopback(Remote) && !Remote.Equals(IPAddress.Any) && !Remote.Equals(IPAddress.IPv6Any)
            : !IPAddress.IsLoopback(Local);
    }

    private static class Endpoints
    {
        private const int AfInet = 2;
        private const int AfInet6 = 23;
        private const int TcpTableOwnerPidAll = 5;
        private const int UdpTableOwnerPid = 1;
        private const int StateListen = 2;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sort, int family, int tableClass, uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedUdpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool sort, int family, int tableClass, uint reserved);

        public static HashSet<Endpoint> OfProcesses(int[] ids)
        {
            var set = new HashSet<int>(ids);
            var found = new HashSet<Endpoint>();
            foreach (int family in new[] { AfInet, AfInet6 })
            {
                ReadTable(family, tcp: true, set, found);
                ReadTable(family, tcp: false, set, found);
            }
            return found;
        }

        private static void ReadTable(int family, bool tcp, HashSet<int> owners, HashSet<Endpoint> into)
        {
            bool v6 = family == AfInet6;
            // The table is a count then rows; its size changes between the two calls, so it is asked again.
            int size = 0;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    uint result = tcp
                        ? GetExtendedTcpTable(buffer, ref size, false, family, TcpTableOwnerPidAll, 0)
                        : GetExtendedUdpTable(buffer, ref size, false, family, UdpTableOwnerPid, 0);
                    if (result == 0) break;
                    if (result != 122) return; // not ERROR_INSUFFICIENT_BUFFER
                    if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                    buffer = Marshal.AllocHGlobal(size);
                }
                if (buffer == IntPtr.Zero) return;
                int rows = Marshal.ReadInt32(buffer);
                // Rows (TCP v4: state, local addr, local port, remote addr, remote port, pid = 6 DWORDs;
                // v6: local addr 16 bytes, scope id, local port, remote addr 16, scope id, remote port, state, pid;
                // UDP v4: local addr, local port, pid; v6: local addr 16, scope id, local port, pid).
                int rowSize = (tcp, v6) switch
                {
                    (true, false) => 24,
                    (true, true) => 56,
                    (false, false) => 12,
                    (false, true) => 28,
                };
                IntPtr row = buffer + 4;
                for (int i = 0; i < rows; i++, row += rowSize)
                {
                    int pid;
                    IPAddress local, remote = IPAddress.Any;
                    int localPort, remotePort = 0;
                    bool listening = false;
                    if (tcp && !v6)
                    {
                        listening = Marshal.ReadInt32(row) == StateListen;
                        local = new IPAddress((uint)Marshal.ReadInt32(row, 4));
                        localPort = Port(Marshal.ReadInt32(row, 8));
                        remote = new IPAddress((uint)Marshal.ReadInt32(row, 12));
                        remotePort = Port(Marshal.ReadInt32(row, 16));
                        pid = Marshal.ReadInt32(row, 20);
                    }
                    else if (tcp)
                    {
                        local = Address6(row, 0, Marshal.ReadInt32(row, 16));
                        localPort = Port(Marshal.ReadInt32(row, 20));
                        remote = Address6(row, 24, Marshal.ReadInt32(row, 40));
                        remotePort = Port(Marshal.ReadInt32(row, 44));
                        listening = Marshal.ReadInt32(row, 48) == StateListen;
                        pid = Marshal.ReadInt32(row, 52);
                    }
                    else if (!v6)
                    {
                        local = new IPAddress((uint)Marshal.ReadInt32(row));
                        localPort = Port(Marshal.ReadInt32(row, 4));
                        pid = Marshal.ReadInt32(row, 8);
                    }
                    else
                    {
                        local = Address6(row, 0, Marshal.ReadInt32(row, 16));
                        localPort = Port(Marshal.ReadInt32(row, 20));
                        pid = Marshal.ReadInt32(row, 24);
                    }
                    if (owners.Contains(pid)) into.Add(new Endpoint(tcp, listening, local, localPort, remote, remotePort, pid));
                }
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }

        // A port is kept in network byte order in the low 16 bits of a DWORD.
        private static int Port(int raw) => ((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF);

        private static IPAddress Address6(IntPtr row, int offset, int scope)
        {
            byte[] bytes = new byte[16];
            Marshal.Copy(row + offset, bytes, 0, 16);
            return new IPAddress(bytes, scope);
        }
    }
}
