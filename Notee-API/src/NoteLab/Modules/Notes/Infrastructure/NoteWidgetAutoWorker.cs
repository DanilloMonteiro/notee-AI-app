using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using NoteLab.Application;
using NoteLab.Domain;

namespace NoteLab.Infrastructure;

/// <summary>
/// Modo automático do widget contextual (ADR-048). Só para contas com <c>AutoWidget</c> ligado (padrão: desligado).
/// A tabela de notas é a fila (sem evento no outbox nem acoplamento ao salvamento): a cada ciclo procura notas salvas há pelo menos
/// <c>Widgets:AutoDelaySeconds</c> (não gera enquanto a pessoa ainda edita) e que:
/// - nunca tiveram widget e têm texto com pelo menos <see cref="MinChars"/> caracteres; ou
/// - têm widget sugerido (ou tentativa sem tipo) de versão anterior e o texto mudou mais de <see cref="MinChars"/> caracteres.
/// Widget fixado ou dispensado pela pessoa nunca é substituído. O provedor segue as regras de consentimento
/// (sem consentimento, simulação local). Limite por conta: <c>Ai:WidgetMaxPerHour</c>. Falha do provedor espera 1 h.
/// </summary>
public sealed class NoteWidgetAutoWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<NoteWidgetAutoWorker> logger) : BackgroundService
{
    public const int MinChars = 300;
    private const int BatchSize = 5;
    private static readonly TimeSpan FailureBackoff = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _backoff = new();

    private bool Enabled => config.GetValue<bool?>("Widgets:AutoEnabled") ?? true;
    private TimeSpan Poll => TimeSpan.FromSeconds(Math.Max(1, config.GetValue<int?>("Widgets:AutoPollSeconds") ?? 30));
    private TimeSpan Delay => TimeSpan.FromSeconds(Math.Max(0, config.GetValue<int?>("Widgets:AutoDelaySeconds") ?? 120));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(Poll);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Falha no ciclo do widget automático");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        using IServiceScope scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NoteDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<NoteWidgetService>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset settled = now - Delay;

        List<Guid> candidates = await (
            from n in db.Notes
            join p in db.UserPreferences on n.OwnerId equals p.UserId
            where p.AutoWidget && n.Status != NoteStatus.Trashed && n.UpdatedAt <= settled && n.PlainText != null
            let last = db.NoteWidgets.Where(w => w.NoteId == n.Id).OrderByDescending(w => w.CreatedAt).FirstOrDefault()
            where last == null
                ? n.PlainText!.Length >= MinChars
                : (last.Status == NoteWidgetStatus.Suggested || last.Kind == NoteWidgetAi.KindNone)
                  && n.Version > last.NoteVersion
                  && Math.Abs(n.PlainText!.Length - last.TextLength) > MinChars
            orderby n.UpdatedAt
            select n.Id).Take(BatchSize * 4).ToListAsync(ct);

        int done = 0;
        int perHour = NoteWidgetEndpoints.MaxPerHour(config);
        foreach (Guid id in candidates.Where(id => !_backoff.TryGetValue(id, out DateTimeOffset until) || until <= now).Take(BatchSize))
        {
            Note? note = await db.Notes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id, ct);
            if (note is null)
            {
                continue;
            }

            int lastHour = await db.NoteWidgets.CountAsync(w => w.OwnerId == note.OwnerId && w.CreatedAt > now.AddHours(-1), ct);
            if (lastHour >= perHour)
            {
                continue; // cota da conta nesta hora; tenta no próximo ciclo
            }

            UserPreferences prefs = await db.UserPreferences.AsNoTracking().SingleAsync(p => p.UserId == note.OwnerId, ct);
            WidgetGeneration result = await service.GenerateAsync(note, prefs, replacePinned: false, ct, automatic: true);
            if (result.Problem is not null)
            {
                _backoff[id] = now + FailureBackoff;
                logger.LogInformation("Widget automático não gerado para a nota {NoteId}; nova tentativa em 1 h", id);
            }
            else
            {
                _backoff.TryRemove(id, out _);
            }

            db.ChangeTracker.Clear();
            done++;
        }

        return done;
    }
}
