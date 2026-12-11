const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const geometry = require('../wwwroot/static/workspace_geometry.js');

test('Uma âncora visual a 400 px continua alinhada ao menu na escala compacta', () => {
    const anchor = { getBoundingClientRect: () => ({ x: 400, y: 160, left: 400, right: 480, top: 160, bottom: 192, width: 80, height: 32 }) };
    const bounds = geometry.rect(anchor, .8);
    assert.equal(bounds.left, 500);
    assert.equal(bounds.bottom, 240);
    const menuLeft = bounds.right - 150;
    assert.equal(menuLeft * .8 + 150 * .8, 480);
});

test('Arraste do diagrama preserva a distância visual nas escalas normal e compacta', () => {
    for (const factor of [1, .9, .8, .7556]) assert.ok(Math.abs(geometry.unscale(120, factor) * factor - 120) < .001);
    assert.equal(geometry.unscale(120, 0), 120);
});

test('Conexões do organograma consideram sua escala local junto da escala da página', () => {
    const html = { zoom: .8, parentElement: null };
    const board = { zoom: .8889, parentElement: html };
    const node = { zoom: 1, parentElement: board };
    const context = { module: { exports: {} }, getComputedStyle: el => ({ zoom: el.zoom }) };
    vm.runInNewContext(fs.readFileSync(require.resolve('../wwwroot/static/workspace_geometry.js'), 'utf8'), context);
    const factor = context.module.exports.scale(node);
    assert.ok(Math.abs(factor - .71112) < .00001);
    assert.ok(Math.abs(context.module.exports.unscale(71.112, factor) - 100) < .001);
});

test('Geometria permanece válida sem escala em navegadores com zoom normal', () => {
    assert.equal(geometry.scale(), 1);
    assert.equal(geometry.unscale(240), 240);
    assert.equal(geometry.unscale(240, NaN), 240);
});
