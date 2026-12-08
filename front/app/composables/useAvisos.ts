// Avisos rápidos (toasts) no canto da tela.

export type TipoAviso = 'sucesso' | 'erro' | 'alerta'

export interface Aviso {
  id: number
  tipo: TipoAviso
  texto: string
}

let sequencia = 0

export const useAvisos = () => {
  const avisos = useState<Aviso[]>('avisos', () => [])

  const remover = (id: number) => {
    avisos.value = avisos.value.filter((a) => a.id !== id)
  }

  const mostrar = (tipo: TipoAviso, texto: string, duracaoMs = 5000) => {
    const id = ++sequencia
    avisos.value = [...avisos.value, { id, tipo, texto }]
    setTimeout(() => remover(id), duracaoMs)
  }

  return {
    avisos,
    remover,
    sucesso: (texto: string) => mostrar('sucesso', texto),
    alerta: (texto: string) => mostrar('alerta', texto, 7000),
    erro: (texto: string) => mostrar('erro', texto, 8000)
  }
}
