import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import CalendarioMes from '~/components/CalendarioMes.vue'
import CartaoSolicitacao from '~/components/CartaoSolicitacao.vue'
import TrilhaAuditoria from '~/components/TrilhaAuditoria.vue'
import type { RegistroAuditoria } from '~/utils/auditoria'
import { montarMes, type Solicitacao } from '~/utils/calendario'

const sol = (parcial: Partial<Solicitacao> = {}): Solicitacao => ({
  id: 7,
  funcionarioId: 3,
  funcionario: 'Ana Silva',
  data: '2026-12-04',
  minutos: 90,
  motivo: 'Fechamento do inventário',
  status: 'Pendente',
  solicitanteId: 3,
  criadaEmUtc: '2026-12-04T21:00:00',
  decisorId: null,
  decididaEmUtc: null,
  motivoDecisao: null,
  podeDecidir: false,
  podeCancelar: false,
  ...parcial
})

describe('CartaoSolicitacao', () => {
  const botoes = (s: Solicitacao, extra = {}) => {
    const w = mount(CartaoSolicitacao, { props: { solicitacao: s, ...extra } })
    return ['aprovar', 'reprovar', 'cancelar', 'trilha'].filter((b) => w.find(`[data-teste="${b}"]`).exists())
  }

  it('gestor que pode decidir vê aprovar/reprovar', () => {
    expect(botoes(sol({ podeDecidir: true }))).toEqual(['aprovar', 'reprovar'])
  })

  it('quem pediu vê só cancelar', () => {
    expect(botoes(sol({ podeCancelar: true }))).toEqual(['cancelar'])
  })

  it('pedido já decidido não tem ação (só a trilha, se pedida)', () => {
    expect(botoes(sol({ status: 'Aprovada' }))).toEqual([])
    expect(botoes(sol({ status: 'Aprovada' }), { mostrarTrilha: true })).toEqual(['trilha'])
  })

  it('emite aprovar e mostra minutos/status', async () => {
    const w = mount(CartaoSolicitacao, { props: { solicitacao: sol({ podeDecidir: true }), mostrarFuncionario: true } })
    expect(w.text()).toContain('Ana Silva')
    expect(w.text()).toContain('+1h30')
    expect(w.text()).toContain('Pendente')
    await w.find('[data-teste="aprovar"]').trigger('click')
    expect(w.emitted('aprovar')).toHaveLength(1)
  })

  it('ocupado desabilita os botões (evita clique duplo)', () => {
    const w = mount(CartaoSolicitacao, { props: { solicitacao: sol({ podeDecidir: true }), ocupado: true } })
    expect(w.find('[data-teste="aprovar"]').attributes('disabled')).toBeDefined()
  })
})

describe('CalendarioMes', () => {
  it('desenha o mês e emite o dia clicado', async () => {
    const semanas = montarMes(2026, 12, [sol({ status: 'Aprovada' })], new Date(2026, 11, 7))
    const w = mount(CalendarioMes, { props: { semanas, selecionado: '2026-12-07' } })

    expect(w.findAll('.dia')).toHaveLength(35)
    expect(w.find('[data-data="2026-12-25"]').classes()).toContain('dia--feriado')
    expect(w.find('[data-data="2026-12-07"]').attributes('aria-selected')).toBe('true')
    expect(w.find('[data-data="2026-12-04"] .marca--aprovada').exists()).toBe(true)

    await w.find('[data-data="2026-12-04"]').trigger('click')
    expect(w.emitted('selecionar')![0]![0]).toMatchObject({ data: '2026-12-04', saldoAprovadoMinutos: 90 })
  })
})

describe('TrilhaAuditoria', () => {
  it('mostra quem alterou e o de -> para', () => {
    const registros: RegistroAuditoria[] = [
      { id: 1, tabela: 'Solicitacoes', chave: '7', acao: 'INSERT', usuario: 'ana.silva', dataHoraUtc: '2026-12-04T21:00:00', alteracoes: { Status: { de: null, para: 'Pendente' } } },
      { id: 2, tabela: 'Solicitacoes', chave: '7', acao: 'UPDATE', usuario: 'bruno.gestor', dataHoraUtc: '2026-12-05T11:00:00', alteracoes: { Status: { de: 'Pendente', para: 'Aprovada' } } }
    ]
    const w = mount(TrilhaAuditoria, { props: { registros } })
    const itens = w.findAll('.trilha__item')
    expect(itens).toHaveLength(2)
    expect(itens[0]!.text()).toContain('Criou')
    expect(itens[1]!.text()).toContain('bruno.gestor')
    expect(itens[1]!.find('.de').text()).toBe('Pendente')
    expect(itens[1]!.find('.para').text()).toBe('Aprovada')
  })
})
