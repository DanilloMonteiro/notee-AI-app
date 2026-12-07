# Widget contextual da nota (ADR-048, proposta)

> Status: **implementado em 07/12/2026** na branch `feature/widget-contextual` (ver ADR-048 e `ESTADO_DO_PROJETO.md`). Desvio do plano: o modo automático usa polling da tabela de notas, sem outbox.

## Contexto
A pessoa quer que, conforme o assunto da nota, apareça **no máximo um** card especial logo abaixo da barra de ferramentas do editor (`ne-tools`: tipo de bloco, Dúvida, Comentar, Citar…), para ajudar a se situar no tema: linha do tempo histórica, livros de referência, pessoas relacionadas, conceitos-chave, lugares, fórmulas.
Decisões já tomadas:
- **Disparo:** botão "Sugerir widget", com estimativa de custo como no Organizar com IA, mais uma opção em Configurações para gerar sozinho ao salvar. Essa opção vem desligada por padrão.
- **Conferência:** a IA escolhe o tipo e os itens. Livros são conferidos no Open Library e pessoas, datas e lugares no Wikidata. O que não for encontrado fica marcado "não conferido" ou é removido.
- **Tipos v1:** `timeline`, `books`, `people`, `concepts`, `places`, `formulas`.

Regras do AGENTS.md que se aplicam:
- Nada vai para a IA externa sem consentimento (termo v3).
- O widget é sugestão: a pessoa pode fixar ou dispensar, e ele nunca altera o texto da nota.
- Nenhum link é inventado: só entra URL que veio do catálogo conferido.

## Backend (Notee-API/src/NoteLab)

**1. Domínio:** `Modules/Notes/Domain/NoteWidget.cs`
- Campos: `Id`, `NoteId`, `OwnerId`, `NoteVersion` (versão da nota usada), `Kind`, `Title`, `PayloadJson` (itens normalizados), `Status` (`suggested|pinned|dismissed`), `Provider`, `CostUsd`, `CreatedAt`.
- Regra de uma nota → um widget ativo: o mais recente que não foi dispensado.
- Migration `AddNoteWidgets`, com índice único em `(NoteId)` filtrado por status ativo e `OwnerId` em todas as consultas.

**2. Regras (puras, testáveis):** `Modules/Notes/Application/NoteWidgetAi.cs`, no mesmo molde de `NoteAiOrganizer.cs`
- `Marker`, `SystemPrompt`, `UserPrompt(title, plainText)`. O texto é truncado em cerca de 12k caracteres, como em `TaxonomyAiEndpoints`.
- O prompt pede JSON `{kind, title, items:[…]}` com um esquema por tipo:
  - **timeline:** `{year, endYear?, label, isNoteFocus}`, de 5 a 9 itens;
  - **books:** `{title, author, year}`, de 3 a 6;
  - **people:** `{name, born?, died?, role}`, de 3 a 6;
  - **concepts:** `{term, definition}`, curto;
  - **places:** `{name, why}`;
  - **formulas:** `{name, expression, meaning}`.
- `kind:"none"` quando nenhum tipo se encaixa.
- `Parse` + `Validate`:
  - aceita só os tipos permitidos e corta os limites de itens e de tamanho dos textos;
  - descarta qualquer URL vinda da IA;
  - rejeita a resposta com `WidgetRejectedException`, sem salvar nada, quando ela não puder ser aproveitada.

**3. Conferência externa:** `Modules/Research/Infrastructure/OpenLibraryLookup.cs` e `WikidataLookup.cs`
- São `HttpClient` tipados, registrados como `OpenAlexSearch` em `Program.cs:109`, com timeout curto, User-Agent genérico e feature flag em `Widgets:Verify`.
- **Livros:** busca em `openlibrary.org/search.json?title=&author=`. Se achar, grava `verified=true`, o ano real, o link da obra e a capa (`covers.openlibrary.org`).
- **Pessoas, lugares e eventos:** `wbsearchentities` + `wbgetentities` no Wikidata, conferindo nascimento e morte (P569/P570), coordenadas (P625) e data do evento (P585/P580). Se achar, corrige a data e marca `verified` com o link da entidade.
- `concepts` e `formulas` não têm catálogo: ficam com o selo "gerado por IA, não conferido".
- Livros e pessoas que não forem encontrados são removidos; se sobrarem menos de 2 itens, o resultado é `kind:"none"`.
- Para a IA vai o texto da nota. Para os catálogos vão **só os nomes e títulos** que a IA devolveu, nunca o conteúdo da nota.

