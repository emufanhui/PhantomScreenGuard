using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace PhantomScreenGuard;

internal sealed class AudioDeviceInfo
{
    public string Id { get; init; }
    public string Name { get; init; }
    public bool IsDefault { get; init; }

    public override string ToString() => (IsDefault ? L10n.Get("SystemDefaultPrefix") : "") + Name;
}

internal sealed class SoundKeeper : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    private readonly object _sync = new();
    private WasapiOut _output;
    private MMDevice _device;
    private string _expectedDeviceId;
    private int _missingSessionTicks;
    private DateTime _nextRetry = DateTime.MinValue;
    private bool _disposed;

    public bool IsRunning
    {
        get
        {
            lock (_sync)
                return _output?.PlaybackState == PlaybackState.Playing;
        }
    }

    public string Status
    {
        get
        {
            if (!AppSettings.Current.KeepAudioAlive)
                return L10n.Get("AudioStatusOff");
            return IsRunning ? L10n.Get("AudioStatusRunning") : L10n.Get("AudioStatusRetry");
        }
    }

    public static List<AudioDeviceInfo> EnumerateDevices()
    {
        var result = new List<AudioDeviceInfo>();

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string defaultId = null;

            try
            {
                defaultId = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)?.ID;
            }
            catch
            {
                // 没有默认设备时仍能列出其它输出。
            }

            var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                result.Add(new AudioDeviceInfo
                {
                    Id = device.ID,
                    Name = device.FriendlyName,
                    IsDefault = string.Equals(device.ID, defaultId, StringComparison.OrdinalIgnoreCase)
                });
                device.Dispose();
            }
        }
        catch (Exception ex)
        {
            Logger.Log(L10n.Get("EnumAudioFailed") + ex.Message);
        }

        return result;
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed || _output != null)
                return;

            _nextRetry = DateTime.MinValue;
            Initialize();
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            Cleanup();
        }
    }

    public void Restart()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            Cleanup();
            _nextRetry = DateTime.MinValue;
            Initialize();
        }
    }

    public void OnSystemResume()
    {
        if (_disposed || !AppSettings.Current.KeepAudioAlive)
            return;

        Logger.Log(L10n.Get("SystemResumed"));
        Restart();
    }

    public void EnsureRunning()
    {
        if (_disposed || !AppSettings.Current.KeepAudioAlive)
            return;

        lock (_sync)
        {
            string desiredId = ResolveDesiredDeviceId();
            if (desiredId == null)
                return;

            bool alive = _output != null && _output.PlaybackState == PlaybackState.Playing;
            bool deviceChanged = alive &&
                !string.Equals(desiredId, _expectedDeviceId, StringComparison.OrdinalIgnoreCase);
            bool deviceInactive = alive &&
                (_device == null || _device.State != DeviceState.Active);

            bool sessionMissing = false;
            if (alive && !deviceChanged && !deviceInactive && _device != null)
            {
                if (HasActiveSession(_device))
                {
                    _missingSessionTicks = 0;
                }
                else if (++_missingSessionTicks >= 3)
                {
                    sessionMissing = true;
                    Logger.Log(L10n.Get("SessionMissing"));
                }
            }
            else
            {
                _missingSessionTicks = 0;
            }

            if (deviceChanged)
                Logger.Log(L10n.Get("DefaultAudioChanged", _expectedDeviceId, desiredId));

            if (alive && !deviceChanged && !deviceInactive && !sessionMissing)
                return;

            if (deviceChanged || sessionMissing)
                _nextRetry = DateTime.MinValue;

            if (DateTime.Now < _nextRetry)
                return;

            Cleanup();
            Initialize();
        }
    }

    private static string ResolveDesiredDeviceId()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();

            string configured = AppSettings.Current.SoundDeviceId;
            if (!string.IsNullOrWhiteSpace(configured))
            {
                var configuredDevice = enumerator.GetDevice(configured);
                if (configuredDevice != null)
                {
                    string id = configuredDevice.ID;
                    bool active = configuredDevice.State == DeviceState.Active;
                    configuredDevice.Dispose();

                    if (active)
                        return id;
                }
            }

            var fallback = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (fallback == null)
                return null;

            string fallbackId = fallback.ID;
            fallback.Dispose();
            return fallbackId;
        }
        catch
        {
            return null;
        }
    }

    private static bool HasActiveSession(MMDevice device)
    {
        try
        {
            var sessions = device.AudioSessionManager.Sessions;
            uint currentPid = (uint)Environment.ProcessId;

            for (int i = 0; i < sessions.Count; i++)
            {
                var session = sessions[i];
                if (session.GetProcessID == currentPid &&
                    session.State == AudioSessionState.AudioSessionStateActive)
                {
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    private void Initialize()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();

            MMDevice device;
            if (string.IsNullOrWhiteSpace(AppSettings.Current.SoundDeviceId))
            {
                device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            }
            else
            {
                device = enumerator.GetDevice(AppSettings.Current.SoundDeviceId)
                         ?? enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            }

            if (device == null)
                throw new InvalidOperationException(L10n.Get("NoRenderDevice"));

            var output = new WasapiOut(device, AudioClientShareMode.Shared, false, 200);
            bool initialized = false;

            foreach (var format in CandidateFormats())
            {
                try
                {
                    output.Init(new ZeroWaveProvider(format));
                    initialized = true;
                    break;
                }
                catch
                {
                    // 尝试下一种格式。
                }
            }

            if (!initialized)
            {
                output.Dispose();
                throw new InvalidOperationException(L10n.Get("NoAudioFormat"));
            }

            output.Play();

            _device = device;
            _output = output;
            _expectedDeviceId = device.ID;
            _nextRetry = DateTime.MinValue;

            Logger.Log(L10n.Get("AudioStarted") + device.FriendlyName);
        }
        catch (Exception ex)
        {
            _nextRetry = DateTime.Now.Add(RetryDelay);
            Logger.Log(L10n.Get("AudioStartFailed") + ex.Message);
        }
    }

    private static IEnumerable<WaveFormat> CandidateFormats()
    {
        yield return new WaveFormat(48000, 16, 2);
        yield return new WaveFormat(44100, 16, 2);
        yield return WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
    }

    private void Cleanup()
    {
        if (_output != null)
        {
            try
            {
                if (_output.PlaybackState != PlaybackState.Stopped)
                    _output.Stop();
            }
            catch
            {
                // 忽略设备已断开时的停止异常。
            }

            try
            {
                _output.Dispose();
            }
            catch
            {
                // 忽略释放异常。
            }

            _output = null;
        }

        _expectedDeviceId = null;
        _missingSessionTicks = 0;

        if (_device != null)
        {
            try
            {
                _device.Dispose();
            }
            catch
            {
                // 忽略释放异常。
            }

            _device = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            Cleanup();
        }
    }

    private sealed class ZeroWaveProvider : IWaveProvider
    {
        public WaveFormat WaveFormat { get; }

        public ZeroWaveProvider(WaveFormat waveFormat)
        {
            WaveFormat = waveFormat;
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            Array.Clear(buffer, offset, count);
            return count;
        }
    }
}
