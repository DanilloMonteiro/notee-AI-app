// Identidade (M04): access token curto, refresh rotativo com detecção de reuso, logout e erros.
import { call, ok, summary } from './lib.mjs';

const email = `auth${Date.now()}@test.local`;
const account = { email, password: 'Senha!Forte123', fullName: '  Ana   Souza ', phoneNumber: '(11) 98765-4321' };

const bare = await call(null, 'POST', '/auth/register', { email: `sem${email}`, password: 'Senha!Forte123' });
ok(bare.status === 400 && bare.json?.some(e => e.code === 'InvalidFullName'), 'registro sem nome -> 400 InvalidFullName');
ok(bare.status === 400 && bare.json?.some(e => e.code === 'InvalidPhoneNumber'), 'registro sem telefone -> 400 InvalidPhoneNumber');
const badPhone = await call(null, 'POST', '/auth/register', { ...account, email: `tel${email}`, phoneNumber: '123' });
ok(badPhone.status === 400 && badPhone.json?.some(e => e.code === 'InvalidPhoneNumber'), 'telefone inválido -> 400 InvalidPhoneNumber');

ok((await call(null, 'POST', '/auth/register', account)).status === 200, 'registro');
ok((await call(null, 'POST', '/auth/register', account)).status === 400, 'e-mail duplicado -> 400');
ok((await call(null, 'POST', '/auth/login', { email, password: 'errada' })).status === 401, 'senha errada -> 401');

const login = (await call(null, 'POST', '/auth/login', { email, password: 'Senha!Forte123' })).json;
ok(login.token && login.refreshToken && new Date(login.expiresAt) > new Date(), 'login devolve access e refresh token');
const me = await call(login.token, 'GET', '/me');
ok(me.status === 200, 'access token autentica');
ok(me.json?.fullName === 'Ana Souza' && me.json?.phoneNumber === '11987654321', '/me devolve nome e telefone normalizados');

const r1 = await call(null, 'POST', '/auth/refresh', { refreshToken: login.refreshToken });
ok(r1.status === 200 && r1.json.refreshToken !== login.refreshToken, 'refresh rotaciona o token');
ok((await call(r1.json.token, 'GET', '/me')).status === 200, 'novo access token funciona');

// Reuso do refresh antigo = possível roubo: revoga a família inteira
ok((await call(null, 'POST', '/auth/refresh', { refreshToken: login.refreshToken })).status === 401, 'reusar refresh já usado -> 401');
ok((await call(null, 'POST', '/auth/refresh', { refreshToken: r1.json.refreshToken })).status === 401, 'reuso revoga também o token mais novo');

// Logout revoga a sessão
const s2 = (await call(null, 'POST', '/auth/login', { email, password: 'Senha!Forte123' })).json;
ok((await call(null, 'POST', '/auth/logout', { refreshToken: s2.refreshToken })).status === 204, 'logout');
ok((await call(null, 'POST', '/auth/refresh', { refreshToken: s2.refreshToken })).status === 401, 'refresh após logout -> 401');
ok((await call(null, 'POST', '/auth/logout', { refreshToken: 'inexistente' })).status === 204, 'logout não revela tokens inexistentes');
ok((await call(null, 'POST', '/auth/refresh', { refreshToken: 'inexistente' })).status === 401, 'refresh inválido -> 401');

// Sessões independentes: logout de uma não derruba a outra
const a = (await call(null, 'POST', '/auth/login', { email, password: 'Senha!Forte123' })).json;
const b = (await call(null, 'POST', '/auth/login', { email, password: 'Senha!Forte123' })).json;
await call(null, 'POST', '/auth/logout', { refreshToken: a.refreshToken });
ok((await call(null, 'POST', '/auth/refresh', { refreshToken: b.refreshToken })).status === 200, 'outra sessão continua válida');

// Erros específicos (cadastro e login robustos)
const badEmail = await call(null, 'POST', '/auth/register', { ...account, email: 'sem-arroba' });
ok(badEmail.status === 400 && badEmail.json?.some(e => e.code === 'InvalidEmail'), 'e-mail inválido -> 400 InvalidEmail');
const dup = await call(null, 'POST', '/auth/register', { ...account, email: `  ${email.toUpperCase()} ` });
ok(dup.status === 400 && dup.json?.some(e => e.code === 'DuplicateEmail'), 'e-mail duplicado (caixa/espaços diferentes) -> DuplicateEmail');
const many = await call(null, 'POST', '/auth/register', { email: `x${email}`, password: 'fraca' });
const codes = new Set((many.json ?? []).map(e => e.code));
ok(many.status === 400 && codes.has('InvalidFullName') && codes.has('PasswordRequiresDigit'), 'cadastro devolve todos os erros de uma vez');
const noPass = await call(null, 'POST', '/auth/register', { ...account, email: `np${email}`, password: '' });
ok(noPass.status === 400 && noPass.json?.some(e => e.code === 'PasswordRequired'), 'senha vazia -> 400 PasswordRequired (não 500)');

const wrong = await call(null, 'POST', '/auth/login', { email, password: 'errada' });
ok(wrong.json?.code === 'InvalidCredentials', 'senha errada traz code InvalidCredentials');
const ghost = await call(null, 'POST', '/auth/login', { email: `ninguem${email}`, password: 'x' });
ok(ghost.status === 401 && ghost.json?.code === 'InvalidCredentials', 'e-mail inexistente responde igual à senha errada');
const empty = await call(null, 'POST', '/auth/login', { email: '', password: '' });
ok(empty.status === 400 && empty.json?.code === 'MissingCredentials', 'login vazio -> 400 MissingCredentials');
ok((await call(null, 'POST', '/auth/login', { email: `  ${email} `, password: 'Senha!Forte123' })).status === 200, 'login ignora espaços no e-mail');

// Bloqueio após 5 senhas erradas seguidas, com tempo de espera
const lockEmail = `lock${email}`;
await call(null, 'POST', '/auth/register', { ...account, email: lockEmail });
let last;
for (let i = 0; i < 5; i++) last = await call(null, 'POST', '/auth/login', { email: lockEmail, password: 'errada' });
ok(last.status === 423 && last.json?.code === 'LockedOut' && last.json?.retryAfterSeconds > 0, '5 erros seguidos -> 423 LockedOut');
const stillLocked = await call(null, 'POST', '/auth/login', { email: lockEmail, password: 'Senha!Forte123' });
ok(stillLocked.status === 423, 'conta bloqueada recusa até a senha certa');

ok((await call(null, 'POST', '/auth/forgot-password', { email: 'naoexiste@test.local' })).status === 200, 'esqueci a senha não revela se o e-mail existe');

process.exit(summary('auth') ? 1 : 0);
