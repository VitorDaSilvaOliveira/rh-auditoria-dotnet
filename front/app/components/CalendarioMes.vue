<script lang="ts" setup>
import { DIAS_DA_SEMANA, NOMES_MESES, deChave, formatarMinutos, type DiaCalendario } from '~/utils/calendario'

// Só desenha a grade que recebe (montada por montarMes) e avisa qual dia foi escolhido.
defineProps<{ semanas: DiaCalendario[][]; selecionado: string | null }>()
const emit = defineEmits<{ selecionar: [dia: DiaCalendario] }>()

const descrever = (dia: DiaCalendario): string => {
  const d = deChave(dia.data)
  const partes = [`${dia.dia} de ${NOMES_MESES[d.getMonth()]!.toLowerCase()}`]
  if (dia.hoje) partes.push('hoje')
  if (dia.feriado) partes.push(dia.feriado.nome)
  else if (dia.fimDeSemana) partes.push('fim de semana')
  const qtd = dia.solicitacoes.length
  if (qtd) partes.push(`${qtd} ${qtd === 1 ? 'solicitação' : 'solicitações'}`)
  return partes.join(', ')
}
</script>

<template>
  <div class="calendario" role="grid" aria-label="Calendário do mês">
    <div class="calendario__linha calendario__titulos" role="row">
      <span v-for="nome in DIAS_DA_SEMANA" :key="nome" role="columnheader" class="calendario__titulo">{{ nome }}</span>
    </div>

    <div v-for="(semana, i) in semanas" :key="i" class="calendario__linha" role="row">
      <button
        v-for="dia in semana"
        :key="dia.data"
        type="button"
        role="gridcell"
        class="dia"
        :class="{
          'dia--fora': !dia.doMes,
          'dia--fds': dia.fimDeSemana,
          'dia--feriado': dia.feriado,
          'dia--hoje': dia.hoje,
          'dia--futuro': dia.futuro,
          'dia--selecionado': dia.data === selecionado
        }"
        :data-data="dia.data"
        :aria-label="descrever(dia)"
        :aria-selected="dia.data === selecionado"
        @click="emit('selecionar', dia)"
      >
        <span class="dia__topo">
          <span class="dia__numero">{{ dia.dia }}</span>
          <span v-if="dia.saldoAprovadoMinutos" class="dia__saldo" :class="dia.saldoAprovadoMinutos > 0 ? 'positivo' : 'negativo'">
            {{ formatarMinutos(dia.saldoAprovadoMinutos) }}
          </span>
        </span>
        <span v-if="dia.feriado" class="dia__feriado" :title="dia.feriado.nome">{{ dia.feriado.nome }}</span>
        <span v-if="dia.solicitacoes.length" class="dia__marcas">
          <span
            v-for="s in dia.solicitacoes"
            :key="s.id"
            class="marca"
            :class="`marca--${s.status.toLowerCase()}`"
            :title="`${s.status}: ${formatarMinutos(s.minutos)}`"
          >
            <span class="marca__texto">{{ formatarMinutos(s.minutos) }}</span>
          </span>
        </span>
      </button>
    </div>
  </div>
</template>

<style scoped>
.calendario {
  display: flex;
  flex-direction: column;
  gap: clamp(0.15rem, 0.45vw, 0.4rem);
  min-width: 0;
}

.calendario__linha {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: clamp(0.15rem, 0.45vw, 0.4rem);
}

.calendario__titulo {
  text-align: center;
  font-size: 0.8em;
  font-weight: 700;
  color: var(--cor-suave);
  text-transform: uppercase;
}

.dia {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  gap: 0.2rem;
  min-width: 0;
  min-height: clamp(3.2rem, 11vh, 6.5rem);
  padding: clamp(0.2rem, 0.5vw, 0.4rem);
  border: 0.0625rem solid var(--cor-borda);
  border-radius: calc(var(--raio) * 0.8);
  background: var(--cor-superficie);
  font: inherit;
  color: inherit;
  text-align: left;
  cursor: pointer;
  overflow: hidden;
}

.dia:hover {
  border-color: var(--cor-primaria);
}

.dia--fds {
  background: var(--cor-fds-fundo);
}

.dia--feriado {
  background: var(--cor-feriado-fundo);
}

.dia--fora {
  opacity: 0.45;
}

.dia--futuro .dia__numero {
  color: var(--cor-suave);
}

.dia--selecionado {
  border-color: var(--cor-primaria);
  box-shadow: inset 0 0 0 0.125rem var(--cor-primaria);
}

.dia__topo {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.2rem;
  min-width: 0;
}

.dia__numero {
  display: inline-grid;
  place-items: center;
  min-width: 1.7em;
  height: 1.7em;
  border-radius: 999rem;
  font-weight: 700;
  font-size: 0.9em;
}

.dia--hoje .dia__numero {
  background: var(--cor-primaria);
  color: #fff;
}

.dia__saldo {
  font-size: 0.72em;
  font-weight: 700;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.positivo {
  color: var(--cor-sucesso);
}

.negativo {
  color: var(--cor-erro);
}

.dia__feriado {
  font-size: 0.7em;
  color: var(--cor-feriado);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.dia__marcas {
  display: flex;
  flex-wrap: wrap;
  gap: 0.15rem;
  margin-top: auto;
  min-width: 0;
}

.marca {
  display: inline-flex;
  max-width: 100%;
  padding: 0 0.35em;
  border-radius: 0.3rem;
  font-size: 0.7em;
  font-weight: 700;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.marca--pendente {
  background: var(--cor-alerta-fundo);
  color: var(--cor-alerta);
}

.marca--aprovada {
  background: var(--cor-sucesso-fundo);
  color: var(--cor-sucesso);
}

.marca--reprovada {
  background: var(--cor-erro-fundo);
  color: var(--cor-erro);
  text-decoration: line-through;
}

.marca--cancelada {
  background: var(--cor-neutro-fundo);
  color: var(--cor-neutro);
  text-decoration: line-through;
}

/* Celular: sem texto dentro do dia; nome do feriado vira só a cor e as solicitações viram pontos */
@media (max-width: 40em) {
  .dia {
    min-height: clamp(2.6rem, 6.5vh, 3.6rem);
  }

  .dia__feriado,
  .dia__saldo,
  .marca__texto {
    display: none;
  }

  .dia__topo {
    justify-content: center;
  }

  .dia__marcas {
    justify-content: center;
  }

  .marca {
    width: 0.5rem;
    height: 0.5rem;
    padding: 0;
    border-radius: 50%;
  }

  .marca--pendente {
    background: var(--cor-alerta);
  }

  .marca--aprovada {
    background: var(--cor-sucesso);
  }

  .marca--reprovada {
    background: var(--cor-erro);
  }

  .marca--cancelada {
    background: var(--cor-neutro);
  }
}
</style>
