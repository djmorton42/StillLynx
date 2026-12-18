using System.Net;
using System.Net.Sockets;
using System.Text;
using FinishImageExporter.Core.RemoteControl;

namespace FinishImageExporter.Tests.RemoteControl;

/// <summary>The client against a fake FinishLynx: a TCP server that echoes each command and replies from a script.</summary>
public class LynxRemoteClientTests
{
    /// <summary>
    /// A fake FinishLynx that answers one connection. For each packet received, <paramref name="reply"/> gives what to send back.
    /// As the real one: a packet ends at CR, and an LF on its own is an empty packet, which runs the last packet again.
    /// With <paramref name="needsLineFeed"/>, a packet ends only at LF.
    /// </summary>
    private sealed class FakeServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Task _serving;

        public FakeServer(Func<string, IEnumerable<string>?> reply, string banner = "", bool needsLineFeed = false)
        {
            _listener.Start();
            _serving = Task.Run(async () =>
            {
                using var client = await _listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                if (banner.Length > 0)
                {
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(banner));
                }

                var line = new StringBuilder();
                var last = "";
                var buffer = new byte[1];
                while (await stream.ReadAsync(buffer) == 1)
                {
                    var c = (char)buffer[0];
                    var ends = needsLineFeed ? c == '\n' : c is '\r' or '\n';
                    if (!ends)
                    {
                        if (c != '\r')
                        {
                            line.Append(c);
                        }

                        continue;
                    }

                    // An empty packet runs the last one again.
                    var command = line.Length > 0 ? line.ToString() : last;
                    line.Clear();
                    last = command;
                    Received.Add(command);
                    var chunks = reply(command);
                    if (chunks is null)
                    {
                        return; // Close the connection.
                    }

                    foreach (var chunk in chunks)
                    {
                        await stream.WriteAsync(Encoding.ASCII.GetBytes(chunk));
                        await stream.FlushAsync();
                        await Task.Delay(5);
                    }
                }
            });
        }

        public List<string> Received { get; } = [];

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            try
            {
                await _serving.WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (Exception)
            {
                // The test is over.
            }

            _listener.Dispose();
        }
    }

    private static Task<LynxRemoteClient> Connect(FakeServer server, double commandTimeoutSeconds = 5) =>
        LynxRemoteClient.ConnectAsync("127.0.0.1", server.Port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(commandTimeoutSeconds), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_command_ends_with_cr_alone_so_finishlynx_runs_it_once()
    {
        await using var server = new FakeServer(command => [command + "\r\nReply=Ok;\r\n"]);
        await using var client = await Connect(server);

        await client.SendAsync("Command=EventOpen;File=a.evn;", TestContext.Current.CancellationToken);
        await client.SendAsync("Command=ImageGetInfo;Window=1;", TestContext.Current.CancellationToken);

        Assert.Equal(["Command=EventOpen;File=a.evn;", "Command=ImageGetInfo;Window=1;"], server.Received);
    }

    [Fact]
    public async Task Without_an_echo_after_cr_the_lf_is_sent_and_every_later_command_ends_with_cr_lf()
    {
        var wait = LynxRemoteClient.EchoWait;
        LynxRemoteClient.EchoWait = TimeSpan.FromMilliseconds(200);
        try
        {
            await using var server = new FakeServer(command => [command + "\r\nReply=Ok;N=" + command[^2] + ";\r\n"], needsLineFeed: true);
            var log = new RemoteLog();
            await using var client = await LynxRemoteClient.ConnectAsync("127.0.0.1", server.Port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken, log);

            var first = await client.SendAsync("Command=A;", TestContext.Current.CancellationToken);
            var second = await client.SendAsync("Command=B;", TestContext.Current.CancellationToken);

            Assert.Equal(("A", "B"), (first["N"], second["N"]));
            Assert.Equal(["Command=A;", "Command=B;"], server.Received);
            Assert.Contains("> Command=B;\\r\\n", log.ToString());
        }
        finally
        {
            LynxRemoteClient.EchoWait = wait;
        }
    }

    [Fact]
    public async Task Skips_the_echo_and_reads_the_reply_in_one_packet()
    {
        await using var server = new FakeServer(command => [command + "\r\nReply=Ok;Orientation=Right;ImageSize=5867,1279;\r\n"]);
        await using var client = await Connect(server);

        var reply = await client.SendAsync("Command=ImageGetInfo;Window=1;Options=;", TestContext.Current.CancellationToken);

        Assert.Equal("Ok", reply.Status);
        Assert.Equal("5867,1279", reply["ImageSize"]);
        Assert.Equal(["Command=ImageGetInfo;Window=1;Options=;"], server.Received);
    }

    [Fact]
    public async Task Reads_an_echo_and_a_reply_that_come_in_many_small_packets()
    {
        await using var server = new FakeServer(command => (command + "\r\nReply=Ok;Time=3:01.7886;\r\n").Select(c => c.ToString()));
        await using var client = await Connect(server);

        var reply = await client.SendAsync("Command=ImageGetInfo;Options=64;", TestContext.Current.CancellationToken);

        Assert.Equal("3:01.7886", reply["Time"]);
    }

    [Fact]
    public async Task Reads_a_reply_on_the_same_line_as_an_echo_without_a_line_end()
    {
        await using var server = new FakeServer(command => [command + "Reply=Ok;Zoom=100%;\r\n"]);
        await using var client = await Connect(server);

        var reply = await client.SendAsync("Command=ImageGetInfo;Options=2;", TestContext.Current.CancellationToken);

        Assert.Equal("100%", reply["Zoom"]);
    }

    [Fact]
    public async Task Replies_to_two_commands_in_a_row_each_get_their_own_reply()
    {
        var n = 0;
        await using var server = new FakeServer(command => [command + "\r\n", $"Reply=Ok;N={++n};\r\n"], banner: "Welcome\r\n");
        await using var client = await Connect(server);

        var first = await client.SendAsync("Command=A;", TestContext.Current.CancellationToken);
        var second = await client.SendAsync("Command=B;", TestContext.Current.CancellationToken);

        Assert.Equal(("1", "2"), (first["N"], second["N"]));
    }

    [Fact]
    public async Task A_late_reply_to_an_earlier_command_is_not_taken_as_the_reply()
    {
        var n = 0;
        // The first command gets a second reply, which arrives after the next command is sent, before its echo.
        await using var server = new FakeServer(command => ++n == 1
            ? [command + "\r\nReply=Error;\r\n"]
            : ["Reply=Unknown;\r\n", command + "\r\n", "Reply=Ok;N=2;\r\n"]);
        await using var client = await Connect(server);

        await Assert.ThrowsAsync<LynxRemoteException>(() => client.SendAsync("Command=ImageGetInfo;Window=3;", TestContext.Current.CancellationToken));
        var reply = await client.SendAsync("Command=ImageDraw;Window=1;Zoom=100%;", TestContext.Current.CancellationToken);

        Assert.Equal("2", reply["N"]);
    }

    [Fact]
    public async Task The_log_has_each_command_and_the_data_as_it_came()
    {
        await using var server = new FakeServer(command => [command + "\r\n", "Reply=Ok;\r\n"]);
        var log = new RemoteLog();
        await using var client = await LynxRemoteClient.ConnectAsync("127.0.0.1", server.Port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken, log);

        await client.SendAsync("Command=A;", TestContext.Current.CancellationToken);

        var text = log.ToString();
        Assert.Contains("> Command=A;\\r\n", text);
        Assert.Contains("< Reply=Ok;\\r\\n", text);
        Assert.Contains("# Reply: Reply=Ok;", text);
    }

    [Theory]
    [InlineData("Error")]
    [InlineData("Unknown")]
    public async Task Error_and_unknown_throw_with_the_command(string status)
    {
        await using var server = new FakeServer(command => [command + $"\r\nReply={status};\r\n"]);
        await using var client = await Connect(server);

        var e = await Assert.ThrowsAsync<LynxRemoteException>(() => client.SendAsync("Command=EventOpen;File=x.evn;", TestContext.Current.CancellationToken));

        Assert.Equal(("Command=EventOpen;File=x.evn;", status), (e.Command, e.Status));
    }

    [Fact]
    public async Task No_reply_is_a_timeout_and_the_connection_is_not_used_again()
    {
        await using var server = new FakeServer(command => [command + "\r\n"]);
        await using var client = await Connect(server, commandTimeoutSeconds: 0.3);

        await Assert.ThrowsAsync<TimeoutException>(() => client.SendAsync("Command=ImageExport;", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<IOException>(() => client.SendAsync("Command=ImageGetInfo;", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_closed_connection_is_an_io_error()
    {
        await using var server = new FakeServer(_ => null);
        await using var client = await Connect(server);

        await Assert.ThrowsAsync<IOException>(() => client.SendAsync("Command=ImageGetInfo;", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task No_server_is_a_socket_error()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await Assert.ThrowsAsync<SocketException>(() =>
            LynxRemoteClient.ConnectAsync("127.0.0.1", port, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }
}
