# Estado do projeto Notee — atualizar somente com evidências

## Preparação de entrega contínua (09/11/2026)

- O workflow existente de CI também foi configurado para executar em pushes na branch `deploy`; pull requests continuam cobertos. A configuração ainda precisa ser enviada ao GitHub e executada para ser validada.
- Hospedagem, branch remota, proteção de branch, credenciais e deploy automático ainda não estão configurados. A seleção da plataforma e seus custos dependem da escolha do responsável.
- Antes de publicar, configurar URL do frontend e CORS, secrets de produção, execução de migrations e persistência das chaves de Data Protection; validar o fluxo completo no ambiente escolhido.
- Railway escolhido pelo responsável: imagem da API ajustada para incluir o bundle de migrations e imagem do frontend aceita argumentos de build `VITE_API_URL` e `VITE_ADMIN_PATH`. Os builds Docker locais das duas imagens passaram em 09/11/2026; a execução no Railway ainda não foi verificada.
- Railway, 09/11/2026: PostgreSQL criado com volume persistente e conexão privada configurada na API. Os logs confirmam acesso ao banco novo, mas a inicialização falha porque as migrations ainda não foram aplicadas (`AspNetUsers` ausente). O bundle no Dockerfile local precisa ser publicado antes de configurar o pré-deploy.
- Atualização Railway: branch `deploy` publicada no commit `f0276a3`, CI aprovado; migrations executadas no pré-deploy e API conectada ao PostgreSQL. Deploy `d6a2605a-0cb8-47ec-b4dc-607f81f0c710` observado como SUCCESS, com `/health/ready` retornando 200. Persistência das chaves de Data Protection e bloqueio de deploy por CI pendem de configuração.

**Data de preparação deste pacote:** 09/11/2026.

> O texto original do pacote dizia que nenhum repositório havia sido inspecionado. **Isso mudou:** o repositório real foi inspecionado e evoluído em 09/11/2026; a tabela abaixo reflete o estado verificado.

## Situação atual (09/11/2026, commit `1ff6603` + consolidação)

> Atualizado com evidência do repositório real. "Verificado" = coberto por teste automatizado executado nesta data (CI no GitHub Actions e/ou execução local). Itens não validados estão marcados.

| Marco | Situação | Evidência |
|---|---|---|
| M01 Base reproduzível | Feito | CI (`.github/workflows/ci.yml`): testes, migrations, suítes HTTP, lint/build front, build de imagens |
| M02 Domínio de notas | Feito | arquivar/lixeira/restaurar/excluir só da lixeira; `NoteLifecycleTests`, suíte `notes` |
| M03 API e persistência | Feito (parcial: sem prefixo `/api/v1` e sem cursor) | Problem Details com traceId, concorrência otimista, Idempotency-Key em jobs; suítes HTTP |
| M04 Identidade e recuperação | Feito | refresh rotativo com detecção de reuso, logout, reset revoga sessões, rate limit; suíte `auth` |
| M05 Design system e telas | Feito (JS, sem TS/TanStack — ADR-018) | build + lint no CI; verificação manual no Chrome |
| M06 Editor, revisões | Feito | `NoteRevisions`, histórico e restauração; suíte `revisions` |
| M07 Busca e organização | Feito (ILIKE, não FTS) | filtros, busca no servidor, CRUD de categorias/tags; suíte `notes` |
| M08 Publicação revisada | Feito | snapshots, 3 visibilidades, revogação, perfil, biblioteca; suíte `publishing` |
| M09 Dúvidas e contrato de pesquisa | Feito | 202 + job, Fake determinístico, "Sem fonte"; suíte `research` |
| M10 Sugestões e automação | Feito | análise local, aceite/descarte, precedência conta/nota; suíte `analysis` |
| M11 Outbox + SQS LocalStack | Feito | Outbox/Inbox; CI roda suítes em modo `sqs` com LocalStack |
| M12 Worker recuperável | Feito | lease + fencing, retry/backoff, cancelamento; `ResearchJobTests`; recuperação de lease verificada no banco |
| M13 Pesquisa real com fontes | Implementado, **não validado contra a API real** | servidor Gemini falso (unitário + suíte `provider`); consentimento v2 |
| M14 Segurança e avaliação | Parcial | cabeçalhos, 500 sem detalhes, quotas, URLs http(s), conteúdo publicado como texto; **sem** pentest nem avaliação de qualidade de respostas |
| M15 Observabilidade | Feito | OpenTelemetry (OTLP opcional), métricas/spans por JobId, health checks; suíte `ops` |
| M16 Terraform/AWS full-local | Parcial | Terraform de SQS + DLQ aplicado no LocalStack (local e CI); SES/RDS/ECS/ALB **não** provisionados |
| M17 Entrega/desempenho/restore | Feito (laboratório) | `docs/RUNBOOK.md`; restore verificado; carga local 800 req / 0 erros |
| M18 Evidências e consolidação | Feito | ADRs 011–029, este arquivo, README |
| MAP-01..05 Mapas de Ideias | Feito | suítes `maps` (AC01–AC13) e `graph-ai`; "perguntar ao mapa" com provider real fica pendente (ADR-024) |

