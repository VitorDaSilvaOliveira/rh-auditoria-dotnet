import { describe, expect, it } from 'vitest'
import { formatarValor, rotuloCampo } from '~/utils/auditoria'
import { formatarDataHoraUtc, mensagemDeErro, statusDoErro } from '~/utils/formatos'

describe('formatarDataHoraUtc', () => {
  it('sem fuso é tratado como UTC (mesmo resultado que com Z)', () => {
    expect(formatarDataHoraUtc('2026-12-04T12:00:00')).toBe(formatarDataHoraUtc('2026-12-04T12:00:00Z'))
  })

  it('vazio vira traço', () => {
    expect(formatarDataHoraUtc(null)).toBe('—')
  })
})

describe('mensagemDeErro', () => {
  it('usa o detail do ProblemDetails da API', () => {
    expect(mensagemDeErro({ statusCode: 422, data: { title: 'Regra', detail: 'Motivo muito curto.' } })).toBe('Motivo muito curto.')
  })

  it('usa o primeiro erro de validação', () => {
    expect(mensagemDeErro({ statusCode: 400, data: { errors: { Motivo: ['Obrigatório'] } } })).toBe('Obrigatório')
  })

  it('sem resposta = API fora do ar', () => {
    expect(mensagemDeErro(new Error('fetch failed'))).toMatch(/Sem conexão/)
    expect(statusDoErro(new Error('x'))).toBeUndefined()
  })

  it('403 e 409 com texto próprio', () => {
    expect(mensagemDeErro({ statusCode: 403 })).toMatch(/permissão/)
    expect(mensagemDeErro({ statusCode: 409 })).toMatch(/alterou/)
  })
})

describe('auditoria', () => {
  it('formata valores e rótulos', () => {
    expect(formatarValor(null)).toBe('—')
    expect(formatarValor(true)).toBe('Sim')
    expect(formatarValor('***')).toBe('***')
    expect(rotuloCampo('MotivoDecisao')).toBe('Motivo da decisão')
    expect(rotuloCampo('CampoNovo')).toBe('CampoNovo')
  })
})
