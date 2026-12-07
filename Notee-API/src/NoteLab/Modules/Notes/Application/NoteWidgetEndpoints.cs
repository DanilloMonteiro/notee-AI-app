using System.Diagnostics.Metrics;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NoteLab.Domain;
using NoteLab.Infrastructure;

namespace NoteLab.Application;

public sealed record GenerateWidgetRequest(bool Confirm = false, bool Replace = false);

public sealed record NoteWidgetResponse(
    Guid Id,
    Guid NoteId,
    string Kind,
    string Title,
    IReadOnlyList<WidgetItem> Items,
    string Status,
    string Provider,
    decimal? CostUsd,
    long NoteVersion,
    bool Stale,
    DateTimeOffset CreatedAt);

/// <summary>Resultado da geração: widget salvo, "nenhum tipo se encaixa" ou problema HTTP.</summary>
public sealed record WidgetGeneration(NoteWidget? Widget, IResult? Problem, string Provider, int? InputTokens, int? OutputTokens, decimal? CostUsd);

/// <summary>
/// Gera, confere e salva o widget de uma nota (ADR-048). Usado pelo botão "Sugerir widget" e pelo modo automático.
/// Usa o texto salvo da nota (não o do cliente), para o widget ficar amarrado à versão.
/// </summary>
public sealed class NoteWidgetService(NoteDbContext db, AiProviderSelector selector, WidgetVerifier verifier, IConfiguration config,
    ILogger<NoteWidgetService> logger)
{
    private static readonly Meter Meter = new("Notee.Ai");
    private static readonly Counter<long> Runs = Meter.CreateCounter<long>("notee.ai.widget", description: "Gerações de widget contextual");
    private static readonly Counter<long> Tokens = Meter.CreateCounter<long>("notee.ai.widget.tokens", description: "Tokens usados no widget contextual");

    public static string NoteText(Note note) => note.PlainText ?? "";

    /// <param name="automatic">
    /// Modo automático: "nenhum tipo se encaixa" fica registrado (linha dispensada, kind none) para o worker
    /// não repetir a chamada a cada ciclo; só tenta de novo quando a nota mudar bastante.
    /// </param>
    public async Task<WidgetGeneration> GenerateAsync(Note note, UserPreferences prefs, bool replacePinned, CancellationToken ct,
        bool automatic = false)
    {
        string provider = selector.Describe(prefs);
        IAiService ai = selector.For(prefs);
        string text = NoteText(note);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        AiCompletion completion;
        try
        {
            completion = await ai.CompleteAsync(NoteWidgetAi.SystemPrompt, NoteWidgetAi.UserPrompt(note.Title.Value, text),
                NoteWidgetAi.MaxOutputTokens, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or NotSupportedException
                                       or OperationCanceledException && !ct.IsCancellationRequested)
        {
            // Sem detalhes do provedor (podem ecoar o conteúdo).
            logger.LogWarning("Falha no widget contextual ({Provider}): {Kind}", provider, ex.GetType().Name);
            Runs.Add(1, new("provider", provider), new("result", "provider_error"));
            return new(null, Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "Falha no provedor de IA",
                detail: "O provedor não respondeu. Nenhum widget foi criado."), provider, null, null, null);
        }

        Tokens.Add((completion.InputTokens ?? 0) + (completion.OutputTokens ?? 0), new KeyValuePair<string, object?>("provider", provider));
        decimal? cost = provider == "fake" ? 0m : AiPricing.Cost(config, provider, completion.InputTokens, completion.OutputTokens);

        WidgetDraft draft;
        try
        {
            draft = NoteWidgetAi.Parse(completion.Text);
        }
        catch (WidgetRejectedException rejected)
        {
            Runs.Add(1, new("provider", provider), new("result", "rejected"));
            return new(null, Results.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Resposta da IA recusada",
                detail: rejected.Message), provider, completion.InputTokens, completion.OutputTokens, cost);
        }

        draft = await verifier.VerifyAsync(draft, ct);
        if (draft.IsNone)
        {
            Runs.Add(1, new("provider", provider), new("result", "none"));
            if (automatic)
            {
                var marker = new NoteWidget(note.Id, note.OwnerId, note.Version, text.Length, NoteWidgetAi.KindNone, "", "[]", provider, cost);
                marker.Dismiss();
                db.NoteWidgets.Add(marker);
                await db.SaveChangesAsync(ct);
            }

            return new(null, null, provider, completion.InputTokens, completion.OutputTokens, cost);
        }

        List<NoteWidget> active = await db.NoteWidgets
            .Where(w => w.NoteId == note.Id && w.OwnerId == note.OwnerId && w.Status != NoteWidgetStatus.Dismissed).ToListAsync(ct);
        if (!replacePinned && active.Any(w => w.Status == NoteWidgetStatus.Pinned))
        {
            Runs.Add(1, new("provider", provider), new("result", "pinned"));
            return new(null, PinnedConflict(), provider, completion.InputTokens, completion.OutputTokens, cost);
        }

        foreach (NoteWidget old in active)
        {
            old.Dismiss();
        }

        var widget = new NoteWidget(note.Id, note.OwnerId, note.Version, text.Length, draft.Kind, draft.Title,
            JsonSerializer.Serialize(draft.Items, NoteWidgetAi.Json), provider, cost);
        db.NoteWidgets.Add(widget);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Duas gerações simultâneas: o índice único (um ativo por nota) barra a segunda.
            return new(null, Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflito",
                detail: "Outro widget foi criado para esta nota ao mesmo tempo. Recarregue."), provider, completion.InputTokens, completion.OutputTokens, cost);
        }

        Runs.Add(1, new("provider", provider), new("result", "ok"));
        return new(widget, null, provider, completion.InputTokens, completion.OutputTokens, cost);
    }

    public static IResult PinnedConflict() => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Widget fixado",
        detail: "Esta nota tem um widget fixado. Confirme a substituição para gerar outro.",
        extensions: new Dictionary<string, object?> { ["code"] = "WidgetPinned" });

    public static NoteWidgetResponse ToResponse(NoteWidget w, long currentNoteVersion) => new(
        w.Id, w.NoteId, w.Kind, w.Title,
        JsonSerializer.Deserialize<List<WidgetItem>>(w.PayloadJson, NoteWidgetAi.Json) ?? [],
        w.Status.ToString().ToLowerInvariant(), w.Provider, w.CostUsd, w.NoteVersion, w.NoteVersion < currentNoteVersion, w.CreatedAt);
}

