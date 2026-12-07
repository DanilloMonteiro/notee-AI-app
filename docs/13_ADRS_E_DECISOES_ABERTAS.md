# Decisões arquiteturais (ADRs) e pendências

**Base:** PDF p. 43 (ADR 001–010). Extensões 011–016 são propostas para Mapas de Ideias.

## ADRs do planejamento original

| ID | Decisão inicial | Critério de revisão |
|---|---|---|
| 001 | Monólito modular, API + Worker | isolamento/equipes independentes demonstrados |
| 002 | SPA React/Vite + API .NET | indexação/SSR de publicações virar requisito central |
| 003 | Identity com política de sessão explicitada | cookies vs JWT: segurança e complexidade |
| 004 | Editor em blocos com schema/IDs estáveis | migração e novos tipos de bloco |
| 005 | Publicação como snapshot revogável | autor aprovar atualização pública automática |
| 006 | Providers com capacidades; resposta/fonte separadas | modos de integração reais e limitações |
| 007 | Outbox + SQS + checkpoints no PostgreSQL | garantias/retry/lease demonstrados |
| 008 | PostgreSQL e FTS; Redis/embeddings após medição | gargalo/qualidade justificados |
| 009 | AWS somente emulada no LocalStack | suporte/plano e ambiente validados |
| 010 | Testes backend; frontend manual agora | evolução de escopo decidida |

## ADRs novos a elaborar

| ID sugerido | Pergunta | Proposta inicial (não aprovada definitivamente) |
|---|---|---|
| 011 | Onde moram mapas? | módulo `KnowledgeMaps`, dados de board/placement/edge sem copiar notas |
| 012 | Todas as notas em todos os mapas? | demo inclui todas as notas ativas; conservar até decisão de membership seletivo |
| 013 | Como representar dúvidas criadas no mapa? | `Doubt` de origem `BoardQuestion`, sem âncora, associada à nota |
| 014 | Que informação vai ao modelo? | snapshot versionado; `all`/`selected`; somente notas do owner e edges internas; consentimento |
| 015 | Como aplicar propostas de IA? | comando de aceite humano versionado/atômico; Fake por padrão |
| 016 | Onde registrar livros/fontes? | metadados `NoteReference` por nota, não por board nem equivalentes a `ResearchSource` verificado |

## Decisões ainda não resolvidas pelos anexos

- **Membership do mapa:** adicionar toda nota ativa automaticamente ou permitir adicionar/remover sem apagar a nota? A demo faz a primeira opção.
- **Escala/canvas:** quantidade máxima de notas/edges, performance, virtualização, layout automático e sincronização de posição em arrasto contínuo.
- **Rótulos de arestas:** permitir duplicatas semânticas, arestas paralelas com mesmo tipo e label, auto-ligação e direção inversa como relação separada.
- **Versão do contexto:** semântica de `boardVersion`, `noteRevision`, referência e status de dúvida quando pergunta em andamento; tratamento de contexto obsoleto.
- **Consumo de IA do mapa:** estrutura exata do comando de pergunta, limite de tokens, redator do plano de consulta, política de fontes, cota, forma de revisar resposta.
- **Consentimento por escopo:** se o usuário permite textos de fontes/autores indicados em nota, respostas revisadas e campos de referência na pesquisa externa.
- **Privacidade e lifecycle:** política de exclusão de grafo, estado de nós em notas arquivadas e revogação de snapshots em jobs ativos.
- **UI v1.2:** valores mínimos/máximos dos painéis, persistência por usuário ou só browser, comportamento de preferência entre dispositivos.
- **Política de testes frontend:** o PDF posterga automação, mas um grafo interativo pode justificar ADR posterior para testes focados, sem alterar silently o escopo original.

## Template de ADR

```md
# ADR-011 — Título
Status: Proposto | Aceito | Substituído
Data: YYYY-MM-DD
Contexto:
Opções consideradas:
Decisão:
Consequências positivas e negativas:
Testes/evidências:
Quando reconsiderar:
```

Nunca marcar ADR proposto como aprovado apenas por estar escrito aqui.

## ADRs registrados na implementação de MAP-01/MAP-02 (09/11/2026)

> Status **Proposto/Implementado**: refletem o código entregue, mas aguardam aceite do responsável pelo produto.

### ADR-011 — Mapas no módulo KnowledgeMaps
Status: Proposto (implementado) · Data: 2026-11-09
Contexto: o repositório usa um único `NoteDbContext` e tabelas no schema `public`, sem prefixo `/api/v1`.
Decisão: entidades `Board`, `BoardPlacement`, `BoardEdge` em `Modules/KnowledgeMaps`; tabelas `Boards`, `BoardPlacements`, `BoardEdges` no schema padrão e rotas `/boards`, seguindo a convenção atual em vez do `knowledge_maps.*`/`/api/v1` sugerido no pacote. Conteúdo de nota nunca é copiado para o board.
Consequências: consistente com o código existente; migrar para schema/prefixo próprios exigirá migration e ajuste de rotas.
Testes: `KnowledgeMapsDomainTests.cs` + teste HTTP (ver `ESTADO_DO_PROJETO.md`).

### ADR-012 — Todas as notas não arquivadas em todos os mapas
Status: Proposto (implementado) · Data: 2026-11-09
Contexto: a demo inclui "todas as notas ativas". No repositório, notas novas nascem `Draft` e não há endpoint que as torne `Active`.
Decisão: exibir notas `Draft` e `Active` (excluir `Archived`). Limite de 500 nós por mapa. O GET **não grava** posições: notas sem placement recebem posição padrão determinística (`positionVersion: null`) e só são persistidas ao arrastar/reorganizar.
Quando reconsiderar: introdução de membership seletivo ou de fluxo Draft→Active.

### ADR-013 — Dúvidas criadas no mapa (adiado)
Status: Aberto. `Doubt.Anchor` é obrigatório hoje e o módulo Research tem alterações em andamento; a criação de dúvida sem âncora (`origin=BoardQuestion`) não foi implementada. O mapa só **exibe** dúvidas existentes e direciona para o editor.

### ADR-016 — Livros/fontes como `NoteReference` da nota
Status: Substituído parcialmente por ADR-040 · Data original: 2026-11-09
Decisão original: tabela `NoteReferences` (FK para `Notes`, cascade), rotas `/notes/{id}/references`. URL aceita apenas http/https.
Atualização (2026-11-16): a biblioteca reutilizável e as citações por nota agora são `Sources` e `SourceCitations`; a migration copia referências legadas. O adapter mantém as rotas antigas para o inspetor do mapa. `NoteReferences` permanece no banco por compatibilidade, sem ser a interface nova.

