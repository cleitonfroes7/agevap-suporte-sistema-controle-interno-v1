const { test } = require('node:test');
const assert = require('node:assert/strict');
const { formatarSigad, validarSigad } = require('../wwwroot/static/processo_campos.js');

test('SIGAD formata digitação e colagem com todos os dígitos variáveis', () => {
    assert.equal(formatarSigad('123451234562026'), '12345.123456/2026');
    assert.equal(formatarSigad('00001.000123/2026'), '00001.000123/2026');
    assert.equal(formatarSigad('123456'), '12345.6');
    assert.equal(formatarSigad('12345.123456/202699'), '12345.123456/2026');
    assert.equal(formatarSigad(''), '');
});

test('SIGAD rejeita número incompleto e pontuação incorreta', () => {
    assert.ok(validarSigad('98765.987654/1999'));
    for (const value of ['', '12345.123456/26', '1234.123456/2026', '12345-123456/2026', '12345.abcdef/2026'])
        assert.equal(validarSigad(value), false, value);
});
