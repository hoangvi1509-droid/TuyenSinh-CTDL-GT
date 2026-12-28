using Microsoft.AspNetCore.Components.Server.Circuits;

namespace TuyenSinh.Web.Services;

/// <summary>Local diagnostic events, deliberately excluding IDs, credentials and form content.</summary>
public sealed class ConnectionDiagnostics(ILogger<ConnectionDiagnostics> logger) : CircuitHandler
{
    public override Task OnConnectionDownAsync(Circuit circuit,CancellationToken cancellationToken)
    {
        logger.LogInformation("Blazor connection down. Waiting for reconnect.");
        return Task.CompletedTask;
    }
    public override Task OnConnectionUpAsync(Circuit circuit,CancellationToken cancellationToken)
    {
        logger.LogInformation("Blazor connection active.");
        return Task.CompletedTask;
    }
    public override Task OnCircuitClosedAsync(Circuit circuit,CancellationToken cancellationToken)
    {
        logger.LogInformation("Blazor circuit closed.");
        return Task.CompletedTask;
    }
}
