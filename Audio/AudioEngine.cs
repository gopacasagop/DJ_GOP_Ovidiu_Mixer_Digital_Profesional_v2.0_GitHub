using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Dsp;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using DJGopMixer.Models;

namespace DJGopMixer.Audio
{
    public class TenBandEqSampleProvider : ISampleProvider
    {
        public static readonly float[] Frequencies = { 31f, 62f, 125f, 250f, 500f, 1000f, 2000f, 4000f, 8000f, 16000f };
        private readonly ISampleProvider _source;
        private readonly BiQuadFilter[,] _filters;
        private readonly float[] _gains = new float[10];
        private readonly object _lock = new();
        public bool Enabled { get; set; }

        public WaveFormat WaveFormat => _source.WaveFormat;

        public TenBandEqSampleProvider(ISampleProvider source)
        {
            _source = source;
            int ch = Math.Max(1, source.WaveFormat.Channels);
            _filters = new BiQuadFilter[ch, 10];
            UpdateFilters();
        }

        public void SetBands(float[] bands)
        {
            lock (_lock)
            {
                for (int i = 0; i < 10 && i < bands.Length; i++)
                    _gains[i] = Math.Clamp(bands[i], -12f, 12f);
                UpdateFilters();
            }
        }

        private void UpdateFilters()
        {
            int ch = _filters.GetLength(0);
            float sr = _source.WaveFormat.SampleRate;
            for (int c = 0; c < ch; c++)
                for (int b = 0; b < 10; b++)
                    _filters[c, b] = BiQuadFilter.PeakingEQ(sr, Frequencies[b], 1.4f, _gains[b]);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = _source.Read(buffer, offset, count);
            if (!Enabled || read <= 0) return read;

            lock (_lock)
            {
                int ch = _filters.GetLength(0);
                for (int i = 0; i < read; i++)
                {
                    int c = i % ch;
                    float s = buffer[offset + i];
                    for (int b = 0; b < 10; b++)
                    {
                        if (Math.Abs(_gains[b]) > 0.05f)
                            s = _filters[c, b].Transform(s);
                    }
                    buffer[offset + i] = Math.Clamp(s, -1f, 1f);
                }
            }
            return read;
        }
    }

    internal class OutputRouteBus : IDisposable
    {
        public string DeviceId { get; }
        public WasapiOut? Output { get; private set; }
        public MixingSampleProvider Mixer { get; }
        public TenBandEqSampleProvider Eq { get; }
        private bool _disposed;

        public OutputRouteBus(MMDevice device)
        {
            DeviceId = device.ID;
            var format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
            Mixer = new MixingSampleProvider(format) { ReadFully = true };
            Eq = new TenBandEqSampleProvider(Mixer);
            Output = new WasapiOut(device, AudioClientShareMode.Shared, true, 40);
            Output.Init(Eq);
            Output.Play();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { Output?.Stop(); } catch { }
            try { Output?.Dispose(); } catch { }
            Output = null;
        }
    }

    internal class InputCaptureNode : IDisposable
    {
        public string DeviceId { get; }
        public WasapiCapture Capture { get; }
        public ConcurrentDictionary<string, BufferedWaveProvider> TargetBuffers { get; } = new();
        private bool _disposed;

        public InputCaptureNode(MMDevice device)
        {
            DeviceId = device.ID;
            Capture = new WasapiCapture(device);
            Capture.DataAvailable += OnDataAvailable;
            Capture.StartRecording();
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            if (e.BytesRecorded <= 0 || _disposed) return;
            foreach (var kv in TargetBuffers)
            {
                try { kv.Value.AddSamples(e.Buffer, 0, e.BytesRecorded); } catch { }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                Capture.DataAvailable -= OnDataAvailable;
                Capture.StopRecording();
                Capture.Dispose();
            }
            catch { }
            TargetBuffers.Clear();
        }
    }

    public class AudioEngine : IDisposable
    {
        private readonly object _devLock = new();
        private readonly MMDeviceEnumerator _enumerator = new();
        private readonly Dictionary<string, MMDevice> _outputDevices = new();
        private readonly Dictionary<string, MMDevice> _inputDevices = new();
        private readonly ConcurrentDictionary<string, OutputRouteBus> _routeBuses = new();
        private readonly ConcurrentDictionary<string, InputCaptureNode> _captureNodes = new();
        private readonly ConcurrentDictionary<string, VolumeSampleProvider> _routeGainNodes = new();

