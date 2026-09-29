var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));
var app = builder.Build();
app.UseCors();

var connections = new[]
{
    new IntegrationConnection("conn-1", "HubSpot", "hub-123", ConnectionStatus.Connected),
    new IntegrationConnection("conn-2", "Stripe", "acct_123", ConnectionStatus.ReauthRequired)
};
var runs = new List<SyncRun>
{
    new("run-1", "conn-1", SyncStatus.Succeeded, "cur-20", new[] { "128 contacts synced" }),
    new("run-2", "conn-2", SyncStatus.Failed, "evt-4", new[] { "429 from provider, retry scheduled" })
};
var webhookEvents = new HashSet<string>();
var conflicts = new List<SyncConflict>();

app.MapGet("/api/connections", () => Results.Ok(connections));
app.MapGet("/api/sync-runs", () => Results.Ok(runs));
app.MapPost("/api/connections/{connectionId}/sync", (string connectionId) =>
{
    var run = new SyncRun($"run-{runs.Count + 1}", connectionId, SyncStatus.Queued, null, new[] { "manual sync queued" });
    runs.Add(run);
    return Results.Accepted($"/api/sync-runs/{run.Id}", run);
});

app.MapPost("/webhooks/{provider}", (string provider, WebhookEvent input) =>
{
    if (!webhookEvents.Add($"{provider}:{input.EventId}")) return Results.Ok(new { duplicate = true });
    return Results.Accepted($"/webhooks/{provider}/{input.EventId}", new { accepted = true, provider, idempotencyKey = input.EventId });
});

app.MapPost("/api/conflicts", (CreateConflict input) =>
{
    var conflict = new SyncConflict($"conf-{conflicts.Count + 1}", input.Resource, input.LocalId, input.ExternalId, input.Payload, null);
    conflicts.Add(conflict);
    return Results.Created($"/api/conflicts/{conflict.Id}", conflict);
});

app.Run();

record IntegrationConnection(string Id, string Provider, string AccountExternalId, ConnectionStatus Status);
record SyncRun(string Id, string ConnectionId, SyncStatus Status, string? Cursor, string[] Logs);
record WebhookEvent(string EventId, string Resource, string ExternalId, Dictionary<string, object?> Payload);
record CreateConflict(string Resource, string LocalId, string ExternalId, Dictionary<string, object?> Payload);
record SyncConflict(string Id, string Resource, string LocalId, string ExternalId, Dictionary<string, object?> Payload, DateTimeOffset? ResolvedAt);
enum ConnectionStatus { Connected, ReauthRequired, Disabled }
enum SyncStatus { Queued, Running, Succeeded, Failed }
