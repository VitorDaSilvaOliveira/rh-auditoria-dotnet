<script lang="ts" setup>
import { formatarData, formatarMinutos, type Solicitacao } from '~/utils/calendario'
import { formatarDataHoraUtc } from '~/utils/formatos'
import StatusBadge from './StatusBadge.vue'

// Os botões seguem o que a API mandou (podeDecidir / podeCancelar): a tela não recalcula a regra.
withDefaults(
  defineProps<{ solicitacao: Solicitacao; mostrarFuncionario?: boolean; mostrarTrilha?: boolean; ocupado?: boolean }>(),
  { mostrarFuncionario: false, mostrarTrilha: false, ocupado: false }
)
const emit = defineEmits<{ aprovar: []; reprovar: []; cancelar: []; trilha: [] }>()
</script>

<template>
  <article class="sol" :class="`sol--${solicitacao.status.toLowerCase()}`">
    <header class="sol__cabecalho">
      <div class="sol__quem">
        <strong v-if="mostrarFuncionario" class="sol__nome" :title="solicitacao.funcionario">{{ solicitacao.funcionario }}</strong>
        <span class="sol__data">{{ formatarData(solicitacao.data) }}</span>
      </div>
      <span class="sol__minutos" :class="solicitacao.minutos > 0 ? 'positivo' : 'negativo'">
        {{ formatarMinutos(solicitacao.minutos) }}
      </span>
      <StatusBadge :status="solicitacao.status" />
    </header>

    <p class="sol__motivo">{{ solicitacao.motivo }}</p>
    <p v-if="solicitacao.motivoDecisao" class="sol__decisao">
      <strong>Motivo da decisão:</strong> {{ solicitacao.motivoDecisao }}
    </p>
    <p class="sol__meta">
      Pedida em {{ formatarDataHoraUtc(solicitacao.criadaEmUtc) }}
      <template v-if="solicitacao.decididaEmUtc"> · {{ solicitacao.status === 'Cancelada' ? 'cancelada' : 'decidida' }} em {{ formatarDataHoraUtc(solicitacao.decididaEmUtc) }}</template>
    </p>

    <footer v-if="solicitacao.podeDecidir || solicitacao.podeCancelar || mostrarTrilha" class="barra-botoes sol__acoes">
      <button
        v-if="solicitacao.podeDecidir"
        type="button"
        class="btn btn--sucesso btn--pequeno"
        data-teste="aprovar"
        :disabled="ocupado"
        @click="emit('aprovar')"
      >
        <span aria-hidden="true">✓</span> Aprovar
      </button>
      <button
        v-if="solicitacao.podeDecidir"
        type="button"
        class="btn btn--perigo btn--pequeno"
        data-teste="reprovar"
        :disabled="ocupado"
        @click="emit('reprovar')"
      >
        <span aria-hidden="true">✕</span> Reprovar
      </button>
      <button
        v-if="solicitacao.podeCancelar"
        type="button"
        class="btn btn--contorno btn--pequeno"
        data-teste="cancelar"
        :disabled="ocupado"
        @click="emit('cancelar')"
      >
        Cancelar pedido
      </button>
      <button v-if="mostrarTrilha" type="button" class="btn btn--fantasma btn--pequeno" data-teste="trilha" @click="emit('trilha')">
        <span aria-hidden="true">🕘</span> Ver trilha
      </button>
    </footer>
  </article>
</template>

<style scoped>
.sol {
  display: flex;
  flex-direction: column;
  gap: 0.45rem;
  padding: var(--espaco-p) var(--espaco);
  border: 0.0625rem solid var(--cor-borda);
  border-left: 0.3rem solid var(--cor-borda);
  border-radius: var(--raio);
  background: var(--cor-superficie);
  min-width: 0;
}

.sol--pendente {
  border-left-color: var(--cor-alerta);
}

.sol--aprovada {
  border-left-color: var(--cor-sucesso);
}

.sol--reprovada {
  border-left-color: var(--cor-erro);
}

.sol--cancelada {
  border-left-color: var(--cor-neutro);
}

.sol__cabecalho {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.3rem 0.75rem;
}

.sol__quem {
  display: flex;
  flex-direction: column;
  flex: 1 1 10rem;
  min-width: 0;
}

.sol__nome {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sol__data {
  color: var(--cor-suave);
  font-size: 0.92em;
}

.sol__minutos {
  font-weight: 800;
  font-size: 1.1em;
  white-space: nowrap;
}

.positivo {
  color: var(--cor-sucesso);
}

.negativo {
  color: var(--cor-erro);
}

.sol__motivo,
.sol__decisao {
  overflow-wrap: anywhere;
}

.sol__decisao {
  font-size: 0.92em;
  color: var(--cor-erro);
}

.sol--aprovada .sol__decisao {
  color: var(--cor-sucesso);
}

.sol__meta {
  font-size: 0.82em;
  color: var(--cor-suave);
}

.sol__acoes {
  padding-top: 0.2rem;
}
</style>
