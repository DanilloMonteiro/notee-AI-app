namespace NoteLab.Domain;

/// <summary>
/// Widget contextual da nota (ADR-048): um card de apoio (linha do tempo, livros, pessoas…) gerado por IA
/// e conferido em catálogos públicos. É só sugestão: nunca altera o texto da nota.
/// Uma nota tem no máximo um widget ativo (suggested ou pinned); os dispensados ficam como histórico.
/// </summary>
public sealed class NoteWidget
{
    public const int TitleMaxLength = 120;

    public Guid Id { get; private set; }
    public Guid NoteId { get; private set; }
    public string OwnerId { get; private set; }
    /// <summary>Versão da nota usada na geração; menor que a atual = widget desatualizado.</summary>
    public long NoteVersion { get; private set; }
    /// <summary>Tamanho do texto usado na geração (critério do modo automático).</summary>
    public int TextLength { get; private set; }
    public string Kind { get; private set; }
    public string Title { get; private set; }
    /// <summary>Itens normalizados e conferidos (JSON).</summary>
    public string PayloadJson { get; private set; }
    public NoteWidgetStatus Status { get; private set; }
    public string Provider { get; private set; }
    public decimal? CostUsd { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private NoteWidget()
    {
        OwnerId = null!;
        Kind = null!;
        Title = null!;
        PayloadJson = null!;
        Provider = null!;
    }

    public NoteWidget(Guid noteId, string ownerId, long noteVersion, int textLength, string kind, string title, string payloadJson,
        string provider, decimal? costUsd)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            throw new DomainException("Dono é obrigatório.");
        }

        Id = Guid.NewGuid();
        NoteId = noteId;
        OwnerId = ownerId;
        NoteVersion = noteVersion;
        TextLength = Math.Max(0, textLength);
        Kind = kind;
        Title = title.Length > TitleMaxLength ? title[..TitleMaxLength] : title;
        PayloadJson = payloadJson;
        Provider = provider;
        CostUsd = costUsd;
        Status = NoteWidgetStatus.Suggested;
        CreatedAt = UpdatedAt = DateTimeOffset.UtcNow;
    }

    public bool IsActive => Status != NoteWidgetStatus.Dismissed;

    public void Pin()
    {
        if (Status == NoteWidgetStatus.Dismissed)
        {
            throw new DomainException("Widget dispensado não pode ser fixado.");
        }

        Status = NoteWidgetStatus.Pinned;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Dismiss()
    {
        Status = NoteWidgetStatus.Dismissed;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public enum NoteWidgetStatus
{
    Suggested,
    Pinned,
    Dismissed,
}