### ADR-017 — Regras de grafo e concorrência
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: rejeitar auto-conexão (domínio + `CHECK`); rejeitar duplicata exata (from, to, tipo, rótulo sem diferenciar maiúsculas) com 409; permitir direção inversa. Limites: 2000 arestas/mapa, coordenadas em [-1000, 7000]. Concorrência otimista: `Board.Version`, `BoardEdge.Version`, `BoardPlacement.PositionVersion` (tokens de concorrência + `expectedVersion`) → 409. Reorganizar usa `PUT /boards/{id}/placements` atômico. Excluir nota remove posições/arestas por cascade; excluir mapa nunca apaga notas.

### ADR-018 — Frontend do mapa sem TanStack Query/TypeScript
Status: Proposto · Data: 2026-11-09
Contexto: o front real é React + JavaScript com `apiFetch`, sem TanStack Query nem TS.
Decisão: implementar `src/features/boards/*.jsx` no padrão existente, sem adicionar dependências. Migração para TS/TanStack Query fica como decisão separada.

### ADR-019 — Consentimento explícito antes de IA externa; Fake por padrão
Status: Proposto (implementado) · Data: 2026-11-09
Contexto: o worker enviava pergunta e trecho ao Gemini sem consentimento, contrariando `10_SEGURANCA_E_PRIVACIDADE.md`.
Decisão: tabela `UserPreferences` (pesquisa ligada/desligada, consentimento versionado). `AiProviderSelector` usa Gemini só se a conta consentiu na versão vigente do termo **e** há chave real configurada; caso contrário, `FakeAiService` determinístico, que declara "Sem fonte". Pesquisa desligada deixa a dúvida pendente. Revogação vale para os próximos processamentos.
Consequências: contas existentes passam a receber respostas simuladas até consentirem em Configurações.

### ADR-020 — Segredos via configuração
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: `Jwt:*`, `ConnectionStrings:Default` e `Cors:Origins` vêm da configuração (appsettings local não versionado, variáveis de ambiente). Na ausência, valores de desenvolvimento com **aviso no log**. A chave JWT antiga deixou de existir no código: tokens emitidos antes da mudança são invalidados. Expiração padrão reduzida de 240h para 12h. Rate limit de 10 req/min por IP em `/auth` (`RateLimit:AuthPerMinute`).

### ADR-021 — Ciclo de vida da nota e busca no servidor
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: estados `Draft`, `Active`, `Archived`, `Trashed` (novo). Rotas `POST /notes/{id}/archive|trash|restore` (com `expectedVersion` opcional) e `DELETE /notes/{id}` **somente na lixeira** (409 caso contrário), apagando também as dúvidas da nota. Nota na lixeira não é editável. `GET /notes` passa a filtrar por `status` (padrão: rascunho+ativa), `query`, `categoryId`, `tagId`, ordenado por `UpdatedAt desc, Id` e com `X-Total-Count`. Busca via `ILIKE` em título e na nova coluna `PlainText` (texto extraído dos blocos no servidor; notas antigas usam `Content` até serem salvas). FTS do PostgreSQL fica para quando houver medição (ADR-008).
`PUT /notes/{id}` passa a substituir categoria (nula = remove) e tags (lista vazia = remove; nula = mantém). Categorias e tags ganharam listagem com contagem, renomear e excluir (nome único por dono, sem diferenciar maiúsculas).

### ADR-022 — Revisões imutáveis de notas
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: tabela `NoteRevisions` (UNIQUE `NoteId, NoteVersion`) com título, conteúdo, categoria e tags de cada versão salva. Criar e editar geram revisão; arquivar/lixeira e mapas não. Notas anteriores ao histórico recebem uma revisão `Baseline` com o estado anterior na primeira edição. `POST /notes/{id}/restore-revision` aplica o conteúdo como **nova** versão (`Restored`, com `RestoredFromVersion`) — o histórico nunca é reescrito. Categoria/tags que não existem mais são ignoradas na restauração. Sem política de retenção por enquanto (reavaliar com volume real).

### ADR-013 (atualização) — Dúvidas criadas no mapa
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: `Doubt.Anchor` passou a ser opcional e `Doubt.Origin` (`Selection` | `BoardQuestion`) foi adicionado. `POST /notes/{noteId}/doubts {question}` cria a dúvida sem âncora, ligada à nota (nunca ao mapa). Dúvidas do editor continuam exigindo âncora.

### ADR-023 — Jobs de pesquisa duráveis com a tabela como fila
Status: Proposto (implementado) · Data: 2026-11-09
Contexto: M09/M11/M12 pedem 202 + job durável, idempotência, lease/fencing, retry e cancelamento. SQS/LocalStack (M11/M16) ainda não está provisionado.
Decisão: `ResearchJobs` é criado **na mesma transação** da dúvida (ou por `POST /doubts/{id}/research-jobs`, que responde `202` + `Location`). O worker reivindica com `UPDATE ... WHERE Id IN (SELECT ... FOR UPDATE SKIP LOCKED) RETURNING`, lease de 2 min e `FencingToken` (token de concorrência do EF: escrita de worker obsoleto é descartada). Lease vencido é reivindicado de novo. Falhas: até 3 tentativas com backoff 10s/20s/40s. Cancelamento: imediato na fila; em execução, sinalizado e respeitado antes de gravar. Índices únicos: um job ativo por dúvida; `Idempotency-Key` por dono. Respostas registram provider e `Evidence = NoSource` (providers atuais não devolvem citações verificáveis).
Consequências: sem broker externo, a tabela é a fila e já funciona como Outbox transacional; publicar em SQS fica para quando LocalStack existir (M11/M16), mantendo este contrato.
Testes: unitários de `ResearchJob`; suíte HTTP `research` (19 verificações); recuperação de lease e migration com dados legados verificadas manualmente no banco de teste.

### ADR-024 — Contexto do mapa e sugestões com aceite humano (MAP-04/MAP-05)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: `POST /boards/{id}/context-preview` monta o snapshot `notee-graph-context/1` com escopo `all` ou `selected`. Só entram notas elegíveis **do dono** (IDs alheios/arquivados são ignorados), arestas com as duas pontas na seleção, texto simples (até 2000 caracteres por nota, 50 notas), referências, perguntas e estado das dúvidas — respostas de IA não revisadas ficam fora. Um `contextHash` (SHA-256 de IDs+versões) identifica o snapshot.
`POST /boards/{id}/suggestions` gera propostas `Pending` com um gerador **local e determinístico** (tags, categoria e termos em comum; não chama provedor externo). Aceite (`/accept`) é individual, revalida dono, elegibilidade e **versões das notas** (mudou → `Stale`, 409) e cria a aresta na mesma transação; `/dismiss` descarta. Gerar nunca altera o grafo.
Pendente: "Perguntar com este contexto" a um provedor real exige definir onde a resposta mora (dúvida de várias notas) — fica para ADR futuro; o envio externo continuará sujeito ao consentimento (ADR-019).

