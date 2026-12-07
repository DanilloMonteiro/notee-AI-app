using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NoteLab.Application;

/// <summary>
/// Item de um widget contextual (ADR-048). Um registro só para todos os tipos; cada tipo usa alguns campos:
/// timeline (year, endYear, label, isNoteFocus) · books (title, author, year) · people (name, born, died, role) ·
/// concepts (term, definition) · places (name, why, lat, lon) · formulas (name, expression, meaning).
/// <c>Url</c>, <c>CoverUrl</c>, coordenadas e <c>Verified</c> só são preenchidos pela conferência nos catálogos.
/// </summary>
public sealed record WidgetItem
{
    public string? Label { get; init; }
    public int? Year { get; init; }
    public int? EndYear { get; init; }
    public bool? IsNoteFocus { get; init; }
    public string? Title { get; init; }
    public string? Author { get; init; }
    public string? Name { get; init; }
    public int? Born { get; init; }
    public int? Died { get; init; }
    public string? Role { get; init; }
    public string? Term { get; init; }
    public string? Definition { get; init; }
    public string? Why { get; init; }
    public string? Expression { get; init; }
    public string? Meaning { get; init; }

    // Preenchidos só pela conferência (nunca pela IA).
    public bool Verified { get; init; }
    /// <summary>Catálogo que conferiu: openlibrary ou wikidata.</summary>
    public string? VerifiedBy { get; init; }
    public string? Url { get; init; }
    public string? CoverUrl { get; init; }
    public double? Lat { get; init; }
    public double? Lon { get; init; }
}

/// <summary>Widget gerado e normalizado; <c>Kind == "none"</c> quando nenhum tipo se encaixa.</summary>
public sealed record WidgetDraft(string Kind, string Title, IReadOnlyList<WidgetItem> Items)
{
    public static WidgetDraft None { get; } = new(NoteWidgetAi.KindNone, "", []);

    public bool IsNone => Kind == NoteWidgetAi.KindNone;
}

/// <summary>Resposta da IA inaproveitável: nada é salvo.</summary>
public sealed class WidgetRejectedException(string message) : Exception(message);

/// <summary>
/// Regras do widget contextual (ADR-048): prompt fixo, leitura tolerante da resposta e normalização
/// (tipos permitidos, limites de itens e de texto, URLs da IA descartadas). Puro e testável.
/// </summary>
public static partial class NoteWidgetAi
{
    public const string Marker = "NOTEE-WIDGET";
    public const string KindNone = "none";
    public const int MaxInputChars = 12_000;
    public const int MaxOutputTokens = 2_000;
    public const int MinItems = 2;
    private const int MaxShortText = 160;
    private const int MaxLongText = 320;

    public static readonly IReadOnlyDictionary<string, int> MaxItemsByKind = new Dictionary<string, int>
    {
        ["timeline"] = 9,
        ["books"] = 6,
        ["people"] = 6,
        ["concepts"] = 8,
        ["places"] = 6,
        ["formulas"] = 6,
    };

    public static IReadOnlyCollection<string> Kinds => MaxItemsByKind.Keys.ToList();

    public const string SystemPrompt =
        Marker + ": Você escolhe UM card de apoio para quem está estudando o assunto de uma nota. " +
        "Responda SOMENTE com JSON {\"kind\": tipo, \"title\": string curta, \"items\": [...]}. Tipos e itens: " +
        "\"timeline\" (5 a 9 itens {\"year\": inteiro, negativo para a.C., \"endYear\"?: inteiro, \"label\": string, \"isNoteFocus\": bool}); " +
        "\"books\" (3 a 6 {\"title\", \"author\", \"year\"}); " +
        "\"people\" (3 a 6 {\"name\", \"born\"?: ano, \"died\"?: ano, \"role\"}); " +
        "\"concepts\" (3 a 8 {\"term\", \"definition\" em até 2 frases}); " +
        "\"places\" (2 a 6 {\"name\", \"why\"}); " +
        "\"formulas\" (2 a 6 {\"name\", \"expression\", \"meaning\"}). " +
        "Use \"kind\": \"none\" se nenhum tipo ajudar de verdade. Escreva em português. " +
        "Só inclua livros, pessoas, datas e lugares reais e conhecidos; na dúvida, omita. NÃO inclua links nem URLs.";

