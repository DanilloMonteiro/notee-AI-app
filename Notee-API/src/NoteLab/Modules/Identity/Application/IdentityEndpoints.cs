using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NoteLab.Domain;

namespace NoteLab.Application;

public record RefreshRequest(string RefreshToken);

/// <summary>Token = access token (JWT curto); RefreshToken = segredo opaco rotacionado a cada uso.</summary>
public record AuthResponse(string Token, DateTimeOffset ExpiresAt, string RefreshToken, DateTimeOffset RefreshExpiresAt);

/// <summary>
/// Identidade (M04): registro, login com access token curto + refresh token rotativo,
/// refresh com detecção de reuso, logout que revoga a sessão e reset de senha que encerra sessões.
/// </summary>
public static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").RequireRateLimiting("auth");

        group.MapPost("/register", async (UserManager<ApplicationUser> userManager, ILogger<Program> logger, RegisterRequest request) =>
        {
            // Mesmo formato dos erros do Identity ({ code, description }) para o frontend tratar tudo igual.
            // Todos os problemas voltam de uma vez, para a pessoa corrigir o formulário numa só tentativa.
            var invalid = new List<IdentityError>();
            string email = (request.Email ?? "").Trim();
            if (email.Length == 0)
            {
                invalid.Add(new IdentityError { Code = "EmailRequired", Description = "Informe seu e-mail." });
            }
            else if (!AccountData.IsValidEmail(email))
            {
                invalid.Add(new IdentityError { Code = "InvalidEmail", Description = "Informe um e-mail válido, ex.: voce@exemplo.com." });
            }

            string password = request.Password ?? "";
            string? fullName = AccountData.NormalizeFullName(request.FullName);
            if (fullName is null)
            {
                invalid.Add(new IdentityError { Code = "InvalidFullName", Description = $"Informe seu nome ({ApplicationUser.FullNameMinLength} a {ApplicationUser.FullNameMaxLength} caracteres)." });
            }

            string? phone = AccountData.NormalizePhone(request.PhoneNumber);
            if (phone is null)
            {
                invalid.Add(new IdentityError { Code = "InvalidPhoneNumber", Description = "Informe um telefone válido com DDD, ex.: (11) 98765-4321." });
            }

            var user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, PhoneNumber = phone };
            if (password.Length == 0)
            {
                invalid.Add(new IdentityError { Code = "PasswordRequired", Description = "Crie uma senha." });
            }
            else if (invalid.Count > 0)
            {
                // Já há erro em outro campo: valida a senha também, para não esconder os problemas dela.
                foreach (IPasswordValidator<ApplicationUser> validator in userManager.PasswordValidators)
                {
                    IdentityResult check = await validator.ValidateAsync(userManager, user, password);
                    invalid.AddRange(check.Errors);
                }
            }

            if (invalid.Count > 0)
            {
                return Results.BadRequest(invalid);
            }

            IdentityResult result;
            try
            {
                result = await userManager.CreateAsync(user, password);
            }
            catch (DbUpdateException ex)
            {
                // Dois cadastros simultâneos com o mesmo e-mail: o índice único do banco barra o segundo.
                logger.LogInformation(ex, "Cadastro concorrente barrado pelo índice único");
                return Results.BadRequest(new[] { new IdentityError { Code = "DuplicateEmail", Description = "Já existe uma conta com este e-mail." } });
            }

            return result.Succeeded ? Results.Ok() : Results.BadRequest(result.Errors);
        });

        group.MapPost("/login", async (UserManager<ApplicationUser> userManager, NoteDbContext db, JwtSettings jwt, HttpContext http, LoginrRequest request, CancellationToken ct) =>
        {
            string email = (request.Email ?? "").Trim();
            string password = request.Password ?? "";
            if (email.Length == 0 || password.Length == 0)
            {
                return AuthProblem(StatusCodes.Status400BadRequest, "MissingCredentials", "Dados incompletos", "Informe e-mail e senha.");
            }

            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                // Mesma resposta da senha errada: não revela quais e-mails têm conta.
                return InvalidCredentials();
            }

            if (await userManager.IsLockedOutAsync(user))
            {
                return LockedOut(http, await userManager.GetLockoutEndDateAsync(user));
            }

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                await userManager.AccessFailedAsync(user); // conta a falha; na 5ª seguida bloqueia por 15 min
                return await userManager.IsLockedOutAsync(user)
                    ? LockedOut(http, await userManager.GetLockoutEndDateAsync(user))
                    : InvalidCredentials();
            }

            await userManager.ResetAccessFailedCountAsync(user);
            return Results.Ok(await IssueAsync(db, jwt, user.Id, familyId: null, ct));
        });

        // Rotação: o refresh usado é invalidado e substituído. Reuso de um já usado revoga a família.
        group.MapPost("/refresh", async (RefreshRequest request, NoteDbContext db, JwtSettings jwt, ILogger<Program> logger, CancellationToken ct) =>
        {
            string hash = RefreshSession.Hash(request.RefreshToken);
            RefreshSession? session = await db.RefreshSessions.SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
            DateTimeOffset now = DateTimeOffset.UtcNow;

            if (session is null)
            {
                return Results.Unauthorized();
            }

            if (session.UsedAt is not null || session.RevokedAt is not null)
            {
                if (session.UsedAt is not null && session.RevokedAt is null)
                {
                    logger.LogWarning("Reuso de refresh token detectado; família {FamilyId} revogada", session.FamilyId);
                }

                await RevokeFamilyAsync(db, session.FamilyId, now, ct);
                return Results.Unauthorized();
            }

            if (session.ExpiresAt <= now)
            {
                return Results.Unauthorized();
            }

            AuthResponse response = await IssueAsync(db, jwt, session.UserId, session.FamilyId, ct, rotated: session);
            return Results.Ok(response);
        });

        group.MapPost("/logout", async (RefreshRequest request, NoteDbContext db, CancellationToken ct) =>
        {
            string hash = RefreshSession.Hash(request.RefreshToken);
            RefreshSession? session = await db.RefreshSessions.SingleOrDefaultAsync(s => s.TokenHash == hash, ct);
            if (session is not null)
            {
                await RevokeFamilyAsync(db, session.FamilyId, DateTimeOffset.UtcNow, ct);
            }

            return Results.NoContent(); // não revela se o token existia
        });

        group.MapPost("/forgot-password", async (UserManager<ApplicationUser> userManager, IWebHostEnvironment env, ILogger<Program> logger, ForgotPasswordRequest request) =>
        {
            var user = await userManager.FindByEmailAsync(request.Email);
            if (user != null)
            {
                string token = await userManager.GeneratePasswordResetTokenAsync(user);
                // Sem provedor de e-mail configurado: o token só aparece no log em Development.
                if (env.IsDevelopment())
                {
                    logger.LogInformation("[E-MAIL SIMULADO] Token de redefinição para {Email}: {Token}", request.Email, token);
                }
            }

            return Results.Ok(new { Message = "Se o e-mail existir, receberá um link de recuperação" });
        });

        group.MapPost("/reset-password", async (UserManager<ApplicationUser> userManager, NoteDbContext db, ResetPasswordRequest request, CancellationToken ct) =>
        {
            var user = await userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                return Results.BadRequest(new { Message = "Falha ao redefinir a senha." });
            }

            var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            if (!result.Succeeded)
            {
                return Results.BadRequest(result.Errors);
            }

            // Trocar a senha encerra todas as sessões abertas.
            DateTimeOffset now = DateTimeOffset.UtcNow;
            await db.RefreshSessions.Where(s => s.UserId == user.Id && s.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
            return Results.Ok(new { Message = "Senha trocada com sucesso!" });
        });
    }

    private static async Task<AuthResponse> IssueAsync(NoteDbContext db, JwtSettings jwt, string userId, Guid? familyId, CancellationToken ct,
        RefreshSession? rotated = null)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (RefreshSession session, string refreshToken) = RefreshSession.Issue(userId, familyId, TimeSpan.FromDays(jwt.RefreshDays));
        db.RefreshSessions.Add(session);
        rotated?.MarkRotated(session.Id, now);
        await db.SaveChangesAsync(ct);

        DateTimeOffset accessExpires = now.AddMinutes(jwt.AccessMinutes);
        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())],
            expires: accessExpires.UtcDateTime,
            signingCredentials: new SigningCredentials(jwt.SigningKey, SecurityAlgorithms.HmacSha256));

        return new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), accessExpires, refreshToken, session.ExpiresAt);
    }

    /// <summary>ProblemDetails com um <c>code</c> estável, que o frontend traduz sem depender do texto.</summary>
    private static IResult AuthProblem(int status, string code, string title, string detail, IDictionary<string, object?>? extra = null)
    {
        var extensions = new Dictionary<string, object?>(extra ?? new Dictionary<string, object?>()) { ["code"] = code };
        return Results.Problem(statusCode: status, title: title, detail: detail, extensions: extensions);
    }

    private static IResult InvalidCredentials() =>
        AuthProblem(StatusCodes.Status401Unauthorized, "InvalidCredentials", "Credenciais inválidas", "E-mail ou senha incorretos.");

    private static IResult LockedOut(HttpContext http, DateTimeOffset? lockoutEnd)
    {
        int seconds = Math.Max(1, (int)Math.Ceiling(((lockoutEnd ?? DateTimeOffset.UtcNow) - DateTimeOffset.UtcNow).TotalSeconds));
        http.Response.Headers.RetryAfter = seconds.ToString();
        return AuthProblem(StatusCodes.Status423Locked, "LockedOut", "Conta bloqueada temporariamente",
            "Muitas tentativas de senha incorretas. Por segurança, a conta foi bloqueada temporariamente.",
            new Dictionary<string, object?> { ["retryAfterSeconds"] = seconds });
    }

    private static Task RevokeFamilyAsync(NoteDbContext db, Guid familyId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshSessions.Where(s => s.FamilyId == familyId && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
}