### ADR-025 — Observabilidade e endurecimento básico (M14/M15)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: OpenTelemetry (ASP.NET Core, HttpClient e fonte própria `Notee.Research`) com exportação OTLP **somente** se `OTEL_EXPORTER_OTLP_ENDPOINT` estiver definido. Span `research.job.process` e métricas `notee.research.jobs.enqueued|finished` e `notee.research.job.duration` carregam só IDs, tentativa, provider e estado — nunca texto. `/health/live` (sem dependências) e `/health/ready` (banco). Problem Details sempre com `traceId`; erros 500 não expõem mensagem interna. Cabeçalhos `nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` e CSP restritiva. Limite global por usuário/IP (`RateLimit:ApiPerMinute`, padrão 600/min) e cota de pesquisa por conta (`Research:MaxJobsPerHour`, padrão 60; acima disso a dúvida fica pendente e o enfileiramento manual responde 429). Swagger apenas em Development ou com `Swagger:Enabled=true`; `Properties/launchSettings.json` sobe local em Development na porta 5000.
Atualização (2026-11-16): a consulta de links de fontes introduz egress controlado. `SafeHttpClient` valida DNS/IP no socket, revalida redirects, limita método/protocolo/porta/tempo/tamanho e bloqueia redes locais/reservadas. Essa proteção não substitui controle de egress da infraestrutura.

### ADR-026 — Publicação como snapshot revisado (M08)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: módulo `Publishing` com `Publications` (slug único por autor entre ativas, `ShareToken` aleatório de 192 bits, visibilidade `Private|Unlisted|Public`, revogação), `PublicationRevisions` (cópia imutável de título+conteúdo de uma versão da nota) e `PublicProfiles` (handle único + nome público). Editar a nota não altera o publicado; o autor publica nova revisão explicitamente. Leitura anônima: `/public/notes/{handle}/{slug}` (só Public), `/shared/{token}` (Unlisted/Public), `/public/profiles/{handle}`, `/public/notes` (biblioteca). Privada só aparece na prévia do autor. Revogar e trocar o link valem imediatamente. Dúvidas, respostas de IA, trechos privados da fonte, arquivos e IDs internos não são publicados. A partir do ADR-040, cada revisão inclui uma bibliografia allowlisted com status e link de snapshot Wayback disponível no momento da publicação. Excluir a nota definitivamente remove as publicações (cascade).
O front renderiza o conteúdo publicado como texto pelo React (sem HTML do autor), evitando XSS.

### ADR-027 — Análise assistida e precedência de pesquisa automática (M10)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: `POST /notes/{id}/analysis-runs` executa um analisador **local e determinístico** (termos frequentes e tags já existentes citadas → tag; categoria existente citada → categoria; frases interrogativas → dúvida). Sugestões ficam `Pending` vinculadas à versão da nota; nova análise marca as de versões anteriores como `Stale` e não repete o que foi descartado. Aceite individual (`/suggestions/{id}/accept`) revalida a versão e aplica pelo mesmo caminho do PUT (nova versão + revisão); dúvida aceita recebe âncora real no bloco onde a frase está. Pesquisa automática: `UserPreferences.AutoResearch` (padrão ligado) e `NoteSettings.AutoResearch = inherit|on|off`; precedência pesquisa desligada > nota > conta. Mudar configurações nunca enfileira dúvidas antigas (sem backfill).

### ADR-003 (atualização) — Sessão com access token curto e refresh token rotativo (M04)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: login devolve JWT de acesso (`Jwt:AccessMinutes`, padrão 30) e refresh token opaco (`Jwt:RefreshDays`, padrão 14) guardado só como hash SHA-256 em `RefreshSessions`. `POST /auth/refresh` rotaciona (o usado é marcado e substituído na mesma família); reutilizar um token já usado revoga **toda a família** (detecção de roubo). `POST /auth/logout` revoga a família e não revela se o token existia. Reset de senha revoga todas as sessões da conta. O token de redefinição só é registrado em log em Development (não há provedor de e-mail). O front renova automaticamente uma vez ao receber 401 e redireciona ao login se falhar.
Trade-off consciente: tokens ficam no `localStorage` (risco em caso de XSS); a mitigação atual é renderizar conteúdo como texto e a CSP da API. Migrar para cookie `HttpOnly` + proteção CSRF fica para revisão deste ADR.

### ADR-028 — Outbox transacional, SQS emulado e Inbox (M11/M16)
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: todo job criado grava `OutboxMessages` (`research.job.enqueued`) na mesma transação. `OutboxDispatcher` publica pendentes (`FOR UPDATE SKIP LOCKED`, até 10 tentativas). `Messaging:Provider=inprocess` (padrão) apenas acorda o worker; `sqs` publica no SQS do **LocalStack** (credenciais fictícias, endpoint local) e `SqsJobListener` consome com dedupe em `InboxMessages (Consumer, MessageId)`. O worker continua sendo a autoridade (lease/fencing na tabela), então mensagem perdida ou duplicada não perde nem duplica pesquisa. Infra em `infra/terraform/localstack`: fila com long polling, visibility 120 s e DLQ após 5 recebimentos.
Evidência (09/11/2026, local): Terraform aplicado no LocalStack 4.4 (2 recursos); dúvida concluída em ~1 s com polling configurado em 30 s (acordada pelo evento SQS); reenvio duplicado do mesmo evento ignorado pelo Inbox; fila drenada; 11 suítes HTTP verdes em modo SQS. O CI roda as suítes nos dois modos.
Fora do escopo: SES, RDS, ECS e ALB do M16 não foram provisionados; equivalência com AWS real não é afirmada.

### ADR-029 — Provider real com fontes e custo (M13)
Status: Proposto (implementado; **não validado contra a API real**) · Data: 2026-11-09
Decisão: `IAiService.AnswerAsync` devolve texto, fontes e uso de tokens. O Gemini é chamado com a ferramenta `google_search` (grounding); somente URIs http/https presentes em `groundingMetadata.groundingChunks` viram `ResearchSources` (sem duplicatas, até 10). Com fontes, `Evidence = Sourced`; sem fontes, `NoSource` ("Sem fonte"). Tokens (`promptTokenCount`, `candidatesTokenCount`) ficam no job. A chave vai no cabeçalho `x-goog-api-key` (antes ia na URL) e o corpo de erros do provider não é propagado. Modelo e URL base configuráveis (`Gemini:Model`, `Gemini:BaseUrl`). Termo de consentimento passou à versão 2 (inclui busca na web); consentimentos v1 deixam de valer.
Evidência: testes unitários com servidor HTTP falso e suíte `provider` de ponta a ponta contra um servidor local que imita o formato documentado. Nenhuma chamada real ao Gemini foi feita nesta sessão (exigiria enviar dados para fora); validar com a chave real é a próxima verificação manual recomendada.

