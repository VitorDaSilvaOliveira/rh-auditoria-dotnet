// Formatação e tradução de erros da API — funções puras, testadas em tests/formatos.test.ts.

/**
 * Data/hora gravada em UTC na API. O SQLite devolve sem o "Z" (DateTimeKind.Unspecified) e o
 * navegador leria como horário local, deslocando 3h. Sem fuso explícito, assume UTC.
 */
export const formatarDataHoraUtc = (valor: string | null | undefined): string => {
  if (!valor) return '—'
  const temFuso = /([zZ]|[+-]\d{2}:?\d{2})$/.test(valor)
  const data = new Date(temFuso ? valor : `${valor}Z`)
  if (Number.isNaN(data.getTime())) return valor
  return data.toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
}

interface ErroHttp {
  statusCode?: number
  status?: number
  data?: {
    detail?: string
    title?: string
    errors?: Record<string, string[]>
  }
}

/** Mensagem amigável a partir do erro do $fetch (ProblemDetails da API quando houver). */
export const mensagemDeErro = (e: unknown, padrao = 'Não foi possível concluir. Tente de novo.'): string => {
  const erro = (e ?? {}) as ErroHttp
  const dados = erro.data
  if (dados?.detail) return dados.detail
  const primeiroErro = dados?.errors ? Object.values(dados.errors).flat()[0] : undefined
  if (primeiroErro) return primeiroErro
  const status = erro.statusCode ?? erro.status
  if (status === 401) return 'Sessão expirada. Entre de novo.'
  if (status === 403) return 'Você não tem permissão para isso.'
  if (status === 409) return 'Outra pessoa alterou este registro. A lista foi atualizada.'
  if (!status) return 'Sem conexão com a API. Confira se ela está rodando.'
  return dados?.title ?? padrao
}

/** Status HTTP do erro do $fetch (undefined = sem resposta, ex.: API fora do ar). */
export const statusDoErro = (e: unknown): number | undefined => {
  const erro = (e ?? {}) as ErroHttp
  return erro.statusCode ?? erro.status
}
