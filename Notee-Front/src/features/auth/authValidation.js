// Validação e mensagens de erro do login e do cadastro (M04).
// As regras espelham a API (Program.cs → AddIdentityCore e AccountData.IsValidEmail):
// o front avisa cedo, mas quem decide é sempre o servidor.

export const EMAIL_MAX_LENGTH = 256;
export const FULL_NAME_MIN = 2;
export const FULL_NAME_MAX = 120;

/** Regras de senha do ASP.NET Identity configuradas na API, na ordem em que aparecem na tela. */
export const PASSWORD_RULES = [
  { id: 'length', label: 'Pelo menos 8 caracteres', test: p => p.length >= 8 },
  { id: 'upper', label: 'Uma letra maiúscula', test: p => /\p{Lu}/u.test(p) },
  { id: 'lower', label: 'Uma letra minúscula', test: p => /\p{Ll}/u.test(p) },
  { id: 'digit', label: 'Um número', test: p => /\p{Nd}/u.test(p) },
  { id: 'symbol', label: 'Um símbolo (ex.: ! @ # $)', test: p => /[^\p{L}\p{Nd}]/u.test(p) },
];

export function passwordChecklist(password = '') {
  return PASSWORD_RULES.map(rule => ({ id: rule.id, label: rule.label, ok: rule.test(password) }));
}

/** Formato prático: local@dominio.tld, sem espaços. Mesma regra de AccountData.IsValidEmail. */
export function isValidEmail(value = '') {
  const email = value.trim();
  if (!email || email.length > EMAIL_MAX_LENGTH || /\s/.test(email) || email.includes('..')) return false;
  const at = email.indexOf('@');
  if (at <= 0 || at !== email.lastIndexOf('@') || at > 64) return false;
  const domain = email.slice(at + 1);
  const dot = domain.lastIndexOf('.');
  return dot > 0 && dot < domain.length - 2 && !domain.startsWith('-');
}

function emailError(value) {
  if (!value.trim()) return 'Informe seu e-mail.';
  if (!isValidEmail(value)) return 'Informe um e-mail válido, ex.: voce@exemplo.com.';
  return null;
}

function phoneDigits(value = '') {
  return value.replace(/\D/g, '');
}

/** Erros por campo do login. Só checa presença e formato: a senha em si quem valida é a API. */
export function validateLogin({ email = '', password = '' }) {
  const errors = {};
  const e = emailError(email);
  if (e) errors.email = e;
  if (!password) errors.password = 'Informe sua senha.';
  return errors;
}

/** Erros por campo do cadastro. `password` só recebe mensagem resumida; o checklist mostra o detalhe. */
export function validateRegister({ fullName = '', phoneNumber = '', email = '', password = '', confirm = '' }) {
  const errors = {};
  const name = fullName.trim().replace(/\s+/g, ' ');
  if (!name) errors.fullName = 'Informe seu nome.';
  else if (name.length < FULL_NAME_MIN) errors.fullName = `O nome precisa ter pelo menos ${FULL_NAME_MIN} caracteres.`;
  else if (name.length > FULL_NAME_MAX) errors.fullName = `O nome pode ter no máximo ${FULL_NAME_MAX} caracteres.`;

  const digits = phoneDigits(phoneNumber);
  if (!phoneNumber.trim()) errors.phoneNumber = 'Informe seu telefone.';
  else if (digits.length < 10 || digits.length > 15) errors.phoneNumber = 'Informe um telefone válido com DDD, ex.: (11) 98765-4321.';

  const e = emailError(email);
  if (e) errors.email = e;

  if (!password) errors.password = 'Crie uma senha.';
  else if (passwordChecklist(password).some(r => !r.ok)) errors.password = 'A senha ainda não atende a todos os requisitos.';

  if (!confirm) errors.confirm = 'Repita a senha.';
  else if (password && confirm !== password) errors.confirm = 'As senhas não coincidem.';

  return errors;
}

/** Ordem dos campos na tela: usada para focar o primeiro com erro. */
export const REGISTER_FIELDS = ['fullName', 'phoneNumber', 'email', 'password', 'confirm'];
export const LOGIN_FIELDS = ['email', 'password'];

export function firstInvalid(errors, order) {
  return order.find(f => errors[f]) || null;
}

// ---- Erros vindos da API ----