**Números da última execução local (09/11/2026):** 89 testes unitários; 11 suítes HTTP com 221 verificações passando (in-process); em modo SQS as mesmas suítes passaram (exceto `provider`, criada depois e coberta no CI).

**Pendências conhecidas:** validar o Gemini com chave real (com consentimento), migrar tokens para cookie HttpOnly (ADR-003), TypeScript/TanStack Query no front (ADR-018), FTS do PostgreSQL quando houver volume, prefixo `/api/v1` e paginação por cursor, provisionar demais serviços AWS no LocalStack, testes automatizados de interface.

## Atualização 09/11/2026 — repositório inspecionado e incremento de Mapas

- **Repositório:** branch `main`, base `b756867`, com alterações locais do autor ainda não commitadas (Notes/Research/Note.jsx), preservadas.
- **Existe de fato:** API .NET 10 (Identity JWT, Notes, Research com Worker e IA Gemini/OpenAI/Fake), EF Core + PostgreSQL com migrations, front React+JS (Vite, Router), docker-compose.
- **Implementado nesta tarefa (modo: desenvolvedora autorizada):**
  - MAP-01: domínio/API/migration `AddKnowledgeMaps` (Boards, BoardPlacements, BoardEdges, NoteReferences) — ADR-011/012/016/017.
  - MAP-02: `/boards` (catálogo) e `/boards/:boardId` (canvas: pan, zoom, arrastar, enquadrar, reorganizar, conectar, editar/remover relação, painel redimensionável/ocultável).
  - MAP-03 parcial: livros/fontes por nota; dúvidas existentes como satélites. **Não feito:** criar dúvida a partir do mapa (ADR-013).
  - Correções: referência quebrada do projeto de testes (`..\NoteLab` → `..\..\src\NoteLab`); pasta `src/context` → `src/contexts` (imports já alterados pelo autor quebravam o build); connection string configurável por `ConnectionStrings__Default`; `DomainException` → 400.
- **Comandos executados e resultado (09/11/2026, Windows, .NET SDK 10.0.403, Node):**
  - `dotnet test tests/NoteLab.Tests` → **41 aprovados, 0 falhas** (2 de título + 39 novos de domínio/NoteText).
  - `dotnet ef database update` em Postgres 16 descartável (container temporário, já removido) → todas as migrations aplicadas.
  - Teste HTTP (script Node, fora do repo) contra a API nesse banco → **40/40 verificações**: AC01–AC06, AC08, AC10, AC11 (404 entre contas), AC13 (409), cascatas.
  - `vite build` → ok. `oxlint` nos arquivos novos → 0 erros, 3 avisos `set-state-in-effect` (padrão de fetch já usado nas páginas existentes).
  - Verificação manual no Chrome (localhost): catálogo, canvas, reorganizar, arrastar (posição persistida v2), inspector e criação de conexão — sem erros no console.
- **Não executado/pendente:** MAP-AC07 e AC12 sem teste automatizado; AC09 não implementado; MAP-04/MAP-05 (contexto e IA do mapa) não iniciados — a aba "IA e contexto" informa isso e nada é enviado; testes de integração automatizados no repositório (o script HTTP ficou fora do repo).
- **Próxima tarefa pequena sugerida:** endpoint de arquivar/restaurar nota (habilita AC12) ou ADR-013 (dúvida sem âncora).

## Campos que o desenvolvedor/IA deverá manter

```md
Marco atual (M01–M18): [confirmar após inspecionar repositório]
Incremento de mapas (MAP-01..MAP-05): [não verificado]
Tarefa atual: [preencher]
Branch/commit/versão inspecionada: [preencher]
Arquivos realmente presentes: [preencher]
Implementado e verificado: [preencher com evidência]
Comandos executados e resultado (data/ambiente): [preencher]
Testes não executados ou falhos: [preencher]
Componentes simulados/ausentes: [preencher]
Decisões (ADRs): [preencher]
Pendências e riscos: [preencher]
Falha atual + reprodução mínima: [preencher]
Próxima tarefa pequena: [preencher]
Modo atual da IA: [mentora | desenvolvedora autorizada]
```

## Próxima ação sugerida sem assumir progresso

1. Inspecionar repositório real (estrutura, branches, dependências e testes).
2. Marcar os M01–M18 e MAP-01–MAP-05 como concluídos, parciais ou pendentes **somente** com evidência.
3. Se já existe app web/backend, alinhar contratos reais com este pacote sem substituições globais.
4. Se ainda é apenas o protótipo, começar M01 do PDF ou, sob autorização explícita, construir um incremento de UI de mapas demonstrável sem fingir backend.

## Atualização 10/11/2026 — interface de tags

- No editor, o campo de tags recebeu botão de adicionar, foco visível e layout flexível; as tags selecionadas receberam ajustes visuais e de remoção.
- Validação local: `npm run build` em `Notee-Front` concluído; `git diff --check` sem erros. Verificação visual no navegador não executada.

## Atualização 10/11/2026 — seleção e sugestões de tags

