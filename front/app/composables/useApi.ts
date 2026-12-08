// Cliente HTTP único: base da API, token Bearer e 401 -> volta para o login.

export const useApi = () => {
  const config = useRuntimeConfig()
  const { sessao, sair } = useSessao()

  return $fetch.create({
    baseURL: config.public.apiBase as string,
    onRequest({ options }) {
      const token = sessao.value?.token
      if (!token) return
      const headers = new Headers(options.headers as HeadersInit | undefined)
      headers.set('Authorization', `Bearer ${token}`)
      options.headers = headers
    },
    async onResponseError({ response }) {
      // Token vencido ou usuário inativado depois do login: limpa e manda para o login
      if (response.status === 401 && sessao.value) {
        sair()
        await navigateTo('/login')
      }
    }
  })
}
