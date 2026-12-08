<script lang="ts" setup>
import {
  NOMES_MESES,
  deslocarMes,
  formatarData,
  formatarMinutos,
  montarMes,
  paraChave,
  resumirMes,
  type DiaCalendario,
  type Solicitacao
} from '~/utils/calendario'
import { mensagemDeErro } from '~/utils/formatos'

// Calendário de frequência do próprio usuário: saldo aprovado por dia, pedidos e feriados.
// Clicar num dia mostra o detalhe; dia passado ou hoje permite pedir ajuste ao gestor.

// VARIÁVEIS ===
const api = useApi()
const { sessao } = useSessao()
const avisos = useAvisos()

const hoje = new Date()
const ano = ref(hoje.getFullYear())
const mes = ref(hoje.getMonth() + 1)
const diaSelecionado = ref<string>(paraChave(hoje))

const solicitacoes = ref<Solicitacao[]>([])
const carregando = ref(false)
const erroCarga = ref('')
const ocupadoId = ref<number | null>(null)

// Modal de nova solicitação
const modalAberto = ref(false)
const tipo = ref<'credito' | 'debito'>('credito')
const horas = ref(1)
const minutos = ref(0)
const motivo = ref('')
const enviando = ref(false)
const erroModal = ref('')

// COMPUTED ===
const minhas = computed(() => solicitacoes.value.filter((s) => s.funcionarioId === sessao.value?.funcionarioId))
const semanas = computed(() => montarMes(ano.value, mes.value, minhas.value, hoje))
const resumo = computed(() => resumirMes(ano.value, mes.value, minhas.value))
const dia = computed<DiaCalendario | null>(() => semanas.value.flat().find((d) => d.data === diaSelecionado.value) ?? null)
const tituloMes = computed(() => `${NOMES_MESES[mes.value - 1]} de ${ano.value}`)
const ehMesAtual = computed(() => ano.value === hoje.getFullYear() && mes.value === hoje.getMonth() + 1)

const totalMinutos = computed(() => (tipo.value === 'debito' ? -1 : 1) * ((Number(horas.value) || 0) * 60 + (Number(minutos.value) || 0)))
const motivoCurto = computed(() => motivo.value.trim().length < 10)
const podeEnviar = computed(
  () => !enviando.value && totalMinutos.value !== 0 && Math.abs(totalMinutos.value) <= 720 && !motivoCurto.value
)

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

const irPara = (delta: number) => {
  const alvo = deslocarMes(ano.value, mes.value, delta)
  ano.value = alvo.ano
  mes.value = alvo.mes
  diaSelecionado.value = paraChave(new Date(alvo.ano, alvo.mes - 1, 1))
}

const irParaHoje = () => {
  ano.value = hoje.getFullYear()
  mes.value = hoje.getMonth() + 1
  diaSelecionado.value = paraChave(hoje)
}

const selecionar = async (d: DiaCalendario) => {
  if (!d.doMes) {
    const [a, m] = d.data.split('-').map(Number)
    ano.value = a!
    mes.value = m!
  }
  diaSelecionado.value = d.data
  // Celular/tela estreita: o detalhe fica abaixo do calendário, então rola até ele
  await nextTick()
  if (!window.matchMedia('(min-width: 64em)').matches) {
    document.getElementById('detalhe-dia')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  }
}

const abrirNova = () => {
  tipo.value = 'credito'
  horas.value = 1
  minutos.value = 0
  motivo.value = ''
  erroModal.value = ''
  modalAberto.value = true
}

const enviarNova = async () => {
  if (!dia.value || !podeEnviar.value) return
  enviando.value = true
  erroModal.value = ''
  try {
    const criada = await api<Solicitacao>('/solicitacoes', {
      method: 'POST',
      body: { data: dia.value.data, minutos: totalMinutos.value, motivo: motivo.value.trim() }
    })
    solicitacoes.value = [...solicitacoes.value, criada]
    modalAberto.value = false
    avisos.sucesso('Pedido enviado para o seu gestor.')
  } catch (e) {
    erroModal.value = mensagemDeErro(e) // regra da API (422) aparece aqui, no próprio modal
  } finally {
    enviando.value = false
  }
}

const cancelar = async (s: Solicitacao) => {
  ocupadoId.value = s.id
  try {
    const atualizada = await api<Solicitacao>(`/solicitacoes/${s.id}/cancelar`, { method: 'POST' })
    solicitacoes.value = solicitacoes.value.map((x) => (x.id === s.id ? atualizada : x))
    avisos.sucesso('Pedido cancelado.')
  } catch (e) {
    avisos.erro(mensagemDeErro(e))
    await carregar()
  } finally {
    ocupadoId.value = null
  }
}

onMounted(carregar)
</script>