### ADR-030 — Múltiplos provedores de IA e painel administrativo
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: adaptadores para Gemini (grounding com fontes), Claude (SDK oficial `Anthropic` 13.6.0, `claude-opus-5-5` por padrão, ferramenta `web_search_20260209` com fontes vindas dos resultados de busca; recusa do modelo vira falha do job), ChatGPT, Grok e DeepSeek (adaptador HTTP comum no formato chat completions, sem fontes — "Sem fonte"). O antigo `OpenAiService` (pacote `OpenAI`) foi removido. A IA ativa e o modelo por provedor ficam em `SystemSettings` (cache de 10 s); chaves continuam só na configuração e nunca passam pelo painel. Acesso administrativo: conta criada a partir de `Admin:Email`/`Admin:Password` com a claim `notee_role=admin`; só `POST /auth/admin/login` emite token com `Role=admin` (30 min, sem refresh, com limite de tentativas); `/admin/*` exige a política `Admin`. A rota "escondida" do front (`VITE_ADMIN_PATH`) é só conveniência — **não** é controle de segurança. Trocas registram quem e quando. O consentimento dos usuários continua obrigatório: o texto cita o provedor ativo; trocar de provedor **não** pede novo aceite (revisar se a política de privacidade exigir consentimento por provedor).
Evidência: testes unitários dos adaptadores; suíte `admin` de ponta a ponta contra um servidor local que imita OpenAI-compatível e a Messages API (as SDKs atuais enviam a chave como `Authorization: Bearer`). Nenhuma chamada real a OpenAI, Anthropic, xAI ou DeepSeek foi feita nesta sessão.

### ADR-031 — Chaves de IA cadastradas pelo painel
Status: Proposto (implementado) · Data: 2026-11-09
Decisão: o administrador pode cadastrar/remover a chave de um provedor **apenas quando não houver chave na configuração do servidor** (`appsettings.json`/ambiente), que sempre tem prioridade e nunca é alterável pelo painel (409). Chaves do painel ficam na tabela `AiProviderSecrets`, **criptografadas** com ASP.NET Data Protection (propósito `Notee.AiProviderKeys.v1`); o valor nunca é devolvido pela API nem registrado em log — a interface mostra só a origem (`config`, `panel`, `none`). Se as chaves do Data Protection se perderem, a chave cadastrada deixa de ser legível e o provedor aparece como sem chave (basta cadastrar de novo); por isso o compose persiste o volume `notee-dpkeys`.
Evidência: suíte `admin` (31 verificações) — 409 ao tentar sobrescrever/remover chave do servidor, cadastro e remoção pelo painel, valor nunca devolvido, DeepSeek respondendo com a chave do painel; no banco de teste o valor gravado começa com `CfDJ8...` (Data Protection) e não contém o texto original.

## ADR-033 — evolução social incremental (10/11/2026)

Decisão autorizada pelo usuário: evoluir o escopo anterior sem rede social para seguidores unilaterais, feed de publicações e reposts, comunidades públicas criadas pelos usuários, avaliações de utilidade e edição simultânea por convite. Somente o dono publica uma revisão explícita. As categorias pessoais permanecem independentes das comunidades.

A implementação desta execução cobre somente a fundação: seguidores, feed cronológico paginado, curtidas e reposts. O feed consulta apenas publicações públicas ativas e revisões publicadas; nunca usa o rascunho. Chaves compostas e operações idempotentes evitam duplicação de relações e reações.

Pendentes para concluir a primeira etapa: cursor de paginação, destaques, identificação dos autores dos reposts, interações na leitura pública, biografia e aba de reposts no perfil, bloqueio e denúncias. Comunidades, comentários, métricas, ranking combinado e colaboração em tempo real ainda não implementados. A arquitetura Yjs e seu serviço de sincronização permanecem propostas para a etapa de colaboração.

## ADR-034 - descoberta combinada incremental (10/11/2026)

A descoberta permite selecionar ate 20 comunidades (uniao sem duplicacao), buscar titulo/conteudo publicado e escolher periodo de 7, 30 dias ou todo o periodo. Criterios iniciais: curtidas, reposts e recencia; pesos iguais entre criterios ativos. Contagens usam ln(1+n)/(1+ln(1+n)); recencia usa 1/(1+idadeEmDias/7); pontuacao e a media. O periodo limita publicacoes e eventos contados. Empate por data original e identificador.

Primeira entrega usa paginacao por pagina e nao congela ranking durante navegacao; cursor com janela estavel e visualizacoes permanecem pendentes. Esta limitacao deve ser resolvida antes de considerar a descoberta completa.

## ADR-035 - leituras, respostas e moderacao de comunidades (10/11/2026)

Leituras sociais contam usuarios autenticados distintos por publicacao e dia UTC, excluindo o autor. O endpoint resolve apenas publicacoes publicas ativas e usa chave composta para idempotencia concorrente. A descoberta inclui visualizacoes no conjunto de criterios de mesmo peso; leitores anonimos continuam acessando o snapshot sem registro de leitura social.

Comentarios aceitam um nivel de resposta, sempre na mesma publicacao. Exclusao pelo autor apaga o texto e preserva o marcador e as respostas. Cada comentario registra a revisao publica consultada.

O criador nomeia moderadores e suspende/restaura membros. Moderadores removem somente vinculos da comunidade, sem alterar notas de terceiros ou discussoes globais. Suspensao permanece registrada mesmo ao tentar sair da comunidade; nao impede leitura publica ou comentarios na discussao global. Moderacao global, denuncias e bloqueios ainda nao implementados.

## ADR-036 — Gráficos estruturados em notas (12/11/2026)

Status: Proposto (implementado, v1) · Plano: [PLANO_GRAFICOS_EM_NOTAS.md](PLANO_GRAFICOS_EM_NOTAS.md)

Decisão: o gráfico é um bloco do próprio conteúdo da nota (`type: "chart"`, `schemaVersion: 1`) que guarda **dados**, não imagem: `chartType` (`line` | `bar`), `title`, `description`, `xAxisLabel`, `yAxisLabel`, `unit`, `labels[]`, `series[{name, values[]}]` e `sources[{label, url?}]`. Valor ausente é `null` e nunca vira zero. Sem migration: `Content` continua sendo o array JSON de blocos e notas antigas (texto puro ou blocos sem gráfico) seguem aceitas sem mudança.

