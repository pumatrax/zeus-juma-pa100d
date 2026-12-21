// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.IO.Ports;

namespace Zeus.Community.JumaPa100d;

/// <summary>
/// Serial client for the JUMA PA-100D. Mirrors prototype\pa100d.py: 115200 8N1,
/// ASCII commands prefixed with '=', one request/reply per '=R' status poll.
/// </summary>
public sealed class Pa100dClient : IDisposable
{
    public static readonly IReadOnlyDictionary<int, string> Bands = new Dictionary<int, string>
    {
        [1] = "160m", [2] = "80m", [3] = "40m", [4] = "30m", [5] = "20m",
        [6] = "17m", [7] = "15m", [8] = "12m", [9] = "10m",
    };

    private static readonly (int Bit, string Name)[] AlarmBits =
    {
        (0x01, "high_swr"),
        (0x02, "over_current"),
        (0x04, "high_temperature"),
        (0x08, "high_voltage"),
    };

    private readonly SerialPort _port;
    private readonly object _gate = new();
    private readonly int _timeoutMs;

    public Pa100dClient(string portName, int baudRate = 115200, int timeoutMs = 1000)
    {
        _timeoutMs = timeoutMs;
        _port = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
        {
            NewLine = "\n",
            ReadTimeout = timeoutMs,
            WriteTimeout = timeoutMs,
            DtrEnable = true,
            RtsEnable = true,
        };
        _port.Open();
    }

    public string PortName => _port.PortName;

    /// <summary>Sends a command and returns the first non-empty reply line, or null on timeout.</summary>
    public string? Query(string command)
    {
        lock (_gate)
        {
            _port.DiscardInBuffer();
            _port.Write(command + "\r\n");
            var deadline = DateTime.UtcNow.AddMilliseconds(_timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    var line = _port.ReadLine().Trim();
                    if (line.Length > 0) return line;
                }
                catch (TimeoutException)
                {
                    break;
                }
            }
            return null;
        }
    }

    /// <summary>Sends a command without waiting for a reply. Read status to confirm the effect.</summary>
    public void Send(string command)
    {
        lock (_gate)
        {
            _port.Write(command + "\r\n");
        }
    }

    // The amp only accepts band changes while its band-control setting is "manual".
    public void SetBand(int band)
    {
        if (!Bands.ContainsKey(band))
            throw new ArgumentOutOfRangeException(nameof(band), band, "Band must be 1-9.");
        Send($"=B{band}");
    }

    // Gain levels 1-4 match the Node-RED "Gain-PAD" control range.
    public void SetGain(int level)
    {
        if (level is < 1 or > 4)
            throw new ArgumentOutOfRangeException(nameof(level), level, "Gain must be 1-4.");
        Send($"=G{level}");
    }

    public void Operate() => Send("=O");

    public void Standby() => Send("=S");

    public void ClearAlarm() => Send("=C");

    public string? StatusRaw() => Query("=R");

    public AmpStatus? Status() => ParseStatus(StatusRaw());

    /// <summary>
    /// Parses an '=R' reply. Field positions follow the Node-RED status switch in
    /// Juma-PA100D-Amplifier-v1_1.json. Returns null if the reply is malformed.
    /// </summary>
    public static AmpStatus? ParseStatus(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        var f = line.Split(':').Select(x => x.Trim()).ToArray();
        if (f.Length < 13) return null;

        if (!int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var band) ||
            !int.TryParse(f[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var gain) ||
            !int.TryParse(f[11], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fan) ||
            !int.TryParse(f[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out var alarmMask) ||
            !TryDouble(f[6], out var swr) ||
            !TryDouble(f[7], out var volts) ||
            !TryDouble(f[8], out var amps) ||
            !TryDouble(f[9], out var fwd) ||
            !TryDouble(f[10], out var paTemp))
        {
            return null;
        }

        var alarms = AlarmBits.Where(b => (alarmMask & b.Bit) != 0).Select(b => b.Name).ToArray();
        return new AmpStatus(
            State: f[0],
            TempUnit: f[3],
            Band: band,
            BandLabel: Bands.TryGetValue(band, out var label) ? label : f[4],
            GainLevel: gain,
            Swr: swr,
            Volts: volts,
            Amps: amps,
            ForwardPower: fwd,
            PaTemp: paTemp,
            FanSpeed: fan,
            Alarms: alarms);
    }

    private static bool TryDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_port.IsOpen) _port.Close();
            _port.Dispose();
        }
    }
}

/// <summary>Decoded '=R' reply. State is the raw amp code (field 0).</summary>
public sealed record AmpStatus(
    string State,
    string TempUnit,
    int Band,
    string BandLabel,
    int GainLevel,
    double Swr,
    double Volts,
    double Amps,
    double ForwardPower,
    double PaTemp,
    int FanSpeed,
    IReadOnlyList<string> Alarms);
