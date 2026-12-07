import test from 'node:test';
import assert from 'node:assert/strict';
import {
  describeLoginError,
  firstInvalid,
  formatWait,
  isValidEmail,
  mapRegisterErrors,
  passwordChecklist,
  REGISTER_FIELDS,
  validateLogin,
  validateRegister,
} from './authValidation.js';

const valid = { fullName: 'Ana Souza', phoneNumber: '(11) 98765-4321', email: 'ana@exemplo.com', password: 'Senha!Forte1', confirm: 'Senha!Forte1' };

test('e-mail: aceita formatos comuns e recusa inválidos', () => {
  for (const ok of ['ana@exemplo.com', 'a.b+tag@sub.dominio.com.br', '  ana@x.io  ']) assert.equal(isValidEmail(ok), true, ok);
  for (const bad of ['', 'ana', 'ana@', '@x.com', 'ana@x', 'ana@x.c', 'a@@x.com', 'a b@x.com', 'ana@x..com', 'ana..b@x.com', 'ana@-x.com'])
    assert.equal(isValidEmail(bad), false, bad);
});

test('senha: checklist segue as regras do Identity', () => {
  const byId = p => Object.fromEntries(passwordChecklist(p).map(r => [r.id, r.ok]));
  assert.deepEqual(byId('abc'), { length: false, upper: false, lower: true, digit: false, symbol: false });
  assert.deepEqual(byId('Senha!Forte1'), { length: true, upper: true, lower: true, digit: true, symbol: true });
  assert.equal(byId('ÁRVORE#é1x').upper, true); // maiúscula acentuada conta, como no char.IsUpper do .NET
});

test('cadastro: formulário válido não tem erros', () => {
  assert.deepEqual(validateRegister(valid), {});
});

test('cadastro: aponta cada campo com problema', () => {
  const errors = validateRegister({ fullName: ' a ', phoneNumber: '123', email: 'ana@', password: 'fraca', confirm: 'outra' });
  assert.deepEqual(Object.keys(errors).sort(), ['confirm', 'email', 'fullName', 'password', 'phoneNumber']);
  assert.equal(errors.confirm, 'As senhas não coincidem.');
  assert.equal(firstInvalid(errors, REGISTER_FIELDS), 'fullName');
  assert.equal(validateRegister({ ...valid, confirm: '' }).confirm, 'Repita a senha.');
});

test('login: exige e-mail válido e senha', () => {
  assert.deepEqual(validateLogin({ email: 'ana@exemplo.com', password: 'x' }), {});
  assert.deepEqual(Object.keys(validateLogin({ email: 'x', password: '' })), ['email', 'password']);
});

test('login: mensagem específica para cada falha', () => {
  assert.match(describeLoginError({ status: 401, problem: { code: 'InvalidCredentials' } }), /E-mail ou senha incorretos/);
  assert.match(describeLoginError({ status: 423, problem: { code: 'LockedOut', retryAfterSeconds: 840 } }), /bloqueada.*14 minutos/);
  assert.match(describeLoginError({ status: 429, retryAfter: 30 }), /Aguarde 30 segundos/);
  assert.match(describeLoginError({ status: 503 }), /servidor teve um problema/);
  assert.match(describeLoginError(new TypeError('Failed to fetch')), /Não foi possível conectar/);
});

test('cadastro: erros da API viram erros por campo', () => {
  const r = mapRegisterErrors({
    status: 400,
    problem: [
      { code: 'DuplicateUserName', description: 'x' },
      { code: 'DuplicateEmail', description: 'x' },
      { code: 'PasswordRequiresDigit', description: 'x' },
      { code: 'PasswordRequiresUpper', description: 'x' },
      { code: 'InvalidPhoneNumber', description: 'x' },
      { code: 'Desconhecido', description: 'Algo novo.' },
    ],
  });
  assert.equal(r.fields.email, 'Já existe uma conta com este e-mail.');
  assert.equal(r.emailTaken, true);
  assert.match(r.fields.password, /número.*maiúscula/);
  assert.ok(r.fields.phoneNumber);
  assert.deepEqual(r.form, ['Algo novo.']);
  assert.deepEqual(mapRegisterErrors({ status: 429 }).form, ['Muitas tentativas seguidas. Aguarde um pouco e tente novamente.']);
});

test('espera formatada', () => {
  assert.equal(formatWait(1), '1 segundo');
  assert.equal(formatWait(59), '59 segundos');
  assert.equal(formatWait(60), '1 minuto');
  assert.equal(formatWait(900), '15 minutos');
});
