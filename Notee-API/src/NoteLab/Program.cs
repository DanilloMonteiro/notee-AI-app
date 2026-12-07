using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using NoteLab.Application;
using NoteLab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using NoteLab.Infrastructure;
using Microsoft.Extensions.Logging.Console;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.SystemConsole.Themes;
using Amazon.Runtime;
using Amazon;
using Amazon.S3;


var builder = WebApplication.CreateBuilder(args);

// Segredos vêm da configuração (appsettings.json local, variáveis de ambiente ou user-secrets).
// Sem configuração, valores de DESENVOLVIMENTO são usados com aviso no log.
string connectionString = ConnectionStrings.Resolve(builder.Configuration, out bool devConnection);
JwtSettings jwt = JwtSettings.From(builder.Configuration);
builder.Services.AddSingleton(jwt);
string[] corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? ["http://localhost:3000", "http://localhost:5173", "http://localhost:4200"];

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "[HH:mm:ss] ";
    options.ColorBehavior = LoggerColorBehavior.Enabled;
    options.IncludeScopes = false;
});

builder.Services.AddSerilog((services, config) => config
    .MinimumLevel.Warning()

    // Permite logs informativos da aplicação
    .MinimumLevel.Override(
        "Notee",
        LogEventLevel.Information
    )

    // Permite resumos informativos das requisições
    .MinimumLevel.Override(
        "Serilog.AspNetCore.RequestLoggingMiddleware",
        LogEventLevel.Information
    )
    .MinimumLevel.Override("NoteLab", LogEventLevel.Information)
    .MinimumLevel.Override("Program", LogEventLevel.Information)

    .Enrich.FromLogContext()

    .WriteTo.Console(
        theme: AnsiConsoleTheme.Code,
        outputTemplate:
            "[{Timestamp:HH:mm:ss} {Level:u3}] " +
            "{Message:lj}{NewLine}{Exception}"
    )
);

