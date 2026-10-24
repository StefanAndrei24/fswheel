# ADR 0002: Flutter Web SignalR client

- Status: Accepted
- Date: 2026-08-30
- Scope: development realtime spike only

## Context

Flutter Web needs to receive server notifications while REST remains the authoritative snapshot. The client must negotiate with ASP.NET Core SignalR, use WebSockets, receive JSON hub messages, reconnect after a temporary interruption and release the connection cleanly.

This spike does not introduce project or round groups, business events, authentication or Azure SignalR Service.

## Decision

Use `signalr_netcore` 1.4.4 behind the application-owned interfaces `RoundRealtimeClient` and `SignalRConnection`.

The connection is configured to:

- execute SignalR negotiate instead of skipping it;
- request the WebSockets transport;
- use automatic reconnect delays of 0, 2, 5 and 10 seconds;
- keep message-content logging disabled;
- expose connected, reconnecting and disconnected states to the application;
- parse only the separate `RealtimeProbe` development contract during this spike.

Negotiation stays enabled because skipping it is incompatible with the intended future Azure SignalR flow and would bypass evidence that the negotiate endpoint works.

## Evidence available

- ASP.NET Core integration test confirms `/hubs/development/negotiate?negotiateVersion=1` advertises WebSockets.
- ASP.NET Core integration test confirms the development publish endpoint accepts and returns the separate probe contract.
- Flutter Web Release compilation succeeds with `signalr_netcore` 1.4.4.
- Adapter tests cover start, receive, reconnect callbacks, stop and dispose.
- Feature and shared UI code do not import `signalr_netcore`; only the core transport wrapper does.
- Browser validation on 2026-08-30 passed in Google Chrome and Microsoft Edge against the local ASP.NET Core backend and Flutter Web frontend.

## Browser validation

The following matrix passed against the real local backend on 2026-08-30:

| Check | Chrome | Edge |
|---|---|---|
| negotiate request succeeds | Passed | Passed |
| WebSocket is established | Passed | Passed |
| two tabs receive the same probe | Passed | Passed |
| refresh reconnects | Passed | Passed |
| backend restart enters reconnecting and recovers | Passed | Passed |
| temporary connection loss recovers | Passed | Passed |
| disconnect/route disposal closes the connection | Passed | Passed |

Evidence was observed in the diagnostics UI and backend logs:

- both browsers displayed `Status: connected` and `Transport: WebSocket after negotiate`;
- one publish incremented `Received` in both tabs with the same event payload;
- a refreshed tab reconnected and received the next event;
- stopping the backend changed the clients to `reconnecting`; restarting it restored `connected` without refreshing and the next event reached both tabs;
- manual disconnect and connect changed the status as expected;
- leaving the diagnostics route and closing its test tab completed the corresponding `/hubs/development` WebSocket request in the backend log.

The backend-restart scenario is also the temporary-connection-loss test: the interruption lasted long enough to enter the reconnecting state and ended within the configured retry window.

## Fallback

If any browser gate fails because of the Dart client, replace only `SignalRNetCoreConnection` with a Dart JS-interop wrapper over the official Microsoft `@microsoft/signalr` JavaScript client. The JavaScript package must be pinned, included locally in the built artifact and covered by the same `RoundRealtimeClient` contract and browser matrix. No feature may import either SignalR implementation directly.

## Consequences

- The package choice remains reversible without changing feature code.
- REST continues to own snapshots and recovery after reconnect.
- The development hub and probe endpoint exist only in Development and Testing environments.
- No real business event names are committed by this spike.
