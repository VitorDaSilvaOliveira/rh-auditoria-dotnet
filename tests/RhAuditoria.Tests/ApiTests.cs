using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using RhAuditoria.Api.Dados;
using RhAuditoria.Api.Endpoints;

namespace RhAuditoria.Tests;

/// <summary>API de verdade em memória (WebApplicationFactory), com um arquivo SQLite temporário por teste.</summary>
public sealed class ApiTests : IDisposable
{
    private readonly string _arquivoBanco = Path.Combine(Path.GetTempPath(), $"rh-auditoria-teste-{Guid.NewGuid():N}.db");
    private readonly WebApplicationFactory<Program> _fabrica;

    public ApiTests()
    {
        _fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Rh", $"Data Source={_arquivoBanco};Pooling=False");
        });
    }

    private async Task<HttpClient> LogadoComoAsync(string login)
    {
        var cliente = _fabrica.CreateClient();
        var resposta = await cliente.PostAsJsonAsync("/auth/login", new LoginRequest(login, CargaInicial.SenhaDemo));
        resposta.EnsureSuccessStatusCode();
        var token = (await resposta.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    [Fact]
    public async Task Health_e_versao_respondem_sem_login_para_o_deploy_conferir()
    {
        var cliente = _fabrica.CreateClient();

        var health = await cliente.GetAsync("/health");
        var versao = await cliente.GetFromJsonAsync<JsonElement>("/versao");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(versao.GetProperty("versao").GetString()));
    }

    [Fact]
    public async Task Senha_errada_e_sem_token_dao_401()
    {
        var cliente = _fabrica.CreateClient();

        var login = await cliente.PostAsJsonAsync("/auth/login", new LoginRequest("ana.silva", "senha-errada"));
        var semToken = await cliente.GetAsync("/solicitacoes");

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
    }

    [Fact]
    public async Task Fluxo_completo_pela_API_com_trilha_e_permissoes()
    {
        var ana = await LogadoComoAsync("ana.silva");
        var bruno = await LogadoComoAsync("bruno.gestor");
        var ontem = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));

        // Ana abre
        var criacao = await ana.PostAsJsonAsync("/solicitacoes", new { data = ontem, minutos = 60, motivo = "Fechamento de inventário" });
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var id = (await criacao.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        // Ana não aprova a própria (403) e a tela do Bruno mostra o botão de decidir
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.PostAsync($"/solicitacoes/{id}/aprovar", null)).StatusCode);
        var listaBruno = await bruno.GetFromJsonAsync<JsonElement>("/solicitacoes");
        Assert.True(listaBruno.EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == id).GetProperty("podeDecidir").GetBoolean());

        // Reprovar sem motivo é regra de negócio (422); com motivo, passa
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await bruno.PostAsJsonAsync($"/solicitacoes/{id}/reprovar", new { motivo = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bruno.PostAsJsonAsync($"/solicitacoes/{id}/reprovar", new { motivo = "Sem registro de ponto neste dia" })).StatusCode);

        // Trilha: só gestor consulta
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.GetAsync($"/auditoria/Solicitacoes/{id}")).StatusCode);
        var trilha = await bruno.GetFromJsonAsync<JsonElement>($"/auditoria/Solicitacoes/{id}");
        Assert.Equal(["INSERT:ana.silva", "UPDATE:bruno.gestor"],
            trilha.EnumerateArray().Select(a => $"{a.GetProperty("acao").GetString()}:{a.GetProperty("usuario").GetString()}"));
    }

    [Fact]
    public async Task Gestor_altera_funcionario_da_equipe_e_a_trilha_guarda_so_o_que_mudou()
    {
        var bruno = await LogadoComoAsync("bruno.gestor");
        var ana = await LogadoComoAsync("ana.silva");
        var idAna = (await ana.GetFromJsonAsync<JsonElement>("/funcionarios"))[0].GetProperty("id").GetInt32();

        var alteracao = await bruno.PutAsJsonAsync($"/funcionarios/{idAna}",
            new AtualizarFuncionarioRequest("Analista de Logística Sênior", "Logística", 5900m, true));
        var tentativaDaAna = await ana.PutAsJsonAsync($"/funcionarios/{idAna}",
            new AtualizarFuncionarioRequest("Diretora", "Logística", 99999m, true));

        Assert.Equal(HttpStatusCode.NoContent, alteracao.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, tentativaDaAna.StatusCode);

        var trilha = (await bruno.GetFromJsonAsync<JsonElement>($"/auditoria/Funcionarios/{idAna}")).EnumerateArray().ToList();
        var update = Assert.Single(trilha, a => a.GetProperty("acao").GetString() == "UPDATE");
        Assert.Equal("bruno.gestor", update.GetProperty("usuario").GetString());
        Assert.Equal(["Cargo", "Salario"], update.GetProperty("alteracoes").EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal("***", update.GetProperty("alteracoes").GetProperty("Salario").GetProperty("para").GetString());
    }

    [Fact]
    public async Task Corpo_invalido_da_400_e_nao_500()
    {
        var bruno = await LogadoComoAsync("bruno.gestor");
        var corpo = new ByteArrayContent([0x7B, 0x22, 0x63, 0x61, 0x72, 0x67, 0x6F, 0x22, 0x3A, 0x22, 0xED, 0x22, 0x7D]);  // {"cargo":"í"} em Windows-1252
        corpo.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        var resposta = await bruno.PutAsync("/funcionarios/3", corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Colaborador_nao_ve_salario_e_gestor_ve_o_da_equipe()
    {
        var ana = await LogadoComoAsync("ana.silva");
        var bruno = await LogadoComoAsync("bruno.gestor");

        var daAna = (await ana.GetFromJsonAsync<JsonElement>("/funcionarios")).EnumerateArray().ToList();
        var daEquipe = (await bruno.GetFromJsonAsync<JsonElement>("/funcionarios")).EnumerateArray().ToList();

        Assert.Single(daAna);
        Assert.Equal(JsonValueKind.Null, daAna[0].GetProperty("salario").ValueKind);
        Assert.Equal(3, daEquipe.Count);                                   // ele + Ana + Carlos
        Assert.Equal(2, daEquipe.Count(f => f.GetProperty("salario").ValueKind == JsonValueKind.Number));
    }

    public void Dispose()
    {
        _fabrica.Dispose();
        File.Delete(_arquivoBanco);
    }
}
