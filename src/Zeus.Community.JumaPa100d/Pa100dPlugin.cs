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
    private Pa100dClient? _amp;
    private string _portName = DefaultPort;

    public async Task InitializeAsync(IPluginContext context, CancellationToken ct)
    {
        _context = context;
        var saved = await context.Settings.GetAsync<string>("port", ct);
        if (!string.IsNullOrWhiteSpace(saved))
            _portName = saved;
        try
        {
            OpenPort(_portName);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Keep the plugin loaded so the endpoints can report the problem and let the user pick another port.
            context.Logger.LogWarning(ex, "JUMA PA-100D not available on {Port}", _portName);
        }
    }

    public Task ShutdownAsync(CancellationToken ct)
    {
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
