// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Ports;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Zeus.Plugins.Contracts;
using Zeus.Plugins.Contracts.Extensions;

namespace Zeus.Community.JumaPa100d;

/// <summary>
/// Exposes the JUMA PA-100D over HTTP at /api/plugins/zeus.community.jumapa100d/...
/// The serial port defaults to COM7 and is changed through the panel, which saves it to the "port" setting.
/// </summary>
public sealed class Pa100dPlugin : IZeusPlugin, IBackendPlugin
{
    private const string DefaultPort = "COM7";

    private readonly object _lock = new();
    private IPluginContext? _context;
    private IRadioStateReader? _radio;
    private Pa100dClient? _amp;
    private string _portName = DefaultPort;
    private bool _followRadio;
    private int _lastFollowedBand;

    public async Task InitializeAsync(IPluginContext context, CancellationToken ct)
    {
        _context = context;
        var saved = await context.Settings.GetAsync<string>("port", ct);
        if (!string.IsNullOrWhiteSpace(saved))
            _portName = saved;
        _followRadio = await context.Settings.GetAsync<bool?>("followRadio", ct) == true;
        try
        {
            OpenPort(_portName);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Keep the plugin loaded so the endpoints can report the problem and let the user pick another port.
            context.Logger.LogWarning(ex, "JUMA PA-100D not available on {Port}", _portName);
        }

        _radio = context.Radio;
        if (_radio is not null)
        {
            _radio.FrequencyChanged += OnFrequencyChanged;
            lock (_lock)
            {
                if (_followRadio)
                    FollowBand(_radio.FrequencyHz);
            }
        }
    }

    public Task ShutdownAsync(CancellationToken ct)
    {
        if (_radio is not null)
            _radio.FrequencyChanged -= OnFrequencyChanged;
        lock (_lock)
        {
            _amp?.Dispose();
            _amp = null;
        }
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("port", () => Results.Ok(new { port = _portName, available = SerialPort.GetPortNames().OrderBy(p => p).ToArray() }));

        endpoints.MapGet("follow", () => Results.Ok(new { enabled = _followRadio, radioAvailable = _radio is not null }));

        endpoints.MapPost("follow/{enabled:bool}", async (bool enabled) =>
        {
            if (enabled && _radio is null)
                return Results.Problem("ZeusSDR radio state is not available to this plugin.", statusCode: StatusCodes.Status409Conflict);
            lock (_lock)
            {
                _followRadio = enabled;
                _lastFollowedBand = 0;
                if (enabled)
                    FollowBand(_radio!.FrequencyHz);
            }
            if (_context is not null)
                await _context.Settings.SetAsync("followRadio", enabled);
            return Results.Accepted();
        });

        endpoints.MapPost("port/{name}", async (string name) =>
        {
            if (string.IsNullOrWhiteSpace(name))
                return Results.BadRequest("Port name is required.");
            lock (_lock)
            {
                try
                {
                    OpenPort(name);
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
                }
            }
            if (_context is not null)
                await _context.Settings.SetAsync("port", name);
            return Results.Accepted();
        });

        endpoints.MapGet("status", () => WithAmp(amp =>
            amp.Status() is { } status
                ? Results.Ok(status)
                : Results.Problem("No reply from the amplifier.", statusCode: StatusCodes.Status503ServiceUnavailable)));

        endpoints.MapPost("band/{band:int}", (int band) => WithAmp(amp =>
        {
            amp.SetBand(band);
            return Results.Accepted();
        }));

        endpoints.MapPost("gain/{level:int}", (int level) => WithAmp(amp =>
        {
            amp.SetGain(level);
            return Results.Accepted();
        }));

        endpoints.MapPost("operate", () => WithAmp(amp =>
        {
            amp.Operate();
            return Results.Accepted();
        }));

        endpoints.MapPost("standby", () => WithAmp(amp =>
        {
            amp.Standby();
            return Results.Accepted();
        }));

        endpoints.MapPost("clear-alarm", () => WithAmp(amp =>
        {
            amp.ClearAlarm();
            return Results.Accepted();
        }));
    }

    private void OnFrequencyChanged(long hz)
    {
        lock (_lock)
        {
            if (_followRadio)
                FollowBand(hz);
        }
    }

    /// <summary>Sends the amp the band matching ZeusSDR's frequency when it changes. Caller must hold _lock.</summary>
    private void FollowBand(long hz)
    {
        var band = BandFromHz(hz);
        if (band == 0 || band == _lastFollowedBand || _amp is null)
            return;
        try
        {
            _amp.SetBand(band);
            _lastFollowedBand = band;
        }
        catch (System.IO.IOException ex)
        {
            _context?.Logger.LogWarning(ex, "JUMA PA-100D band follow failed for band {Band}", band);
        }
    }

    /// <summary>Maps a frequency to the amp's band number (1=160m ... 9=10m), or 0 outside the amateur bands.</summary>
    private static int BandFromHz(long hz) => hz switch
    {
        >= 1_800_000 and <= 2_000_000 => 1,
        >= 3_500_000 and <= 4_000_000 => 2,
        >= 7_000_000 and <= 7_300_000 => 3,
        >= 10_100_000 and <= 10_150_000 => 4,
        >= 14_000_000 and <= 14_350_000 => 5,
        >= 18_068_000 and <= 18_168_000 => 6,
        >= 21_000_000 and <= 21_450_000 => 7,
        >= 24_890_000 and <= 24_990_000 => 8,
        >= 28_000_000 and <= 29_700_000 => 9,
        _ => 0,
    };

    /// <summary>Closes any current connection and opens the given port. Caller must hold _lock or be initializing.</summary>
    private void OpenPort(string portName)
    {
        var previous = _amp;
        var next = new Pa100dClient(portName);
        _amp = next;
        _portName = portName;
        previous?.Dispose();
        _context?.Logger.LogInformation("JUMA PA-100D connected on {Port}", portName);
    }

    private IResult WithAmp(Func<Pa100dClient, IResult> action)
    {
        Pa100dClient? amp;
        lock (_lock) amp = _amp;
        if (amp is null)
            return Results.Problem("JUMA PA-100D is not connected.", statusCode: StatusCodes.Status503ServiceUnavailable);
        try
        {
            lock (_lock) return action(amp);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Results.BadRequest(ex.Message);
        }
        catch (System.IO.IOException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
