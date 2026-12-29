using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TicketPilot;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 32768);
builder.Services.AddOptions<TriageSettings>().BindConfiguration("Triage")
    .Validate(x => x.Valid(), "Set an API key >= 24 characters; an enabled model requires a model name and loopback Ollama /api/chat URL.")
    .ValidateOnStart();
builder.Services.AddHttpClient<TriageEngine>().ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(15))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<TriageSettings>>().Value);
var app = builder.Build();
var settings = app.Services.GetRequiredService<TriageSettings>();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok", mode = settings.UseOllama ? "optional-local-model" : "rules" }));
app.MapPost("/api/triage", async (HttpRequest req, Ticket ticket, TriageEngine engine, CancellationToken ct) =>
{
    var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(req.Headers["X-Api-Key"].ToString()));
    var expected = SHA256.HashData(Encoding.UTF8.GetBytes(settings.ApiKey));
    if (!CryptographicOperations.FixedTimeEquals(supplied, expected)) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(ticket.Subject) || string.IsNullOrWhiteSpace(ticket.Description) ||
        ticket.Subject.Length > 200 || ticket.Description.Length > 4000)
        return Results.BadRequest(new { error = "Provide a subject (max 200 characters) and description (max 4000)." });
    try { return Results.Ok(await engine.ClassifyAsync(ticket,ct)); }
    catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
    { return Results.BadRequest(new { error = "Input could not be safely processed." }); }
});
app.Run();
