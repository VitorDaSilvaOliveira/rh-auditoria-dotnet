// Lógica do calendário, sem Vue nem Nuxt: fácil de testar.
// Datas sempre como texto 'AAAA-MM-DD' (o mesmo formato do DateOnly da API) e montadas no horário
// LOCAL. Nada de toISOString() para "pegar o dia": ele converte para UTC e, no Brasil, depois das
// 21h devolve o dia seguinte.

export type StatusSolicitacao = 'Pendente' | 'Aprovada' | 'Reprovada' | 'Cancelada'

export interface Solicitacao {
  id: number
  funcionarioId: number
  funcionario: string
  data: string
  minutos: number
  motivo: string
  status: StatusSolicitacao
  solicitanteId: number
  criadaEmUtc: string
  decisorId: number | null
  decididaEmUtc: string | null
  motivoDecisao: string | null
  podeDecidir: boolean
  podeCancelar: boolean
}

export interface Feriado {
  data: string
  nome: string
}

export interface DiaCalendario {
  data: string
  dia: number
  doMes: boolean // false = dia do mês anterior/seguinte que completa a semana
  fimDeSemana: boolean
  hoje: boolean
  futuro: boolean
  feriado: Feriado | null
  solicitacoes: Solicitacao[]
  saldoAprovadoMinutos: number
}

export interface ResumoMes {
  saldoAprovadoMinutos: number
  pendentes: number
  minutosPendentes: number
  reprovadas: number
}

export const DIAS_DA_SEMANA = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'] as const

export const NOMES_MESES = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'
] as const

const doisDigitos = (n: number) => String(n).padStart(2, '0')

export const paraChave = (d: Date): string =>
  `${d.getFullYear()}-${doisDigitos(d.getMonth() + 1)}-${doisDigitos(d.getDate())}`

export const deChave = (chave: string): Date => {
  const [ano, mes, dia] = chave.split('-').map(Number)
  return new Date(ano!, mes! - 1, dia!)
}

const somarDias = (d: Date, dias: number): Date => new Date(d.getFullYear(), d.getMonth(), d.getDate() + dias)

/** Domingo de Páscoa (algoritmo de Meeus/Jones/Butcher, calendário gregoriano). */
export const domingoDePascoa = (ano: number): Date => {
  const a = ano % 19
  const b = Math.floor(ano / 100)
  const c = ano % 100
  const d = Math.floor(b / 4)
  const e = b % 4
  const f = Math.floor((b + 8) / 25)
  const g = Math.floor((b - f + 1) / 3)
  const h = (19 * a + b - d - g + 15) % 30
  const i = Math.floor(c / 4)
  const k = c % 4
  const l = (32 + 2 * e + 2 * i - h - k) % 7
  const m = Math.floor((a + 11 * h + 22 * l) / 451)
  const mes = Math.floor((h + l - 7 * m + 114) / 31)
  const dia = ((h + l - 7 * m + 114) % 31) + 1
  return new Date(ano, mes - 1, dia)
}

/**
 * Feriados nacionais + pontos facultativos de data móvel (Carnaval, Corpus Christi).
 * Estaduais e municipais dependem da cidade da empresa: viriam da API.
 */
export const feriadosNacionais = (ano: number): Feriado[] => {
  const pascoa = domingoDePascoa(ano)
  const fixos: [number, number, string][] = [
    [1, 1, 'Confraternização Universal'],
    [4, 21, 'Tiradentes'],
    [5, 1, 'Dia do Trabalho'],
    [9, 7, 'Independência do Brasil'],
    [10, 12, 'Nossa Senhora Aparecida'],
    [11, 2, 'Finados'],
    [11, 15, 'Proclamação da República'],
    [11, 20, 'Dia Nacional de Zumbi e da Consciência Negra'],
    [12, 25, 'Natal']
  ]
  const moveis: [number, string][] = [
    [-48, 'Carnaval (ponto facultativo)'],
    [-47, 'Carnaval (ponto facultativo)'],
    [-2, 'Sexta-feira Santa'],
    [60, 'Corpus Christi (ponto facultativo)']
  ]

  return [
    ...fixos.map(([mes, dia, nome]) => ({ data: paraChave(new Date(ano, mes - 1, dia)), nome })),
    ...moveis.map(([deslocamento, nome]) => ({ data: paraChave(somarDias(pascoa, deslocamento)), nome }))
  ].sort((x, y) => x.data.localeCompare(y.data))
}

