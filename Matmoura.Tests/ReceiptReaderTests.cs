using System.Net;
using System.Text.Json;
using Matmoura.Shared;

namespace Matmoura.Tests;

public class ReceiptReaderTests
{
    private sealed class Gemini(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Url, string Key, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Calls.Add((request.RequestUri!.ToString(), request.Headers.GetValues("x-goog-api-key").Single(), request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancel)));
            cancel.ThrowIfCancellationRequested();
            return answer(request);
        }
    }

    private static HttpResponseMessage Reply(string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new object[] { new { text = "hm", thought = true }, new { text } } } } } }))
    };

    private static HttpResponseMessage Error(int status, string body = "{}") => new((HttpStatusCode)status) { Content = new StringContent(body) };

    private const string Good = """{"store":"REWE","date":"2026-12-24","total":3.5,"lines":[{"name":"Milch","price":1.5,"cat":"dairy"},{"name":"Brot","price":2,"cat":"bread"}]}""";

    private static async Task<ReceiptProblem> ProblemOf(Gemini gemini) =>
        (await Assert.ThrowsAsync<ReceiptException>(() => new ReceiptReader(new HttpClient(gemini)).ReadAsync("key", "AAAA"))).Problem;

    [Fact]
    public async Task Reads_a_receipt_with_the_users_key()
    {
        var gemini = new Gemini(_ => Reply(Good));
        var found = await new ReceiptReader(new HttpClient(gemini)).ReadAsync("my-key", "AAAA");
        Assert.Equal(("REWE", new DateOnly(2026, 12, 24), 3.5m), (found.Store, found.Date!.Value, found.Total!.Value));
        Assert.Equal([new Line("Milch", 1.5m, Category.Dairy), new Line("Brot", 2, Category.Bread)], found.Lines);

        var call = Assert.Single(gemini.Calls);
        Assert.Equal("my-key", call.Key);
        Assert.DoesNotContain("my-key", call.Url + call.Body);
        var parts = JsonDocument.Parse(call.Body).RootElement.GetProperty("contents")[0].GetProperty("parts");
        Assert.Equal("AAAA", parts[1].GetProperty("inline_data").GetProperty("data").GetString());
    }

    [Fact]
    public async Task Gemini_can_use_every_category()
    {
        var all = Enum.GetValues<Category>();
        var gemini = new Gemini(_ => Reply(JsonSerializer.Serialize(new { lines = all.Select(c => new { name = "x", price = 1, cat = c.ToString().ToLowerInvariant() }) })));
        Assert.Equal(all, (await new ReceiptReader(new HttpClient(gemini)).ReadAsync("key", "AAAA")).Lines.Select(l => l.Cat));

        var body = JsonDocument.Parse(Assert.Single(gemini.Calls).Body).RootElement;
        var allowed = body.GetProperty("generationConfig").GetProperty("response_schema").GetProperty("properties").GetProperty("lines").GetProperty("items").GetProperty("properties").GetProperty("cat").GetProperty("enum");
        Assert.Equal(all.Select(c => c.ToString().ToLowerInvariant()), allowed.EnumerateArray().Select(c => c.GetString()));
        var prompt = body.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString();
        Assert.All(all, c => Assert.Contains($"\"{c.ToString().ToLowerInvariant()}\" (", prompt));

        // Saved under the same names.
        var plan = new Plan { Month = new(2026, 12), Receipts = [new Receipt { Date = new(2026, 12, 1), Lines = all.Select(c => new Line("x", 1, c)).ToList() }] };
        Assert.All(all, c => Assert.Contains($"\"cat\":\"{c.ToString().ToLowerInvariant()}\"", plan.ToJson()));
        Assert.Equal(all, Plan.FromJson(plan.ToJson())!.Receipts[0].Lines.Select(l => l.Cat));
    }

    [Fact]
    public async Task Another_model_answers_when_the_first_cannot()
    {
        var gemini = new Gemini(r => r.RequestUri!.ToString().Contains("lite") ? Reply(Good) : Error(503));
        Assert.Equal(2, (await new ReceiptReader(new HttpClient(gemini)).ReadAsync("key", "AAAA")).Lines.Count);
        Assert.Equal(2, gemini.Calls.Count);
    }

    [Theory]
    [InlineData(404, ReceiptProblem.NoModel)]
    [InlineData(429, ReceiptProblem.Quota)]
    [InlineData(503, ReceiptProblem.Failed)]
    public async Task Only_the_chosen_model_is_asked(int status, ReceiptProblem expected)
    {
        var gemini = new Gemini(_ => Reply(Good));
        await new ReceiptReader(new HttpClient(gemini)).ReadAsync("key", "AAAA", "gemini-helium");
        Assert.EndsWith("/v1beta/models/gemini-helium:generateContent", Assert.Single(gemini.Calls).Url);

        gemini = new Gemini(_ => Error(status));
        Assert.Equal(expected, (await Assert.ThrowsAsync<ReceiptException>(() => new ReceiptReader(new HttpClient(gemini)).ReadAsync("key", "AAAA", "gemini-helium"))).Problem);
        Assert.Single(gemini.Calls);
    }

    [Fact]
    public async Task Only_models_that_can_read_a_photo_can_be_chosen()
    {
        // Names from Google's own list in December 2026.
        string[] good = ["gemini-helium", "gemini-4-carbon", "gemini-3.5-flash-lite", "gemini-flash-latest"];
        string[] other = ["gemini-3.8-flash-tts", "gemini-3-pro-image", "gemini-nano-banana-3", "gemini-4-live-translate", "gemini-3.5-transcribe", "gemini-omni-1.2-flash", "gemini-decision-2", "gemini-robotics-er-2-preview", "gemini-2.5-computer-use-preview-10-2025", "gemma-4", "../evil"];
        static object Model(string id, string method = "generateContent", string? name = null) => new { name = "models/" + id, displayName = name ?? "Name of " + id, supportedGenerationMethods = new[] { "countTokens", method } };
        object[] list = [.. good.Concat(other).Select(id => Model(id)), Model("gemini-embedding-2", "embedContent"), Model("gemini-a", name: "Twin"), Model("gemini-b", name: "Twin"), Model("gemini-c", name: ""), new { name = "models/gemini-d" }];
        var gemini = new Gemini(_ => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { models = list })) });

        var models = await new ReceiptReader(new HttpClient(gemini)).ModelsAsync("my-key");
        Assert.Equal([.. good.Select(id => new GeminiModel(id, "Name of " + id)), new("gemini-a", "Twin (gemini-a)"), new("gemini-b", "Twin (gemini-b)"), new("gemini-c", "gemini-c")], models);
        var call = Assert.Single(gemini.Calls);
        Assert.Equal(("https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000", "my-key"), (call.Url, call.Key));
    }

    [Theory]
    [InlineData("{}", null)]
    [InlineData("oops", ReceiptProblem.Failed)]
    [InlineData("[]", ReceiptProblem.Failed)]
    [InlineData("""{"models":[{"name":7,"supportedGenerationMethods":["generateContent"]}]}""", ReceiptProblem.Failed)]
    public async Task Odd_model_lists_do_no_harm(string reply, ReceiptProblem? expected)
    {
        var reader = new ReceiptReader(new HttpClient(new Gemini(_ => new(HttpStatusCode.OK) { Content = new StringContent(reply) })));
        if (expected is null) Assert.Empty(await reader.ModelsAsync("key"));
        else Assert.Equal(expected, (await Assert.ThrowsAsync<ReceiptException>(() => reader.ModelsAsync("key"))).Problem);
    }

    [Theory]
    [InlineData(400, """{"error":{"message":"API key not valid.","details":[{"reason":"API_KEY_INVALID"}]}}""", ReceiptProblem.BadKey, 1)]
    [InlineData(403, "{}", ReceiptProblem.BadKey, 1)]
    [InlineData(404, "{}", ReceiptProblem.NoModel, 2)]
    [InlineData(429, "{}", ReceiptProblem.Quota, 2)]
    [InlineData(500, "oops", ReceiptProblem.Failed, 2)]
    public async Task Errors_are_told_apart(int status, string body, ReceiptProblem expected, int calls)
    {
        var gemini = new Gemini(_ => Error(status, body));
        Assert.Equal(expected, await ProblemOf(gemini));
        Assert.Equal(calls, gemini.Calls.Count);
    }

    [Fact]
    public async Task No_connection_is_told_apart() => Assert.Equal(ReceiptProblem.Offline, await ProblemOf(new Gemini(_ => throw new HttpRequestException("offline"))));

    [Theory]
    [InlineData("""{"lines":[]}""", ReceiptProblem.Empty)]
    [InlineData("""{"lines":[{"name":"","price":1},{"name":"x","price":"free"},7]}""", ReceiptProblem.Empty)]
    [InlineData("sorry", ReceiptProblem.Failed)]
    [InlineData("[]", ReceiptProblem.Failed)]
    public async Task Useless_answers_are_refused(string answer, ReceiptProblem expected) => Assert.Equal(expected, await ProblemOf(new Gemini(_ => Reply(answer))));

    [Fact]
    public async Task A_withheld_answer_is_refused() =>
        Assert.Equal(ReceiptProblem.Failed, await ProblemOf(new Gemini(_ => new(HttpStatusCode.OK) { Content = new StringContent("""{"promptFeedback":{"blockReason":"SAFETY"}}""") })));

    [Fact]
    public async Task Cancelling_is_not_an_error_to_show()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ReceiptReader(new HttpClient(new Gemini(_ => Reply(Good)))).ReadAsync("key", "AAAA", cancel: cancel.Token));
    }

    [Fact]
    public void Odd_values_are_sorted_out()
    {
        var found = ReceiptReader.Tidy("""{"store":7,"date":"24.12.2026","total":"3","lines":[{"name":"A","price":1.234,"cat":"3"},{"name":"B","price":-0.25,"cat":"toString"},{"name":"C","price":1e30,"cat":"veg"},{"name":"D","price":2}]}""");
        Assert.Equal(("", null, null), (found.Store, found.Date, found.Total));
        Assert.Equal([new Line("A", 1.23m, Category.Other), new Line("B", -0.25m, Category.Other), new Line("D", 2, Category.Other)], found.Lines);
    }

    [Theory]
    [InlineData("AIzaSyA-1234567890_abcdefghijk", true)]
    [InlineData("AQ.Ab8RN6-1234567890", true)]
    [InlineData("abc", false)]
    [InlineData("two words that are long enough", false)]
    [InlineData("مفتاحمفتاحمفتاحمفتاحمفتاح", false)]
    public void Keys_are_checked_for_their_shape(string text, bool ok) => Assert.Equal(ok, ReceiptReader.LooksLikeKey(text));
}