/** "30 segundos", "1 minuto", "15 minutos". */
export function formatWait(seconds) {
  const s = Math.max(1, Math.ceil(Number(seconds) || 0));
  if (s < 60) return `${s} segundo${s === 1 ? '' : 's'}`;
  const m = Math.ceil(s / 60);
  return `${m} minuto${m === 1 ? '' : 's'}`;
}

function waitSeconds(err) {
  return err?.problem?.retryAfterSeconds ?? err?.retryAfter ?? null;
}

/** Falhas que não dependem do formulário: sem rede, limite de tentativas, erro interno. */
function transportError(err) {
  if (!err?.status) return 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.';
  if (err.status === 429) {
    const wait = waitSeconds(err);
    return wait
      ? `Muitas tentativas seguidas. Aguarde ${formatWait(wait)} e tente novamente.`
      : 'Muitas tentativas seguidas. Aguarde um pouco e tente novamente.';
  }
  if (err.status >= 500) return 'O servidor teve um problema ao processar seu pedido. Tente novamente em instantes.';
  return null;
}

/** Mensagem única para uma falha de login. */
export function describeLoginError(err) {
  const transport = transportError(err);
  if (transport) return transport;
  const code = err?.problem?.code;
  if (err.status === 423 || code === 'LockedOut') {
    const wait = waitSeconds(err);
    return `Sua conta foi bloqueada temporariamente após várias tentativas com senha incorreta. Tente novamente${
      wait ? ` em ${formatWait(wait)}` : ' mais tarde'
    }.`;
  }
  if (err.status === 401 || code === 'InvalidCredentials') return 'E-mail ou senha incorretos. Confira os dados e tente novamente.';
  if (code === 'MissingCredentials') return 'Informe e-mail e senha.';
  return err?.problem?.detail || 'Não foi possível entrar. Tente novamente.';
}

const PASSWORD_CODES = {
  PasswordRequired: 'Crie uma senha.',
  PasswordTooShort: 'A senha precisa ter pelo menos 8 caracteres.',
  PasswordRequiresDigit: 'A senha precisa ter pelo menos um número.',
  PasswordRequiresLower: 'A senha precisa ter pelo menos uma letra minúscula.',
  PasswordRequiresUpper: 'A senha precisa ter pelo menos uma letra maiúscula.',
  PasswordRequiresNonAlphanumeric: 'A senha precisa ter pelo menos um símbolo (ex.: ! @ #).',
  PasswordRequiresUniqueChars: 'A senha precisa ter mais caracteres diferentes.',
};

const FIELD_CODES = {
  DuplicateUserName: ['email', 'Já existe uma conta com este e-mail.'],
  DuplicateEmail: ['email', 'Já existe uma conta com este e-mail.'],
  EmailRequired: ['email', 'Informe seu e-mail.'],
  InvalidEmail: ['email', 'Informe um e-mail válido, ex.: voce@exemplo.com.'],
  InvalidUserName: ['email', 'Informe um e-mail válido, ex.: voce@exemplo.com.'],
  InvalidFullName: ['fullName', 'Informe seu nome (pelo menos 2 caracteres).'],
  InvalidPhoneNumber: ['phoneNumber', 'Informe um telefone válido com DDD, ex.: (11) 98765-4321.'],
};

/**
 * Converte a resposta de POST /auth/register em erros por campo.
 * @returns {{ fields: Record<string,string>, form: string[], emailTaken: boolean }}
 */
export function mapRegisterErrors(err) {
  const result = { fields: {}, form: [], emailTaken: false };
  const transport = transportError(err);
  if (transport) {
    result.form.push(transport);
    return result;
  }

  const list = Array.isArray(err?.problem) ? err.problem : [];
  const passwordMsgs = [];
  for (const item of list) {
    if (PASSWORD_CODES[item.code]) {
      passwordMsgs.push(PASSWORD_CODES[item.code]);
    } else if (FIELD_CODES[item.code]) {
      const [field, msg] = FIELD_CODES[item.code];
      result.fields[field] ??= msg;
      if (item.code === 'DuplicateEmail' || item.code === 'DuplicateUserName') result.emailTaken = true;
    } else if (item.description) {
      result.form.push(item.description);
    }
  }
  if (passwordMsgs.length) result.fields.password = [...new Set(passwordMsgs)].join(' ');
  if (!list.length) result.form.push(err?.problem?.detail || err?.message || 'Não foi possível criar a conta. Tente novamente.');
  result.form = [...new Set(result.form)];
  return result;
}
