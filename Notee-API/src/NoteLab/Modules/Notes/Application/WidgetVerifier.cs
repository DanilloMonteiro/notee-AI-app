using NoteLab.Infrastructure;

namespace NoteLab.Application;

/// <summary>
/// Conferência dos itens do widget (ADR-048):
/// livros no Open Library; pessoas, lugares e eventos da linha do tempo no Wikidata.
/// Livros e pessoas não encontrados saem; o resto fica "não conferido". Catálogo fora do ar não remove nada.
/// Para os catálogos vão só nomes e títulos devolvidos pela IA, nunca o texto da nota.
/// Desligável com <c>Widgets:Verify=false</c> (tudo fica "não conferido").
/// </summary>
public sealed class WidgetVerifier(OpenLibraryLookup books, WikidataLookup wikidata, IConfiguration config, ILogger<WidgetVerifier> logger)
{
    private const int MaxParallel = 3;

    public bool Enabled => config.GetValue<bool?>("Widgets:Verify") ?? true;

    public async Task<WidgetDraft> VerifyAsync(WidgetDraft draft, CancellationToken ct)
    {
        if (draft.IsNone || !Enabled || draft.Kind is "concepts" or "formulas")
        {
            return draft;
        }

        using var gate = new SemaphoreSlim(MaxParallel);
        WidgetItem?[] checkedItems = await Task.WhenAll(draft.Items.Select(async item =>
        {
            await gate.WaitAsync(ct);
            try
            {
                return await VerifyItemAsync(draft.Kind, item, ct);
            }
            finally
            {
                gate.Release();
            }
        }));

        List<WidgetItem> kept = checkedItems.OfType<WidgetItem>().ToList();
        if (draft.Kind == "timeline")
        {
            kept = kept.OrderBy(i => i.Year).ToList();
        }

        return kept.Count < NoteWidgetAi.MinItems ? WidgetDraft.None : draft with { Items = kept };
    }

    /// <summary>Item conferido/corrigido, o mesmo item sem selo (não achado ou catálogo fora) ou null (removido).</summary>
    private async Task<WidgetItem?> VerifyItemAsync(string kind, WidgetItem item, CancellationToken ct)
    {
        try
        {
            switch (kind)
            {
                case "books":
                {
                    BookMatch? match = await books.FindBookAsync(item.Title!, item.Author, ct);
                    return match is null ? null : item with
                    {
                        Title = match.Title,
                        Author = match.Author ?? item.Author,
                        Year = match.Year ?? item.Year,
                        Verified = true,
                        VerifiedBy = "openlibrary",
                        Url = match.Url,
                        CoverUrl = match.CoverUrl,
                    };
                }
                case "people":
                {
                    EntityMatch? match = await wikidata.FindAsync(item.Name!, ct);
                    if (match is null || (match.Born is null && match.Died is null))
                    {
                        return null; // não achado, ou o que achou não é pessoa (sem nascimento/morte)
                    }

                    return item with { Born = match.Born ?? item.Born, Died = match.Died ?? item.Died, Verified = true, VerifiedBy = "wikidata", Url = match.Url };
                }
                case "places":
                {
                    EntityMatch? match = await wikidata.FindAsync(item.Name!, ct);
                    return match?.Lat is null || match.Lon is null
                        ? item
                        : item with { Lat = match.Lat, Lon = match.Lon, Verified = true, VerifiedBy = "wikidata", Url = match.Url };
                }
                case "timeline":
                {
                    EntityMatch? match = await wikidata.FindAsync(item.Label!, ct);
                    if (match?.Start is not { } start)
                    {
                        return item;
                    }

                    return item with
                    {
                        Year = start,
                        EndYear = match.End is { } end && end > start ? end : null,
                        Verified = true,
                        VerifiedBy = "wikidata",
                        Url = match.Url,
                    };
                }
                default:
                    return item;
            }
        }
        catch (CatalogUnavailableException ex)
        {
            logger.LogInformation("Conferência do widget indisponível ({Kind}): {Reason}", kind, ex.Message);
            return item;
        }
    }
}