        private readonly ConcurrentDictionary<string, float> _outputBaseVolumes = new();
        private readonly ConcurrentDictionary<string, float> _outputCurrentDuckFactor = new();
        private readonly ConcurrentDictionary<string, LiveMeterSnapshot> _outputSnapshots = new();
        private readonly ConcurrentDictionary<string, LiveMeterSnapshot> _inputSnapshots = new();
        private readonly ConcurrentDictionary<int, string> _pidNameCache = new();

        private DateTime _lastMicVoiceUtc = DateTime.MinValue;
        public volatile bool IsMicTalking;

        private readonly Thread _pollThread;
        private volatile bool _running = true;
        private volatile bool _disposed;

        public MixerAppSettings Settings { get; private set; }
        private readonly string _settingsPath;
        private readonly object _saveLock = new();

        public AudioEngine()
        {
            string appDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DJ_GOP_Ovidiu_Mixer");
            Directory.CreateDirectory(appDir);
            _settingsPath = Path.Combine(appDir, "mixer_settings.json");
            Settings = LoadSettings();

            _pollThread = new Thread(PollLoop)
            {
                IsBackground = true,
                Name = "AudioMeterPollThread"
            };
            _pollThread.SetApartmentState(ApartmentState.MTA);
            _pollThread.Start();
        }

