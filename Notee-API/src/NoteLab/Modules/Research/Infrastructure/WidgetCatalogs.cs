using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace NoteLab.Infrastructure;

/// <summary>Catálogo fora do ar ou lento: o item fica "não conferido" (não é removido).</summary>
public sealed class CatalogUnavailableException(string message) : Exception(message);

public sealed record BookMatch(string Title, string? Author, int? Year, string Url, string? CoverUrl);

public sealed record EntityMatch(string Id, string Label, string Url, int? Born, int? Died, int? Start, int? End, double? Lat, double? Lon);

/// <summary>Base dos catálogos do widget: timeout curto, User-Agent genérico, erro sem eco da consulta.</summary>
public abstract class CatalogClient(HttpClient http)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    protected async Task<JsonNode?> GetJsonAsync(string url, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("NoteeApp", "1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new CatalogUnavailableException($"Catálogo respondeu {(int)response.StatusCode}.");
            }

            return JsonNode.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CatalogUnavailableException("Catálogo demorou demais.");
        }
        catch (HttpRequestException)
        {
            throw new CatalogUnavailableException("Catálogo indisponível.");
        }
        catch (System.Text.Json.JsonException)
        {
            throw new CatalogUnavailableException("Catálogo devolveu resposta inválida.");
        }
    }

    protected static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    /// <summary>Comparação frouxa de nomes/títulos: sem acento, caixa e pontuação; um contém o outro.</summary>
    public static bool SimilarText(string? a, string? b)
    {
        string x = Fold(a);
        string y = Fold(b);
        return x.Length > 0 && y.Length > 0 && (x.Contains(y, StringComparison.Ordinal) || y.Contains(x, StringComparison.Ordinal));
    }

    public static string Fold(string? value)
    {
        string normalized = (value ?? "").Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        return string.Join(' ', new string(chars.ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

/// <summary>Open Library (ADR-048): <c>/search.json?title=&amp;author=</c>. Recebe só título e autor, nunca o texto da nota.</summary>
public sealed class OpenLibraryLookup(HttpClient http, IConfiguration config) : CatalogClient(http)
{
    private string BaseUrl => (config["Widgets:OpenLibraryUrl"] is { Length: > 0 } url ? url : "https://openlibrary.org").TrimEnd('/');
    private string CoversUrl => (config["Widgets:OpenLibraryCoversUrl"] is { Length: > 0 } url ? url : "https://covers.openlibrary.org").TrimEnd('/');

    /// <summary>Primeiro resultado com título parecido; null se não houver.</summary>
    public async Task<BookMatch?> FindBookAsync(string title, string? author, CancellationToken ct)
    {
        string url = $"{BaseUrl}/search.json?title={Uri.EscapeDataString(title)}" +
                     (string.IsNullOrWhiteSpace(author) ? "" : $"&author={Uri.EscapeDataString(author)}") +
                     "&limit=3&fields=key,title,author_name,first_publish_year,cover_i";
        return Parse(await GetJsonAsync(url, ct), title, CoversUrl, BaseUrl);
    }

    public static BookMatch? Parse(JsonNode? json, string title, string coversUrl = "https://covers.openlibrary.org", string baseUrl = "https://openlibrary.org")
    {
        foreach (JsonNode? doc in json?["docs"]?.AsArray() ?? [])
        {
            string? found = Str(doc?["title"]);
            string? key = Str(doc?["key"]);
            if (found is null || key is null || !key.StartsWith("/works/", StringComparison.Ordinal) || !SimilarText(found, title))
            {
                continue;
            }

            string? author = (doc!["author_name"] as JsonArray)?.Select(Str).FirstOrDefault(a => a is { Length: > 0 });
            int? year = doc["first_publish_year"] is JsonValue y && y.TryGetValue(out int v) ? v : null;
            string? cover = doc["cover_i"] is JsonValue c && c.TryGetValue(out long id) && id > 0 ? $"{coversUrl}/b/id/{id}-M.jpg" : null;
            return new BookMatch(found, author, year, baseUrl + key, cover);
        }

        return null;
    }
}

/// <summary>
/// Wikidata (ADR-048): <c>wbsearchentities</c> + <c>wbgetentities</c>. Confere nascimento/morte (P569/P570),
/// coordenadas (P625) e datas de eventos (P585 ponto no tempo, P580/P582 início/fim). Recebe só o nome.
/// </summary>
public sealed class WikidataLookup(HttpClient http, IConfiguration config) : CatalogClient(http)
{
    private string ApiUrl => config["Widgets:WikidataApiUrl"] is { Length: > 0 } url ? url : "https://www.wikidata.org/w/api.php";

    public async Task<EntityMatch?> FindAsync(string name, CancellationToken ct)
    {
        JsonNode? search = await GetJsonAsync(
            $"{ApiUrl}?action=wbsearchentities&search={Uri.EscapeDataString(name)}&language=pt&uselang=pt&type=item&limit=3&format=json", ct);
        string? id = (search?["search"] as JsonArray)?
            .Where(r => SimilarText(Str(r?["label"]), name) || SimilarText(Str(r?["match"]?["text"]), name))
            .Select(r => Str(r?["id"])).FirstOrDefault(i => i is { Length: > 1 } && i[0] == 'Q');
        if (id is null)
        {
            return null;
        }

        JsonNode? entities = await GetJsonAsync($"{ApiUrl}?action=wbgetentities&ids={id}&props=claims|labels&languages=pt|en&format=json", ct);
        return ParseEntity(entities, id);
    }

    public static EntityMatch? ParseEntity(JsonNode? json, string id)
    {
        JsonNode? entity = json?["entities"]?[id];
        if (entity is null)
        {
            return null;
        }

        string label = Str(entity["labels"]?["pt"]?["value"]) ?? Str(entity["labels"]?["en"]?["value"]) ?? id;
        JsonNode? claims = entity["claims"];
        JsonNode? coord = Value(claims, "P625");
        double? lat = coord?["latitude"] is JsonValue la && la.TryGetValue(out double a) ? a : null;
        double? lon = coord?["longitude"] is JsonValue lo && lo.TryGetValue(out double o) ? o : null;
        return new EntityMatch(id, label, $"https://www.wikidata.org/wiki/{id}",
            Year(claims, "P569"), Year(claims, "P570"), Year(claims, "P585") ?? Year(claims, "P580"), Year(claims, "P582"), lat, lon);
    }

    private static JsonNode? Value(JsonNode? claims, string property) =>
        (claims?[property] as JsonArray)?.FirstOrDefault()?["mainsnak"]?["datavalue"]?["value"];

    /// <summary>Ano de um valor de tempo do Wikidata (ex.: "+1879-03-14T00:00:00Z", "-0044-03-15T00:00:00Z").</summary>
    public static int? Year(JsonNode? claims, string property) => ParseYear(Str(Value(claims, property)?["time"]));

    public static int? ParseYear(string? time)
    {
        if (string.IsNullOrEmpty(time) || time.Length < 2)
        {
            return null;
        }

        int dash = time.IndexOf('-', 1);
        string digits = dash > 0 ? time[1..dash] : time[1..];
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int year)
            ? (time[0] == '-' ? -year : year)
            : null;
    }
}