- O organizador lista e filtra tags existentes ao focar o campo e permite criar categorias no próprio editor. O botão de análise existente identifica também as sugestões de tags; a análise é local e exige aceite individual.
- `npm run build` em `Notee-Front` e `git diff --check` concluídos. Verificação visual no navegador não executada.

## Atualização 10/11/2026 — apresentação de categorias

- O seletor de categoria recebeu estilo alinhado ao campo de tags, e a criação abre em um card junto ao botão.
- `npm run build` em `Notee-Front` e `git diff --check` concluídos; verificação visual no navegador não executada.

## Atualização 10/11/2026 — conteúdo vazio no editor

- Corrigida a interpretação da lista vazia de blocos para abrir o editor com parágrafo vazio, sem exibir `[]`.
- `npm run build` em `Notee-Front` e `git diff --check` concluídos; teste no navegador não executado.

## Atualização 10/11/2026 — explicação das sugestões

- O painel explica a análise local da versão salva, os tipos de sugestão e o aceite individual; indica quando é preciso salvar antes de analisar.
- `npm run build` em `Notee-Front` e `git diff --check` concluídos; verificação no navegador não executada.

## Atualização 10/11/2026 — fundação social (parcial)

- Implementados seguidores unilaterais, contagens no perfil, feed cronológico em `/feed`, curtidas de utilidade e reposts. Relações idempotentes com chaves compostas; feed somente de publicações públicas ativas e seus snapshots.
- Migration `AddSocialFoundation` gerada e aplicada no banco isolado `notee_social_test_20261110`. A instância existente e o banco da aplicação não foram alterados.
- Verificado: build frontend; compilação API Release; suíte HTTP social 12/12; suíte HTTP publishing 30/30; `git diff --check` sem erros.
- Escopo ainda parcial: faltam cursor, destaques, atribuição de reposts, biografia, aba de reposts, bloqueios e denúncias; comunidades, discussão, ranking combinado e edição simultânea não implementados. ADR-033 registra continuidade. Nenhum deploy executado.

## Atualizacao 10/11/2026 - comunidades e discussao inicial

- Comunidades abertas: criacao, participacao, vinculo idempotente de publicacoes publicas proprias e remocao pelo criador. Conversas vinculadas a publicacao com referencia a revisao e exclusao pelo autor do comentario.
- Frontend: catalogo, pagina da comunidade, compartilhamento de publicacoes e comentarios. Ordenacoes iniciais por data, curtidas, reposts e soma de curtidas/reposts (ainda nao e o ranking normalizado completo planejado).
- Migration AddCommunities aplicada somente no banco isolado notee_social_test_20261110. Suite HTTP communities: 14/14; build da API Release e frontend aprovados.
- Pendentes: moderadores e suspensoes, respostas nos comentarios, pesquisa e filtros combinados completos, visualizacoes, paginacao da interface da comunidade, colaboracao simultanea. Sem deploy.

## Atualizacao 10/11/2026 - descoberta combinada

- Pagina /discover com busca, selecao de comunidades, periodo e combinacao de curtidas, reposts e recencia. Consulta apenas snapshots publicos ativos; uniao de comunidades sem duplicacao. ADR-034 descreve calculo e limites.
- Verificado: build frontend aprovado; API Release sem avisos/erros; suite HTTP discovery 10/10 contra PostgreSQL isolado.
- Commits desta continuidade: d0803b3 (fundacao social), 36bd493 (comunidades e comentarios). Descoberta registrada em commit separado a seguir.
- O plano maior continua parcial: visualizacoes, cursor estavel, moderacao completa, respostas em comentarios e colaboracao simultanea ainda pendentes. Nao houve deploy ou alteracao do banco principal.

## Atualizacao 10/11/2026 - leituras, respostas e moderacao

- Implementadas leituras unicas por usuario/dia UTC, exclusao do autor da contagem e criterio de mais vistas na descoberta. A leitura publica autenticada recebeu botoes de utilidade/repost e conversa.
- Comentarios com um nivel de resposta, exclusao por marcador preservando respostas e validacao de publicacao/revisao.
- Criador nomeia moderadores e suspende/restaura membros; moderadores removem vinculos de notas da comunidade. Sair/entrar nao contorna suspensao. ADR-035 registra os limites.
- Migration AddCommunityModerationAndReading aplicada no banco isolado notee_social_test_20261110. Testes HTTP: moderation 18/18, communities 14/14, discovery 10/10, social 12/12, publishing 30/30 (84 verificacoes). API Release e build frontend aprovados; lint concluiu com avisos.
- Verificacao de interface no navegador inconclusiva: pagina carregou API_URL localhost:5000, enquanto a instancia isolada usa 5099; nao declarar fluxo visual aprovado. Instancias de teste encerradas.
- Pendentes: cursor estavel, moderacao global/denuncias/bloqueios, refinamentos de perfil/feed, colaboracao simultanea. Nenhum deploy realizado; banco principal preservado.

## Atualização 10/11/2026 — consistência visual das telas sociais

