using System.Net;
using System.Text.Json;
using TicketPilot;
var count = 0;
void Check(bool b) { if (!b) throw new Exception("Assertion failed"); }
void Pass(string s) { Console.WriteLine("PASS: " + s); count++; }
var r = Redactor.Apply("Please call +91 12345 67890 or abc@example.com. password=do-not-share Bearer abcdefghijk");
Check(r.Count == 4 && !r.Text.Contains("abc@example.com") && !r.Text.Contains("do-not-share") &&
      !r.Text.Contains("abcdefghijk") && !r.Text.Contains("12345"));
Pass("Detects common email, phone, password and bearer token patterns");
Check(RuleClassifier.Classify("entire service down for all users").Priority == "P1");
Check(RuleClassifier.Classify("Login failed").Category == "Access");
Check(RuleClassifier.Classify("How do I configure reports?").Priority == "P3");
Pass("Rules distinguish outage, access and low-impact questions");
var setup = new TriageSettings { ApiKey = new string('a',24) };
Check(setup.Valid());
setup.UseOllama = true;
setup.Model = "test-model";
Check(setup.Valid());
setup.OllamaUrl = "https://external.example/api/chat";
Check(!setup.Valid());
setup.OllamaUrl = "http://127.0.0.1:11434/api/chat";
Pass("Optional AI destination must be loopback");
using var client = new HttpClient(new Stub(async req =>
{
    var body = await req.Content!.ReadAsStringAsync();
    Check(body.Contains("REDACTED_EMAIL") && !body.Contains("abc@example.com"));
    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
        JsonSerializer.Serialize(new {message=new{content="{\"category\":\"Access\",\"priority\":\"P2\",\"reason\":\"Login blocked.\"}"}})) };
}));
var engine = new TriageEngine(setup,client);
var result = await engine.ClassifyAsync(new("Login failed","User abc@example.com cannot log in"));
Check(result.Category == "Access" && result.Provider == "ollama" && result.Redactions == 1 && result.HumanReviewRequired);
Pass("Optional adapter receives only redacted text and validates model result");
using var broken = new HttpClient(new Stub(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    { Content = new StringContent("{\"message\":{\"content\":\"not json\"}}") })));
result = await new TriageEngine(setup,broken).ClassifyAsync(new("Login failed","User cannot log in"));
Check(result.Provider == "rules-fallback" && result.Category == "Access");
Pass("Invalid model response falls back to rules");
setup.UseOllama = false;
result = await new TriageEngine(setup,broken).ClassifyAsync(new("Invoice","How do I download an invoice?"));
Check(result.Provider == "rules" && result.Category == "Billing");
Pass("Default offline mode uses no model");
Console.WriteLine($"{count} checks passed.");

sealed class Stub(Func<HttpRequestMessage,Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => responder(request);
}
