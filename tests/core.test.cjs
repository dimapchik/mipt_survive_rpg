'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const G = require('../src/core.js');
const C = require('../src/content.js');
function at(s, id) { const e = G.entity(id); s.player.x = e.x; s.player.y = e.y + 35; return s; }
function act(s, type, data = {}) { const result = G.dispatch(s, { type, ...data }); assert.equal(result.ok, true, result.message); return result.state; }
function study(s, id) { return act(at(s, C.ACTIVITIES[id].at), 'ACTIVITY', { id }); }

test('a theory-led route wins, consumes items, levels up, and survives save/load mid-run', () => {
  let s = G.initialState();
  s = act(at(s, 'notes'), 'PICKUP', { id: 'notes' });
  s = act(s, 'USE_ITEM', { item: 'notes' });
  s = act(at(s, 'tutor'), 'TALK', { id: 'tutor' });
  s = study(s, 'theory');
  s = G.deserialize(G.serialize(s));
  s = study(s, 'theory');
  assert.equal(s.player.level, 2);
  s = act(s, 'LEVEL_UP', { stat: 'theory' });
  assert.equal(G.examPreview(s, 'theory').ready, false, 'cramming requires recovery');
  s = study(s, 'rest');
  s = act(at(s, 'professor'), 'EXAM', { approach: 'theory' });
  assert.equal(s.phase, 'won');
  assert.equal(s.minutes, 310);
  assert.equal(s.metrics.itemsUsed, 1);
  assert.equal(s.inventory.notes, 0);
  assert.equal(s.attempts, 1);
  assert.equal(G.dispatch(s, { type: 'ACTIVITY', id: 'rest' }).ok, false);
  assert.deepEqual(G.deserialize(G.serialize(s)), s);
});
test('a practice/cooperation route can also win without the notebook', () => {
  let s = study(G.initialState(), 'practice');
  s = study(s, 'practice');
  s = act(s, 'LEVEL_UP', { stat: 'practice' });
  s = study(s, 'group');
  s = study(s, 'rest');
  s = act(at(s, 'professor'), 'EXAM', { approach: 'practice' });
  assert.equal(s.phase, 'won');
  assert.equal(s.friendship, true);
  assert.equal(s.collected.length, 0);
});
test('unprepared exam fails but leaves a recoverable day and records the reason', () => {
  const s = act(at(G.initialState(), 'professor'), 'EXAM', { approach: 'theory' });
  assert.equal(s.phase, 'playing');
  assert.equal(s.attempts, 1);
  assert.equal(s.minutes, 60);
  assert.equal(s.player.morale, 47);
  assert.equal(s.events.at(-1).success, false);
});
test('repeated cramming reaches a clear concentration failure', () => {
  let s = G.initialState();
  for (let i = 0; i < 4; i++) s = study(s, 'theory');
  assert.equal(s.phase, 'lost');
  assert.match(s.result, /Концентрация|Сил/);
  assert.equal(s.events.filter(e => e.type === 'session_finished').length, 1);
});
test('rest cannot extend the day indefinitely; resources stay clamped', () => {
  let s = G.initialState();
  for (let i = 0; i < 7; i++) s = study(s, 'rest');
  assert.equal(s.phase, 'lost');
  assert.equal(s.minutes, 600);
  assert.equal(s.player.energy, 100);
  assert.equal(s.player.focus, 100);
});
test('an exam ending exactly at 18:00 wins, one minute later fails', () => {
  const prepared = () => { const s = at(G.initialState(), 'professor'); s.player.theory = 8; return s; };
  const inTime = prepared(); inTime.minutes = 540;
  const late = prepared(); late.minutes = 541;
  assert.equal(act(inTime, 'EXAM', { approach: 'theory' }).phase, 'won');
  assert.equal(act(late, 'EXAM', { approach: 'theory' }).phase, 'lost');
});
test('knowledge alone cannot bypass energy and concentration thresholds', () => {
  for (const [resource, value] of [['energy', 19], ['focus', 29]]) {
    const s = at(G.initialState(), 'professor'); s.player.theory = 12; s.player[resource] = value;
    const result = act(s, 'EXAM', { approach: 'theory' });
    assert.notEqual(result.phase, 'won');
    assert.equal(result.events.find(e => e.type === 'exam_attempt').ready, false);
  }
});
test('pickups cannot duplicate and consuming an absent item has no effects', () => {
  const initial = at(G.initialState(), 'apple');
  const s = act(initial, 'PICKUP', { id: 'apple' });
  assert.equal(initial.inventory.apple, 0, 'commands must not mutate prior state');
  assert.equal(G.dispatch(s, { type: 'PICKUP', id: 'apple' }).ok, false);
  const used = act(s, 'USE_ITEM', { item: 'apple' });
  assert.equal(used.player.energy, 100);
  const absent = G.dispatch(used, { type: 'USE_ITEM', item: 'apple' });
  assert.equal(absent.ok, false);
  assert.equal(absent.state, used);
});
test('shop enforces money, inventory storage, and later consumption', () => {
  let s = at(G.initialState(), 'vendor');
  s = act(s, 'BUY', { item: 'coffee' });
  assert.equal(s.player.focus, 65);
  assert.equal(s.inventory.coffee, 1);
  assert.equal(s.player.money, 20);
  assert.equal(G.dispatch(s, { type: 'BUY', item: 'apple' }).ok, false);
  s = act(s, 'USE_ITEM', { item: 'coffee' });
  assert.equal(s.player.focus, 90);
  assert.equal(s.inventory.coffee, 0);
});
test('remote, unknown, and prototype-property commands leave state unchanged', () => {
  const s = G.initialState(), snapshot = G.serialize(s);
  for (const command of [{ type: 'ACTIVITY', id: 'theory' }, { type: 'EXAM', approach: 'theory' }, { type: 'ACTIVITY', id: '__proto__' }, { type: 'USE_ITEM', item: 'constructor' }, { type: 'PICKUP', id: 'unknown' }, { type: 'LEVEL_UP', stat: 'theory' }, { type: 'bad' }, null]) {
    assert.equal(G.dispatch(s, command).ok, false);
    assert.equal(G.serialize(s), snapshot);
  }
});
test('save validation rejects broken, future, impossible, and oversized saves', () => {
  assert.throws(() => G.deserialize('{oops'));
  assert.throws(() => G.deserialize('x'.repeat(200001)));
  for (const modify of [s => s.version = 2, s => s.player.energy = -1, s => s.player.x = 0, s => s.inventory.apple = 99, s => s.events = null, s => s.player.focus = '65', s => s.minutes = 600, s => s.collected.push('apple', 'apple'), s => s.result = 'wrong', s => s.metrics.distance = -1]) {
    const s = G.initialState(); modify(s); assert.throws(() => G.deserialize(JSON.stringify(s)));
  }
});
test('all interactable entities are reachable from spawn without crossing walls', () => {
  const start = G.initialState(), queue = [[190, 510]], seen = new Set(['190,510']);
  const reached = new Set();
  for (let i = 0; i < queue.length; i++) {
    const [x, y] = queue[i]; start.player.x = x; start.player.y = y;
    for (const e of C.ENTITIES) if (G.nearby(start, e.id)) reached.add(e.id);
    for (const [dx, dy] of [[10, 0], [-10, 0], [0, 10], [0, -10]]) {
      const key = `${x + dx},${y + dy}`;
      if (!seen.has(key) && G.fits(x + dx, y + dy)) { seen.add(key); queue.push([x + dx, y + dy]); }
    }
  }
  assert.deepEqual([...reached].sort(), C.ENTITIES.map(e => e.id).sort());
});
test('movement collides with walls, prevents tunnelling, and stops at terminal states', () => {
  const s = G.initialState(); s.player.x = 100; s.player.y = 400;
  assert.equal(G.move(s, -80, 0), true);
  assert.ok(s.player.x >= 65);
  assert.equal(G.fits(s.player.x, s.player.y), true);
  assert.equal(G.move(s, -1000, 0), false);
  const x = s.player.x; s.phase = 'lost';
  assert.equal(G.move(s, 30, 0), false); assert.equal(s.player.x, x);
});
test('observer notifies after valid commands and replacement, and can unsubscribe', () => {
  const store = G.createStore(at(G.initialState(), 'apple')); let calls = 0;
  const off = store.subscribe(() => calls++);
  store.dispatch({ type: 'BUY', item: 'coffee' }); assert.equal(calls, 0);
  store.dispatch({ type: 'PICKUP', id: 'apple' }); assert.equal(calls, 1);
  store.replace(G.initialState()); assert.equal(calls, 2);
  off(); store.replace(G.initialState()); assert.equal(calls, 2);
});
