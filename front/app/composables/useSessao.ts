// Sessão do usuário logado: useState (reativo no app todo) + localStorage (sobrevive ao F5).
// Projeto de estudo: em produção eu preferiria cookie httpOnly emitido pela API, longe do JS.

export type Perfil = 'Colaborador' | 'Gestor'

export interface Sessao {
  token: string
  id: number
  funcionarioId: number | null
  login: string
  nome: string
  perfil: Perfil
}

const CHAVE = 'rh-auditoria:sessao'

const lerSalva = (): Sessao | null => {
  try {
    const texto = localStorage.getItem(CHAVE)
    return texto ? (JSON.parse(texto) as Sessao) : null
  } catch {
    return null // modo privado/bloqueado: segue sem persistir
  }
}

export const useSessao = () => {
  const sessao = useState<Sessao | null>('sessao', lerSalva)

  const entrar = (nova: Sessao) => {
    sessao.value = nova
    try {
      localStorage.setItem(CHAVE, JSON.stringify(nova))
    } catch {
      /* ignora */
    }
  }

  const sair = () => {
    sessao.value = null
    try {
      localStorage.removeItem(CHAVE)
    } catch {
      /* ignora */
    }
  }

  const ehGestor = computed(() => sessao.value?.perfil === 'Gestor')

  return { sessao, entrar, sair, ehGestor }
}