        public MixerAppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    string json = File.ReadAllText(_settingsPath);
                    var loaded = JsonSerializer.Deserialize<MixerAppSettings>(json);
                    if (loaded != null) return loaded;
                }
            }
            catch { }
            return new MixerAppSettings();
        }

        public void SaveSettings()
        {
            lock (_saveLock)
            {
                try
                {
                    var opts = new JsonSerializerOptions { WriteIndented = true };
                    File.WriteAllText(_settingsPath, JsonSerializer.Serialize(Settings, opts));
                }
                catch { }
            }
        }

        public static bool IsGpuHdmiDevice(string friendlyName)
        {
            string n = friendlyName.ToLowerInvariant();
            if (n.Contains("nvidia") || n.Contains("amd high definition") || n.Contains("amd streaming") ||
                n.Contains("radeon") || n.Contains("intel(r) display audio") || n.Contains("intel display audio") ||
                n.Contains("displayport") || n.Contains("lcdtv") || n.Contains("hdmi"))
            {
                // Keep USB capture/audio cards only if they aren't NVIDIA/AMD/Intel
                if (n.Contains("nvidia") || n.Contains("amd") || n.Contains("intel") || n.Contains("lcdtv") || n.Contains("hdmi to usb"))
                    return true;
                return true;
            }
            return false;
        }

        public static string ShortenInputName(string name, InputDeviceCategory cat)
        {
            if (cat == InputDeviceCategory.Microphone)
            {
                string s = name
                    .Replace("Desktop Microphone", "MIC", StringComparison.OrdinalIgnoreCase)
                    .Replace("Microphone Array", "MIC", StringComparison.OrdinalIgnoreCase)
                    .Replace("Microphone", "MIC", StringComparison.OrdinalIgnoreCase)
                    .Replace("Microfon", "MIC", StringComparison.OrdinalIgnoreCase);
                return s.Trim();
            }
            return name;
        }

        public (List<AudioDeviceInfo> RealOutputs, List<AudioDeviceInfo> HdmiOutputs, List<AudioDeviceInfo> Inputs) RefreshDevices(bool includeUnplugged)
        {
            var realOutputs = new List<AudioDeviceInfo>();
            var hdmiOutputs = new List<AudioDeviceInfo>();
            var inputs = new List<AudioDeviceInfo>();

            lock (_devLock)
            {
                DisposeDeviceRefsLocked();
                _outputSnapshots.Clear();
                _inputSnapshots.Clear();

                var stateMask = includeUnplugged
                    ? (DeviceState.Active | DeviceState.Unplugged)
                    : DeviceState.Active;

                try
                {
                    var renderCol = _enumerator.EnumerateAudioEndPoints(DataFlow.Render, stateMask);
                    foreach (var dev in renderCol)
                    {
                        bool isActive = dev.State == DeviceState.Active;
                        bool isGpu = IsGpuHdmiDevice(dev.FriendlyName);

                        if (!isGpu && realOutputs.Count >= 10)
                        {
                            dev.Dispose();
                            continue;
                        }

                        _outputDevices[dev.ID] = dev;
                        if (isActive && !_outputBaseVolumes.ContainsKey(dev.ID))
                        {
                            try { _outputBaseVolumes[dev.ID] = dev.AudioEndpointVolume.MasterVolumeLevelScalar; }
                            catch { _outputBaseVolumes[dev.ID] = 1.0f; }
                        }
                        _outputCurrentDuckFactor.TryAdd(dev.ID, 1.0f);

                        var info = new AudioDeviceInfo
                        {
                            Id = dev.ID,
                            Name = dev.FriendlyName,
                            IsActive = isActive,
                            IsOutput = true,
                            IsGpuHdmi = isGpu
                        };

                        if (isGpu)
                        {
                            info.SlotNumber = hdmiOutputs.Count + 1;
                            hdmiOutputs.Add(info);
                        }
                        else
                        {
                            info.SlotNumber = realOutputs.Count + 1;
                            realOutputs.Add(info);
                        }
                    }
                }
                catch { }

                try
                {
                    var capCol = _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, stateMask);
                    foreach (var dev in capCol)
                    {
                        _inputDevices[dev.ID] = dev;
                        bool isActive = dev.State == DeviceState.Active;
                        var cat = ClassifyInput(dev.FriendlyName);
                        var info = new AudioDeviceInfo
                        {
                            Id = dev.ID,
                            Name = dev.FriendlyName,
                            IsActive = isActive,
                            IsOutput = false,
                            Category = cat
                        };

                        if (isActive && cat == InputDeviceCategory.Microphone)
                            TryReadHardwareBoost(dev, info);

                        inputs.Add(info);
                    }
                }
                catch { }

                inputs = inputs.OrderBy(i => i.Category).ThenBy(i => i.Name).ToList();
            }

            RebuildAllRoutes();
            return (realOutputs, hdmiOutputs, inputs);
        }

        private void PollLoop()
        {
            int slowTick = 0;
            while (_running && !_disposed)
            {
                try
                {
                    slowTick++;
                    bool pollSessions = (slowTick % 35 == 1); // ~every 550ms
                    float maxMic = 0f;

                    lock (_devLock)
                    {
                        // 1. Poll Inputs
                        foreach (var kv in _inputDevices)
                        {
                            string id = kv.Key;
                            var dev = kv.Value;
                            if (dev.State != DeviceState.Active) continue;
                            try
                            {
                                var meter = dev.AudioMeterInformation;
                                float l, r;
                                if (meter.PeakValues.Count >= 2)
                                {
                                    l = meter.PeakValues[0];
                                    r = meter.PeakValues[1];
                                }
                                else
                                {
                                    l = r = meter.MasterPeakValue;
                                }

                                bool muted = false;
                                if (pollSessions)
                                    muted = dev.AudioEndpointVolume.Mute;
                                else if (_inputSnapshots.TryGetValue(id, out var prev))
                                    muted = prev.Muted;

                                if (!muted && ClassifyInput(dev.FriendlyName) == InputDeviceCategory.Microphone)
                                {
                                    float pk = MathF.Max(l, r);
                                    if (pk > maxMic) maxMic = pk;
                                }

                                _inputSnapshots[id] = new LiveMeterSnapshot
                                {
                                    Left = l,
                                    Right = r,
                                    Muted = muted
                                };
                            }
                            catch { }
                        }

                        // 2. Ducking decision
                        bool voiceNow = maxMic >= Settings.DuckingMicThreshold;
                        if (voiceNow) _lastMicVoiceUtc = DateTime.UtcNow;
                        bool shouldDuck = voiceNow || (DateTime.UtcNow - _lastMicVoiceUtc).TotalMilliseconds < 450;
                        IsMicTalking = shouldDuck;

                        // 3. Poll Outputs
                        foreach (var kv in _outputDevices)
                        {
                            string id = kv.Key;
                            var dev = kv.Value;
                            if (dev.State != DeviceState.Active) continue;
                            try
                            {
                                var meter = dev.AudioMeterInformation;
                                float l, r;
                                if (meter.PeakValues.Count >= 2)
                                {
                                    l = meter.PeakValues[0];
                                    r = meter.PeakValues[1];
                                }
                                else
                                {
                                    l = r = meter.MasterPeakValue;
                                }

                                // Apply ducking smoothly
                                var cfg = Settings.GetOrCreateOutput(id);
                                float targetFactor = (shouldDuck && cfg.DuckingEnabled)
                                    ? Math.Clamp(cfg.DuckingTargetPercent / 100f, 0.05f, 0.35f)
                                    : 1.0f;
                                float current = _outputCurrentDuckFactor.GetValueOrDefault(id, 1.0f);
                                float speed = targetFactor < current ? 0.25f : 0.08f;
                                float next = current + (targetFactor - current) * speed;
                                if (MathF.Abs(next - targetFactor) < 0.005f) next = targetFactor;
                                if (MathF.Abs(next - current) > 0.001f)
                                {
                                    _outputCurrentDuckFactor[id] = next;
                                    ApplyOutputVolumeAndBalanceLocked(dev, id);
                                }

                                _outputSnapshots.TryGetValue(id, out var prev);
                                bool muted = prev.Muted;
                                int appCount = prev.AppCount;
                                string topApp = prev.TopAppName ?? "";

                                if (pollSessions)
                                {
                                    muted = dev.AudioEndpointVolume.Mute;
                                    (appCount, topApp) = ReadTopAppLocked(dev);
                                }

                                _outputSnapshots[id] = new LiveMeterSnapshot
                                {
                                    Left = l,
                                    Right = r,
                                    Muted = muted,
                                    Ducked = next < 0.98f,
                                    AppCount = appCount,
                                    TopAppName = topApp
                                };
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                Thread.Sleep(15); // ~60 Hz background polling
            }
        }

        private (int Count, string TopName) ReadTopAppLocked(MMDevice dev)
        {
            int count = 0;
            string activeName = "";
            string firstNonSys = "";
            try
            {
                var sessions = dev.AudioSessionManager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                    count++;
                    if (s.IsSystemSoundsSession) continue;

                    string name = ResolveShortProcessName((int)s.GetProcessID, s.DisplayName);
                    if (string.IsNullOrEmpty(firstNonSys)) firstNonSys = name;
                    if (s.State == AudioSessionState.AudioSessionStateActive && string.IsNullOrEmpty(activeName))
                        activeName = name;
                }
            }
            catch { }
            string top = !string.IsNullOrEmpty(activeName) ? activeName : firstNonSys;
            return (count, top);
        }

        private string ResolveShortProcessName(int pid, string displayName)
        {
            if (_pidNameCache.TryGetValue(pid, out var cached)) return cached;
            string res = displayName;
            if (string.IsNullOrWhiteSpace(res) || res.StartsWith("@"))
            {
                try
                {
                    using var proc = Process.GetProcessById(pid);
                    res = proc.ProcessName;
                    if (res.Length > 0)
                        res = char.ToUpper(res[0]) + res.Substring(1);
                }
                catch
                {
                    res = $"App {pid}";
                }
            }
            if (_pidNameCache.Count > 200) _pidNameCache.Clear();
            _pidNameCache[pid] = res;
            return res;
        }

        public LiveMeterSnapshot GetOutputSnapshot(string id) =>
            _outputSnapshots.TryGetValue(id, out var s) ? s : default;

        public LiveMeterSnapshot GetInputSnapshot(string id) =>
            _inputSnapshots.TryGetValue(id, out var s) ? s : default;

        private static InputDeviceCategory ClassifyInput(string name)
        {
            string lower = name.ToLowerInvariant();
            if (lower.Contains("stereo mix") || lower.Contains("what u hear") || lower.Contains("wave out") || lower.Contains("loopback"))
                return InputDeviceCategory.StereoMix;
            if (lower.Contains("line in") || lower.Contains("line-in") || lower.Contains("aux") || lower.Contains("intrare linie") || lower.Contains("line "))
                return InputDeviceCategory.LineInAux;
            if (lower.Contains("mic") || lower.Contains("microfon") || lower.Contains("headset"))
                return InputDeviceCategory.Microphone;
            return InputDeviceCategory.Other;
        }

        private static object? FindBoostVolumeLevel(MMDevice dev)
        {
            try
            {
                var topo = dev.GetType().GetProperty("DeviceTopology")?.GetValue(dev);
                var conn = topo?.GetType().GetMethod("GetConnector")?.Invoke(topo, new object[] { 0 });
                if (conn == null) return null;

                var visited = new HashSet<object>();
                var queue = new Queue<object>();
                var startPart = conn.GetType().GetProperty("ConnectedTo")?.GetValue(conn)?.GetType().GetProperty("Part")?.GetValue(conn.GetType().GetProperty("ConnectedTo")?.GetValue(conn));
                if (startPart != null) queue.Enqueue(startPart);

                while (queue.Count > 0)
                {
                    var part = queue.Dequeue();
                    if (!visited.Add(part)) continue;
                    string? partName = part.GetType().GetProperty("Name")?.GetValue(part) as string;
                    if (partName != null && (partName.Contains("Boost", StringComparison.OrdinalIgnoreCase) || partName.Contains("Amplif", StringComparison.OrdinalIgnoreCase)))
                    {
                        var vl = part.GetType().GetProperty("AudioVolumeLevel")?.GetValue(part);
                        if (vl != null) return vl;
                    }
                    var partsList = part.GetType().GetMethod("EnumPartsIncoming")?.Invoke(part, null);
                    if (partsList != null)
                    {
                        int count = (int)(partsList.GetType().GetProperty("Count")?.GetValue(partsList) ?? 0);
                        var getPart = partsList.GetType().GetMethod("get_Item");
                        for (int i = 0; i < count; i++)
                        {
                            var child = getPart?.Invoke(partsList, new object[] { i });
                            if (child != null) queue.Enqueue(child);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static void TryReadHardwareBoost(MMDevice dev, AudioDeviceInfo info)
        {
            try
            {
                var vl = FindBoostVolumeLevel(dev);
                if (vl == null) return;
                var getRange = vl.GetType().GetMethod("GetLevelRange");
                var getLevel = vl.GetType().GetMethod("GetLevel");
                if (getRange != null && getLevel != null)
                {
                    object[] args = { (uint)0, 0f, 0f, 0f };
                    getRange.Invoke(vl, args);
                    info.HasHardwareBoost = true;
                    info.HardwareBoostMinDb = (float)args[1];
                    info.HardwareBoostMaxDb = (float)args[2];
                    info.HardwareBoostStepDb = Math.Max(1f, (float)args[3]);
                    info.HardwareBoostCurrentDb = (float)(getLevel.Invoke(vl, new object[] { (uint)0 }) ?? 0f);
                }
            }
            catch { info.HasHardwareBoost = false; }
        }

        public bool SetHardwareBoost(string inputId, float db)
        {
            lock (_devLock)
            {
                if (!_inputDevices.TryGetValue(inputId, out var dev) || dev.State != DeviceState.Active) return false;
                try
                {
                    var vl = FindBoostVolumeLevel(dev);
                    if (vl == null) return false;
                    int ch = (int)(vl.GetType().GetProperty("ChannelCount")?.GetValue(vl) ?? 1);
                    var setLevel = vl.GetType().GetMethod("SetLevel");
                    for (uint c = 0; c < ch; c++) setLevel?.Invoke(vl, new object[] { c, db });
                    return true;
                }
                catch { return false; }
            }
        }

        public float GetDeviceVolume(string deviceId, bool isOutput)
        {
            if (isOutput && _outputBaseVolumes.TryGetValue(deviceId, out float bv)) return bv;
            lock (_devLock)
            {
                var dict = isOutput ? _outputDevices : _inputDevices;
                if (dict.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                {
                    try { return dev.AudioEndpointVolume.MasterVolumeLevelScalar; } catch { }
                }
            }
            return 0f;
        }

        private void ApplyOutputVolumeAndBalanceLocked(MMDevice dev, string deviceId)
        {
            try
            {
                float baseVol = Math.Clamp(_outputBaseVolumes.GetValueOrDefault(deviceId, 1.0f), 0f, 1f);
                float duck = _outputCurrentDuckFactor.GetValueOrDefault(deviceId, 1.0f);
                float master = Math.Clamp(baseVol * duck, 0f, 1f);
                float bal = Math.Clamp(Settings.GetOrCreateOutput(deviceId).Balance, -1f, 1f);

                var epv = dev.AudioEndpointVolume;
                if (epv.Channels.Count >= 2 && MathF.Abs(bal) > 0.01f)
                {
                    float gainL = bal > 0 ? 1f - bal : 1f;
                    float gainR = bal < 0 ? 1f + bal : 1f;
                    epv.Channels[0].VolumeLevelScalar = Math.Clamp(master * gainL, 0f, 1f);
                    epv.Channels[1].VolumeLevelScalar = Math.Clamp(master * gainR, 0f, 1f);
                }
                else
                {
                    epv.MasterVolumeLevelScalar = master;
                }
            }
            catch { }
        }

        public void SetDeviceVolume(string deviceId, bool isOutput, float scalar)
        {
            scalar = Math.Clamp(scalar, 0f, 1f);
            lock (_devLock)
            {
                if (isOutput)
                {
                    _outputBaseVolumes[deviceId] = scalar;
                    if (_outputDevices.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                        ApplyOutputVolumeAndBalanceLocked(dev, deviceId);
                }
                else if (_inputDevices.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                {
                    try { dev.AudioEndpointVolume.MasterVolumeLevelScalar = scalar; } catch { }
                }
            }
        }

        public void SetOutputBalance(string deviceId, float balance)
        {
            var cfg = Settings.GetOrCreateOutput(deviceId);
            cfg.Balance = Math.Clamp(balance, -1f, 1f);
            lock (_devLock)
            {
                if (_outputDevices.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                    ApplyOutputVolumeAndBalanceLocked(dev, deviceId);
            }
        }

        public bool GetDeviceMute(string deviceId, bool isOutput)
        {
            lock (_devLock)
            {
                var dict = isOutput ? _outputDevices : _inputDevices;
                if (dict.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                {
                    try { return dev.AudioEndpointVolume.Mute; } catch { }
                }
            }
            return false;
        }

        public void SetDeviceMute(string deviceId, bool isOutput, bool mute)
        {
            lock (_devLock)
            {
                var dict = isOutput ? _outputDevices : _inputDevices;
                if (dict.TryGetValue(deviceId, out var dev) && dev.State == DeviceState.Active)
                {
                    try { dev.AudioEndpointVolume.Mute = mute; } catch { }
                }
            }
        }

        public void SetInputDigitalBoost(string inputId, float db)
        {
            var cfg = Settings.GetOrCreateInput(inputId);
            cfg.DigitalBoostDb = Math.Clamp(db, 0f, 20f);
            float lin = (float)Math.Pow(10.0, cfg.DigitalBoostDb / 20.0);
            foreach (var kv in _routeGainNodes)
                if (kv.Key.StartsWith(inputId + "->", StringComparison.Ordinal))
                    kv.Value.Volume = lin;
            SaveSettings();
        }

        public void SetInputRoutes(string inputId, List<string> targetOutputIds)
        {
            var cfg = Settings.GetOrCreateInput(inputId);
            cfg.RoutedOutputIds = targetOutputIds.Distinct().ToList();
            SaveSettings();
            RebuildAllRoutes();
        }

        public void UpdateOutputEq(string outputId)
        {
            var cfg = Settings.GetOrCreateOutput(outputId);
            if (_routeBuses.TryGetValue(outputId, out var bus))
            {
                bus.Eq.Enabled = cfg.EqEnabled;
                bus.Eq.SetBands(cfg.EqBands);
            }
            SaveSettings();
        }

        private void RebuildAllRoutes()
        {
            StopAllRouting();
            lock (_devLock)
            {
                foreach (var kv in Settings.Inputs)
                {
                    string inputId = kv.Key;
                    var inCfg = kv.Value;
                    if (inCfg.RoutedOutputIds.Count == 0) continue;
                    if (!_inputDevices.TryGetValue(inputId, out var inDev) || inDev.State != DeviceState.Active) continue;

                    var validTargets = inCfg.RoutedOutputIds
                        .Where(oid => _outputDevices.TryGetValue(oid, out var od) && od.State == DeviceState.Active)
                        .ToList();
                    if (validTargets.Count == 0) continue;

                    try
                    {
                        var capNode = new InputCaptureNode(inDev);
                        _captureNodes[inputId] = capNode;
                        float linGain = (float)Math.Pow(10.0, Math.Clamp(inCfg.DigitalBoostDb, 0f, 20f) / 20.0);

                        foreach (string outId in validTargets)
                        {
                            var outDev = _outputDevices[outId];
                            var bus = _routeBuses.GetOrAdd(outId, id =>
                            {
                                var b = new OutputRouteBus(outDev);
                                var oCfg = Settings.GetOrCreateOutput(id);
                                b.Eq.Enabled = oCfg.EqEnabled;
                                b.Eq.SetBands(oCfg.EqBands);
                                return b;
                            });

                            var buf = new BufferedWaveProvider(capNode.Capture.WaveFormat)
                            {
                                DiscardOnBufferOverflow = true,
                                BufferDuration = TimeSpan.FromMilliseconds(200)
                            };
                            capNode.TargetBuffers[outId] = buf;

                            ISampleProvider sp = buf.ToSampleProvider();
                            if (sp.WaveFormat.Channels == 1)
                                sp = new MonoToStereoSampleProvider(sp);
                            else if (sp.WaveFormat.Channels > 2)
                                sp = new MultiplexingSampleProvider(new[] { sp }, 2);

                            if (sp.WaveFormat.SampleRate != 48000)
                                sp = new WdlResamplingSampleProvider(sp, 48000);

                            var volSp = new VolumeSampleProvider(sp) { Volume = linGain };
                            _routeGainNodes[$"{inputId}->{outId}"] = volSp;
                            bus.Mixer.AddMixerInput(volSp);
                        }
                    }
                    catch { }
                }
            }
        }

        private void StopAllRouting()
        {
            foreach (var kv in _captureNodes) kv.Value.Dispose();
            _captureNodes.Clear();
            foreach (var kv in _routeBuses) kv.Value.Dispose();
            _routeBuses.Clear();
            _routeGainNodes.Clear();
        }

        public List<AppSessionInfo> GetAppSessions(string outputId)
        {
            var list = new List<AppSessionInfo>();
            lock (_devLock)
            {
                if (!_outputDevices.TryGetValue(outputId, out var dev) || dev.State != DeviceState.Active)
                    return list;
                try
                {
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                        int pid = (int)s.GetProcessID;
                        string name = s.IsSystemSoundsSession
                            ? "Sunete de sistem Windows"
                            : ResolveShortProcessName(pid, s.DisplayName);

                        list.Add(new AppSessionInfo
                        {
                            ProcessId = pid,
                            DisplayName = name,
                            Volume = s.SimpleAudioVolume.Volume,
                            Mute = s.SimpleAudioVolume.Mute,
                            IsSystemSounds = s.IsSystemSoundsSession,
                            IsActive = s.State == AudioSessionState.AudioSessionStateActive
                        });
                    }
                }
                catch { }
            }
            return list;
        }

        public void SetAppSessionVolume(string outputId, int pid, bool isSystem, float volume)
        {
            lock (_devLock)
            {
                if (!_outputDevices.TryGetValue(outputId, out var dev) || dev.State != DeviceState.Active) return;
                try
                {
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if ((isSystem && s.IsSystemSoundsSession) || (!isSystem && (int)s.GetProcessID == pid))
                            s.SimpleAudioVolume.Volume = Math.Clamp(volume, 0f, 1f);
                    }
                }
                catch { }
            }
        }

        public void SetAppSessionMute(string outputId, int pid, bool isSystem, bool mute)
        {
            lock (_devLock)
            {
                if (!_outputDevices.TryGetValue(outputId, out var dev) || dev.State != DeviceState.Active) return;
                try
                {
                    var sessions = dev.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if ((isSystem && s.IsSystemSoundsSession) || (!isSystem && (int)s.GetProcessID == pid))
                            s.SimpleAudioVolume.Mute = mute;
                    }
                }
                catch { }
            }
        }

        private void DisposeDeviceRefsLocked()
        {
            foreach (var kv in _outputDevices) try { kv.Value.Dispose(); } catch { }
            _outputDevices.Clear();
            foreach (var kv in _inputDevices) try { kv.Value.Dispose(); } catch { }
            _inputDevices.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _running = false;
            try { _pollThread.Join(300); } catch { }
            StopAllRouting();
            lock (_devLock) DisposeDeviceRefsLocked();
            _enumerator.Dispose();
        }
    }
}