Validação no servidor (`NoteContent.Validate`, chamada no create e no update; restauração de revisão reaplica conteúdo já aceito): até 20 gráficos por nota, 1–8 séries, 1–120 rótulos, título ≤ 200, descrição ≤ 2000, eixos/unidade/rótulo/nome de série ≤ 80, até 10 fontes com rótulo obrigatório (≤ 200) e URL opcional absoluta http(s) (≤ 2048), cada série com um valor por rótulo, valores numéricos finitos ou `null`. Violação → 400 (`DomainException`). Blocos de outros tipos não são validados (compatibilidade).

Texto pesquisável: `NoteText.Extract` inclui título, descrição, eixos, unidade, rótulos, nomes de séries e rótulos de fontes (sem valores) — alimenta busca, excerpt dos mapas, contexto e analisador. `FindSentence` passou a ignorar blocos sem `text` string.

Renderização: SVG próprio no front (sem biblioteca nova), gerado da mesma estrutura que a tabela acessível exibida junto ao gráfico. Séries distinguidas por cor e por traço/marcador/padrão; ausente aparece como lacuna (linha), retângulo tracejado (barras) e “sem dado” (tabela). Fontes exibidas como “Fontes declaradas (não verificadas pelo Notee)”; links só http(s) com `rel="noopener noreferrer nofollow"`. Publicações renderizam o snapshot publicado sem buscar dados externos nem executar conteúdo do autor.

Pendências: fonte por série, importação de CSV, gráficos empilhados/outros tipos, edição simultânea, sugestão de dados vinda de conversa de IA (sempre com prévia e aceite humano), testes automatizados de interface e verificação em tela estreita.

Atualização (12/11/2026) — colagem: ao colar texto num bloco do editor (exceto código), tabelas numéricas (≥ 2 linhas `rótulo + 1..8 valores`, separadas por tab, `;`, `|` ou 2+ espaços; cabeçalho opcional) são convertidas automaticamente em blocos de gráfico, substituindo as linhas da tabela; o texto em volta continua como parágrafos. Detecção local e determinística (`features/charts/detectTables.js`), aceita formatos pt-BR (`−3,0%`, `+2,5%`, `1.234,5`) e ausentes (`—`, `n/d` → `null`). Barras quando há valores com sinal/negativos, linha para séries de anos. Fontes **nunca** são inferidas do texto em volta. Um aviso permite **Desfazer** (volta ao texto colado sem conversão); nada é salvo sem a pessoa salvar.

Atualização (12/11/2026) — visualização: o gráfico é interativo (destaque por hover/foco, tooltip, setas ←/→ percorrem os períodos com anúncio para leitor de tela) e aparece **compacto** por padrão; “Ver dados” expande descrição, tabela e fontes. `Fonte:` imediatamente abaixo de uma tabela (até 1 linha em branco) passa a ser a fonte declarada do gráfico; fontes distantes continuam não inferidas. Linhas separadoras markdown (`| --- |`) são aceitas.

## ADR-037 — Organizar em tópicos: regras locais e IA com custo (12/11/2026)

Status: Proposto (implementado).

**Regras locais (padrão).** Botão “Organizar em tópicos” reestrutura os parágrafos da nota sem reescrever palavras (`features/notes/organizeText.js`): `#`/`##`/`###` → títulos com `level` 1–3 (o primeiro `#` vira o título da nota se ele ainda for o padrão), listas, citações, código, `---` descartado, linhas só em negrito → subtítulo (negritos seguidos unidos com “·”), cartões “rótulo / # valor / legenda” → lista de destaques, tabelas → gráficos (título da seção quando a tabela não tiver um). Teste automatizado garante, no texto de referência, que nenhuma palavra é perdida nem inventada. Desfazer disponível.

**IA (opcional, com custo).** `POST /notes/{id}/organize-ai/estimate` (sem envio) e `POST /notes/{id}/organize-ai` (`confirm: true` obrigatório). Usa o provedor ativo só com consentimento v2 vigente (ADR-019); sem consentimento ou sem chave, usa a simulação local sem custo. Novo `IAiService.CompleteAsync` (sem ferramentas/busca) em Gemini, Claude, OpenAI-compatíveis e Fake. A resposta deve ser JSON de blocos; é **recusada (422)** se omitir > 2% ou acrescentar > 1% das palavras, ou perder/duplicar gráficos (enviados como `[[grafico:N]]`). A nota nunca é alterada no servidor: o editor mostra prévia e a pessoa aplica (com Desfazer). Cota em memória por usuário (`Ai:OrganizeMaxPerHour`, padrão 10/h → 429), timeout de 60 s, métricas `notee.ai.organize*` sem texto.

**Custo.** Preços opcionais em `Ai:Pricing:{provider}:InputPerMillionUsd|OutputPerMillionUsd`; nenhum preço é embutido no código. Sem configuração, a interface mostra tokens e “preço não configurado”.

**Pendências.** Revisar o texto do consentimento (v3) para citar a organização de notas — não feito agora para não invalidar consentimentos existentes; registrar o consumo por usuário em banco (hoje só métricas); cota em memória não é compartilhada entre instâncias; validação real contra provedores pagos não realizada.

## ADR-038 — Sugestões de categoria e tags (13/11/2026)

- O editor propõe categorias e tags existentes a partir de nomes presentes na nota, e tags novas a partir de termos repetidos. A proposta local usa apenas dados carregados no navegador.
- A opção de IA usa a versão salva da nota, mostra provedor, estimativa e custo antes da confirmação. Só usa provedor externo quando a conta permitiu; sem isso, executa regras locais no servidor.
- O servidor normaliza nomes da resposta, vincula nomes existentes por comparação sem acentos, limita a cinco tags e não altera taxonomia nem nota. A pessoa aplica cada item; novas entradas são criadas pelos endpoints de taxonomia. A nota só muda ao salvar.
- Limite da execução: `Ai:TaxonomyMaxPerHour` por usuário, padrão 20.

## ADR-039 — Comentários em trechos e avisos (13/11/2026)

- `NoteComments` guarda observações privadas do dono em trechos da nota salva. O editor tenta reencontrar a citação no mesmo bloco e depois em outros blocos; trechos ausentes são mostrados separadamente. A seleção de Dúvidas ou Comentários é local ao navegador.
- `PublicationComments` continua preso ao snapshot da revisão publicada; novos campos opcionais registram o trecho. Respostas de um nível herdam a âncora. O servidor valida o trecho no snapshot atual antes de criar o comentário.
- Discussão pública exige publicação Pública ativa e perfil público. `CommentsEnabled` permite ao autor impedir novos comentários. Links não listados continuam sem discussão. Comentários ocultos só aparecem ao autor, que pode restaurá-los.
- `PublicationCommentLikes` usa chave composta para uma curtida por pessoa, sem curtida própria. A visão `top` mostra três raízes por trecho (cinco comentários gerais se houver mais de dez), ordenadas por curtidas e recência; `all` pagina cinquenta raízes por página.
- `Notifications` são gravadas na mesma operação do comentário ou resposta, para o autor da publicação ou do comentário pai. O sino consulta periodicamente e marca avisos como lidos ao abrir.
- Cota de novas mensagens: `Social:CommentsPerHour` por usuário, padrão 60. A implementação usa limitador em memória, portanto a cota não é compartilhada entre instâncias.