- Feed, descoberta, comunidades, participantes, comentários e ações de leitura alinhados aos tokens existentes: cabeçalhos, cards, avatares, ícones, campos, botões e espaçamentos. Componentes visuais compartilhados em SocialUI.jsx e estilos restritos em social.css.
- Filtros em painel lateral; criação de comunidade com foco no nome; estados de carregamento, vazio e erro com nova tentativa; formulários de conversa com foco ao responder. Navegação com grupos e nomes de páginas reais. Paginação da comunidade utiliza o endpoint já existente.
- Validação executada: build frontend aprovado; lint concluído com avisos, incluindo set-state-in-effect nos fluxos de fetch; diff conferido. Navegador com respostas simuladas (sem API/banco): catálogo, descoberta, moderação, conversa, foco na resposta/criação, erro e recuperação, feed vazio e reação ativa. Sem rolagem horizontal no feed em 1120 px e nas telas inspecionadas em 1440 px.
- Esta rodada não revalidou persistência ou permissões da API; testes HTTP anteriores não foram repetidos. Não houve alteração de backend, migration ou deploy.

## Atualização 12/11/2026 — gráficos estruturados em notas (v1, ADR-036)

- Branch `feature/editor-organizacao-deploy`, base `ad87423`; alterações **não commitadas**. Escopo autorizado: somente gráficos (a importação de conversa de IA continua sugestão pendente).
- Backend: `NoteContent.Validate` (create/update; 400 para gráfico inválido), `NoteText.Extract` inclui metadados do gráfico na busca/contexto, `FindSentence` ignora blocos sem texto. Sem migration.
- Frontend: bloco “Gráfico” no editor (`ChartEditor`: metadados, tabela rótulos × séries, fontes, pré-visualização), `ChartView` em SVG + tabela acessível + fontes declaradas, renderização nas páginas públicas, parser único `features/notes/noteBlocks.js`. Sem dependência nova.
- Comandos executados (12/11/2026, Windows, .NET SDK 10, Node):
  - `dotnet test` (Notee-API) → **138 aprovados, 0 falhas** (inclui `NoteContentTests`).
  - Postgres 16 descartável (porta 5499, removido ao final) + `dotnet ef database update` + API em `:5099` com a configuração do CI (modo `inprocess`) → `node tests/http/run-all.mjs`: **17 suítes, 326 verificações, 0 falhas**, incluindo a nova `charts` (16/16). Modo SQS não executado nesta rodada.
  - `npm run lint` → sem avisos nos arquivos novos (avisos preexistentes permanecem); `npm run build` → ok.
  - Chrome (localhost, contra a API de teste): renderização de linha e barras com ausente/negativo, edição de valor refletida em gráfico e tabela, salvar (v2) e persistência, adicionar/cancelar gráfico novo, validação no editor, link compartilhado mostrando o snapshot publicado; sem erros no console.
- Não verificado: largura estreita (o redimensionamento da janela não teve efeito e o app define `min-width: 1120px` no `body`), leitor de tela real, restauração de revisão pela interface (coberta pela suíte HTTP).

## Atualização 12/11/2026 — colar texto com tabela vira gráfico

- Novo `Notee-Front/src/features/charts/detectTables.js` + integração no `onPaste` do editor (`Note.jsx`), com aviso “Desfazer/OK”. Sem mudança no backend. Alterações **não commitadas**.
- Comandos executados: `npm test` (novo script, runner nativo `node --test`, sem dependência) → **8/8**, incluindo o texto exato fornecido pelo usuário (Produção industrial 2014–2018 → barras `[-3, -8,3, -6,4, 2,5, 1,1]` %); `npm run lint` → sem avisos novos; `npm run build` → ok.
- Chrome (localhost:5174 contra API de teste em Postgres descartável, removido ao final): colagem do texto completo → parágrafo + gráfico + parágrafo; Desfazer → texto original intacto; colar sobre seleção + salvar → v2 aceita pela API (200), persistida após recarregar; colagem de prosa com percentuais não é interceptada; sem erros no console. Evento de colagem simulado via `ClipboardEvent` (não pela área de transferência do sistema).
- Não coberto: colagem real com Ctrl+V do sistema operacional, planilhas coladas com colunas vazias no meio, tabelas com mais de 120 linhas (dividem-se em mais de um gráfico).

## Atualização 12/11/2026 — gráfico interativo/compacto, organizar em tópicos (local e IA) e remoção de faixas vazias

