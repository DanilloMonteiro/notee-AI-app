// Exemplos da galeria pública de widgets (ADR-048). Dados ilustrativos fixos: nenhuma chamada à API,
// à IA ou aos catálogos. Marcas "conferido" simulam o resultado da conferência, mas SEM links de catálogo
// (não inventamos URLs verificadas); só os lugares trazem coordenadas conhecidas para o link do mapa.

/** Regras de cada tipo, espelhando NoteWidgetAi (backend). */
export const KIND_INFO = {
  timeline: {
    when: 'Notas de história, biografias e processos com datas: guerras, revoluções, períodos, movimentos.',
    items: '5 a 9 marcos (ano, fim opcional e descrição), com o período da nota em destaque.',
    verification: 'Datas de eventos conferidas no Wikidata (ponto no tempo ou início/fim). O que não for encontrado fica “não conferido”.',
  },
  books: {
    when: 'Literatura, teoria, autores e obras de referência sobre o assunto.',
    items: '3 a 6 livros (título, autor e ano).',
    verification: 'Conferidos no Open Library: o ano é corrigido e entram capa e link da obra. Livro não encontrado sai do card.',
  },
  people: {
    when: 'Ciência, filosofia, política e artes: quem foram as pessoas centrais do tema.',
    items: '3 a 6 pessoas (nome, nascimento e morte, papel).',
    verification: 'Nascimento e morte conferidos no Wikidata. Pessoa não encontrada sai do card.',
  },
  concepts: {
    when: 'Matérias com vocabulário próprio: economia, direito, biologia, programação.',
    items: '3 a 8 termos com definição curta.',
    verification: 'Não há catálogo: sempre “Gerado por IA, não conferido”.',
  },
  places: {
    when: 'Geografia, viagens, navegações, batalhas e qualquer tema ligado a lugares.',
    items: '2 a 6 lugares com o motivo de cada um.',
    verification: 'Coordenadas conferidas no Wikidata; com elas aparece o link para o OpenStreetMap.',
  },
  formulas: {
    when: 'Física, química, matemática e estatística.',
    items: '2 a 6 fórmulas (nome, expressão e significado).',
    verification: 'Não há catálogo: sempre “Gerado por IA, não conferido”.',
  },
};

const wd = { verified: true, verifiedBy: 'wikidata' };
const ol = { verified: true, verifiedBy: 'openlibrary' };

export const WIDGET_DEMOS = [
  {
    id: 'demo-timeline',
    kind: 'timeline',
    title: 'Revolução Francesa',
    note: 'Nota de exemplo: “Revolução Francesa — causas e fases”',
    items: [
      { year: 1789, label: 'Queda da Bastilha', isNoteFocus: true, ...wd },
      { year: 1791, label: 'Constituição de 1791', ...wd },
      { year: 1792, label: 'Proclamação da Primeira República', ...wd },
      { year: 1793, endYear: 1794, label: 'Período do Terror', verified: false },
      { year: 1799, label: 'Golpe do 18 de Brumário', ...wd },
      { year: 1804, label: 'Napoleão é coroado imperador', ...wd },
      { year: 1815, label: 'Batalha de Waterloo', ...wd },
    ],
  },
  {
    id: 'demo-books',
    kind: 'books',
    title: 'Realismo no Brasil',
    note: 'Nota de exemplo: “Realismo e naturalismo na literatura brasileira”',
    items: [
      { title: 'Memórias Póstumas de Brás Cubas', author: 'Machado de Assis', year: 1881, ...ol },
      { title: 'O Ateneu', author: 'Raul Pompeia', year: 1888, ...ol },
      { title: 'O Cortiço', author: 'Aluísio Azevedo', year: 1890, ...ol },
      { title: 'Dom Casmurro', author: 'Machado de Assis', year: 1899, ...ol },
    ],
  },
  {
    id: 'demo-people',
    kind: 'people',
    title: 'Física moderna',
    note: 'Nota de exemplo: “O nascimento da física quântica”',
    items: [
      { name: 'Max Planck', born: 1858, died: 1947, role: 'Propôs a quantização da energia (1900).', ...wd },
      { name: 'Marie Curie', born: 1867, died: 1934, role: 'Pesquisas pioneiras sobre radioatividade.', ...wd },
      { name: 'Albert Einstein', born: 1879, died: 1955, role: 'Efeito fotoelétrico e teoria da relatividade.', ...wd },
      { name: 'Niels Bohr', born: 1885, died: 1962, role: 'Modelo atômico com níveis de energia.', ...wd },
    ],
  },
  {
    id: 'demo-concepts',
    kind: 'concepts',
    title: 'Conceitos de macroeconomia',
    note: 'Nota de exemplo: “Como os juros afetam a inflação”',
    items: [
      { term: 'Inflação', definition: 'Aumento generalizado e contínuo dos preços, que reduz o poder de compra da moeda.' },
      { term: 'PIB', definition: 'Valor de todos os bens e serviços finais produzidos em um país num período.' },
      { term: 'Taxa Selic', definition: 'Taxa básica de juros da economia brasileira, definida pelo Copom do Banco Central.' },
      { term: 'Câmbio', definition: 'Preço de uma moeda estrangeira expresso na moeda nacional.' },
    ],
  },
  {
    id: 'demo-places',
    kind: 'places',
    title: 'Grandes Navegações',
    note: 'Nota de exemplo: “A expansão marítima portuguesa”',
    items: [
      { name: 'Lisboa', why: 'Porto de partida das principais expedições portuguesas.', lat: 38.7223, lon: -9.1393, ...wd },
      { name: 'Cabo da Boa Esperança', why: 'Contornado por Bartolomeu Dias em 1488, abrindo a rota para o Índico.', lat: -34.3568, lon: 18.474, ...wd },
      { name: 'Calicute', why: 'Onde Vasco da Gama chegou em 1498, estabelecendo a rota marítima para a Índia.', lat: 11.2588, lon: 75.7804, ...wd },
      { name: 'Porto Seguro', why: 'Região onde a frota de Cabral chegou em 1500.', verified: false },
    ],
  },
  {
    id: 'demo-formulas',
    kind: 'formulas',
    title: 'Mecânica básica',
    note: 'Nota de exemplo: “Leis de Newton e energia”',
    items: [
      { name: 'Segunda lei de Newton', expression: 'F = m · a', meaning: 'A força resultante é o produto da massa pela aceleração.' },
      { name: 'Energia cinética', expression: 'Ec = m · v² / 2', meaning: 'Energia associada ao movimento de um corpo.' },
      { name: 'Energia potencial gravitacional', expression: 'Ep = m · g · h', meaning: 'Energia armazenada pela altura em relação a um referencial.' },
      { name: 'Velocidade média', expression: 'v = Δs / Δt', meaning: 'Deslocamento dividido pelo intervalo de tempo.' },
    ],
  },
];

/** Converte um exemplo no formato do widget da API (status sugerido, simulação). */
export function demoWidget(demo, { unverified = false } = {}) {
  return {
    id: demo.id,
    kind: demo.kind,
    title: demo.title,
    status: 'suggested',
    provider: 'demo',
    noteVersion: 1,
    items: unverified ? demo.items.map(({ verified: _v, verifiedBy: _b, lat: _la, lon: _lo, ...rest }) => ({ ...rest, verified: false })) : demo.items,
  };
}
