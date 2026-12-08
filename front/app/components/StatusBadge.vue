<script lang="ts" setup>
import type { StatusSolicitacao } from '~/utils/calendario'

defineProps<{ status: StatusSolicitacao }>()
</script>

<template>
  <span class="status" :class="`status--${status.toLowerCase()}`">{{ status }}</span>
</template>

<style scoped>
.status {
  display: inline-flex;
  align-items: center;
  white-space: nowrap;
  padding: 0.1em 0.6em;
  border-radius: 999rem;
  font-size: 0.8em;
  font-weight: 700;
}

.status--pendente {
  background: var(--cor-alerta-fundo);
  color: var(--cor-alerta);
}

.status--aprovada {
  background: var(--cor-sucesso-fundo);
  color: var(--cor-sucesso);
}

.status--reprovada {
  background: var(--cor-erro-fundo);
  color: var(--cor-erro);
}

.status--cancelada {
  background: var(--cor-neutro-fundo);
  color: var(--cor-neutro);
}
</style>
