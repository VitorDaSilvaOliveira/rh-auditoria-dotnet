<script lang="ts" setup>
const { avisos, remover } = useAvisos()
</script>

<template>
  <div class="avisos" aria-live="polite">
    <div v-for="a in avisos" :key="a.id" class="aviso" :class="`aviso--${a.tipo}`" role="status">
      <span class="aviso__texto">{{ a.texto }}</span>
      <button type="button" class="btn btn--fantasma btn--pequeno" aria-label="Fechar aviso" @click="remover(a.id)">✕</button>
    </div>
  </div>
</template>

<style scoped>
.avisos {
  position: fixed;
  right: var(--espaco);
  bottom: var(--espaco);
  z-index: 60;
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  width: min(24rem, calc(100vw - 2 * var(--espaco)));
}

.aviso {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.5rem 0.5rem 0.5rem 0.9rem;
  border-radius: var(--raio);
  box-shadow: 0 0.4rem 1.2rem rgb(15 23 42 / 0.18);
  color: #fff;
}

.aviso__texto {
  flex: 1 1 auto;
  min-width: 0;
  overflow-wrap: anywhere;
}

.aviso--sucesso {
  background: var(--cor-sucesso);
}

.aviso--erro {
  background: var(--cor-erro);
}

.aviso--alerta {
  background: var(--cor-alerta);
}
</style>