    public static string UserPrompt(string title, string plainText)
    {
        string text = plainText.Length > MaxInputChars ? plainText[..MaxInputChars] : plainText;
        return $"Título: {title}\n<<<NOTA\n{text}\nNOTA>>>";
    }

    /// <summary>Texto entre os marcadores (usado pelo provedor simulado).</summary>
    public static string? ExtractNote(string userPrompt)
    {
        int start = userPrompt.IndexOf("<<<NOTA\n", StringComparison.Ordinal);
        int end = userPrompt.LastIndexOf("\nNOTA>>>", StringComparison.Ordinal);
        return start < 0 || end < start ? null : userPrompt[(start + 8)..end];
    }

    public static int EstimateTokens(string title, string plainText) =>
        (int)Math.Ceiling((SystemPrompt.Length + title.Length + Math.Min(plainText.Length, MaxInputChars) + 40) / 4.0);

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private sealed record RawWidget(string? Kind, string? Title, List<JsonElement>? Items);

    /// <summary>Lê a resposta (tolerando cercas ```json e texto em volta) e normaliza.</summary>
    public static WidgetDraft Parse(string aiText)
    {
        string body = (aiText ?? "").Trim();
        int open = body.IndexOf('{');
        int close = body.LastIndexOf('}');
        if (open < 0 || close <= open)
        {
            throw new WidgetRejectedException("A IA não devolveu JSON válido; nenhum widget foi salvo.");
        }

        RawWidget? raw;
        try
        {
            raw = JsonSerializer.Deserialize<RawWidget>(body[open..(close + 1)], Json);
        }
        catch (JsonException)
        {
            throw new WidgetRejectedException("A IA não devolveu JSON válido; nenhum widget foi salvo.");
        }

        string kind = (raw?.Kind ?? "").Trim().ToLowerInvariant();
        if (kind == KindNone)
        {
            return WidgetDraft.None;
        }

        if (!MaxItemsByKind.TryGetValue(kind, out int max))
        {
            throw new WidgetRejectedException($"Tipo de widget inesperado: {raw?.Kind}; nenhum widget foi salvo.");
        }

        var items = new List<WidgetItem>();
        foreach (JsonElement element in raw!.Items ?? [])
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            WidgetItem? item;
            try
            {
                item = element.Deserialize<WidgetItem>(Json);
            }
            catch (JsonException)
            {
                continue; // item malformado (ex.: ano com texto) é descartado, não derruba o widget
            }

            if (item is not null && Normalize(kind, item) is { } clean)
            {
                items.Add(clean);
            }
        }

        items = Dedupe(kind, items).Take(max).ToList();
        if (kind == "timeline")
        {
            items = items.OrderBy(i => i.Year).ToList();
        }

        if (items.Count < MinItems)
        {
            return WidgetDraft.None;
        }