## ADR-040 — Biblioteca de fontes e citações por nota (16/11/2026)

- `Sources` é a biblioteca privada reutilizável por dono; `SourceCitations` liga uma fonte à nota e guarda âncora/localização. Uma fonte citada não pode ser excluída até remover seus vínculos. A migration copia `NoteReferences` existentes; as rotas e tabela antigas continuam temporariamente para o inspetor do mapa.
- A aba Fontes pode resolver DOI, ISBN, YouTube ou URL para preencher um formulário, mas não salva sem ação da pessoa. A detecção local oferece citações candidatas para aceite individual; não altera a nota automaticamente.
- Publicação grava snapshot da bibliografia e dos status conhecidos. O estilo é próximo da ABNT, sem alegar conformidade normativa. Um snapshot posterior exige publicar uma nova revisão.
- O resumo e os argumentos da verificação são sinais de conferência, não prova de verdade. `SourceQuote`, arquivos e conteúdo extraído continuam privados.

## ADR-041 — Arquivos privados, licenças e snapshots (16/11/2026)

- Upload aceita PDF legível e TXT UTF-8; limite de 10 MB por arquivo e 200 MB por dono. Arquivos e texto extraído são guardados no S3 privado sob prefixo do dono/fonte; download usa URL assinada por cinco minutos. Publicação nunca inclui esses objetos.
- Cópia automática de PDF exige licença reconhecida do Unpaywall (`public-domain`, `cc-by*`, `cc-zero` ou `cc-mark`). HTML só é copiado como texto extraído quando `rel=license` aponta para licença CC conhecida em `creativecommons.org`; o HTML original não é preservado. Licença ausente/desconhecida mantém somente o link e busca de snapshot.
- Snapshot é apenas URL HTTPS de `web.archive.org/web/...`, guardada como metadado, sem cópia no S3. “Save Page Now” é opt-in pela configuração `Sources:Wayback:SaveEnabled` e começa desligado. Transcrição automática de vídeo não faz parte desta entrega.
- Extração de PDF usa PdfPig `0.1.16`; o `.nuspec` instalado declara Apache-2.0. A infraestrutura LocalStack cria o bucket e bloqueia acesso público. Em produção, a política equivalente precisa ser configurada no provedor S3.
- Limite atual: não há fluxo de exclusão de conta implementado; quando existir, deve chamar a limpeza dos objetos por dono.

## ADR-042 — Verificação em camadas e análise de citação por IA (16/11/2026)

- Camada de existência consulta Crossref para DOI, Open Library para ISBN e HTTP para URL. Compara título, ano e primeiro autor quando disponíveis; uma URL respondendo 200 confirma somente acessibilidade. Wayback é consultado em separado. A consulta automática persiste `SourceCheck` e evento Outbox; o worker usa `SKIP LOCKED`, lease de dois minutos, fencing, retry até cinco tentativas e backoff.
- Camada de citação busca `SourceQuote` (ou trecho citado) no texto extraído, primeiro na página indicada e depois no documento. A busca normaliza acentos/pontuação; resultado semelhante usa heurística de cobertura de palavras de 75%, portanto é indicação para revisão, não comparação semântica.
- Camada de IA é acionada sob demanda após estimativa e confirmação explícita. Envia afirmação/contexto curto e até 6.000 caracteres do arquivo apenas se houver consentimento externo vigente. Sem arquivo, retorna `Unverifiable` sem chamada. Fake é local e sem custo. Cota padrão: cinco análises por hora.
- A saída só é persistida quando cada excerto citado existe literalmente no texto enviado; caso contrário retorna 422. Registra veredito, argumentos, provedor, tokens e custo informado. Não apresenta percentual nem declara fato verdadeiro/falso.
- Limite: cota diária padrão de 200 verificações é conferida em banco por dono, mas a contagem e inserção ainda não são serializadas entre requisições concorrentes. A análise por IA tem a mesma limitação de corrida na cota horária.
- Verificação executada nesta implementação: build API Release, testes unitários, testes Node do frontend e build frontend. As novas suítes HTTP usam provedores falsos locais; a execução requer Postgres e LocalStack S3, e o resultado desta rodada está registrado em `docs/ESTADO_DO_PROJETO.md`.

## ADR-043 — Lentes e crítica de raciocínio (17/11/2026)

Status: Aceito para a fatia F1 (domínio + Fake). API, migration, interface e provedor real (F2–F5) continuam como proposta em `PLANO_LENTES_E_CRITICA.md`.

- `PerspectiveSuggestion` fica no módulo `Research`, ao lado de `NoteSuggestion` e `Doubt`, porque aceitar uma sugestão cria uma `Doubt` e reaproveita o fluxo de pesquisa. Tipos: `Lens` (outro ângulo sobre a nota inteira, sem âncora) e `Critique` (lacuna de raciocínio, âncora obrigatória `BlockId/ExactQuote/StartIndex/EndIndex`). Categorias fechadas em `PerspectiveCategories`.
- Regra "só perguntas" é invariante de domínio: o texto precisa terminar em `?` (até 500 caracteres). Lentes de temas políticos usam redação equilibrada ("defensores e críticos"), sem veredicto.
- A origem é a `Note.Version` usada na geração (mesmo padrão de `NoteSuggestion`), não um ID de `NoteRevision`. Versão diferente → `IsStale`; `Accept` lança `StalePerspectiveException` (a API deve mapear para 409). Aceitar cria `Doubt` com nova origem `DoubtOrigin.Perspective` (persistida como texto, sem migration); descartar guarda motivo opcional, até 300 caracteres, visível só para o owner.
- Fake determinístico (`PerspectiveRules`): até 4 lentes, escolhidas por palavras-chave (conjunto de humanas ou de matemática), e até 3 críticas, encontradas por marcadores em frases dos blocos. Também sugere crítica "um lado só" quando não há contraponto. Menos de 15 palavras → "contexto insuficiente". Conteúdo legado sem IDs de bloco recebe só lentes. É heurística lexical, não análise lógica.
- Aberto para F5: escopo enviado à IA externa (nota inteira × blocos selecionados), consentimento por nota e validação JSON da saída.

## ADR-044 — Criação de nota assistida por IA (17/11/2026)