builder.Services.AddScoped<NoteRepository>();
builder.Services.AddScoped<INoteRepository>(sp => sp.GetRequiredService<NoteRepository>());
builder.Services.AddScoped<IDoubtRepository, DoubtRepository>();
builder.Services.AddScoped<BoardService>();
builder.Services.AddScoped<ResearchService>();
builder.Services.AddScoped<GraphContextService>();
builder.Services.AddSingleton<SafeHttpClient>();
builder.Services.AddHostedService<SourceCheckWorker>();
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    IConfiguration config = sp.GetRequiredService<IConfiguration>();
    var options = new AmazonS3Config { ForcePathStyle = true, RegionEndpoint = RegionEndpoint.GetBySystemName(config["Sources:S3:Region"] ?? "us-east-1") };
    string? serviceUrl = config["Sources:S3:ServiceUrl"];
    if (!string.IsNullOrWhiteSpace(serviceUrl))
    {
        options.ServiceURL = serviceUrl;
        return new AmazonS3Client(new BasicAWSCredentials(config["Sources:S3:AccessKey"] ?? "test", config["Sources:S3:SecretKey"] ?? "test"), options);
    }
    return new AmazonS3Client(options);
});
builder.Services.AddSingleton<SourceArchiveStorage>();
builder.Services.AddDbContext<NoteDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddIdentityCore<ApplicationUser>(o =>
{
    // Mesmas regras exibidas no cadastro (Notee-Front/src/features/auth/authValidation.js).
    o.User.RequireUniqueEmail = true; // também liga a validação de formato do e-mail no Identity
    o.Password.RequiredLength = 8;
    o.Password.RequireDigit = true;
    o.Password.RequireLowercase = true;
    o.Password.RequireUppercase = true;
    o.Password.RequireNonAlphanumeric = true;
    // Bloqueio temporário por conta contra força bruta (o rate limit de /auth cobre por IP).
    o.Lockout.AllowedForNewUsers = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<NoteDbContext>().AddDefaultTokenProviders();
builder.Services.AddNoteeObservability(builder.Configuration); // OpenTelemetry, health checks, ProblemDetails com traceId
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddAuthentication();
builder.Services.AddAuthorization(o => o.AddPolicy(AdminEndpoints.Policy, p => p.RequireRole(AdminEndpoints.AdminRole)));
builder.Services.AddNoteeMessaging(builder.Configuration); // Outbox + (opcional) SQS no LocalStack
builder.Services.AddHostedService<DoubtProcessingWorker>(); // É assim que se regista um BackgroundService

// Providers de IA: Fake determinístico é o padrão; externo só com consentimento do dono (ADR-019).
builder.Services.AddSingleton<FakeAiService>();
// Adaptadores de IA (ADR-030). O ativo é escolhido no painel admin; chaves só por configuração.
builder.Services.AddSingleton<AiSettings>();
builder.Services.AddHttpClient<GeminiAiService>();
builder.Services.AddHttpClient<ChatGptAiService>();
builder.Services.AddHttpClient<GrokAiService>();
builder.Services.AddHttpClient<DeepSeekAiService>();
// Busca na web do DeepSeek para respostas e notas embasadas (ADR-046).
// ADR-047: origens de fonte plugáveis (web do DeepSeek e artigos do OpenAlex) combinadas pelo SourceSearchService.
builder.Services.AddHttpClient<DeepSeekWebSearch>();
builder.Services.AddHttpClient<OpenAlexSearch>();
// Widget contextual (ADR-048): catálogos para conferir livros, pessoas, lugares e datas.
builder.Services.AddHttpClient<OpenLibraryLookup>();
builder.Services.AddHttpClient<WikidataLookup>();
builder.Services.AddScoped<WidgetVerifier>();
builder.Services.AddScoped<NoteWidgetService>();
builder.Services.AddHostedService<NoteWidgetAutoWorker>(); // só age para contas com AutoWidget ligado
builder.Services.AddTransient<ISourceSearchProvider>(sp => sp.GetRequiredService<DeepSeekWebSearch>());
builder.Services.AddTransient<ISourceSearchProvider>(sp => sp.GetRequiredService<OpenAlexSearch>());
builder.Services.AddTransient<SourceSearchService>();
builder.Services.AddScoped<ClaudeAiService>();
builder.Services.AddScoped<AiProviderSelector>();
builder.Services.AddScoped<PreferencesService>();

// Limite de tentativas nas rotas de autenticação (M04).
int authPerMinute = builder.Configuration.GetValue<int?>("RateLimit:AuthPerMinute") ?? 10;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Diz ao cliente quanto esperar; o frontend mostra "tente de novo em N s".
    options.OnRejected = (ctx, _) =>
    {
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        return ValueTask.CompletedTask;
    };
    // Limite global por usuário/IP (M14); /auth tem limite próprio mais restrito.
    options.GlobalLimiter = ObservabilityExtensions.ApiLimiter(builder.Configuration.GetValue<int?>("RateLimit:ApiPerMinute") ?? 600);
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // Cota por usuário do "Organizar com IA" (ADR-037).
    options.AddOrganizeAiRateLimit(builder.Configuration);
    options.AddWidgetAiRateLimit(builder.Configuration);
    options.AddTaxonomyAiRateLimit(builder.Configuration);
    options.AddComposeAiRateLimit(builder.Configuration);
    options.AddCommentRateLimit(builder.Configuration);
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey
        };
    });

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendUI", policy =>
    {
        // Origens permitidas vêm de Cors:Origins (padrão: portas locais do Vite/React).
        // Em Development aceita também qualquer porta de localhost: o Vite troca de porta
        // sozinho (5173 → 5174...) quando a padrão está ocupada por outro projeto.
        bool isDev = builder.Environment.IsDevelopment();
        policy.SetIsOriginAllowed(origin =>
                  corsOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)
                  || (isDev && Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)
                      && uri.Scheme is "http" or "https" && uri.IsLoopback))
              .AllowAnyHeader()  // Permite enviarmos o cabeçalho "Authorization: Bearer..."
              .AllowAnyMethod() // Permite GET, POST, PUT, DELETE, etc.
              .WithExposedHeaders("Retry-After"); // o navegador só deixa o JS ler cabeçalhos expostos
    });
});

