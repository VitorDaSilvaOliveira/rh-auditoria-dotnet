<script lang="ts" setup>
const { sessao, sair, ehGestor } = useSessao()

const encerrar = async () => {
  sair()
  await navigateTo('/login')
}
</script>

<template>
  <div class="casca">
    <header class="topo">
      <NuxtLink to="/" class="topo__marca">Banco de horas</NuxtLink>
      <nav class="topo__nav" aria-label="Principal">
        <NuxtLink to="/" class="topo__link">Meu calendário</NuxtLink>
        <NuxtLink v-if="ehGestor" to="/aprovacoes" class="topo__link">Aprovações</NuxtLink>
      </nav>
      <div class="topo__usuario">
        <span class="topo__nome" :title="sessao?.nome">{{ sessao?.nome }}</span>
        <span class="topo__perfil">{{ sessao?.perfil }}</span>
        <button type="button" class="btn btn--contorno btn--pequeno" @click="encerrar">Sair</button>
      </div>
    </header>
    <main class="conteudo">
      <slot />
    </main>
    <AvisosToast />
  </div>
</template>

<style scoped>
.casca {
  min-height: 100dvh;
  display: flex;
  flex-direction: column;
}

.topo {
  position: sticky;
  top: 0;
  z-index: 20;
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--espaco-p) var(--espaco);
  padding: var(--espaco-p) var(--espaco);
  background: var(--cor-superficie);
  border-bottom: 0.0625rem solid var(--cor-borda);
}

.topo__marca {
  font-weight: 800;
  color: var(--cor-primaria);
  text-decoration: none;
  white-space: nowrap;
}

.topo__nav {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
  flex: 1 1 auto;
}

.topo__link {
  padding: 0.35em 0.75em;
  border-radius: var(--raio);
  color: var(--cor-texto);
  text-decoration: none;
  font-weight: 600;
  white-space: nowrap;
}

.topo__link.router-link-exact-active {
  background: var(--cor-primaria-fundo);
  color: var(--cor-primaria-escura);
}

.topo__usuario {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  min-width: 0;
  margin-left: auto;
}

.topo__nome {
  font-weight: 600;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  max-width: 40vw;
}

.topo__perfil {
  padding: 0.05em 0.55em;
  border-radius: 999rem;
  background: var(--cor-neutro-fundo);
  font-size: 0.8em;
  white-space: nowrap;
}

.conteudo {
  flex: 1 1 auto;
  width: min(80rem, 100%);
  margin: 0 auto;
  padding: var(--espaco);
}

/* Celular: marca + usuário na primeira linha, navegação ocupando a linha de baixo inteira */
@media (max-width: 40em) {
  .topo__nav {
    order: 3;
    flex-basis: 100%;
  }

  .topo__link {
    flex: 1 1 0;
    text-align: center;
  }
}
</style>