- "Nova nota" pede o título e oferece três caminhos: escrever (fluxo anterior), descrever e gerar com IA, ou partir de outra nota. Os caminhos de IA usam `POST /notes/compose-ai/estimate` (não envia nada) e `POST /notes/compose-ai` (exige `confirm`, cota `Ai:ComposeMaxPerHour`, padrão 10/h, timeout de 90 s). A resposta é só uma prévia; a nota é criada pelo cliente depois do aceite, com `POST /notes` (que agora aceita `categoryId` e `tagIds` opcionais, validados por owner) e com `POST /sources` + `POST /notes/{id}/citations` para as fontes aceitas.
- Escopo enviado à IA: título, descrição/instrução, texto da nota base (quando houver) e nomes das categorias/tags do owner. Provedor externo só com consentimento vigente (`AiProviderSelector`); sem isso, roda a simulação local.
- Link de outra nota: `/note/{id}` só do mesmo owner (outra conta → 404); `/p/{handle}/{slug}` só publicação ativa e pública; `/s/{token}` só ativa e não privada. Publicações são lidas sempre do snapshot (`PublicationReader`), nunca do rascunho. Base de outra pessoa gera uma fonte de atribuição obrigatória com o link, o título e o nome público da autora.
- Fontes: a IA só propõe DOI/ISBN/URL. Cada um passa pela mesma resolução de `/sources/resolve` (extraída para `SourceResolutionEndpoints.TryResolveAsync`); só as encontradas voltam. Isso confirma que a fonte existe, não que sustenta o texto.
- Gráficos: gráficos da nota base voltam intactos por referência. Gráfico novo só entra se a fonte dos dados for resolvida; ele é validado com `NoteContent.Validate`, recebe a fonte no próprio bloco e a mesma fonte entra na lista da nota. Sem fonte resolvida, o gráfico é descartado. O sistema não confere os números contra a fonte, e a prévia avisa isso. Tabelas geradas ficam como texto, para não virarem gráfico sem fonte.
- O Fake não sugere fontes nem gráficos novos. Ele monta um rascunho a partir da descrição ou da base e usa a taxonomia local (`TaxonomyAi.Fake`).
- Limites: a criação não é atômica. Se uma fonte falhar depois de criada a nota, a nota fica e o problema volta como aviso. Não há cota diária nem registro persistente de custo desta função.

## ADR-045 — Fontes ligadas ao texto: referências declaradas pela IA e conferidas pelo Notee (18/11/2026)

- Contexto: o provedor ativo (DeepSeek) não pesquisa na web; respostas de dúvidas vinham sem fonte, e a nota criada com IA citava as fontes só na nota inteira.
- Decisão: a IA **declara** de onde veio cada informação e o Notee **confere** antes de exibir como fonte.
  - Criação de nota (`NoteComposer`): cada fonte traz `supports` (trechos copiados exatamente do texto gerado; só ficam os que existem no texto) e há `origins` para informação sem DOI/ISBN/URL. No cliente, cada trecho vira citação **ancorada**; sem trecho localizado, citação da nota inteira. DOI/ISBN/URL não encontrado e origens sem identificador viram fonte `Outro`, sem link, com a nota "não conferida".
  - Dúvidas (`ResearchAnswerFormat`, `ResearchReferences`, `DoubtProcessingWorker`): provedores sem busca respondem em JSON com `[n]` no texto e `references` (identificador + rótulo). O worker confere cada identificador com `SourceResolutionEndpoints.TryResolveAsync` (10 s por referência): encontrado → `ResearchSource` com link (`Verified = true`; URL, senão doi.org, senão Open Library); não encontrado/sem identificador → `ResearchSource.Declared` (`Url = null`, `Verified = false`). Marcadores são renumerados pela posição final; `[n]` sem fonte é removido. `Sourced` só com ao menos uma fonte conferida. Claude/Gemini mantêm os links da busca.
  - `GET /doubts/note/{noteId}` passa a devolver `sources`; `SourceResponse` ganha `Verified` e `Url` anulável (migration `AddResearchSourceVerification`; linhas antigas = conferidas).
- Escopo de dados inalterado: a IA continua recebendo só a pergunta e o trecho (dúvidas) e o mesmo conteúdo de antes (criação). Nada é marcado como verificado sem conferência; "conferida" significa que a referência existe, não que sustenta o texto.
- Aberto: conferir se a fonte realmente sustenta o trecho (camada de IA/verificação já existente em `SourceVerification`); números `[n]` inline para Claude/Gemini.

## ADR-046 — Respostas e notas embasadas na busca na web do DeepSeek (18/11/2026)

- Contexto: com o DeepSeek ativo, o modelo não pesquisava; as fontes eram só lembradas pela IA (ADR-045) e muitas não eram encontradas. O DeepSeek passou a oferecer Search/Fetch (`POST /v1/tools/search`, US$ 0,75 por 1.000 buscas com resultado; falha, vazio e tempo esgotado não são cobrados).
- Decisão (opção "o Notee pesquisa, a IA responde só com o que foi encontrado"):
  - Dúvidas: com o DeepSeek ativo, consentimento e chave, o worker pesquisa a pergunta (até 128 caracteres + `lang:pt,en`; o trecho não vai para a busca), filtra (`rerank_score` ≥ 1,5, no máximo 2 por site, até 6) e envia ao modelo só título/site/data/resumo numerados. A resposta cita [n]; ficam só os resultados citados, renumerados, com link, site, data e autoridade. Marcador sem resultado é removido.
  - Criação de nota: caixa "Pesquisar fontes na web" (marcada por padrão). A busca usa título + descrição; a IA indica `{"result": n, "supports": [...]}` e essas fontes entram como páginas reais (sem passar pelo resolvedor). Estimativa e custo incluem a busca.
  - Reserva: busca desligada, sem chave, com erro (402/401/429/5xx/tempo), sem resultado acima da nota mínima ou acima do teto diário → caminho do ADR-045 (referências declaradas e conferidas). A interface indica se houve busca.
  - Nunca é enviado `localization` (IP). Uma nova tentativa só para 408/429/5xx; tempo limite de 10 s.
  - Configuração `Research:WebSearch` (`Enabled`, `MinScore`, `MaxResults`, `MaxPerSite`, `MaxPerDay`, `PricePer1000Usd`); `ResearchJob.WebSearches` registra as buscas cobradas; `ResearchSource` ganha `SiteName`, `PublishedAt`, `Authority` (migration `AddWebSearchMetadata`).
- Escopo de dados: sai só a pergunta (dúvidas) ou título + descrição (criação), para o mesmo provedor que já recebia esse conteúdo; o consentimento vigente já prevê que "o provedor pode buscar na web para indicar fontes".
- Aberto: a documentação do DeepSeek não informa retenção das consultas de busca; Claude/Gemini seguem com a busca própria; desde 18/11/2026 buscas disparadas pelo próprio modelo (Web Tools) não são cobradas — reavaliar a opção 2 se o custo da busca direta pesar; leitura da página inteira (Fetch) não usada.