/// <summary>Endpoints do widget contextual (ADR-048), no molde do "Organizar com IA" (ADR-037).</summary>
public static class NoteWidgetEndpoints
{
    public const string RatePolicy = "widget-ai";

    public static int MaxPerHour(IConfiguration config) => Math.Max(1, config.GetValue<int?>("Ai:WidgetMaxPerHour") ?? 10);

    public static void AddWidgetAiRateLimit(this Microsoft.AspNetCore.RateLimiting.RateLimiterOptions options, IConfiguration config)
    {
        int perHour = MaxPerHour(config);
        options.AddPolicy(RatePolicy, context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anon",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perHour, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    }

    public static void MapNoteWidgetEndpoints(this IEndpointRouteBuilder app)
    {
        var notes = app.MapGroup("/notes").RequireAuthorization().WithTags("Widgets");

        notes.MapGet("/{id:guid}/widget", async (Guid id, ClaimsPrincipal user, NoteDbContext db, CancellationToken ct) =>
        {
            string owner = Owner(user);
            Note? note = await db.Notes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id && n.OwnerId == owner, ct);
            if (note is null)
            {
                return Results.NotFound();
            }

            NoteWidget? widget = await db.NoteWidgets.AsNoTracking()
                .Where(w => w.NoteId == id && w.OwnerId == owner && w.Status != NoteWidgetStatus.Dismissed)
                .OrderByDescending(w => w.CreatedAt).FirstOrDefaultAsync(ct);
            return widget is null ? Results.NoContent() : Results.Ok(NoteWidgetService.ToResponse(widget, note.Version));
        });

        // Estimativa: provedor, consentimento e custo. Não envia nada.
        notes.MapPost("/{id:guid}/widget/estimate", async (Guid id, ClaimsPrincipal user, NoteDbContext db, AiProviderSelector selector,
            IConfiguration config, CancellationToken ct) =>
        {
            string owner = Owner(user);
            if (await CheckAsync(db, owner, id, ct) is not { } note)
            {
                return Results.NotFound();
            }

            if (Invalid(note) is { } problem)
            {
                return problem;
            }

            UserPreferences prefs = await PreferencesAsync(db, owner, ct);
            string provider = selector.Describe(prefs);
            bool external = provider != "fake";
            int input = NoteWidgetAi.EstimateTokens(note.Title.Value, NoteWidgetService.NoteText(note));
            int output = 600;
            bool hasPinned = await db.NoteWidgets.AnyAsync(w => w.NoteId == id && w.OwnerId == owner && w.Status == NoteWidgetStatus.Pinned, ct);
            return Results.Ok(new
            {
                provider,
                providerName = external ? selector.Active.Name : "Simulação local (sem custo)",
                external,
                consentGiven = prefs.AllowsExternalAi,
                externalConfigured = selector.ExternalConfigured,
                estimatedInputTokens = input,
                estimatedOutputTokens = output,
                estimatedCostUsd = external ? AiPricing.Cost(config, provider, input, output) : 0m,
                maxPerHour = MaxPerHour(config),
                hasPinned,
                truncated = NoteWidgetService.NoteText(note).Length > NoteWidgetAi.MaxInputChars,
            });
        });

        // Geração: exige confirm=true. Substitui um widget fixado só com replace=true.
        notes.MapPost("/{id:guid}/widget", async (Guid id, GenerateWidgetRequest body, ClaimsPrincipal user, NoteDbContext db,
            NoteWidgetService service, CancellationToken ct) =>
        {
            string owner = Owner(user);
            if (!body.Confirm)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Confirmação necessária",
                    detail: "Confirme o envio depois de ver o provedor e a estimativa de custo.");
            }

            if (await CheckAsync(db, owner, id, ct) is not { } note)
            {
                return Results.NotFound();
            }

            if (Invalid(note) is { } problem)
            {
                return problem;
            }

            WidgetGeneration result = await service.GenerateAsync(note, await PreferencesAsync(db, owner, ct), body.Replace, ct);
            if (result.Problem is not null)
            {
                return result.Problem;
            }

            return Results.Ok(new
            {
                kind = result.Widget?.Kind ?? NoteWidgetAi.KindNone,
                widget = result.Widget is null ? null : NoteWidgetService.ToResponse(result.Widget, note.Version),
                provider = result.Provider,
                external = result.Provider != "fake",
                inputTokens = result.InputTokens,
                outputTokens = result.OutputTokens,
                costUsd = result.CostUsd,
            });
        }).RequireRateLimiting(RatePolicy);