- Front: `ChartView` reescrito (hover/foco com destaque e tooltip, teclado, modo compacto + “Ver dados”); `organizeText.js` + botão “Organizar em tópicos”; `OrganizeAiModal` (estimativa → envio confirmado → prévia → aplicar/descartar); títulos com nível no editor e na página pública; Backspace remove bloco vazio; remover gráfico leva junto parágrafos vazios vizinhos; altura mínima de 80 px dos blocos removida. Back: `IAiService.CompleteAsync` nos adaptadores, `NoteAiOrganizer` (validação de preservação de texto), endpoints `organize-ai`, cota por usuário. Alterações **não commitadas**.
- Comandos executados (12/11/2026):
  - `npm test` (node --test) → **14/14** (inclui o texto de referência completo: 11 seções, destaques, 3 gráficos com fonte adjacente, nenhuma palavra perdida/inventada); `npm run lint` → sem avisos novos; `npm run build` → ok.
  - `dotnet test` (build em pasta separada porque a API de desenvolvimento do usuário na porta 5000 mantinha o binário em uso) → **151 aprovados, 0 falhas**.
  - Postgres descartável + API em :5099 com a configuração do CI → `run-all.mjs`: **18 suítes, 338 verificações, 0 falhas** (nova `organize`: 12).
  - Verificação ad hoc (fora do repositório) do caminho externo contra servidor OpenAI-compatível **falso** local: consentimento → provedor externo, tokens reportados, requisição sem ferramentas; resposta que inventa conteúdo → 422. **Nenhuma chamada a provedor real.**
  - Chrome (localhost:5174): colar texto de referência → 3 gráficos; “Organizar em tópicos” → título da nota, 28 títulos, listas e destaques; hover em barras e linhas (6 séries) com destaque e tooltip; teclado; Ver dados/Ocultar; remover gráfico sem blocos vazios; Backspace; modal de IA em simulação (prévia + descartar); Desfazer; salvar (v2) e recarregar; página pública com títulos, gráficos e listas; sem erros no console.
- Não coberto: `CompleteAsync` do adaptador OpenAI-compatível por teste unitário (depende de `SystemSettings`; coberto apenas pela verificação ad hoc), Claude/Gemini reais, tela estreita, leitor de tela real.
## Atualização 13/11/2026 — sugestões de taxonomia e comentários em trechos

- Branch inspecionada: `feature/editor-organizacao-deploy`, base `bf6519f`; `docs/PLANO_COMENTARIOS_E_SUGESTOES.md` era arquivo novo do usuário e foi preservado. Commits de implementação por etapa: 1 `41a2466`, 2 `676edaa` e 3 consolidada nesta atualização.
- Etapa 1: sugestão local de categoria e tags no editor, com aceite individual ou em lote; estimativa e confirmação para IA opcional, normalização no servidor e cota. Nenhuma sugestão altera a nota antes de Salvar. ADR-038.
- Etapa 2: `NoteComments` privados com CRUD restrito ao dono e âncora validada na versão salva; aba Comentários e localização de citações movidas. Migration `AddNoteComments`. ADR-039.
- Etapa 3: comentários públicos com âncoras no snapshot, respostas, curtidas idempotentes, visão `top`/`all`, ocultação pelo autor, chave de comentários por publicação, avisos e sino. Migration `AddAnchoredPublicCommentsLikesNotifications`. Links não listados seguem sem discussão. ADR-039.
- Validação executada em Windows/Node/.NET 10, PostgreSQL 16 descartável na porta 5499: migrations aplicadas ao banco isolado `notee_clean`; `dotnet test tests/NoteLab.Tests -c Release --no-restore` **157/157** após alinhar o Fake às regras locais; `npm test` **19/19** e `npm run build` aprovados após invalidar estimativas de IA ao salvar uma nova versão; build API aprovado. HTTP: `taxonomy` **6/6** antes do alinhamento final do Fake, `note-comments` **8/8**, `comments` **22/22** e `communities` **14/14** após a mudança de ocultação. `comments` foi repetida **22/22** após o ajuste final da consulta de avisos. `dotnet ef migrations has-pending-model-changes` informou modelo sincronizado. `npm run lint` terminou com avisos preexistentes; sem aviso novo em `NoteOrganizer.jsx`. O contêiner descartável foi removido após os testes.
- A execução `run-all.mjs` no primeiro banco de teste passou nas suítes ligadas às mudanças, mas `ops` teve 2 falhas e `provider` 4 falhas/erro porque a instância não tinha a configuração de CI para cota e servidor Gemini falso. Não foi interpretada como aprovação da suíte geral. `comments` foi repetida e passou no banco limpo após corrigir o padrão da migration.
- Verificação no navegador (Playwright, front `localhost:5174`, API `:5099`, banco isolado): categoria existente e tags existentes/novas aplicadas no editor, botão Salvar habilitado, estimativa local de IA; aba Comentários, seleção de trecho, comentário privado e destaque amarelo; publicação pública criada, segundo usuário com perfil comentou no trecho, página pública mostrou destaque e fio; autor viu comentário no editor e sino com um aviso, que passou a lido ao abrir. Sem erro de console nesses fluxos. Não foram verificados visualmente curtida, ocultação, nova versão publicada ou telas estreitas.
- Não executados: suíte geral com configuração de CI, chamada a provedor externo real, deploy. Nenhuma alteração foi aplicada ao banco principal.

## Atualização 16/11/2026 — biblioteca de fontes, citações e verificação (ADR-040–042)

