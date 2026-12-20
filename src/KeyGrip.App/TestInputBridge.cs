using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace KeyGrip.App;

/// <summary>
/// Opt-in (--test-port/--test-token) loopback transport for automated end-to-end tests.
/// It is never opened unless the process is launched with those command-line switches.
/// </summary>
internal sealed class TestInputBridge
{
    private readonly int _port;
    private readonly string _token;
    private readonly Func<string> _hello;
    private readonly Func<string, string> _handleCommand;
    private readonly CancellationTokenSource _cancellation = new();
    private TcpListener? _listener;
    private Thread? _thread;

    public TestInputBridge(int port, string token, Func<string> hello, Func<string, string> handleCommand)
    {
        _port = port;
        _token = token;
        _hello = hello;
        _handleCommand = handleCommand;
    }

    public void Start()
    {
        _thread = new Thread(Run)
        {
            Name = "KeyGrip test input socket",
            IsBackground = true,
        };
        _thread.Start();
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        try
        {
            _listener?.Stop();
        }
        catch (SocketException)
        {
            // Shutdown is best-effort for this test-only transport.
        }
    }

    private void Run()
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, _port);
            _listener = listener;
            listener.Start(1);
            using var client = listener.AcceptTcpClient();
            using var stream = client.GetStream();
            using var reader = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 1024,
                leaveOpen: true);
            using var writer = new StreamWriter(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                bufferSize: 1024,
                leaveOpen: true)
            {
                AutoFlush = true,
            };

            if (!string.Equals(reader.ReadLine(), "HELLO " + _token, StringComparison.Ordinal))
            {
                writer.WriteLine("ERR authentication");
                return;
            }

            writer.WriteLine(_hello());
            string? line;
            while (!_cancellation.IsCancellationRequested && (line = reader.ReadLine()) is not null)
            {
                string response;
                try
                {
                    response = _handleCommand(line);
                }
                catch (Exception exception)
                {
                    response = "ERR " + exception.Message.Replace('\r', ' ').Replace('\n', ' ');
                }

                writer.WriteLine(response);
                if (line.Trim().Equals("BYE", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (
            exception is IOException or SocketException or OperationCanceledException
                or ObjectDisposedException or UnauthorizedAccessException)
        {
            // The bridge is a test-only convenience. Closing the app or never connecting is fine.
        }
    }
}