**4. Endpoints:** `Modules/Notes/Application/NoteWidgetEndpoints.cs`, no padrão de `OrganizeAiEndpoints.cs`
- `GET /notes/{id}/widget`: devolve o widget ativo, ou 204 se não houver. Inclui `stale` quando `NoteVersion` é menor que `note.Version`.
- `POST /notes/{id}/widget/estimate`: provedor, consentimento e custo, sem enviar nada.
- `POST /notes/{id}/widget` com `{confirm:true}`:
  - gera, confere e salva o widget como `suggested`;
  - se já houver um widget `pinned`, o novo só o substitui com `replace:true`;
  - tem rate limit `widget-ai`, com `Ai:WidgetMaxPerHour` padrão 10;
  - trata falhas do provedor com 502 sem detalhes e reaproveita as métricas `Notee.Ai`.
- `POST /widgets/{wid}/pin` e `POST /widgets/{wid}/dismiss`.

**5. Automático opcional**
- Novo campo `UserPreferences.AutoWidget`, padrão `false`, editável por `PATCH /me/preferences`.
- Quando ligado, há consentimento e o texto mudou bastante, o salvamento da nota grava uma mensagem no outbox. Proposta de critério: versão nova e mais de 300 caracteres de diferença desde o último widget.
- O worker gera o widget em segundo plano e não substitui um widget `pinned`.
- Reaproveita o padrão de `DoubtProcessingWorker` / Outbox. Detalhe a confirmar na implementação: existe tópico genérico ou será preciso um novo.

**6. Provedor simulado:** em `FakeAiService.cs`, um ramo `system.StartsWith(NoteWidgetAi.Marker)` devolve um widget determinístico. Ex.: palavras como "guerra" ou "século" geram uma `timeline`. Isso permite testar sem custo.

## Frontend (Notee-Front/src)

- `features/widgets/NoteWidget.jsx`: card colapsável inserido em `pages/Note.jsx` logo após o `</div>` da barra `ne-tools` (cerca da linha 1700).
  - **Cabeçalho:** ícone do tipo, título, selo "Conferido em Open Library/Wikidata" ou "Gerado por IA, não conferido", aviso "a nota mudou, atualizar?" quando `stale`, e as ações Fixar, Dispensar, Atualizar e Recolher (o estado recolhido fica salvo no `localStorage`).
  - **Renderizadores por tipo** em `features/widgets/renderers/`:
    - `Timeline`: eixo horizontal rolável, com o período da nota em destaque;
    - `Books`: cards com capa, autor e ano, com link só se conferido;
    - `People`: nome, período de vida e papel;
    - `Concepts`: lista termo → definição;
    - `Places`: lista com link para o mapa do OpenStreetMap a partir das coordenadas do Wikidata, sem embed;
    - `Formulas`: expressão em fonte mono.
- **Sem widget:** um botão discreto "✨ Sugerir widget" na barra `ne-tools`, ao lado de "Organizar com IA". Ele abre um modal de estimativa e confirmação (`WidgetAiModal.jsx`), copiando `OrganizeAiModal.jsx`.
  - Se não houver consentimento v3, o modal mostra o mesmo aviso usado na criação de nota.
- `features/widgets/widgetModel.js`: normalização e funções puras (ordenar a timeline, posicionar o foco, rótulos dos tipos), com testes.
- **Settings.jsx:** opção "Gerar widget contextual automaticamente ao salvar", desligada por padrão, ao lado das opções de fontes.
- **Estilo:** classes `ne-widget*` em `index.css`, usando os tokens existentes (cores de categoria, `card`, `tiny muted`).

## Documentação
- ADR-048 em `docs/13_ADRS_E_DECISOES_ABERTAS.md`.
- Contratos em `docs/06_API_E_CONTRATOS.md` e tabela em `docs/05_MODELO_DE_DADOS.md`.
- Nova entrada em `docs/ESTADO_DO_PROJETO.md`, só com o que for realmente executado.
- Branch nova `feature/widget-contextual`, criada a partir da `main` depois do merge da `feature/fontes-academicas`, ou a partir dela se o PR ainda não tiver sido mesclado.

## Verificação
- **`dotnet test`:**
  - `NoteWidgetAiTests`: parse, limites, tipos inválidos, URLs descartadas e `none`;
  - `WidgetVerificationTests`: Open Library e Wikidata simulados com `HttpMessageHandler` falso, cobrindo item conferido, data corrigida e item removido;
  - `has-pending-model-changes` sem diferenças.
- **HTTP contra o Postgres descartável com o provedor `fake`:**
  - estimativa sem consentimento;
  - geração exige `confirm`;
  - isolamento por dono (404 para outra pessoa);
  - fixar e dispensar;
  - `stale` depois de editar a nota;
  - automático desligado não gera nada.
- **Front:** `npm test` (novos testes de `widgetModel`), `npm run build` e `oxlint` nos arquivos alterados.
- **No navegador**, se houver como abrir: nota de história mostra a linha do tempo abaixo da barra, Dispensar some com o card e Fixar mantém. Se não for possível verificar no navegador, registrar como não verificado.
