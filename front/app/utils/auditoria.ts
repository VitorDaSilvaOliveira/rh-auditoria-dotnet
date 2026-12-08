// Trilha de auditoria como a API devolve (GET /auditoria/{tabela}/{chave}).

export type AcaoAuditoria = 'INSERT' | 'UPDATE' | 'DELETE'

export interface AlteracaoCampo {
  de: unknown
  para: unknown
}

export interface RegistroAuditoria {
  id: number
  tabela: string
  chave: string
  acao: AcaoAuditoria
  usuario: string
  dataHoraUtc: string
  alteracoes: Record<string, AlteracaoCampo>
}

const ACOES: Record<AcaoAuditoria, string> = {
  INSERT: 'Criou',
  UPDATE: 'Alterou',
  DELETE: 'Excluiu'
}

export const descreverAcao = (acao: string): string => ACOES[acao as AcaoAuditoria] ?? acao

/** Nome do campo no banco -> rótulo na tela (o que não estiver aqui aparece como veio). */
const ROTULOS: Record<string, string> = {
  FuncionarioId: 'Funcionário (id)',
  Data: 'Dia',
  Minutos: 'Minutos',
  Motivo: 'Motivo',
  Status: 'Status',
  SolicitanteId: 'Solicitante (id)',
  CriadaEmUtc: 'Criada em (UTC)',
  DecisorId: 'Decisor (id)',
  DecididaEmUtc: 'Decidida em (UTC)',
  MotivoDecisao: 'Motivo da decisão',
  Salario: 'Salário',
  Cpf: 'CPF'
}

export const rotuloCampo = (campo: string): string => ROTULOS[campo] ?? campo

export const formatarValor = (valor: unknown): string => {
  if (valor === null || valor === undefined || valor === '') return '—'
  if (typeof valor === 'boolean') return valor ? 'Sim' : 'Não'
  return String(valor)
}