<template>
  <div class="pagina">
    <div class="barra">
      <div class="barra__titulo">
        <h1>Meu calendário</h1>
        <p class="texto-suave">Saldo aprovado por dia e pedidos de ajuste de banco de horas.</p>
      </div>
      <div class="navegacao-mes" role="group" aria-label="Trocar mês">
        <button type="button" class="btn btn--contorno" aria-label="Mês anterior" @click="irPara(-1)">‹</button>
        <strong class="navegacao-mes__titulo" aria-live="polite">{{ tituloMes }}</strong>
        <button type="button" class="btn btn--contorno" aria-label="Próximo mês" @click="irPara(1)">›</button>
        <button type="button" class="btn btn--fantasma" :disabled="ehMesAtual" @click="irParaHoje">Hoje</button>
      </div>
    </div>

    <section class="resumo" aria-label="Resumo do mês">
      <div class="cartao indicador">
        <span class="indicador__rotulo">Saldo aprovado no mês</span>
        <strong class="indicador__valor" :class="resumo.saldoAprovadoMinutos >= 0 ? 'positivo' : 'negativo'">
          {{ formatarMinutos(resumo.saldoAprovadoMinutos) }}
        </strong>
      </div>
      <div class="cartao indicador">
        <span class="indicador__rotulo">Aguardando o gestor</span>
        <strong class="indicador__valor">{{ resumo.pendentes }}</strong>
        <span class="texto-suave">{{ formatarMinutos(resumo.minutosPendentes) }} em análise</span>
      </div>
      <div class="cartao indicador">
        <span class="indicador__rotulo">Reprovados no mês</span>
        <strong class="indicador__valor">{{ resumo.reprovadas }}</strong>
      </div>
    </section>

    <p v-if="erroCarga" class="mensagem mensagem--erro" role="alert">
      {{ erroCarga }}
      <button type="button" class="btn btn--contorno btn--pequeno" @click="carregar">Tentar de novo</button>
    </p>

    <div class="area">
      <section class="cartao area__calendario" :aria-busy="carregando">
        <CalendarioMes :semanas="semanas" :selecionado="diaSelecionado" @selecionar="selecionar" />
        <ul class="legenda" aria-label="Legenda">
          <li><span class="ponto ponto--aprovada" />Aprovada</li>
          <li><span class="ponto ponto--pendente" />Pendente</li>
          <li><span class="ponto ponto--reprovada" />Reprovada</li>
          <li><span class="ponto ponto--cancelada" />Cancelada</li>
          <li><span class="quadro quadro--feriado" />Feriado</li>
          <li><span class="quadro quadro--fds" />Fim de semana</li>
        </ul>
      </section>

      <aside v-if="dia" id="detalhe-dia" class="cartao detalhe" aria-labelledby="titulo-dia">
        <div class="detalhe__cabecalho">
          <div>
            <h2 id="titulo-dia">{{ formatarData(dia.data) }}</h2>
            <p v-if="dia.feriado" class="detalhe__feriado">{{ dia.feriado.nome }}</p>
            <p v-else-if="dia.fimDeSemana" class="texto-suave">Fim de semana</p>
          </div>
          <span v-if="dia.saldoAprovadoMinutos" class="detalhe__saldo" :class="dia.saldoAprovadoMinutos > 0 ? 'positivo' : 'negativo'">
            {{ formatarMinutos(dia.saldoAprovadoMinutos) }}
          </span>
        </div>

        <div v-if="dia.solicitacoes.length" class="detalhe__lista">
          <CartaoSolicitacao
            v-for="s in dia.solicitacoes"
            :key="s.id"
            :solicitacao="s"
            :ocupado="ocupadoId === s.id"
            @cancelar="cancelar(s)"
          />
        </div>
        <p v-else class="texto-suave">Nenhum pedido neste dia.</p>

        <p v-if="dia.futuro" class="mensagem mensagem--info">Ajuste só para hoje ou dias que já passaram.</p>
        <button v-else type="button" class="btn btn--primario" @click="abrirNova">
          <span aria-hidden="true">＋</span> Pedir ajuste neste dia
        </button>
      </aside>
    </div>

    <ModalBase :aberto="modalAberto" :titulo="`Pedir ajuste · ${dia ? formatarData(dia.data) : ''}`" @fechar="modalAberto = false">
      <form id="form-nova" class="formulario" novalidate @submit.prevent="enviarNova">
        <p v-if="dia?.feriado || dia?.fimDeSemana" class="mensagem mensagem--alerta">
          {{ dia?.feriado ? `${dia.feriado.nome}.` : 'Fim de semana.' }} Confira se é este o dia certo.
        </p>

        <fieldset class="tipo">
          <legend class="campo__rotulo">Tipo</legend>
          <label class="tipo__opcao" :class="{ 'tipo__opcao--ativa': tipo === 'credito' }">
            <input v-model="tipo" type="radio" value="credito" /> Crédito (fiquei a mais)
          </label>
          <label class="tipo__opcao" :class="{ 'tipo__opcao--ativa': tipo === 'debito' }">
            <input v-model="tipo" type="radio" value="debito" /> Débito (saí antes / faltei)
          </label>
        </fieldset>

        <div class="lado-a-lado">
          <label class="campo">
            <span class="campo__rotulo">Horas</span>
            <input v-model.number="horas" class="entrada" type="number" min="0" max="12" inputmode="numeric" />
          </label>
          <label class="campo">
            <span class="campo__rotulo">Minutos</span>
            <input v-model.number="minutos" class="entrada" type="number" min="0" max="59" step="5" inputmode="numeric" />
          </label>
        </div>
        <p class="campo__ajuda">
          Total: <strong :class="totalMinutos >= 0 ? 'positivo' : 'negativo'">{{ formatarMinutos(totalMinutos) }}</strong>
          (máximo de 12h por pedido)
        </p>

        <label class="campo">
          <span class="campo__rotulo">Motivo</span>
          <textarea v-model="motivo" class="entrada" maxlength="500" placeholder="Ex.: fechamento do inventário até 19h" />
          <span class="campo__ajuda" :class="{ negativo: motivo && motivoCurto }">
            {{ motivo.trim().length }}/500 · mínimo de 10 caracteres
          </span>
        </label>

        <p v-if="erroModal" class="mensagem mensagem--erro" role="alert">{{ erroModal }}</p>
      </form>

      <template #rodape>
        <button type="button" class="btn btn--contorno" @click="modalAberto = false">Voltar</button>
        <button type="submit" form="form-nova" class="btn btn--primario" :disabled="!podeEnviar">
          {{ enviando ? 'Enviando…' : 'Enviar ao gestor' }}
        </button>
      </template>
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