        var widgets = app.MapGroup("/widgets").RequireAuthorization().WithTags("Widgets");
        widgets.MapPost("/{wid:guid}/pin", (Guid wid, ClaimsPrincipal user, NoteDbContext db, CancellationToken ct) =>
            ChangeAsync(wid, Owner(user), db, w => w.Pin(), ct));
        widgets.MapPost("/{wid:guid}/dismiss", (Guid wid, ClaimsPrincipal user, NoteDbContext db, CancellationToken ct) =>
            ChangeAsync(wid, Owner(user), db, w => w.Dismiss(), ct));
    }

    private static async Task<IResult> ChangeAsync(Guid wid, string owner, NoteDbContext db, Action<NoteWidget> change, CancellationToken ct)
    {
        NoteWidget? widget = await db.NoteWidgets.SingleOrDefaultAsync(w => w.Id == wid && w.OwnerId == owner, ct);
        if (widget is null)
        {
            return Results.NotFound();
        }

        try
        {
            change(widget);
        }
        catch (DomainException ex)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Regra de negócio violada", detail: ex.Message);
        }

        await db.SaveChangesAsync(ct);
        long version = await db.Notes.Where(n => n.Id == widget.NoteId).Select(n => n.Version).SingleAsync(ct);
        return Results.Ok(NoteWidgetService.ToResponse(widget, version));
    }

    private static Task<Note?> CheckAsync(NoteDbContext db, string owner, Guid id, CancellationToken ct) =>
        db.Notes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id && n.OwnerId == owner, ct);

    private static IResult? Invalid(Note note)
    {
        if (!note.IsEditable)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Regra de negócio violada",
                detail: "Notas na lixeira não recebem widget.");
        }

        return NoteWidgetService.NoteText(note).Trim().Length < 40
            ? Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Erro de validação",
                detail: "Escreva um pouco mais na nota (e salve) para sugerir um widget.")
            : null;
    }

    private static async Task<UserPreferences> PreferencesAsync(NoteDbContext db, string owner, CancellationToken ct) =>
        await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == owner, ct) ?? UserPreferences.Default(owner);

    private static string Owner(ClaimsPrincipal user) =>
        user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? throw new UnauthorizedAccessException();
}
