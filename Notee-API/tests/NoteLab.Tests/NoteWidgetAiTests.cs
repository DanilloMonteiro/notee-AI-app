using System.Text.Json;
using NoteLab.Application;
using NoteLab.Domain;

namespace NoteLab.Tests;

/// <summary>Widget contextual (ADR-048): leitura e normalização da resposta da IA e regras do domínio.</summary>
public class NoteWidgetAiTests
{
    private static string Json(object value) => JsonSerializer.Serialize(value, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

    [Fact]
    public void Parse_accepts_timeline_sorted_and_tolerates_fences()
    {
        string ai = "```json\n" + Json(new
        {
            kind = "Timeline",
            title = "Brasil Império",
            items = new object[]
            {
                new { year = 1889, label = "Proclamação da República" },
                new { year = 1822, label = "Independência", isNoteFocus = true },
                new { year = 1888, label = "Lei Áurea" },
            },
        }) + "\n```";

        WidgetDraft draft = NoteWidgetAi.Parse(ai);

        Assert.Equal("timeline", draft.Kind);
        Assert.Equal("Brasil Império", draft.Title);
        Assert.Equal([1822, 1888, 1889], draft.Items.Select(i => i.Year!.Value));
        Assert.True(draft.Items[0].IsNoteFocus);
        Assert.All(draft.Items, i => Assert.False(i.Verified));
    }

    [Fact]
    public void Parse_drops_urls_and_verification_fields_from_ai()
    {
        string ai = Json(new
        {
            kind = "books",
            title = "Livros",
            items = new object[]
            {
                new { title = "Dom Casmurro https://falso.example/livro", author = "Machado de Assis", year = 1899, url = "https://falso.example", verified = true, coverUrl = "https://x" },
                new { title = "O Cortiço", author = "Aluísio Azevedo", year = 1890 },
            },
        });

        WidgetDraft draft = NoteWidgetAi.Parse(ai);

        Assert.Equal("Dom Casmurro", draft.Items[0].Title);
        Assert.All(draft.Items, i =>
        {
            Assert.Null(i.Url);
            Assert.Null(i.CoverUrl);
            Assert.False(i.Verified);
        });
    }

    [Fact]
    public void Parse_caps_items_and_removes_invalid_and_duplicates()
    {
        var items = Enumerable.Range(0, 15).Select(i => (object)new { term = $"Termo {i}", definition = "Definição." }).ToList();
        items.Add(new { term = "Termo 0", definition = "Duplicado." });
        items.Add(new { term = "Sem definição" });

        WidgetDraft draft = NoteWidgetAi.Parse(Json(new { kind = "concepts", items }));

        Assert.Equal(NoteWidgetAi.MaxItemsByKind["concepts"], draft.Items.Count);
        Assert.Equal("Conceitos-chave", draft.Title);
        Assert.Single(draft.Items, i => i.Term == "Termo 0");
    }

    [Fact]
    public void Parse_returns_none_for_none_or_too_few_items()
    {
        Assert.True(NoteWidgetAi.Parse("{\"kind\":\"none\"}").IsNone);
        Assert.True(NoteWidgetAi.Parse(Json(new { kind = "people", items = new[] { new { name = "Só uma pessoa" } } })).IsNone);
    }

    [Theory]
    [InlineData("sem json")]
    [InlineData("{\"kind\": \"receitas\", \"items\": []}")]
    [InlineData("{ quebrado ")]
    public void Parse_rejects_invalid_responses(string ai) =>
        Assert.Throws<WidgetRejectedException>(() => NoteWidgetAi.Parse(ai));

    [Fact]
    public void Parse_ignores_malformed_item_without_failing_widget()
    {
        string ai = "{\"kind\":\"timeline\",\"items\":[{\"year\":\"talvez\",\"label\":\"x\"},{\"year\":1500,\"label\":\"Chegada\"},{\"year\":1530,\"label\":\"Expedição\"}]}";
        WidgetDraft draft = NoteWidgetAi.Parse(ai);
        Assert.Equal(2, draft.Items.Count);
    }

    [Fact]
    public void Clean_truncates_and_strips_urls()
    {
        Assert.Null(NoteWidgetAi.Clean("   https://so-link.example  ", 50));
        Assert.Equal("abc…", NoteWidgetAi.Clean("abcdefgh", 4));
    }

    [Fact]
    public void Prompt_truncates_note_text()
    {
        string prompt = NoteWidgetAi.UserPrompt("T", new string('a', 20_000));
        Assert.Equal(NoteWidgetAi.MaxInputChars, NoteWidgetAi.ExtractNote(prompt)!.Length);
    }

    [Fact]
    public void Fake_builds_timeline_from_years_in_text_and_parses()
    {
        string text = "A guerra começou em 1914. O armistício veio em 1918. Em 1939 começou outra guerra.";
        WidgetDraft draft = NoteWidgetAi.Parse(NoteWidgetAi.FakeWidget(text));
        Assert.Equal("timeline", draft.Kind);
        Assert.Equal([1914, 1918, 1939], draft.Items.Select(i => i.Year!.Value));
    }

    [Fact]
    public void Fake_returns_none_for_short_text() =>
        Assert.True(NoteWidgetAi.Parse(NoteWidgetAi.FakeWidget("oi")).IsNone);

    [Fact]
    public void Domain_pin_and_dismiss_rules()
    {
        var widget = new NoteWidget(Guid.NewGuid(), "owner", 3, 100, "timeline", "T", "[]", "fake", 0m);
        Assert.Equal(NoteWidgetStatus.Suggested, widget.Status);
        widget.Pin();
        Assert.Equal(NoteWidgetStatus.Pinned, widget.Status);
        widget.Dismiss();
        Assert.False(widget.IsActive);
        Assert.Throws<DomainException>(widget.Pin);
    }
}
