# rh-auditoria-dotnet

API de RH em **.NET 10 + EF Core** com **trilha de auditoria** ("quem mudou o
quê, quando, de qual valor para qual") e **fluxo de aprovação entre perfis**
(colaborador × gestor), com JWT, testes automatizados e CI. Inclui um
**front em Nuxt 4** (`front/`) com calendário de frequência e tela de
aprovação do gestor.

Domínio: o colaborador pede ajuste no banco de horas (hora extra ou desconto
de um dia) e o **gestor imediato** aprova ou reprova.

## Trilha de auditoria

Marcou a entidade com `[Auditavel]`, toda inclusão, alteração e exclusão vira
uma linha na tabela `Auditoria`:

```json
UPDATE por bruno.gestor em 2026-12-07T18:40:08
{ "Cargo":   { "de": "Analista de Logística", "para": "Analista de Logística Sênior" },
  "Salario": { "de": "***", "para": "***" } }
```

Como funciona (`Dados/RhDbContext.cs` + `Auditoria/ColetorAuditoria.cs`):

- **Lê o `ChangeTracker` antes de salvar**, que é a última hora em que os
  valores antigos existem, e guarda **só os campos que mudaram de fato**.
  "Alterar" para o mesmo valor não gera linha.
- **Mesma transação:** salva a alteração, pega as chaves geradas pelo banco
  (IDENTITY) e grava a trilha antes do `COMMIT`. Se a trilha falhar, a
  alteração é desfeita. Se o chamador já tem uma transação aberta, ela é
  respeitada.
- **LGPD:** `[DadoSensivel]` (CPF, salário) registra **que** mudou, mas guarda
  `***` no lugar do valor. `[NaoAuditar]` (hash de senha) nunca entra.
- **Somente inclusão:** o `DbContext` recusa alterar ou excluir registros da
  trilha.
- **Quem:** o usuário vem do JWT (`IUsuarioAtual`). Sem usuário logado (carga
  inicial, rotinas) fica registrado como `sistema`.

## Fluxo de aprovação

`Pendente → Aprovada | Reprovada` (gestor imediato) ou `Cancelada` (o próprio
solicitante). Regras em `Dominio/SolicitacoesService.cs`:

- só o **gestor imediato** do funcionário decide;
- **ninguém decide a própria solicitação**: a do gestor sobe para o gestor
  dele (segregação de funções);
- reprovar **exige motivo**; depois de decidida, não muda mais;
- **concorrência:** duas abas decidindo ao mesmo tempo, a segunda recebe
  `409` em vez de sobrescrever (`[ConcurrencyCheck]` no status);
- sem duas pendentes no mesmo dia, sem ajuste de dia futuro;
- a API devolve `podeDecidir` e `podeCancelar` para o front mostrar só os
  botões que o usuário pode usar.

Erros de negócio viram `ProblemDetails`: 422 (regra), 403 (permissão), 404,
409 (conflito) e 400 (corpo inválido).

## Rodando

```bash
dotnet run --project src/RhAuditoria.Api     # http://localhost:5062, SQLite local
dotnet test

cd front
npm install
npm run dev                                  # http://localhost:3000
npm test                                     # Vitest
```

`src/RhAuditoria.Api/RhAuditoria.Api.http` tem o roteiro completo (login →
solicitar → aprovar → ver trilha). Usuários de demonstração (dados fictícios),
todos com a senha `Senha@123`:

| Login | Perfil | Gestor imediato |
|---|---|---|
| `elisa.gestora` | Gestor | — |
| `bruno.gestor` | Gestor | Elisa |
| `ana.silva` | Colaborador | Bruno |
| `carlos.souza` | Colaborador | Bruno |

**SQL Server:** `Banco__Provedor=SqlServer` e `ConnectionStrings__Rh=...`.
**JWT:** a chave de `appsettings.Development.json` é só para desenvolvimento.
Em produção, use a variável de ambiente `Jwt__Chave` (a API não sobe sem uma
chave de pelo menos 32 caracteres).

## Endpoints

| Método | Rota | Quem |
|---|---|---|
| POST | `/auth/login` | todos |
| GET | `/funcionarios` | colaborador vê a si; gestor vê a equipe (com salário) |
| PUT | `/funcionarios/{id}` | gestor imediato |
| GET/POST | `/solicitacoes` | logado |
| POST | `/solicitacoes/{id}/aprovar` · `/reprovar` · `/cancelar` | conforme as regras acima |
| GET | `/auditoria/{tabela}/{chave}` | gestor |

## Testes (27 na API + 30 no front) e CI

- **Trilha:** INSERT com chave gerada, UPDATE só do que mudou, UPDATE sem
  mudança ignorado, DELETE com valores antigos, mascaramento e campo ignorado,
  "sistema" sem login, trilha imutável, **falha na trilha desfaz a alteração**.
- **Fluxo:** caminho feliz com a trilha contando a história, colaborador não
  aprova, gestor de outra equipe não aprova, ninguém aprova a própria,
  reprovação exige motivo, decidida não muda, **duas decisões simultâneas**,
  duplicidade no dia, dia futuro, só quem abriu cancela.
- **API** (`WebApplicationFactory`): 401 sem token e com senha errada, fluxo
  completo com 403/422, salário visível só para o gestor, alteração de
  funcionário com trilha, corpo inválido → 400.
- Os testes usam **SQLite em memória** (relacional de verdade: transação,
  índice único, concorrência). Testes críticos foram validados por
  sabotagem: sem `[ConcurrencyCheck]` ou sem a transação, eles falham.
- **Front** (Vitest + Vue Test Utils): Páscoa e feriados móveis, grade do
  mês, saldo só com aprovadas, "23h continua sendo o mesmo dia" (sem
  `toISOString`), data UTC sem "Z" vinda do SQLite, erros da API
  (ProblemDetails) e botões do cartão conforme `podeDecidir`/`podeCancelar`.
- **GitHub Actions** (`.github/workflows/ci.yml`): build e testes da API e,
  em outro job, tipos (`nuxt typecheck`), testes e build do front, a cada
  push/PR.

## Entrega contínua: release e deploy no IIS

`.github/workflows/release.yml`, disparado por tag (`git tag v1.2.0 && git push origin v1.2.0`):

```
testes ──► pacote (Windows) ──► GitHub Release ──► deploy-iis
  │          dotnet publish        rh-auditoria-v1.2.0.zip     ⏸ aprovação manual (environment "producao")
  │          + web.config do IIS                               runner self-hosted no servidor
  └─ falhou? não existe pacote                                 backup → app_offline → cópia → /health → rollback
```

- **Sem teste verde, não há pacote.** O pacote leva a versão da tag dentro do
  assembly, e o `GET /versao` mostra qual versão está no ar.
- **Deploy com rede de segurança** (`scripts/deploy-iis.ps1`, PowerShell 5.1):
  1. backup da versão atual (mantém os 5 últimos);
  2. `app_offline.htm` e parada do Application Pool;
  3. `robocopy /MIR`, preservando o que é do servidor (`appsettings.Production.json`, `logs`);
  4. o `/health` (que testa o banco) precisa responder `Healthy`;
  5. se não responder, **rollback automático** para o backup, e o job termina vermelho.
- **Aprovação humana antes de produção:** o job usa o environment `producao`
  com *required reviewers*, então ele para e espera alguém aprovar no GitHub.
- **Um deploy por vez** (`concurrency`).

Para ligar num servidor: instale um runner self-hosted com os rótulos
`windows, iis`, crie o environment `producao` com revisores e defina as
variáveis do repositório `DEPLOY_IIS=true`, `PASTA_SITE`, `POOL_IIS` e
`URL_PRODUCAO`. Os segredos (`Jwt__Chave`, connection string) ficam no
servidor, nunca no repositório.

**Validado localmente** com o script em `-Modo Local` (Kestrel no lugar do
IIS, no Windows PowerShell 5.1): deploy da v1.0.0, deploy da v1.1.0 com
backup, e uma v1.2.0 com DLL corrompida que foi detectada pelo `/health` e
voltou sozinha para a v1.1.0.

## Estrutura

```
src/RhAuditoria.Api
  Auditoria/   atributos, coletor do ChangeTracker, registro, usuário atual
  Dados/       DbContext (auditoria na mesma transação) e carga inicial
  Dominio/     entidades, serviço do fluxo de aprovação, exceções de negócio
  Seguranca/   JWT e tradução de exceções em ProblemDetails
  Endpoints/   minimal APIs
tests/RhAuditoria.Tests
front/                 Nuxt 4 (ssr: false)
  app/utils/       calendário (feriados, grade do mês), formatos, auditoria
  app/composables/ sessão, cliente HTTP com Bearer, avisos
  app/components/  CalendarioMes, CartaoSolicitacao, TrilhaAuditoria, ModalBase
  app/pages/       login, index (meu calendário), aprovacoes (gestor)
  tests/           Vitest
```

## Front (Nuxt)

- **Meu calendário:** mês de domingo a sábado com feriados nacionais
  (inclusive os móveis, calculados pela Páscoa), fins de semana, saldo aprovado
  por dia e marcação de cada pedido por status. Clicar num dia mostra o
  detalhe; dia passado ou hoje abre o pedido de ajuste (crédito/débito, horas,
  motivo). Erro de regra da API (422) aparece dentro do modal.
- **Aprovações (só gestor):** fila da equipe direta com filtro por situação e
  busca, aprovar, reprovar com motivo obrigatório e **trilha de auditoria** do
  pedido (quem criou, quem decidiu, de → para).
- **Quem pode o quê vem da API** (`podeDecidir`, `podeCancelar`, policy
  "Gestor"). O front só mostra/esconde; o middleware de rota é conveniência,
  não segurança.
- **Tela velha:** se o pedido mudou enquanto a tela estava aberta (outra
  pessoa decidiu ou o colaborador cancelou), a API recusa (409/422), o front
  avisa e recarrega a fila.
- **Datas:** sempre `AAAA-MM-DD` montado no horário local, nunca
  `toISOString()` (que converte para UTC e, no Brasil, depois das 21h vira o
  dia seguinte). Horários gravados em UTC são convertidos para exibição.
- **Responsivo:** grid e flex com `clamp()`, sem larguras fixas. No celular
  o dia vira número + pontos coloridos, o detalhe vai para baixo (com rolagem
  automática) e os modais ocupam a tela toda com botões sempre visíveis.
  Conferido em 375×812, 800×600, 1024×768 e 1280×800.
- O token fica no `localStorage` por simplicidade (projeto de estudo); em
  produção eu usaria cookie httpOnly emitido pela API.
