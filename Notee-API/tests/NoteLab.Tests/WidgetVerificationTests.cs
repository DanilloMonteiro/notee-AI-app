using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NoteLab.Application;
using NoteLab.Infrastructure;

namespace NoteLab.Tests;

/// <summary>Conferência do widget (ADR-048) com Open Library e Wikidata simulados: nenhuma chamada real.</summary>
public class WidgetVerificationTests
{
    private const string OpenLibraryHit = """
        {"docs":[{"key":"/works/OL1W","title":"Dom Casmurro","author_name":["Machado de Assis"],"first_publish_year":1899,"cover_i":123}]}
        """;

    private static string WikiSearch(string id, string label) => $$$"""{"search":[{"id":"{{{id}}}","label":"{{{label}}}"}]}""";

    private static string WikiEntity(string id, string claims) =>
        "{\"entities\":{\"" + id + "\":{\"labels\":{\"pt\":{\"value\":\"x\"}},\"claims\":{" + claims + "}}}}";

    private static string Time(string prop, string time) =>
        "\"" + prop + "\":[{\"mainsnak\":{\"datavalue\":{\"value\":{\"time\":\"" + time + "\"}}}}]";

    private static WidgetVerifier Verifier(Func<HttpRequestMessage, (HttpStatusCode, string)> respond, bool enabled = true)
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Widgets:Verify"] = enabled ? "true" : "false",
        }).Build();
        var http = new HttpClient(new StubHandler(respond));
        return new WidgetVerifier(new OpenLibraryLookup(http, config), new WikidataLookup(http, config), config, NullLogger<WidgetVerifier>.Instance);
    }

    [Fact]
    public async Task Books_found_are_verified_with_catalog_data_and_missing_are_removed()
    {
        var calls = new List<string>();
        WidgetVerifier verifier = Verifier(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            calls.Add(url);
            return url.Contains("Dom%20Casmurro") ? (HttpStatusCode.OK, OpenLibraryHit) : (HttpStatusCode.OK, """{"docs":[]}""");
        });
        var draft = new WidgetDraft("books", "Livros", [
            new WidgetItem { Title = "Dom Casmurro", Author = "Machado", Year = 1900 },
            new WidgetItem { Title = "Livro Inventado", Author = "Ninguém" },
            new WidgetItem { Title = "Dom Casmurro", Author = "Machado" },
        ]);

        WidgetDraft result = await verifier.VerifyAsync(draft, CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        WidgetItem book = result.Items[0];
        Assert.True(book.Verified);
        Assert.Equal("openlibrary", book.VerifiedBy);
        Assert.Equal(1899, book.Year); // ano corrigido pelo catálogo
        Assert.Equal("https://openlibrary.org/works/OL1W", book.Url);
        Assert.Equal("https://covers.openlibrary.org/b/id/123-M.jpg", book.CoverUrl);
        Assert.All(calls, c => Assert.DoesNotContain("NOTA", c)); // só título/autor vão ao catálogo
    }

    [Fact]
    public async Task Too_few_items_after_verification_becomes_none()
    {
        WidgetVerifier verifier = Verifier(_ => (HttpStatusCode.OK, """{"docs":[]}"""));
        var draft = new WidgetDraft("books", "Livros", [new WidgetItem { Title = "A" }, new WidgetItem { Title = "B" }]);
        Assert.True((await verifier.VerifyAsync(draft, CancellationToken.None)).IsNone);
    }

    [Fact]
    public async Task People_dates_are_corrected_from_wikidata_and_unknown_removed()
    {
        WidgetVerifier verifier = Verifier(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            if (url.Contains("wbsearchentities"))
            {
                return url.Contains("Einstein") ? (HttpStatusCode.OK, WikiSearch("Q937", "Albert Einstein")) : (HttpStatusCode.OK, """{"search":[]}""");
            }

            return (HttpStatusCode.OK, WikiEntity("Q937", Time("P569", "+1879-03-14T00:00:00Z") + "," + Time("P570", "+1955-04-18T00:00:00Z")));
        });
        var draft = new WidgetDraft("people", "Pessoas", [
            new WidgetItem { Name = "Albert Einstein", Born = 1880, Role = "Físico" },
            new WidgetItem { Name = "Pessoa Inexistente" },
            new WidgetItem { Name = "Einstein" },
        ]);

        WidgetDraft result = await verifier.VerifyAsync(draft, CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1879, result.Items[0].Born);
        Assert.Equal(1955, result.Items[0].Died);
        Assert.Equal("https://www.wikidata.org/wiki/Q937", result.Items[0].Url);
    }

    [Fact]
    public async Task Catalog_down_keeps_items_unverified()
    {
        WidgetVerifier verifier = Verifier(_ => (HttpStatusCode.ServiceUnavailable, ""));
        var draft = new WidgetDraft("people", "Pessoas", [new WidgetItem { Name = "A" }, new WidgetItem { Name = "B" }]);

        WidgetDraft result = await verifier.VerifyAsync(draft, CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, i => Assert.False(i.Verified));
    }

    [Fact]
    public async Task Timeline_event_year_is_corrected_and_unknown_kept()
    {
        WidgetVerifier verifier = Verifier(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            if (url.Contains("wbsearchentities"))
            {
                return url.Contains("Revolu") ? (HttpStatusCode.OK, WikiSearch("Q6534", "Revolução Francesa")) : (HttpStatusCode.OK, """{"search":[]}""");
            }

            return (HttpStatusCode.OK, WikiEntity("Q6534", Time("P580", "+1789-05-05T00:00:00Z") + "," + Time("P582", "+1799-11-09T00:00:00Z")));
        });
        var draft = new WidgetDraft("timeline", "Linha", [
            new WidgetItem { Year = 1790, Label = "Revolução Francesa" },
            new WidgetItem { Year = 1700, Label = "Algo local" },
        ]);

        WidgetDraft result = await verifier.VerifyAsync(draft, CancellationToken.None);

        Assert.Equal(1700, result.Items[0].Year);
        Assert.False(result.Items[0].Verified);
        Assert.Equal(1789, result.Items[1].Year);
        Assert.Equal(1799, result.Items[1].EndYear);
        Assert.True(result.Items[1].Verified);
    }

    [Fact]
    public async Task Disabled_or_uncatalogued_kinds_are_not_sent()
    {
        int calls = 0;
        WidgetVerifier off = Verifier(_ => { calls++; return (HttpStatusCode.OK, "{}"); }, enabled: false);
        var books = new WidgetDraft("books", "L", [new WidgetItem { Title = "A" }, new WidgetItem { Title = "B" }]);
        Assert.Same(books, await off.VerifyAsync(books, CancellationToken.None));

        WidgetVerifier on = Verifier(_ => { calls++; return (HttpStatusCode.OK, "{}"); });
        var concepts = new WidgetDraft("concepts", "C", [new WidgetItem { Term = "a", Definition = "b" }, new WidgetItem { Term = "c", Definition = "d" }]);
        Assert.Same(concepts, await on.VerifyAsync(concepts, CancellationToken.None));
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("+1879-03-14T00:00:00Z", 1879)]
    [InlineData("-0044-03-15T00:00:00Z", -44)]
    [InlineData("+2001-00-00T00:00:00Z", 2001)]
    [InlineData("lixo", null)]
    public void Wikidata_year_parsing(string time, int? expected) =>
        Assert.Equal(expected, WikidataLookup.ParseYear(time));

    [Fact]
    public void Similar_text_ignores_accents_and_case() =>
        Assert.True(CatalogClient.SimilarText("REVOLUÇÃO francesa", "Revolucao Francesa (1789)"));

    private sealed class StubHandler(Func<HttpRequestMessage, (HttpStatusCode, string)> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            (HttpStatusCode status, string body) = respond(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
