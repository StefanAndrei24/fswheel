using FS.Wheel.Api.Contracts.Development;
using Microsoft.AspNetCore.SignalR;

namespace FS.Wheel.Api.Realtime;

public interface IDevelopmentRealtimeClient
{
    Task RealtimeProbe(RealtimeProbeEvent probe);
}

public sealed class DevelopmentRealtimeHub : Hub<IDevelopmentRealtimeClient>;
