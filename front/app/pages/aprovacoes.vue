<script lang="ts" setup>
import type { RegistroAuditoria } from '~/utils/auditoria'
import { formatarData, formatarMinutos, type Solicitacao } from '~/utils/calendario'
import { mensagemDeErro, statusDoErro } from '~/utils/formatos'

// Fila do gestor: pedidos da equipe direta. Quem pode decidir vem da API (podeDecidir);
// a tela só mostra/esconde. Conflito (409 = alguém decidiu antes) recarrega a fila.
definePageMeta({ perfil: 'Gestor' })

// INTERFACES ===
type Filtro = 'pendentes' | 'decididas' | 'todas'

// VARIÁVEIS ===
const api = useApi()
const { sessao } = useSessao()
const avisos = useAvisos()

const solicitacoes = ref<Solicitacao[]>([])
const carregando = ref(false)
const erroCarga = ref('')
const ocupadoId = ref<number | null>(null)
const filtro = ref<Filtro>('pendentes')
const busca = ref('')

// Reprovação (motivo obrigatório)
const reprovando = ref<Solicitacao | null>(null)
const motivoReprovacao = ref('')
const erroReprovacao = ref('')

// Trilha de auditoria
const trilhaDe = ref<Solicitacao | null>(null)
const trilha = ref<RegistroAuditoria[]>([])
const carregandoTrilha = ref(false)
const erroTrilha = ref('')

// COMPUTED ===
const daEquipe = computed(() => solicitacoes.value.filter((s) => s.funcionarioId !== sessao.value?.funcionarioId))

const contagem = computed(() => ({
  pendentes: daEquipe.value.filter((s) => s.status === 'Pendente').length,
  decididas: daEquipe.value.filter((s) => s.status !== 'Pendente').length,
  todas: daEquipe.value.length
}))

const minutosPendentes = computed(() =>
  daEquipe.value.filter((s) => s.status === 'Pendente').reduce((t, s) => t + s.minutos, 0)
)

const lista = computed(() => {
  const termo = busca.value.trim().toLocaleLowerCase('pt-BR')
  return daEquipe.value
    .filter((s) => {
      if (filtro.value === 'pendentes' && s.status !== 'Pendente') return false
      if (filtro.value === 'decididas' && s.status === 'Pendente') return false
      return !termo || s.funcionario.toLocaleLowerCase('pt-BR').includes(termo) || s.motivo.toLocaleLowerCase('pt-BR').includes(termo)
    })
    .sort((a, b) =>
      // pendentes primeiro, do dia mais antigo; decididas, da decisão mais recente
      a.status === 'Pendente' && b.status === 'Pendente'
        ? a.data.localeCompare(b.data)
        : a.status === 'Pendente'
          ? -1
          : b.status === 'Pendente'
            ? 1
            : (b.decididaEmUtc ?? '').localeCompare(a.decididaEmUtc ?? '')
    )
})

const filtros: { valor: Filtro; rotulo: string }[] = [
  { valor: 'pendentes', rotulo: 'Pendentes' },
  { valor: 'decididas', rotulo: 'Decididas' },
  { valor: 'todas', rotulo: 'Todas' }
]

// MÉTODOS ===
const carregar = async () => {
  carregando.value = true
  erroCarga.value = ''
  try {
    solicitacoes.value = await api<Solicitacao[]>('/solicitacoes')
  } catch (e) {
    erroCarga.value = mensagemDeErro(e)
  } finally {
    carregando.value = false
  }
}

const substituir = (atualizada: Solicitacao) => {
  solicitacoes.value = solicitacoes.value.map((s) => (s.id === atualizada.id ? atualizada : s))
}

// A tela pode estar velha (outra aba/pessoa decidiu ou o colaborador cancelou): em qualquer erro
// de decisão recarrega a fila, para o cartão não ficar mostrando "Pendente" com botões que já não valem.
const tratarErroDecisao = async (e: unknown) => {
  if (statusDoErro(e) === 409) {
    avisos.alerta('Este pedido mudou enquanto você olhava (decidido ou cancelado). A fila foi atualizada.')
  } else {
    avisos.erro(mensagemDeErro(e))
  }
  await carregar()
}

