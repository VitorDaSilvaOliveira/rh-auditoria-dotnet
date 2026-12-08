<script lang="ts" setup>
import { nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'

// Modal acessível: Esc e clique fora fecham, foco vai para o modal, rolagem só no corpo.
// No celular ocupa a tela toda; cabeçalho e botões ficam sempre visíveis.
const props = withDefaults(defineProps<{ aberto: boolean; titulo: string; largo?: boolean }>(), { largo: false })
const emit = defineEmits<{ fechar: [] }>()

const caixa = ref<HTMLElement | null>(null)
const idTitulo = `modal-${useId()}`

const aoTeclar = (e: KeyboardEvent) => {
  if (e.key === 'Escape') emit('fechar')
}

const travarRolagem = (travar: boolean) => {
  document.body.style.overflow = travar ? 'hidden' : ''
  if (travar) document.addEventListener('keydown', aoTeclar)
  else document.removeEventListener('keydown', aoTeclar)
}

watch(
  () => props.aberto,
  async (aberto) => {
    travarRolagem(aberto)
    if (aberto) {
      await nextTick()
      caixa.value?.focus()
    }
  },
  { immediate: true }
)

onBeforeUnmount(() => travarRolagem(false))

// Só fecha se o clique começou E terminou no fundo (arrastar seleção de texto para fora não fecha)
const cliqueNoFundo = ref(false)
</script>

<template>
  <div
    v-if="aberto"
    class="modal-fundo"
    @mousedown="cliqueNoFundo = $event.target === $event.currentTarget"
    @click="cliqueNoFundo && $event.target === $event.currentTarget && emit('fechar')"
  >
    <section
      ref="caixa"
      class="modal"
      :class="{ 'modal--largo': largo }"
      role="dialog"
      aria-modal="true"
      :aria-labelledby="idTitulo"
      tabindex="-1"
    >
      <header class="modal__cabecalho">
        <h2 :id="idTitulo">{{ titulo }}</h2>
        <button type="button" class="btn btn--fantasma btn--pequeno" aria-label="Fechar" @click="emit('fechar')">✕</button>
      </header>
      <div class="modal__corpo">
        <slot />
      </div>
      <footer v-if="$slots.rodape" class="modal__rodape">
        <slot name="rodape" />
      </footer>
    </section>
  </div>
</template>

<style scoped>
.modal-fundo {
  position: fixed;
  inset: 0;
  z-index: 50;
  display: flex;
  align-items: center;
  justify-content: center;
  padding: var(--espaco);
  background: rgb(15 23 42 / 0.5);
}

.modal {
  display: flex;
  flex-direction: column;
  width: min(34rem, 100%);
  max-height: min(90dvh, 52rem);
  background: var(--cor-superficie);
  border-radius: var(--raio);
  box-shadow: 0 1rem 2.5rem rgb(15 23 42 / 0.25);
  outline: none;
}

.modal--largo {
  width: min(52rem, 100%);
}

.modal__cabecalho,
.modal__rodape {
  flex: 0 0 auto;
  display: flex;
  align-items: center;
  gap: var(--espaco-p);
  padding: var(--espaco-p) var(--espaco);
}

.modal__cabecalho {
  justify-content: space-between;
  border-bottom: 0.0625rem solid var(--cor-borda);
}

.modal__cabecalho h2 {
  min-width: 0;
  overflow-wrap: anywhere;
}

.modal__corpo {
  flex: 1 1 auto;
  min-height: 0;
  overflow: auto;
  padding: var(--espaco);
}

.modal__rodape {
  flex-wrap: wrap;
  justify-content: flex-end;
  border-top: 0.0625rem solid var(--cor-borda);
}

@media (max-width: 40em) {
  .modal-fundo {
    padding: 0;
    align-items: stretch;
  }

  .modal,
  .modal--largo {
    width: 100%;
    max-height: none;
    height: 100dvh;
    border-radius: 0;
  }

  .modal__rodape > :deep(*) {
    flex: 1 1 auto;
  }
}
</style>