## ADR-047 — Fontes de artigos acadêmicos (OpenAlex) misturáveis com a internet (18/11/2026)

- Contexto: as fontes vinham só da busca na web (ADR-046), e só com o DeepSeek ativo. A pessoa quer fontes preferencialmente acadêmicas, a internet só como complemento, saber quanto veio de cada origem, excluir a Wikipédia e escolher sites bloqueados/confiáveis — e poder somar outros tipos de fonte no futuro.
- Decisão:
  - Origens plugáveis: `ISourceSearchProvider` (`DeepSeekWebSearch` = web, `OpenAlexSearch` = acadêmica) devolvem o formato único `SourceHit` (título, link, resumo, site/periódico, data, autores, DOI, origem, relevância 0–1). Um novo tipo de fonte é um novo provedor. `SourceSearchService` combina as origens.
  - Modos (`SourceMode`): `mixed` (padrão — artigos primeiro; a web só é consultada se vierem menos de `MinAcademicForArticlesOnly`=3 artigos bons, completando até 6), `academic`, `web`, `none`. Padrão da conta em `UserPreferences.SourceMode`; a criação de nota pode escolher outro (`ComposeAiRequest.Sources`; `WebSearch=false` antigo = `none`).
  - OpenAlex: `GET /works?search=…&filter=type:article|review,has_abstract:true,language:en|pt&per_page=10&select=…`; chave opcional `OpenAlex:ApiKey` (cabeçalho Bearer; sem chave o orçamento diário é menor). Resumo remontado do índice invertido; link pelo DOI › cópia aberta › página do editor; relevância normalizada pela maior da resposta (mínimo 0,35). Se a busca em inglês trouxer menos de 6, repete com os termos em português. Filtro recusado (400) → repete só com `has_abstract`. Custo ≈ US$ 1 por 1.000 buscas (erros não contam); teto `Research:Academic:MaxPerDay`.
  - Consulta: uma chamada curta à IA ativa (`SourceQueryPlanner`) gera palavras-chave em português e inglês; falha → texto original. Só quando há busca de artigos. Tokens e buscas entram no job mesmo quando a busca não acha nada e a resposta segue pelo caminho anterior.
  - Regras de sites: Wikipédia/Wikimedia/Wikiwand sempre bloqueadas (`Research:Sources:BlockedDomains` soma outras); por pessoa, `SourceDomainRule` (bloqueado|confiável, vale para subdomínios) em `GET/PUT /me/source-rules` e `DELETE /me/source-rules/{domínio}`. Confiáveis entram primeiro e com metade da nota mínima; selo "confiável".
  - Dúvidas: o caminho embasado vale para qualquer IA externa autorizada (artigos); a web segue exclusiva do DeepSeek. Sem resultado bom → ADR-045 (ou a busca própria de Claude/Gemini).
  - Criação de nota: artigos entram como fonte `article` com DOI, autores e periódico (a checagem pelo Crossref pode confirmá-los).
  - Dados gravados: `ResearchSource.Origin/Doi/Authors/Trusted`, `ResearchJob.AcademicSearches`, `UserPreferences.SourceMode`, tabela `SourceDomainRules` (migration `AddSourceOriginsAndRules`).
  - Interface: Configurações > Fontes (modo e listas), seletor "Fontes" na criação de nota, composição "x% artigos · y% internet" (fontes citadas), selos Artigo/Site, "Não usar este site".
- Escopo de dados e consentimento: sai para o OpenAlex só a consulta em palavras-chave (sem conta, IP do usuário ou nota). Como é um novo destinatário, o termo passa à **v3** (cita o OpenAlex) e quem aceitou a v2 precisa aceitar de novo; até lá nada é enviado à IA externa nem às buscas. O simulador local não pesquisa.
- Aberto: chave do OpenAlex só pela configuração do servidor (o painel admin guarda apenas chaves de provedores de IA); "Só artigos" com Claude/Gemini, quando não há artigo, ainda cai na busca própria deles (web); confiáveis por periódico (não só por site) e outros tipos de fonte (livros, dados oficiais) ficam para depois.

## ADR-048 — Widget contextual da nota (07/12/2026)

- Contexto: a pessoa quer, conforme o assunto da nota, no máximo um card de apoio logo abaixo da barra de ferramentas do editor (linha do tempo, livros, pessoas, conceitos, lugares, fórmulas) para se situar no tema. Plano: `docs/PLANO_WIDGET_CONTEXTUAL.md`.
- Decisão:
  - Disparo manual pelo botão "Sugerir widget" (estimativa de custo e confirmação, como o Organizar com IA, ADR-037) e modo automático opcional `UserPreferences.AutoWidget`, **desligado por padrão**.
  - A IA escolhe o tipo (`timeline|books|people|concepts|places|formulas` ou `none`) a partir do **texto salvo** da nota (até 12 mil caracteres). `NoteWidgetAi` valida tipos, limites de itens e de texto e descarta qualquer URL vinda da IA; resposta inaproveitável → 422, nada salvo; menos de 2 itens → `none`.
  - Conferência (`WidgetVerifier`, `Widgets:Verify`): livros no Open Library (título/autor/ano, link da obra, capa); pessoas (P569/P570), lugares (P625) e eventos da linha do tempo (P585/P580/P582) no Wikidata. Livros e pessoas não encontrados saem; lugares e eventos não encontrados ficam "não conferido"; catálogo fora do ar não remove nada. Conceitos e fórmulas não têm catálogo: selo "Gerado por IA, não conferido". Link só aparece em item conferido.
  - Persistência `NoteWidgets` (`suggested|pinned|dismissed`), um ativo por nota (índice único filtrado), `NoteVersion` para marcar "desatualizado". Fixado só é substituído com `replace:true`; o automático nunca troca fixado ou dispensado.
  - Modo automático: `NoteWidgetAutoWorker` faz polling das notas (sem outbox): nota assentada há `Widgets:AutoDelaySeconds` (120 s), ≥ 300 caracteres na primeira vez ou variação > 300 caracteres desde o último widget sugerido; cota `Ai:WidgetMaxPerHour` por conta; tentativas `none` ficam registradas (linha dispensada) para não repetir chamadas pagas; falha do provedor espera 1 h (em memória).
- Escopo de dados e consentimento: o texto da nota só vai a provedor externo com o consentimento vigente (sem ele, simulação local). Aos catálogos vão só nomes e títulos devolvidos pela IA, nunca o texto. O widget nunca altera a nota.
- Aberto: o recuo de 1 h após falha vive em memória (some ao reiniciar; com várias instâncias, cada uma tem o seu); não há botão para desfazer um "dispensar"; conferência de eventos depende de o rótulo coincidir com uma entidade do Wikidata.