const aprovar = async (s: Solicitacao) => {
  ocupadoId.value = s.id
  try {
    substituir(await api<Solicitacao>(`/solicitacoes/${s.id}/aprovar`, { method: 'POST' }))
    avisos.sucesso(`Aprovado: ${formatarMinutos(s.minutos)} para ${s.funcionario} em ${formatarData(s.data)}.`)
  } catch (e) {
    await tratarErroDecisao(e)
  } finally {
    ocupadoId.value = null
  }
}

const abrirReprovacao = (s: Solicitacao) => {
  reprovando.value = s
  motivoReprovacao.value = ''
  erroReprovacao.value = ''
}

const confirmarReprovacao = async () => {
  const s = reprovando.value
  if (!s) return
  if (motivoReprovacao.value.trim().length < 10) {
    erroReprovacao.value = 'Explique o motivo (mínimo de 10 caracteres): o colaborador vai ver.'
    return
  }
  ocupadoId.value = s.id
  try {
    substituir(
      await api<Solicitacao>(`/solicitacoes/${s.id}/reprovar`, { method: 'POST', body: { motivo: motivoReprovacao.value.trim() } })
    )
    reprovando.value = null
    avisos.sucesso(`Reprovado o pedido de ${s.funcionario}.`)
  } catch (e) {
    if (statusDoErro(e) === 422) erroReprovacao.value = mensagemDeErro(e)
    else {
      reprovando.value = null
      await tratarErroDecisao(e)
    }
  } finally {
    ocupadoId.value = null
  }
}

const verTrilha = async (s: Solicitacao) => {
  trilhaDe.value = s
  trilha.value = []
  erroTrilha.value = ''
  carregandoTrilha.value = true
  try {
    trilha.value = await api<RegistroAuditoria[]>(`/auditoria/Solicitacoes/${s.id}`)
  } catch (e) {
    erroTrilha.value = mensagemDeErro(e)
  } finally {
    carregandoTrilha.value = false
  }
}

onMounted(carregar)
</script>

