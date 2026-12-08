// Sem sessão -> login. Página marcada com perfil 'Gestor' -> só gestor entra.
// A tela só esconde; quem garante de verdade é a API (policy "Gestor" e regras do serviço).

export default defineNuxtRouteMiddleware((to) => {
  const { sessao } = useSessao()

  if (!sessao.value) {
    return to.path === '/login' ? undefined : navigateTo('/login')
  }
  if (to.path === '/login') {
    return navigateTo('/')
  }
  if (to.meta.perfil === 'Gestor' && sessao.value.perfil !== 'Gestor') {
    return navigateTo('/')
  }
})