- Implementados os fluxos F1–F4 do plano `PLANO_FONTES_E_VERIFICACAO.md`: biblioteca e citações com localização; resolução ISBN/DOI/URL; verificações em camadas; upload privado e arquivamento permitido; detecção local de menções; snapshot bibliográfico imutável na publicação. `NoteReferences` foi mantida para compatibilidade. Migrations: `AddSourcesAndCitations`, `AddSourceVerificationAndArchives` e `AddSourceCheckFencing`.
- Também integra as alterações autorizadas do plano de comentários e sugestões já presentes nesta rodada. Decisões e limites estão nos ADRs 038–042 e em `PLANO_FONTES_E_VERIFICACAO.md`.
- Validações executadas: build API Release aprovado; `dotnet test tests/NoteLab.Tests -c Release --no-restore --disable-build-servers` **195/195**; `dotnet ef migrations has-pending-model-changes --configuration Release --no-build` sem diferenças; `npm test` **25/25**; `npm run build` aprovado; `npm run lint` terminou com avisos em arquivos existentes fora dos componentes novos de fontes; `node --check` aprovou os arquivos JavaScript das suítes HTTP de fontes e citações.
- A build Vite emitiu aviso de chunk JavaScript acima de 500 kB. As suítes HTTP de integração de fontes/arquivos não foram executadas porque Docker Desktop não estava disponível e as portas de teste PostgreSQL/LocalStack estavam fechadas. Nenhuma migration foi aplicada ao banco do usuário; navegador e deploy não foram verificados.
- Commit consolidado: `feat(sources): add source verification and bibliography`, na branch `feature/editor-organizacao-deploy`.

## Atualização 17/11/2026 — Lentes e crítica de raciocínio, fatia F1 (ADR-043)

- Implementado somente o F1 de `PLANO_LENTES_E_CRITICA.md`: entidade `PerspectiveSuggestion` (`Research/Domain`), gerador Fake determinístico `PerspectiveRules` (`Research/Application`) e `Doubt.FromPerspective` com nova origem `DoubtOrigin.Perspective`. Sem endpoints, sem tabela/migration e sem interface; F2–F5 continuam como proposta.
- Validação executada: `dotnet test tests/NoteLab.Tests --artifacts-path <pasta temporária>` **207/207** (195 anteriores + 12 novos em `PerspectiveTests.cs`). A saída foi isolada porque uma instância local da API estava travando `bin/`. Não foram executados `npm test`, `npm run build`, suítes HTTP ou checagem de migrations, porque F1 não altera frontend nem `DbContext`.
- Commit: `d5d6f42` (código) e `59c4c81` (docs).

## Atualização 17/11/2026 — Nova nota com IA: gerar, partir de outra nota, gráficos com fonte (ADR-044)

- Implementado: modal "Nova nota" (`Notee-Front/src/features/notes/NewNoteModal.jsx`) com título e três caminhos; endpoints `POST /notes/compose-ai/estimate` e `POST /notes/compose-ai` (`NoteComposeAiEndpoints`, `NoteComposer`); `POST /notes` com `categoryId`/`tagIds` opcionais; leitura de publicações extraída para `PublicationReader`; resolução de fontes extraída para `SourceResolutionEndpoints.TryResolveAsync`, sem mudar o contrato de `/sources/resolve`. A Home abre o modal via `/notes?new=1`. "Nova nota" do mapa não mudou. Sem migration.
- Validações executadas:
  - `dotnet test tests/NoteLab.Tests --artifacts-path <temp>` **224/224** (207 anteriores + 17 em `NoteComposerTests`).
  - `dotnet ef migrations has-pending-model-changes --configuration Release` sem diferenças.
  - `npm test` **30/30** (25 + 5 em `composeNote.test.js`); `npm run build` aprovado, com o aviso já conhecido de chunk > 500 kB; `oxlint` nos arquivos novos e alterados sem avisos novos.
  - Suítes HTTP contra Postgres 16 descartável (porta 55432) e API Release na 5099, mensageria `inprocess`, IA sem chave (Fake): `compose` 16/16, `notes` 36/36, `publishing` 30/30, `taxonomy` 6/6, `organize` 12/12.
  - `source-checks`: 10 ok e 8 falhas. Os 5 casos de `/sources/resolve` passaram. As falhas são do worker de verificação, do arquivamento e das etapas seguintes, que dependem do S3/LocalStack (não estava rodando). Na mesma rodada havia uma alteração não commitada em `SourceCheckWorker.cs`. A relação das falhas com esta entrega não foi isolada.
- Não verificado: provedor real (DeepSeek ou outro) gerando fontes e gráficos; interface no navegador; suítes com LocalStack.
- Commit: `8e9cb1e` (código) e `59c4c81` (docs).

## Atualização 18/11/2026 — Editor (redesign Figma) + fontes ligadas ao texto (ADR-045)

