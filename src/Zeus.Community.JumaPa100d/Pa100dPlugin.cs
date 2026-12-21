// SPDX-License-Identifier: GPL-2.0-or-later
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Zeus.Plugins.Contracts;
using Zeus.Plugins.Contracts.Extensions;

namespace Zeus.Community.JumaPa100d;

/// <summary>
/// Exposes the JUMA PA-100D over HTTP at /api/plugins/zeus.community.jumapa100d/...
/// The serial port defaults to COM7 and can be overridden with the "port" setting.
/// </summary>
public sealed class Pa100dPlugin : IZeusPlugin, IBackendPlugin
{
    private const string DefaultPort = "COM7";

    private Pa100dClient? _amp;

    public async Task InitializeAsync(IPluginContext context, CancellationToken ct)
    {
        var portName = await context.Settings.GetAsync<string>("port", ct) ?? DefaultPort;
        try
        {
            _amp = new Pa100dClient(portName);
            context.Logger.LogInformation("JUMA PA-100D connected on {Port}", portName);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Keep the plugin loaded so the endpoints can report the problem instead of failing activation.
            context.Logger.LogWarning(ex, "JUMA PA-100D not available on {Port}", portName);
        }
    }

    public Task ShutdownAsync(CancellationToken ct)
    {
        _amp?.Dispose();
        _amp = null;
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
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

    private IResult WithAmp(Func<Pa100dClient, IResult> action)
    {
        var amp = _amp;
        if (amp is null)
            return Results.Problem("JUMA PA-100D is not connected.", statusCode: StatusCodes.Status503ServiceUnavailable);
        try
        {
            return action(amp);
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
