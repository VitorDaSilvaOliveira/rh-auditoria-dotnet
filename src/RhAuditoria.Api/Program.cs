using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RhAuditoria.Api.Auditoria;
using RhAuditoria.Api.Dados;
using RhAuditoria.Api.Dominio;
using RhAuditoria.Api.Endpoints;
using RhAuditoria.Api.Seguranca;

var builder = WebApplication.CreateBuilder(args);

// Banco: SQLite por padrão (clonou, rodou). Para SQL Server: Banco:Provedor=SqlServer + ConnectionStrings:Rh
builder.Services.AddDbContext<RhDbContext>(opcoes =>
{
    var conexao = builder.Configuration.GetConnectionString("Rh") ?? "Data Source=rh-auditoria.db";
    if (builder.Configuration["Banco:Provedor"] == "SqlServer")
        opcoes.UseSqlServer(conexao);
    else
        opcoes.UseSqlite(conexao);
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioDoToken>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<SolicitacoesService>();

// JWT: a chave vem da configuração (em produção: variável de ambiente Jwt__Chave, nunca no repositório)
var opcoesJwt = new OpcoesJwt { Chave = builder.Configuration["Jwt:Chave"] ?? "" };
if (opcoesJwt.Chave.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Chave com pelo menos 32 caracteres.");
builder.Services.AddSingleton(opcoesJwt);
builder.Services.AddSingleton<TokenService>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;                        // mantém "sub", "login", "perfil" como vieram
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = OpcoesJwt.Emissor,
            ValidAudience = OpcoesJwt.Emissor,
            IssuerSigningKey = opcoesJwt.ChaveAssinatura(),
            NameClaimType = ClaimsRh.Login,
            RoleClaimType = ClaimsRh.Perfil,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization(o =>
    o.AddPolicy(Endpoints.PoliticaGestor, p => p.RequireRole(nameof(Perfil.Gestor))));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratadorErros>();

// Front Nuxt de desenvolvimento
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:3000").AllowAnyHeader().AllowAnyMethod()));

// Usado pelo deploy (e por monitoramento) para saber se a versão nova subiu de verdade
builder.Services.AddHealthChecks().AddCheck<BancoHealthCheck>("banco");

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

using (var escopo = app.Services.CreateScope())
{
    var db = escopo.ServiceProvider.GetRequiredService<RhDbContext>();
    await db.Database.EnsureCreatedAsync();

    // Usuários fictícios: em dev sempre; em outro ambiente só se pedir (Demo__CargaInicial=true)
    if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Demo:CargaInicial"))
        await CargaInicial.ExecutarAsync(db);
}

app.MapHealthChecks("/health");
app.MapGet("/versao", () => Results.Ok(new
{
    versao = typeof(Program).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "dev",
    ambiente = app.Environment.EnvironmentName
}));

app.MapearEndpoints();
app.Run();

public partial class Program;
