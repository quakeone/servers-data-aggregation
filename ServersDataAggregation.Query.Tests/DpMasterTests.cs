using System.Text;
using ServersDataAggregation.Query.Master;
using Xunit;

namespace ServersDataAggregation.Query.Tests;

public class DpMasterTests
{
    // Reply captured from master.frag-net.com (FTE-Quake): 30 IPv4 and 3 IPv6 entries.
    // Its first IPv6 entry used to spin the parser forever.
    private const string FTE_REPLY =
        "ffffffff67657473657276657273457874526573706f6e7365" +
        "5c6223fc7b6b705c44b9497e6d395c2f06e4406b6c5c340e39ff665a5c340e39" +
        "ff66605cbb4d3bcd6b6c5c59cffc1565905c46275ffe65905c422a684665905c" +
        "d8f9675765905c98436e886f555c98436e886f565c18ef7dc365915c365ea5c4" +
        "6b6c5c365ea5c46bd05cbb4d3bcd6b6d5caced64706b6c2f26003c1300000000" +
        "200071fffef4d8f66b6c5c340e39ff659a5c340e39ff665c5c340e39ff66585c" +
        "340e39ff65a75cbd0c523969b25c680147e169785c680147e171485c265dc713" +
        "65905ccf9405a76b6e5cc06320d76b6d2f26075300006047d700000000000000" +
        "006b6d5cd4e3f5c06b6c2f2a010239031b390000000000000000016b6c5c340e" +
        "39ff65935c416dee5f6b6c5c454f54";

    private static readonly byte[] Ipv4Entry = { (byte)'\\', 10, 1, 2, 3, 0x65, 0x90 }; // 10.1.2.3:26000
    private static readonly byte[] Eot = Encoding.ASCII.GetBytes("\\EOT");

    private static byte[] Reply(params byte[][] parts) =>
        new byte[] { 0xff, 0xff, 0xff, 0xff }
            .Concat(Encoding.ASCII.GetBytes("getserversExtResponse"))
            .Concat(parts.SelectMany(p => p))
            .ToArray();

    // Runs on another thread so a parser that never returns fails the test instead of hanging the run.
    private static ServerAddress[] Parse(byte[] reply)
    {
        var parse = Task.Run(() => new DpMaster().ParseBytes(reply));
        Assert.True(parse.Wait(TimeSpan.FromSeconds(3)), "ParseBytes did not return");
        return parse.Result;
    }

    [Fact]
    public void ParsesCapturedReplyContainingIpv6()
    {
        var servers = Parse(Convert.FromHexString(FTE_REPLY));

        Assert.Equal(30, servers.Length);
        Assert.All(servers, s => Assert.Equal(AddressType.IPv4, s.Type));
        Assert.Equal("98.35.252.123", servers[0].Address);
        Assert.Equal(27504, servers[0].Port);
        // First entry after an IPv6 one, and the last in the packet
        Assert.Equal("52.14.57.255", servers[17].Address);
        Assert.Equal(26010, servers[17].Port);
        Assert.Equal("65.109.238.95", servers[29].Address);
        Assert.Equal(27500, servers[29].Port);
    }

    [Fact]
    public void ParsesIpv4OnlyReply()
    {
        var server = Assert.Single(Parse(Reply(Ipv4Entry, Eot)));
        Assert.Equal("10.1.2.3", server.Address);
        Assert.Equal(26000, server.Port);
    }

    [Fact]
    public void StopsAtUnknownEntryTypeAndKeepsEarlierServers()
    {
        Assert.Single(Parse(Reply(Ipv4Entry, Encoding.ASCII.GetBytes("?garbage"), Eot)));
    }

    [Fact]
    public void StopsAtTruncatedIpv6EntryAndKeepsEarlierServers()
    {
        Assert.Single(Parse(Reply(Ipv4Entry, new byte[] { (byte)'/', 0x26, 0, 1, 2, 3, 4, 5, 6, 7 })));
    }
}
