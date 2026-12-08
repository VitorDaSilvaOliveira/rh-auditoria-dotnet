using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RhAuditoria.Api.Dominio;

namespace RhAuditoria.Api.Dados;

/// <summary>
/// Dados de DEMONSTRAÇÃO (nomes e CPFs fictícios). Hierarquia:
///   Elisa (gestora) -> Bruno (gestor) -> Ana, Carlos (colaboradores)
/// Senha de todos: <see cref="SenhaDemo"/>. Roda sem usuário logado, então a trilha mostra "sistema".
/// </summary>
public static class CargaInicial
{
    public const string SenhaDemo = "Senha@123";

    public static async Task ExecutarAsync(RhDbContext db, CancellationToken ct = default)
    {
        if (await db.Usuarios.AnyAsync(ct))
            return;

        var elisa = Funcionario("Elisa Prado", "00000000001", "Gerente de Operações", "Operações", 14500m, new DateOnly(2018, 3, 5), gestor: null);
        var bruno = Funcionario("Bruno Lima", "00000000002", "Coordenador de Logística", "Logística", 9200m, new DateOnly(2020, 7, 13), gestor: elisa);
        var ana = Funcionario("Ana Silva", "00000000003", "Analista de Logística", "Logística", 5100m, new DateOnly(2022, 2, 1), gestor: bruno);
        var carlos = Funcionario("Carlos Souza", "00000000004", "Auxiliar de Expedição", "Logística", 2900m, new DateOnly(2023, 9, 18), gestor: bruno);

        var hasher = new PasswordHasher<Usuario>();
        Usuario NovoUsuario(string login, Perfil perfil, Funcionario funcionario)
        {
            var usuario = new Usuario { Login = login, Perfil = perfil, Funcionario = funcionario };
            usuario.SenhaHash = hasher.HashPassword(usuario, SenhaDemo);
            return usuario;
        }

        db.Usuarios.AddRange(
            NovoUsuario("elisa.gestora", Perfil.Gestor, elisa),
            NovoUsuario("bruno.gestor", Perfil.Gestor, bruno),
            NovoUsuario("ana.silva", Perfil.Colaborador, ana),
            NovoUsuario("carlos.souza", Perfil.Colaborador, carlos));

        await db.SaveChangesAsync(ct);
    }

    private static Funcionario Funcionario(string nome, string cpf, string cargo, string setor, decimal salario, DateOnly admissao, Funcionario? gestor) =>
        new() { Nome = nome, Cpf = cpf, Cargo = cargo, Setor = setor, Salario = salario, Admissao = admissao, Gestor = gestor };
}
