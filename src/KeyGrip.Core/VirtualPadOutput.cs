using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

namespace KeyGrip.Core;

public readonly record struct OutputStatus(bool Connected, string? Error);

/// <summary>
/// Owns the ViGEm virtual Xbox 360 controller on a small background worker. Keys can arrive
/// inside a low-level hook, so UI work and device attach/detach never run in that callback.
/// Requests are coalesced: the newest frame always wins.
/// </summary>
public sealed class VirtualPadOutput : IDisposable
{
    private readonly object _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _worker;
    private ViGEmClient? _client;
    private IXbox360Controller? _pad;
    private PadFrame _lastSent = PadFrame.Neutral;

    private bool _connectRequested;
    private bool _disconnectRequested;
    private bool _disposed;
    private PadFrame? _pendingFrame;

    public VirtualPadOutput()
    {
        _worker = new Thread(WorkerLoop)
        {
            Name = "KeyGrip virtual pad",
            IsBackground = true,
        };
        _worker.Start();
    }

    public event Action<OutputStatus>? StatusChanged;

    public volatile bool IsConnected;

    public void RequestConnect()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _connectRequested = true;
            _disconnectRequested = false;
        }

        _wake.Set();
    }

    public void RequestFrame(PadFrame frame)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _pendingFrame = frame;
        }

        _wake.Set();
    }

    public void RequestDisconnect()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disconnectRequested = true;
            _connectRequested = false;
            _pendingFrame = null;
        }

        _wake.Set();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _wake.Set();
        if (Thread.CurrentThread != _worker)
        {
            _worker.Join(TimeSpan.FromSeconds(3));
        }
    }

    private void WorkerLoop()
    {
        while (true)
        {
            _wake.WaitOne(250);

            bool connect;
            bool disconnect;
            PadFrame? frame;
            bool disposed;
            lock (_gate)
            {
                disposed = _disposed;
                connect = _connectRequested;
                disconnect = _disconnectRequested;
                frame = _pendingFrame;
                _connectRequested = false;
                _disconnectRequested = false;
                _pendingFrame = null;
            }

            if (disconnect)
            {
                DisconnectCore();
            }

            if (connect)
            {
                ConnectCore();
            }

            if (frame.HasValue && _pad is not null && IsConnected)
            {
                SendFrame(frame.Value);
            }

            if (disposed)
            {
                DisconnectCore();
                _wake.Dispose();
                return;
            }
        }
    }

    private void ConnectCore()
    {
        if (_pad is not null)
        {
            // A rapid pause/start pair can request a connect before the worker saw the
            // disconnect. Reuse the existing device and clear any held input.
            SendFrame(PadFrame.Neutral);
            return;
        }

        try
        {
            var client = new ViGEmClient();
            var pad = client.CreateXbox360Controller();
            pad.Connect();
            _client = client;
            _pad = pad;
            _lastSent = PadFrame.Neutral;

            // ViGEmBus publishes a harmless but non-zero first report on hot-plug. Let
            // enumeration settle, then send two real reports (a one-unit axis nudge and
            // neutral) so games never receive that random first frame as input.
            Thread.Sleep(90);
            SendFrame(new PadFrame(0, 0, 0, 1, 0, 0, 0));
            Thread.Sleep(20);
            SendFrame(PadFrame.Neutral);
            IsConnected = true;
            StatusChanged?.Invoke(new OutputStatus(true, null));
        }
        catch (Exception exception)
        {
            CleanupAfterFailure();
            IsConnected = false;
            StatusChanged?.Invoke(new OutputStatus(false, DescribeError(exception)));
        }
    }

    private void DisconnectCore()
    {
        var pad = _pad;
        if (pad is not null)
        {
            try
            {
                SendFrame(PadFrame.Neutral);
            }
            catch
            {
                // The device may already be gone. Disconnect still needs to run.
            }
        }

        _pad = null;
        _client?.Dispose();
        _client = null;
        IsConnected = false;
        _lastSent = PadFrame.Neutral;
        StatusChanged?.Invoke(new OutputStatus(false, null));
    }

    private void CleanupAfterFailure()
    {
        try
        {
            _pad?.Disconnect();
        }
        catch
        {
            // Best-effort cleanup only.
        }

        _pad = null;

        try
        {
            _client?.Dispose();
        }
        catch
        {
            // Best-effort cleanup only.
        }

        _client = null;
    }

    private void SendFrame(PadFrame frame)
    {
        var pad = _pad;
        if (pad is null)
        {
            return;
        }

        pad.SetButtonsFull(frame.Buttons);
        pad.SetSliderValue(Xbox360Slider.LeftTrigger, frame.LeftTrigger);
        pad.SetSliderValue(Xbox360Slider.RightTrigger, frame.RightTrigger);
        pad.SetAxisValue(Xbox360Axis.LeftThumbX, frame.LeftX);
        pad.SetAxisValue(Xbox360Axis.LeftThumbY, frame.LeftY);
        pad.SetAxisValue(Xbox360Axis.RightThumbX, frame.RightX);
        pad.SetAxisValue(Xbox360Axis.RightThumbY, frame.RightY);
        pad.SubmitReport();
        _lastSent = frame;
    }

    private static string DescribeError(Exception exception)
    {
        var text = exception.Message;
        if (text.Contains("bus", StringComparison.OrdinalIgnoreCase)
            || text.Contains("not found", StringComparison.OrdinalIgnoreCase)
            || text.Contains("device", StringComparison.OrdinalIgnoreCase)
            || text.Contains("driver", StringComparison.OrdinalIgnoreCase)
            || text.Contains("DLL", StringComparison.OrdinalIgnoreCase))
        {
            return "ViGEmBus was not found or is not running. Install the official ViGEmBus driver, then press your pause key or click Start mapping to try again.";
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return "Windows could not start the virtual Xbox 360 controller. Try again with your pause key or Start mapping.";
        }

        return $"Windows could not start the virtual controller: {text}";
    }
}
