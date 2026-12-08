import { describe, expect, it } from 'vitest'
import {
  deslocarMes,
  domingoDePascoa,
  feriadosNacionais,
  formatarMinutos,
  montarMes,
  paraChave,
  resumirMes,
  type Solicitacao
} from '~/utils/calendario'

const sol = (parcial: Partial<Solicitacao>): Solicitacao => ({
  id: 1,
  funcionarioId: 3,
  funcionario: 'Ana Silva',
  data: '2026-12-04',
  minutos: 60,
  motivo: 'Fechamento do inventário',
  status: 'Pendente',
  solicitanteId: 3,
  criadaEmUtc: '2026-12-04T21:00:00',
  decisorId: null,
  decididaEmUtc: null,
  motivoDecisao: null,
  podeDecidir: false,
  podeCancelar: true,
  ...parcial
})

describe('domingoDePascoa', () => {
  it.each([
    [2024, '2024-03-31'],
    [2025, '2025-04-20'],
    [2026, '2026-04-05'],
    [2027, '2027-03-28']
  ])('%i -> %s', (ano, esperado) => {
    expect(paraChave(domingoDePascoa(ano))).toBe(esperado)
  })
})

describe('feriadosNacionais', () => {
  const de2026 = new Map(feriadosNacionais(2026).map((f) => [f.data, f.nome]))

  it('calcula os móveis a partir da Páscoa', () => {
    expect(de2026.get('2026-02-16')).toMatch(/Carnaval/)
    expect(de2026.get('2026-02-17')).toMatch(/Carnaval/)
    expect(de2026.get('2026-04-03')).toBe('Sexta-feira Santa')
    expect(de2026.get('2026-06-04')).toMatch(/Corpus Christi/)
  })

  it('inclui os fixos, com 20/11 nacional', () => {
    expect(de2026.get('2026-04-21')).toBe('Tiradentes')
    expect(de2026.get('2026-11-20')).toMatch(/Consciência Negra/)
    expect(de2026.get('2026-12-25')).toBe('Natal')
    expect(de2026.size).toBe(13)
  })
})

describe('montarMes', () => {
  const hoje = new Date(2026, 11, 7) // 07/12/2026

  it('dezembro/2026: começa no domingo 29/11 e fecha semanas de 7 dias', () => {
    const semanas = montarMes(2026, 12, [], hoje)
    expect(semanas).toHaveLength(5)
    expect(semanas.every((s) => s.length === 7)).toBe(true)
    expect(semanas[0]![0]!.data).toBe('2026-11-29')
    expect(semanas[0]![0]!.doMes).toBe(false)
    expect(semanas[0]![2]!.data).toBe('2026-12-01')
    expect(semanas.at(-1)!.at(-1)!.data).toBe('2027-01-02')
  })

  it('marca hoje, futuro, fim de semana e feriado (inclusive do ano seguinte)', () => {
    const dias = new Map(montarMes(2026, 12, [], hoje).flat().map((d) => [d.data, d]))
    expect(dias.get('2026-12-07')!.hoje).toBe(true)
    expect(dias.get('2026-12-06')!.futuro).toBe(false)
    expect(dias.get('2026-12-08')!.futuro).toBe(true)
    expect(dias.get('2026-12-05')!.fimDeSemana).toBe(true)
    expect(dias.get('2026-12-25')!.feriado?.nome).toBe('Natal')
    expect(dias.get('2027-01-01')!.feriado?.nome).toBe('Confraternização Universal')
  })

  it('soma só as aprovadas no saldo do dia', () => {
    const solicitacoes = [
      sol({ id: 1, minutos: 90, status: 'Aprovada' }),
      sol({ id: 2, minutos: -30, status: 'Aprovada' }),
      sol({ id: 3, minutos: 120, status: 'Pendente' }),
      sol({ id: 4, minutos: 45, status: 'Reprovada' })
    ]
    const dia = montarMes(2026, 12, solicitacoes, hoje).flat().find((d) => d.data === '2026-12-04')!
    expect(dia.solicitacoes).toHaveLength(4)
    expect(dia.saldoAprovadoMinutos).toBe(60)
  })

  it('não depende do fuso: 23h do dia 7 continua sendo dia 7', () => {
    const tarde = new Date(2026, 11, 7, 23, 30)
    const dia = montarMes(2026, 12, [], tarde).flat().find((d) => d.hoje)!
    expect(dia.data).toBe('2026-12-07')
  })
})

describe('resumirMes', () => {
  it('considera só o mês pedido', () => {
    const resumo = resumirMes(2026, 12, [
      sol({ id: 1, data: '2026-12-01', minutos: 60, status: 'Aprovada' }),
      sol({ id: 2, data: '2026-12-02', minutos: 30, status: 'Pendente' }),
      sol({ id: 3, data: '2026-12-03', minutos: -15, status: 'Pendente' }),
      sol({ id: 4, data: '2026-12-03', minutos: 20, status: 'Reprovada' }),
      sol({ id: 5, data: '2026-11-30', minutos: 300, status: 'Aprovada' })
    ])
    expect(resumo).toEqual({ saldoAprovadoMinutos: 60, pendentes: 2, minutosPendentes: 15, reprovadas: 1 })
  })
})

describe('formatarMinutos e deslocarMes', () => {
  it.each([
    [90, '+1h30'],
    [-45, '-0h45'],
    [0, '0h00'],
    [720, '+12h00']
  ])('%i -> %s', (minutos, esperado) => {
    expect(formatarMinutos(minutos)).toBe(esperado)
  })

  it('vira o ano nos dois sentidos', () => {
    expect(deslocarMes(2026, 12, 1)).toEqual({ ano: 2027, mes: 1 })
    expect(deslocarMes(2026, 1, -1)).toEqual({ ano: 2025, mes: 12 })
  })
})