.navegacao-mes {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
}

.navegacao-mes__titulo {
  min-width: 9.5em;
  text-align: center;
  white-space: nowrap;
}

.resumo {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 12rem), 1fr));
  gap: var(--espaco-p);
}

.indicador {
  display: flex;
  flex-direction: column;
  gap: 0.15rem;
  padding: var(--espaco-p) var(--espaco);
}

.indicador__rotulo {
  font-size: 0.85em;
  color: var(--cor-suave);
}

.indicador__valor {
  font-size: clamp(1.25rem, 1rem + 1vw, 1.6rem);
}

.positivo {
  color: var(--cor-sucesso);
}

.negativo {
  color: var(--cor-erro);
}

.area {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: var(--espaco);
  align-items: start;
}

@media (min-width: 64em) {
  .area {
    grid-template-columns: minmax(0, 1fr) minmax(18rem, 24rem);
  }

  .detalhe {
    position: sticky;
    top: 4.5rem;
  }
}

.area__calendario {
  display: flex;
  flex-direction: column;
  gap: var(--espaco-p);
  padding: var(--espaco-p);
}

.legenda {
  display: flex;
  flex-wrap: wrap;
  gap: 0.3rem 1rem;
  margin: 0;
  padding: 0;
  list-style: none;
  font-size: 0.82em;
  color: var(--cor-suave);
}

.legenda li {
  display: inline-flex;
  align-items: center;
  gap: 0.35rem;
  white-space: nowrap;
}

.ponto,
.quadro {
  display: inline-block;
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 50%;
}

.quadro {
  border-radius: 0.2rem;
  border: 0.0625rem solid var(--cor-borda);
}

.ponto--aprovada {
  background: var(--cor-sucesso);
}

.ponto--pendente {
  background: var(--cor-alerta);
}

.ponto--reprovada {
  background: var(--cor-erro);
}

.ponto--cancelada {
  background: var(--cor-neutro);
}

.quadro--feriado {
  background: var(--cor-feriado-fundo);
}

.quadro--fds {
  background: var(--cor-fds-fundo);
}

.detalhe {
  scroll-margin-top: 7rem; /* não fica atrás do topo fixo */
  display: flex;
  flex-direction: column;
  gap: var(--espaco-p);
}

.detalhe__cabecalho {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.5rem;
}

.detalhe__feriado {
  color: var(--cor-feriado);
  font-weight: 600;
}

.detalhe__saldo {
  font-weight: 800;
  font-size: 1.15em;
  white-space: nowrap;
}

.detalhe__lista {
  display: flex;
  flex-direction: column;
  gap: var(--espaco-p);
}

.formulario {
  display: flex;
  flex-direction: column;
  gap: var(--espaco);
}

.tipo {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin: 0;
  padding: 0;
  border: 0;
}

.tipo legend {
  margin-bottom: 0.3rem;
}

.tipo__opcao {
  flex: 1 1 12rem;
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.55rem 0.75rem;
  border: 0.0625rem solid var(--cor-borda);
  border-radius: var(--raio);
  cursor: pointer;
}

.tipo__opcao--ativa {
  border-color: var(--cor-primaria);
  background: var(--cor-primaria-fundo);
}

.lado-a-lado {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 8rem), 1fr));
  gap: var(--espaco-p);
}
</style>