<template>
  <div class="pagina">
    <div class="barra">
      <div class="barra__titulo">
        <h1>Aprovações da equipe</h1>
        <p class="texto-suave">Pedidos de ajuste de banco de horas de quem responde diretamente a você.</p>
      </div>
      <button type="button" class="btn btn--contorno" :disabled="carregando" @click="carregar">
        <span aria-hidden="true">⟳</span> {{ carregando ? 'Atualizando…' : 'Atualizar' }}
      </button>
    </div>

    <div class="filtros">
      <div class="abas" role="tablist" aria-label="Filtrar por situação">
        <button
          v-for="f in filtros"
          :key="f.valor"
          type="button"
          role="tab"
          class="aba"
          :class="{ 'aba--ativa': filtro === f.valor }"
          :aria-selected="filtro === f.valor"
          @click="filtro = f.valor"
        >
          {{ f.rotulo }} <span class="aba__qtd">{{ contagem[f.valor] }}</span>
        </button>
      </div>
      <label class="campo busca">
        <span class="sr-only">Buscar por nome ou motivo</span>
        <input v-model="busca" class="entrada" type="search" placeholder="Buscar por nome ou motivo" />
      </label>
    </div>

    <p v-if="contagem.pendentes" class="mensagem mensagem--alerta">
      {{ contagem.pendentes }} {{ contagem.pendentes === 1 ? 'pedido aguardando' : 'pedidos aguardando' }} você
      ({{ formatarMinutos(minutosPendentes) }} no total).
    </p>

    <p v-if="erroCarga" class="mensagem mensagem--erro" role="alert">
      {{ erroCarga }}
      <button type="button" class="btn btn--contorno btn--pequeno" @click="carregar">Tentar de novo</button>
    </p>

    <section class="lista" :aria-busy="carregando" aria-label="Pedidos">
      <CartaoSolicitacao
        v-for="s in lista"
        :key="s.id"
        :solicitacao="s"
        mostrar-funcionario
        mostrar-trilha
        :ocupado="ocupadoId === s.id"
        @aprovar="aprovar(s)"
        @reprovar="abrirReprovacao(s)"
        @trilha="verTrilha(s)"
      />
      <p v-if="!lista.length && !carregando" class="cartao vazio">
        {{ filtro === 'pendentes' ? 'Nada aguardando sua decisão.' : 'Nenhum pedido encontrado.' }}
      </p>
    </section>

    <ModalBase
      :aberto="!!reprovando"
      :titulo="`Reprovar pedido de ${reprovando?.funcionario ?? ''}`"
      @fechar="reprovando = null"
    >
      <form v-if="reprovando" id="form-reprovar" class="formulario" novalidate @submit.prevent="confirmarReprovacao">
        <p>
          {{ formatarData(reprovando.data) }} · <strong>{{ formatarMinutos(reprovando.minutos) }}</strong>
        </p>
        <p class="texto-suave citacao">“{{ reprovando.motivo }}”</p>
        <label class="campo">
          <span class="campo__rotulo">Motivo da reprovação</span>
          <textarea v-model="motivoReprovacao" class="entrada" maxlength="500" placeholder="Ex.: sem registro de ponto depois das 18h" />
          <span class="campo__ajuda">Obrigatório (mínimo de 10 caracteres). Fica na trilha de auditoria.</span>
        </label>
        <p v-if="erroReprovacao" class="mensagem mensagem--erro" role="alert">{{ erroReprovacao }}</p>
      </form>
      <template #rodape>
        <button type="button" class="btn btn--contorno" @click="reprovando = null">Voltar</button>
        <button type="submit" form="form-reprovar" class="btn btn--perigo" :disabled="ocupadoId !== null">
          <span aria-hidden="true">✕</span> Reprovar
        </button>
      </template>
    </ModalBase>

    <ModalBase
      :aberto="!!trilhaDe"
      :titulo="`Trilha do pedido #${trilhaDe?.id ?? ''}`"
      largo
      @fechar="trilhaDe = null"
    >
      <p v-if="trilhaDe" class="texto-suave trilha-resumo">
        {{ trilhaDe.funcionario }} · {{ formatarData(trilhaDe.data) }} · {{ formatarMinutos(trilhaDe.minutos) }}
      </p>
      <p v-if="carregandoTrilha" class="vazio">Carregando…</p>
      <p v-else-if="erroTrilha" class="mensagem mensagem--erro" role="alert">{{ erroTrilha }}</p>
      <TrilhaAuditoria v-else :registros="trilha" />
    </ModalBase>
  </div>
</template>

<style scoped>
.pagina {
  display: flex;
  flex-direction: column;
  gap: var(--espaco);
}

.barra {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--espaco-p) var(--espaco);
}

.barra__titulo {
  min-width: 0;
}

.filtros {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--espaco-p);
}

.abas {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
  padding: 0.25rem;
  border-radius: var(--raio);
  background: var(--cor-neutro-fundo);
}

.aba {
  display: inline-flex;
  align-items: center;
  gap: 0.4rem;
  white-space: nowrap;
  min-height: 2.2rem;
  padding: 0.3em 0.85em;
  border: 0;
  border-radius: calc(var(--raio) * 0.8);
  background: transparent;
  font: inherit;
  font-weight: 600;
  color: var(--cor-suave);
  cursor: pointer;
}

@media (pointer: coarse) {
  .aba {
    min-height: 2.75rem;
  }
}

.aba--ativa {
  background: var(--cor-superficie);
  color: var(--cor-texto);
  box-shadow: var(--sombra);
}

.aba__qtd {
  min-width: 1.5em;
  padding: 0 0.4em;
  border-radius: 999rem;
  background: var(--cor-borda);
  font-size: 0.8em;
  text-align: center;
}

.busca {
  flex: 1 1 14rem;
}

.lista {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 22rem), 1fr));
  gap: var(--espaco-p);
  align-items: start;
}

.formulario {
  display: flex;
  flex-direction: column;
  gap: var(--espaco);
}

.citacao {
  overflow-wrap: anywhere;
  font-style: italic;
}

.trilha-resumo {
  margin-bottom: var(--espaco);
}

@media (max-width: 40em) {
  .abas {
    width: 100%;
  }

  .aba {
    flex: 1 1 0;
    justify-content: center;
  }
}
</style>