- Branch `feature/editor-nota-redesign-figma`. Inclui o redesign do editor de nota já registrado no commit `35938ec` e, por cima: cabeçalho com usuário/avisos e configurações do sistema na lateral; Ctrl+Z/Ctrl+Y; aviso ao sair sem salvar (roteador de dados + `useBlocker`); divisória redimensionável texto ↔ detalhes; marcações de dúvida/comentário/fonte juntas no texto com card ao passar o mouse; "+" que insere abaixo do bloco; troca de tipo; negrito/itálico (`block.styles`); listas `1./1.1` e `a./a.1` (um bloco por item); zoom do texto; setas ↑/↓/←/→ atravessando blocos; seleção entre blocos (arrastar, Shift+clique, Ctrl+A duas vezes) para apagar, digitar, copiar, recortar e formatar; fontes da nota criada com IA ancoradas nos trechos e origens não conferidas; respostas de dúvidas com `[n]` ligados a fontes conferidas ou declaradas (ADR-045).
- Validações executadas:
  - `dotnet test tests/NoteLab.Tests --artifacts-path <temp>` **233/233** (224 anteriores + 3 em `NoteComposerTests` + 6 em `ResearchReferencesTests`).
  - `dotnet ef migrations has-pending-model-changes --configuration Release`: sem diferenças após `AddResearchSourceVerification`.
  - `npm test` **61/61**; `npm run build` aprovado (aviso conhecido de chunk > 500 kB); `oxlint` nos arquivos alterados sem avisos novos (avisos restantes já existiam).
  - Suítes HTTP contra Postgres 16 descartável (55432) e API Release na 5099, mensageria `inprocess`, variáveis do CI, IA com servidores falsos locais: `compose` 16/16, `research` 19/19, `admin` 31/31, `provider` 7/7, `citations` 24/24, `sources` 10/10. Numa rodada completa anterior também passaram `analysis`, `auth`, `charts`, `comments`, `communities`, `discovery`, `graph-ai`, `maps`, `moderation`, `note-comments`, `notes`, `ops`, `organize`, `preferences`, `publishing`, `revisions`, `social`, `taxonomy`. `admin`/`provider` só passam anulando as chaves do `appsettings.json` local (arquivo ignorado pelo git): com as chaves locais, as verificações de cadastro de chave falham.
  - Não executados: `source-checks` e `source-files` (dependem de S3/LocalStack).
- Não verificado: interface no navegador (extensão indisponível na sessão); provedor real (DeepSeek) gerando `[n]` e referências; banco local de desenvolvimento ainda sem a migration `AddResearchSourceVerification` (rodar `dotnet ef database update` e reiniciar a API).
- Commits: `188f45b` (API, ADR-045), `f070aee` (cabeçalho/configurações), `dcd58ce` (front das fontes), `1f7078e` (editor) e o commit de documentação desta entrada.

## Atualização 18/11/2026 — Busca na web do DeepSeek embasando dúvidas e notas (ADR-046)

- Implementado: `DeepSeekWebSearch` (`/v1/tools/search`), `WebSearchQuery` (consulta e filtro: nota ≥ 1,5, ≤ 2 por site, ≤ 6), `GroundedAnswer` (prompt só com os resultados, leitura do JSON, renumeração de [n]); worker usa a busca com DeepSeek ativo e cai no ADR-045 sem busca; criação de nota com caixa "Pesquisar fontes na web" (marcada), fontes da busca sem resolvedor e custo incluído; fontes com site, data e "alta autoridade"; detalhe da dúvida indica se houve busca. Migration `AddWebSearchMetadata`.
- Validações executadas:
  - `dotnet test tests/NoteLab.Tests --artifacts-path <temp>` **241/241** (8 novos em `WebSearchTests`); `dotnet ef migrations has-pending-model-changes`: sem diferenças.
  - `npm test` **62/62**; `npm run build` aprovado; `oxlint` sem avisos novos.
  - Suítes HTTP (Postgres 16 descartável na 55432, API Release na 5099, variáveis do CI com as chaves do `appsettings.json` local anuladas, servidores falsos de IA): `admin` 37/37 (inclui o fluxo DeepSeek com busca: consulta enviada, filtro, resposta embasada, [n] inválido removido, fonte com site/autoridade, busca registrada), `provider` 7/7, `research` 19/19, `compose` 16/16, `notes` 36/36, `citations` 24/24, `sources` 10/10.
- Não verificado: chamada real ao DeepSeek (busca e chat) com chave de verdade; criação de nota com busca via HTTP (coberta só por testes unitários); interface no navegador.
- Commit: ver histórico da branch `feature/editor-nota-redesign-figma` (merge na main).

## Atualização 18/11/2026 — Painel de fontes compacto

- `SourcesPanel.jsx`: citação em poucas linhas (trecho com 2 linhas, localizador e trecho da fonte na mesma linha); formulário "Adicionar citação" recolhido (abre com trecho selecionado ou nota sem fontes).
- Botões "Conferir trecho" e "Analisar com IA" retirados do painel da nota a pedido (ficam para outra etapa); a API (`/citations/{id}/checks`, `/ai-check`) continua existindo, sem tela.
- Card da fonte no painel: nome em destaque (abre o link quando há URL), autores/ano/observação numa linha, cada citação numa linha com `[n]` igual ao do texto, trecho em até 2 linhas e lixeira que aparece ao passar o mouse.
- Novo `features/sources/checkStatus.js` (rótulos/cores dos status, veredito da IA, dica para "não verificável"), usado também na Biblioteca de fontes e no card do trecho.
- Observação da fonte (ex.: "Sugerida na criação da nota: …") em destaque; ícone (i) ao lado da etiqueta de status explica o que ela significa (`checkStatusHelp`).
- Validação: `npm test` 67/67; `npm run build` ok; `oxlint` sem avisos nos arquivos alterados. Não verificado no navegador.
- Commit: ver histórico da branch `feature/editor-nota-redesign-figma` (merge na main).

