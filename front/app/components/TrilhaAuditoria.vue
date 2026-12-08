<script lang="ts" setup>
import { descreverAcao, formatarValor, rotuloCampo, type RegistroAuditoria } from '~/utils/auditoria'
import { formatarDataHoraUtc } from '~/utils/formatos'

// Linha do tempo: quem fez, quando, o quê (campo: de -> para). Valores sensíveis já chegam mascarados.
defineProps<{ registros: RegistroAuditoria[] }>()
</script>

<template>
  <p v-if="!registros.length" class="vazio">Nenhum registro na trilha.</p>
  <ol v-else class="trilha">
    <li v-for="r in registros" :key="r.id" class="trilha__item" :class="`trilha__item--${r.acao.toLowerCase()}`">
      <div class="trilha__cabecalho">
        <strong>{{ descreverAcao(r.acao) }}</strong>
        <span>por <strong>{{ r.usuario }}</strong></span>
        <time class="texto-suave" :datetime="r.dataHoraUtc">{{ formatarDataHoraUtc(r.dataHoraUtc) }}</time>
      </div>
      <table class="trilha__campos">
        <thead>
          <tr>
            <th scope="col">Campo</th>
            <th v-if="r.acao !== 'INSERT'" scope="col">De</th>
            <th scope="col">{{ r.acao === 'INSERT' ? 'Valor' : 'Para' }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="(alteracao, campo) in r.alteracoes" :key="campo">
            <td :title="String(campo)">{{ rotuloCampo(String(campo)) }}</td>
            <td v-if="r.acao !== 'INSERT'" class="de" :title="formatarValor(alteracao.de)">{{ formatarValor(alteracao.de) }}</td>
            <td class="para" :title="formatarValor(alteracao.para)">{{ formatarValor(alteracao.para) }}</td>
          </tr>
        </tbody>
      </table>
    </li>
  </ol>
</template>

<style scoped>
.trilha {
  list-style: none;
  margin: 0;
  padding: 0 0 0 1rem;
  border-left: 0.15rem solid var(--cor-borda);
  display: flex;
  flex-direction: column;
  gap: var(--espaco);
}

.trilha__item {
  position: relative;
  min-width: 0;
}

.trilha__item::before {
  content: '';
  position: absolute;
  left: -1.42rem;
  top: 0.3rem;
  width: 0.7rem;
  height: 0.7rem;
  border-radius: 50%;
  background: var(--cor-primaria);
  border: 0.15rem solid var(--cor-superficie);
}

.trilha__item--delete::before {
  background: var(--cor-erro);
}

.trilha__cabecalho {
  display: flex;
  flex-wrap: wrap;
  gap: 0.2rem 0.6rem;
  margin-bottom: 0.4rem;
}

.trilha__campos {
  width: 100%;
  table-layout: fixed;
  border-collapse: collapse;
  font-size: clamp(0.78rem, 0.74rem + 0.2vw, 0.9rem);
}

.trilha__campos th,
.trilha__campos td {
  padding: 0.3rem 0.45rem;
  border-bottom: 0.0625rem solid var(--cor-borda);
  text-align: left;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.trilha__campos th {
  font-size: 0.85em;
  color: var(--cor-suave);
}

.trilha__campos th:first-child {
  width: 34%;
}

.de {
  color: var(--cor-erro);
  text-decoration: line-through;
}

.para {
  color: var(--cor-sucesso);
  font-weight: 600;
}

/* Celular: valores podem quebrar linha em vez de cortar */
@media (max-width: 40em) {
  .trilha__campos td {
    white-space: normal;
    overflow-wrap: anywhere;
  }
}
</style>
