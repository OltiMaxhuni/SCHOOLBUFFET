
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolBuffet.Api.Services;

namespace SchoolBuffet.Api.Controllers;

[ApiController]
[Route("api/realtime")]
[Authorize(Policy = "RealtimeStaff")]
public class RealtimeController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly RealtimeService _realtime;

    public RealtimeController(RealtimeService realtime)
    {
        _realtime = realtime;
    }

    [HttpGet("stream")]
    public async Task Stream(CancellationToken cancellationToken)
    {
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers["Cache-Control"] = "no-cache, no-store, no-transform";
        Response.Headers["X-Accel-Buffering"] = "no";

        try
        {
            await using var subscription = _realtime.Subscribe();

            await Write("retry: 2000\n\n", cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                var signal = await subscription.Reader.ReadAsync(
                    cancellationToken
                );

                var payload = JsonSerializer.Serialize(signal, JsonOptions);

                await Write(
                    $"event: ndryshim\ndata: {payload}\n\n",
                    cancellationToken
                );
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Client disconnected.
        }
        catch (IOException)
        {
            // Connection interrupted.
        }
    }

    private async Task Write(
        string text,
        CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(text);

        await Response.Body.WriteAsync(bytes, cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);
    }
}