## Atualização 18/11/2026 — Fontes de artigos acadêmicos (OpenAlex) misturadas com a internet (ADR-047)

- Branch `feature/fontes-academicas` (a partir da `main`). Backend: `ffabeb1`; front: `f715b2b`.
- Backend: origens de fonte plugáveis (`ISourceSearchProvider`: DeepSeek web e OpenAlex), `SourceSearchService` (artigos primeiro; web só completa), `SourceQueryPlanner` (palavras-chave pt/en), regras de sites (`/me/source-rules`, Wikipédia fixa), `sourceMode` nas preferências, `Sources` na criação de nota, consentimento v3, migration `AddSourceOriginsAndRules`.
- Front: Configurações > Fontes, seletor na criação de nota, composição em %, selos Artigo/Site/confiável, "Não usar este site", aviso para aceitar o termo v3.
- Validação:
  - `dotnet test`: 252/252 (novos: `SourceSearchTests`, `WebSearchTests` reescrito). `has-pending-model-changes`: sem pendências.
  - HTTP (banco descartável): admin 51/51 (OpenAlex e DeepSeek falsos: artigos suficientes sem web, web completando, Wikipédia e site bloqueado filtrados, modo só internet, regras de sites), provider 7/7, research 19/19, compose 16/16, notes 36/36, citations 24/24, sources 10/10, preferences 9/9 e demais suítes (analysis, auth, charts, comments, communities, discovery, graph-ai, maps, moderation, note-comments, ops, organize, publishing, revisions, social, taxonomy) sem falhas. `source-checks` e `source-files` (LocalStack) não executadas.
  - `npm test` 71/71; `npm run build` ok; `oxlint` sem avisos novos nos arquivos alterados.
  - Uma consulta real ao OpenAlex com termo genérico ("photosynthesis efficiency", sem dados do usuário) confirmou filtros e campos. Não verificados: criação de nota com artigos de ponta a ponta com provedor real, e a interface no navegador.
- Para usar localmente: `dotnet ef database update --project src/NoteLab` e reiniciar a API; aceitar o termo v3 em Configurações. Opcional: chave gratuita do OpenAlex em `OpenAlex:ApiKey`.

## Atualização 07/12/2026 — Widget contextual da nota (ADR-048)

- Antes, na `feature/fontes-academicas`: cadastro/login robustos (`5d03d38`, `acc80b4`) e o plano do widget (`d9c6347`), enviados ao GitHub.
- Branch `feature/widget-contextual` (criada a partir da `feature/fontes-academicas`, ainda não mesclada na `main`). Backend: `0429c37`; modo automático: `f1e0e5d`; front: `0d52f02`.
- Backend: `NoteWidget` + migration `AddNoteWidgets`; `NoteWidgetAi` (prompt, parse, limites, URLs descartadas); conferência `OpenLibraryLookup`/`WikidataLookup`/`WidgetVerifier`; endpoints `/notes/{id}/widget` (GET, estimate, POST) e `/widgets/{id}/pin|dismiss`; rate limit `widget-ai`; simulação local determinística; `UserPreferences.AutoWidget` + migration `AddAutoWidgetPreference`; `NoteWidgetAutoWorker`.
- Front: botão "Sugerir widget", `WidgetAiModal`, card `NoteWidget` abaixo da barra `ne-tools` com renderizadores por tipo, selo de conferência, Fixar/Atualizar/Dispensar, aviso de nota alterada, recolher lembrado no navegador; opção em Configurações.
- Validação (execuções reais nesta data):
  - `dotnet test`: 291/291 (novos: `NoteWidgetAiTests`, `WidgetVerificationTests` com Open Library/Wikidata simulados). `has-pending-model-changes`: sem pendências.
  - HTTP em Postgres 16 descartável (container removido ao final) + API em `:5099` com `Widgets__Verify=false`: `widgets` 28/28 (inclui modo automático), `notes` 36/36, `organize` 12/12, `preferences` 9/9, `auth` 29/29, `revisions` 9/9, `compose` 16/16, `taxonomy` 6/6. As demais suítes não foram executadas nesta rodada.
  - `npm test` 87/87; `npm run build` ok; `oxlint` sem avisos novos nos arquivos do widget.
  - **Não verificados:** a interface no navegador (extensão do Chrome desconectada); a conferência contra Open Library e Wikidata reais; geração com provedor externo real.
- Para usar localmente: `dotnet ef database update --project src/NoteLab` e reiniciar a API.
- Galeria pública `/widgets` (07/12/2026): mostra os 6 tipos com exemplos fixos (sem API, IA ou catálogos; sem links de catálogo), descrição de quando cada tipo aparece, limites de itens e conferência, filtro por tipo e alternância "ver sem conferência". Usa o próprio card do editor em modo `readOnly`. Validação: `npm test` 91/91 (novo `widgetDemos.test.js`), `npm run build` ok, `oxlint` sem avisos; renderização no servidor (SSR com Node) confirmou 6 cards, sem botões de ação e sem links de catálogo. Visual no navegador **não verificado** (extensão do Chrome desconectada).
