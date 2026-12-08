// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2026-06-01',
  ssr: false, // painel interno com login: roda só no navegador (CSR)
  devtools: { enabled: false },
  css: ['~/assets/css/base.css'],
  runtimeConfig: {
    public: {
      // Sobrescreva com NUXT_PUBLIC_API_BASE e NUXT_PUBLIC_MODO_DEMO=false (esconde os atalhos de login)
      apiBase: 'http://localhost:5062',
      modoDemo: true
    }
  },
  app: {
    head: {
      title: 'Banco de horas',
      htmlAttrs: { lang: 'pt-BR' },
      meta: [{ name: 'viewport', content: 'width=device-width, initial-scale=1' }]
    }
  }
})