/** Minutos aprovados (os que contam no saldo). */
export const saldoAprovado = (solicitacoes: Solicitacao[]): number =>
  solicitacoes.filter((s) => s.status === 'Aprovada').reduce((total, s) => total + s.minutos, 0)

/**
 * Grade do mês em semanas de domingo a sábado, completando o começo e o fim com dias dos meses
 * vizinhos (sempre 7 dias por semana, 4 a 6 semanas).
 * @param mes 1 a 12
 */
export const montarMes = (ano: number, mes: number, solicitacoes: Solicitacao[], hoje: Date = new Date()): DiaCalendario[][] => {
  const primeiro = new Date(ano, mes - 1, 1)
  const ultimo = new Date(ano, mes, 0)
  const inicio = somarDias(primeiro, -primeiro.getDay())
  const fim = somarDias(ultimo, 6 - ultimo.getDay())
  const chaveHoje = paraChave(hoje)

  const feriados = new Map<string, Feriado>()
  for (const f of [...feriadosNacionais(ano - 1), ...feriadosNacionais(ano), ...feriadosNacionais(ano + 1)]) feriados.set(f.data, f)

  const porDia = new Map<string, Solicitacao[]>()
  for (const s of solicitacoes) porDia.set(s.data, [...(porDia.get(s.data) ?? []), s])

  const semanas: DiaCalendario[][] = []
  for (let d = inicio; d <= fim; d = somarDias(d, 1)) {
    if (d.getDay() === 0) semanas.push([])
    const chave = paraChave(d)
    const doDia = porDia.get(chave) ?? []
    semanas[semanas.length - 1]!.push({
      data: chave,
      dia: d.getDate(),
      doMes: d.getMonth() === mes - 1,
      fimDeSemana: d.getDay() === 0 || d.getDay() === 6,
      hoje: chave === chaveHoje,
      futuro: chave > chaveHoje,
      feriado: feriados.get(chave) ?? null,
      solicitacoes: doDia,
      saldoAprovadoMinutos: saldoAprovado(doDia)
    })
  }
  return semanas
}

export const resumirMes = (ano: number, mes: number, solicitacoes: Solicitacao[]): ResumoMes => {
  const prefixo = `${ano}-${doisDigitos(mes)}-`
  const doMes = solicitacoes.filter((s) => s.data.startsWith(prefixo))
  const pendentes = doMes.filter((s) => s.status === 'Pendente')
  return {
    saldoAprovadoMinutos: saldoAprovado(doMes),
    pendentes: pendentes.length,
    minutosPendentes: pendentes.reduce((t, s) => t + s.minutos, 0),
    reprovadas: doMes.filter((s) => s.status === 'Reprovada').length
  }
}

/** 90 -> "+1h30" · -45 -> "-0h45" · 0 -> "0h00" */
export const formatarMinutos = (minutos: number): string => {
  const sinal = minutos > 0 ? '+' : minutos < 0 ? '-' : ''
  const absoluto = Math.abs(minutos)
  return `${sinal}${Math.floor(absoluto / 60)}h${doisDigitos(absoluto % 60)}`
}

/** '2026-12-06' -> '06/12/2026' */
export const formatarData = (chave: string): string => {
  const [ano, mes, dia] = chave.split('-')
  return `${dia}/${mes}/${ano}`
}

/** Mês anterior/seguinte sem estourar o ano. */
export const deslocarMes = (ano: number, mes: number, delta: number): { ano: number; mes: number } => {
  const d = new Date(ano, mes - 1 + delta, 1)
  return { ano: d.getFullYear(), mes: d.getMonth() + 1 }
}
