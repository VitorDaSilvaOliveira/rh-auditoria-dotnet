using System.ComponentModel.DataAnnotations;
using RhAuditoria.Api.Auditoria;

namespace RhAuditoria.Api.Dominio;

public enum Perfil { Colaborador, Gestor }

public enum StatusSolicitacao { Pendente, Aprovada, Reprovada, Cancelada }

[Auditavel]
public class Usuario
{
    public int Id { get; set; }

    [MaxLength(60)]
    public string Login { get; set; } = "";

    public Perfil Perfil { get; set; }

    [NaoAuditar]                                   // hash de senha nunca vai para a trilha
    public string SenhaHash { get; set; } = "";

    public int? FuncionarioId { get; set; }
    public Funcionario? Funcionario { get; set; }

    public bool Ativo { get; set; } = true;
}

[Auditavel]
public class Funcionario
{
    public int Id { get; set; }

    [MaxLength(120)]
    public string Nome { get; set; } = "";

    [DadoSensivel, MaxLength(11)]
    public string Cpf { get; set; } = "";

    [MaxLength(80)]
    public string Cargo { get; set; } = "";

    [MaxLength(80)]
    public string Setor { get; set; } = "";

    [DadoSensivel]
    public decimal Salario { get; set; }

    public DateOnly Admissao { get; set; }

    public bool Ativo { get; set; } = true;

    /// <summary>Gestor imediato: é quem aprova as solicitações deste funcionário.</summary>
    public int? GestorId { get; set; }
    public Funcionario? Gestor { get; set; }
}

/// <summary>
/// Pedido do colaborador para lançar (+) ou descontar (-) minutos no banco de horas de um dia.
/// Fluxo: Pendente -> Aprovada | Reprovada (gestor imediato) ou Cancelada (o próprio solicitante).
/// </summary>
[Auditavel]
public class SolicitacaoAjusteHoras
{
    public int Id { get; set; }

    public int FuncionarioId { get; set; }
    public Funcionario? Funcionario { get; set; }

    public DateOnly Data { get; set; }

    public int Minutos { get; set; }

    [MaxLength(500)]
    public string Motivo { get; set; } = "";

    /// <summary>
    /// Token de concorrência: o UPDATE leva "WHERE Status = 'Pendente'". Se duas pessoas decidirem
    /// ao mesmo tempo, a segunda recebe conflito em vez de sobrescrever a primeira.
    /// </summary>
    [ConcurrencyCheck]
    public StatusSolicitacao Status { get; set; } = StatusSolicitacao.Pendente;

    public int SolicitanteId { get; set; }
    public DateTime CriadaEmUtc { get; set; }

    public int? DecisorId { get; set; }
    public DateTime? DecididaEmUtc { get; set; }

    [MaxLength(500)]
    public string? MotivoDecisao { get; set; }
}
