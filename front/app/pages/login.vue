<script lang="ts" setup>
import type { Sessao } from '~/composables/useSessao'
import { mensagemDeErro, statusDoErro } from '~/utils/formatos'

definePageMeta({ layout: false })

// INTERFACES ===
interface UsuarioDemo {
  login: string
  quem: string
}

// VARIÁVEIS ===
const api = useApi()
const { entrar } = useSessao()
const config = useRuntimeConfig()

const login = ref('')
const senha = ref('')
const enviando = ref(false)
const erro = ref('')

// Usuários criados pela carga inicial da API (só em Development / modo demo)
const modoDemo = computed(() => config.public.modoDemo !== false) // Nuxt já converte "false" da env em boolean
const SENHA_DEMO = 'Senha@123'
const usuariosDemo: UsuarioDemo[] = [
  { login: 'ana.silva', quem: 'Colaboradora · equipe do Bruno' },
  { login: 'carlos.souza', quem: 'Colaborador · equipe do Bruno' },
  { login: 'bruno.gestor', quem: 'Gestor de Ana e Carlos' },
  { login: 'elisa.gestora', quem: 'Gestora do Bruno' }
]

// MÉTODOS ===
const enviar = async () => {
  erro.value = ''
  if (!login.value.trim() || !senha.value) {
    erro.value = 'Informe login e senha.'
    return
  }
  enviando.value = true
  try {
    const resposta = await api<Sessao>('/auth/login', {
      method: 'POST',
      body: { login: login.value.trim(), senha: senha.value }
    })
    entrar(resposta)
    await navigateTo(resposta.perfil === 'Gestor' ? '/aprovacoes' : '/')
  } catch (e) {
    erro.value = statusDoErro(e) === 401 ? 'Login ou senha inválidos.' : mensagemDeErro(e)
  } finally {
    enviando.value = false
  }
}

const usarDemo = (u: UsuarioDemo) => {
  login.value = u.login
  senha.value = SENHA_DEMO
  enviar()
}
</script>

<template>
  <div class="tela-login">
    <form class="cartao formulario" novalidate @submit.prevent="enviar">
      <div>
        <h1>Banco de horas</h1>
        <p class="texto-suave">Ajustes de ponto com aprovação do gestor e trilha de auditoria.</p>
      </div>

      <label class="campo">
        <span class="campo__rotulo">Login</span>
        <input v-model="login" class="entrada" autocomplete="username" autocapitalize="none" spellcheck="false" />
      </label>
      <label class="campo">
        <span class="campo__rotulo">Senha</span>
        <input v-model="senha" class="entrada" type="password" autocomplete="current-password" />
      </label>

      <p v-if="erro" class="mensagem mensagem--erro" role="alert">{{ erro }}</p>

      <button type="submit" class="btn btn--primario" :disabled="enviando">
        {{ enviando ? 'Entrando…' : 'Entrar' }}
      </button>

      <section v-if="modoDemo" class="demo" aria-labelledby="titulo-demo">
        <h2 id="titulo-demo" class="demo__titulo">Ambiente de demonstração — entrar como:</h2>
        <div class="demo__lista">
          <button
            v-for="u in usuariosDemo"
            :key="u.login"
            type="button"
            class="btn btn--contorno demo__usuario"
            :disabled="enviando"
            @click="usarDemo(u)"
          >
            <span class="demo__login">{{ u.login }}</span>
            <span class="demo__quem">{{ u.quem }}</span>
          </button>
        </div>
      </section>
    </form>
  </div>
</template>

<style scoped>
.tela-login {
  min-height: 100dvh;
  display: grid;
  place-items: center;
  padding: var(--espaco);
}

.formulario {
  width: min(28rem, 100%);
  display: flex;
  flex-direction: column;
  gap: var(--espaco);
}

.demo {
  display: flex;
  flex-direction: column;
  gap: 0.5rem;
  padding-top: var(--espaco-p);
  border-top: 0.0625rem dashed var(--cor-borda);
}

.demo__titulo {
  font-size: 0.9em;
  color: var(--cor-suave);
}

.demo__lista {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 11rem), 1fr));
  gap: 0.5rem;
}

/* Aqui o botão tem 2 linhas de propósito (login + papel), não ícone + texto */
.demo__usuario {
  flex-direction: column;
  align-items: flex-start;
  white-space: normal;
  text-align: left;
  font-weight: 400;
  min-width: 0;
}

.demo__login {
  font-weight: 700;
}

.demo__quem {
  font-size: 0.82em;
  color: var(--cor-suave);
}
</style>