var app = builder.Build();

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} " +
        "→ {StatusCode} ({Elapsed:0.0} ms)";

    options.GetLevel = (context, elapsed, exception) =>
    {
        if (exception != null ||
            context.Response.StatusCode >= 500)
            return LogEventLevel.Error;

        if (context.Response.StatusCode >= 400)
            return LogEventLevel.Warning;

        return LogEventLevel.Information;
    };
});


// CORS antes do tratamento de exceções: um 500 continua com Access-Control-Allow-Origin,
// e o navegador mostra o erro real em vez de "CORS error".
app.UseCors("FrontendUI");
app.UseExceptionHandler();
app.UseSecurityHeaders();
app.UseStatusCodePages();
// Swagger só em Development ou se Swagger:Enabled=true (não expor o contrato em produção por padrão).
if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapNoteeHealth();
app.MapIdentityEndpoints();
app.MapPreferenceEndpoints();
app.MapSourceRuleEndpoints();
app.MapNoteEndpoints();
app.MapNoteCommentEndpoints();
app.MapOrganizeAiEndpoints();
app.MapNoteWidgetEndpoints();
app.MapTaxonomyAiEndpoints();
app.MapComposeAiEndpoints();
app.MapResearchEndpoints();
app.MapLegacyNoteReferenceAdapterEndpoints();
app.MapSourceEndpoints();
app.MapSourceResolutionEndpoints();
app.MapSourceFileEndpoints();
app.MapSourceVerificationEndpoints();
app.MapBoardEndpoints();
app.MapGraphAiEndpoints();
app.MapPublishingEndpoints();
app.MapSocialEndpoints();
app.MapCommunityEndpoints();
app.MapDiscussionEndpoints();
app.MapNoteAnalysisEndpoints();
app.MapAdminEndpoints();

var logger = app.Services.GetRequiredService<ILogger<Program>>();

if (jwt.UsesDevelopmentKey)
{
    logger.LogWarning("Jwt:Key não configurada — usando chave de DESENVOLVIMENTO. Configure Jwt__Key fora de ambiente local.");
}

if (devConnection)
{
    logger.LogWarning("ConnectionStrings:Default não configurada — usando o Postgres local de desenvolvimento.");
}

// Verificar conexão com PostgreSQL
try
{
    logger.LogInformation("Verificando conexão com PostgreSQL...");

    await using var scope = app.Services.CreateAsyncScope();

    var db = scope.ServiceProvider
        .GetRequiredService<NoteDbContext>();

    var stopwatch = System.Diagnostics.Stopwatch.StartNew();

    await db.Database.OpenConnectionAsync();

    stopwatch.Stop();

    logger.LogInformation(
        "PostgreSQL conectado | Banco: {Database} | {Elapsed} ms",
        db.Database.GetDbConnection().Database,
        stopwatch.ElapsedMilliseconds
    );

    await db.Database.CloseConnectionAsync();
}
catch (Exception ex)
{
    logger.LogError(
        ex,
        "Falha ao conectar ao PostgreSQL durante a inicialização"
    );

    throw;
}

await AdminEndpoints.SeedAdminAsync(app.Services, app.Configuration, logger);

app.Lifetime.ApplicationStarted.Register(() =>
{
    logger.LogInformation(
        "NoteLab API iniciada | Ambiente: {Environment}",
        app.Environment.EnvironmentName
    );

    foreach (var url in app.Urls)
    {
        logger.LogInformation(
            "API disponível em {Url}",
            url
        );
    }
});

app.Run();