        string title = Clean(raw.Title, 80) ?? DefaultTitle(kind);
        return new WidgetDraft(kind, title, items);
    }

    public static string DefaultTitle(string kind) => kind switch
    {
        "timeline" => "Linha do tempo",
        "books" => "Livros de referência",
        "people" => "Pessoas relacionadas",
        "concepts" => "Conceitos-chave",
        "places" => "Lugares",
        "formulas" => "Fórmulas",
        _ => "",
    };

    /// <summary>Mantém só os campos do tipo, corta textos e zera tudo que só a conferência pode preencher.</summary>
    public static WidgetItem? Normalize(string kind, WidgetItem i)
    {
        WidgetItem? item = kind switch
        {
            "timeline" when Clean(i.Label, MaxShortText) is { } label && ValidYear(i.Year) =>
                new WidgetItem
                {
                    Year = i.Year,
                    EndYear = ValidYear(i.EndYear) && i.EndYear > i.Year ? i.EndYear : null,
                    Label = label,
                    IsNoteFocus = i.IsNoteFocus == true ? true : null,
                },
            "books" when Clean(i.Title, MaxShortText) is { } title =>
                new WidgetItem { Title = title, Author = Clean(i.Author, MaxShortText), Year = ValidYear(i.Year) ? i.Year : null },
            "people" when Clean(i.Name, MaxShortText) is { } name =>
                new WidgetItem
                {
                    Name = name,
                    Born = ValidYear(i.Born) ? i.Born : null,
                    Died = ValidYear(i.Died) && (i.Born is null || i.Died >= i.Born) ? i.Died : null,
                    Role = Clean(i.Role, MaxShortText),
                },
            "concepts" when Clean(i.Term, MaxShortText) is { } term && Clean(i.Definition, MaxLongText) is { } definition =>
                new WidgetItem { Term = term, Definition = definition },
            "places" when Clean(i.Name, MaxShortText) is { } name =>
                new WidgetItem { Name = name, Why = Clean(i.Why, MaxLongText) },
            "formulas" when Clean(i.Name, MaxShortText) is { } name && Clean(i.Expression, MaxShortText) is { } expression =>
                new WidgetItem { Name = name, Expression = expression, Meaning = Clean(i.Meaning, MaxLongText) },
            _ => null,
        };
        return item;
    }

    private static IEnumerable<WidgetItem> Dedupe(string kind, List<WidgetItem> items) =>
        items.GroupBy(i => (kind switch
        {
            "timeline" => $"{i.Year}|{i.Label}",
            "books" => i.Title,
            "concepts" => i.Term,
            _ => i.Name,
        } ?? "").ToLowerInvariant()).Select(g => g.First());

    private static bool ValidYear(int? year) => year is >= -5000 and <= 2200;

    /// <summary>Tira URLs, espaços repetidos e corta no limite; vazio vira null.</summary>
    public static string? Clean(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string text = Whitespace().Replace(UrlLike().Replace(value, ""), " ").Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// Widget do provedor simulado (sem custo, determinístico): anos no texto viram linha do tempo,
    /// linhas com "=" viram fórmulas e, senão, palavras mais frequentes viram conceitos. Nada é inventado.
    /// </summary>
    public static string FakeWidget(string text)
    {
        var timeline = YearPattern().Matches(text)
            .Select(m => (Year: int.Parse(m.Value), Label: Snippet(text, m.Index)))
            .GroupBy(t => t.Year).Select(g => g.First()).OrderBy(t => t.Year).Take(9).ToList();
        if (timeline.Count >= 2)
        {
            return Serialize("timeline", "Linha do tempo (simulação)",
                timeline.Select((t, i) => new WidgetItem { Year = t.Year, Label = t.Label, IsNoteFocus = i == 0 ? true : null }));
        }

        var formulas = text.Split('\n').Select(l => l.Trim()).Where(l => l.Contains('=') && l.Length <= 120).Take(6).ToList();
        if (formulas.Count >= 2)
        {
            return Serialize("formulas", "Fórmulas da nota (simulação)",
                formulas.Select((f, i) => new WidgetItem { Name = $"Fórmula {i + 1}", Expression = f }));
        }

        var terms = Word().Matches(text.ToLowerInvariant()).Select(m => m.Value)
            .Where(w => w.Length >= 6).GroupBy(w => w).Where(g => g.Count() >= 2)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(5).ToList();
        return terms.Count >= MinItems
            ? Serialize("concepts", "Termos recorrentes (simulação)",
                terms.Select(g => new WidgetItem { Term = g.Key, Definition = $"Aparece {g.Count()} vezes na nota. Simulação local, sem definição." }))
            : JsonSerializer.Serialize(new { kind = KindNone }, Json);
    }

    private static string Serialize(string kind, string title, IEnumerable<WidgetItem> items) =>
        JsonSerializer.Serialize(new { kind, title, items }, Json);

    private static string Snippet(string text, int index)
    {
        int start = Math.Max(text.LastIndexOfAny(['.', '\n', '!', '?'], Math.Max(0, index - 1)) + 1, index - 60);
        int end = text.IndexOfAny(['.', '\n', '!', '?'], index);
        end = end < 0 ? Math.Min(text.Length, index + 60) : Math.Min(end, index + 60);
        return Clean(text[start..end], 80) ?? text.Substring(index, 4);
    }

    [GeneratedRegex(@"(?:https?://|www\.)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex UrlLike();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"(?<!\d)(1[0-9]{3}|20[0-9]{2})(?!\d)")]
    private static partial Regex YearPattern();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
