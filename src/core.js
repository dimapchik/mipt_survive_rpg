(function (root, factory) {
  const api = factory(typeof module === 'object' && module.exports ? require('./content.js') : root.MiptContent);
  if (typeof module === 'object' && module.exports) module.exports = api;
  else root.MiptCore = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, function (C) {
  'use strict';
  const copy = value => JSON.parse(JSON.stringify(value));
  const clamp = (n, min, max) => Math.max(min, Math.min(max, n));
  const STATS = ['energy', 'focus', 'morale', 'theory', 'practice'];
  const has = (obj, key) => Object.prototype.hasOwnProperty.call(obj, key);

  function initialState() {
    return {
      version: C.SAVE_VERSION, phase: 'playing', minutes: 0,
      player: { x: 190, y: 510, energy: 80, focus: 65, morale: 65, theory: 1, practice: 1, money: 60, xp: 0, level: 1, skillPoints: 0 },
      inventory: { apple: 0, coffee: 0, notes: 0 }, collected: [], talked: [], friendship: false,
      attempts: 0, result: null, journal: ['08:00 · До зачёта десять часов. Осмотрись в общежитии.'],
      metrics: { actions: 0, studies: 0, rests: 0, itemsUsed: 0, distance: 0 },
      events: [{ type: 'session_started', minute: 0 }]
    };
  }
  function clock(minutes) {
    const time = 480 + minutes;
    return `${String(Math.floor(time / 60)).padStart(2, '0')}:${String(time % 60).padStart(2, '0')}`;
  }
  function entity(id) { return C.ENTITIES.find(e => e.id === id); }
  function available(s, e) { return !!e && !(e.kind === 'pickup' && s.collected.includes(e.id)); }
  function nearby(s, id) {
    const e = entity(id);
    return available(s, e) && Math.hypot(s.player.x - e.x, s.player.y - e.y) <= C.WORLD.reach;
  }
  function nearest(s) {
    return C.ENTITIES.filter(e => nearby(s, e.id)).sort((a, b) =>
      Math.hypot(s.player.x - a.x, s.player.y - a.y) - Math.hypot(s.player.x - b.x, s.player.y - b.y))[0] || null;
  }
  function fits(x, y) {
    const r = C.WORLD.radius;
    if (!Number.isFinite(x) || !Number.isFinite(y) || x < r || y < r || x > C.WORLD.width - r || y > C.WORLD.height - r) return false;
    return !C.WALLS.some(w => x + r > w.x && x - r < w.x + w.w && y + r > w.y && y - r < w.y + w.h);
  }
  function move(s, dx, dy) {
    if (s.phase !== 'playing' || !Number.isFinite(dx) || !Number.isFinite(dy)) return false;
    const length = Math.hypot(dx, dy);
    if (!length || length > 100) return false;
    const steps = Math.ceil(length / 6);
    let distance = 0;
    for (let i = 0; i < steps; i++) {
      const oldX = s.player.x, oldY = s.player.y;
      if (fits(oldX + dx / steps, oldY)) s.player.x += dx / steps;
      if (fits(s.player.x, oldY + dy / steps)) s.player.y += dy / steps;
      distance += Math.hypot(s.player.x - oldX, s.player.y - oldY);
    }
    s.metrics.distance += distance;
    return distance > 0;
  }
  function score(s, approach) {
    const p = s.player;
    return (approach === 'theory' ? p.theory * 2 + p.practice : p.practice * 2 + p.theory)
      + Math.floor(p.focus / 20) + (s.friendship ? 1 : 0);
  }
  function examPreview(s, approach) {
    const points = score(s, approach);
    const ready = s.player.energy >= 20 && s.player.focus >= 30;
    const time = s.minutes + 60 <= C.DEADLINE;
    return { points, ready, time, passes: points >= 14 && ready && time };
  }
  function event(s, type, data = {}) {
    s.events.push({ type, minute: s.minutes, ...data });
    if (s.events.length > 500) s.events.shift();
  }
  function log(s, message) {
    s.journal.unshift(`${clock(s.minutes)} · ${message}`);
    s.journal = s.journal.slice(0, 30);
  }
  function applyEffects(s, effects) {
    for (const stat of STATS) if (effects[stat]) s.player[stat] = clamp(s.player[stat] + effects[stat], 0, stat === 'theory' || stat === 'practice' ? 12 : 100);
  }
  function earnXp(s, amount) {
    s.player.xp += amount;
    while (s.player.level < 3 && s.player.xp >= s.player.level * 40) {
      s.player.level++;
      s.player.skillPoints++;
      log(s, `Уровень ${s.player.level}! Выбери +1 к теории или практике в панели персонажа.`);
    }
  }
  function finish(s, phase, reason) {
    s.phase = phase;
    s.result = reason;
    event(s, 'session_finished', { outcome: phase, reason });
    log(s, reason);
  }
  function checkSurvival(s) {
    if (s.player.energy <= 0) finish(s, 'lost', 'Сил больше нет. День закончился без зачёта.');
    else if (s.player.focus <= 0) finish(s, 'lost', 'Концентрация иссякла. Сегодня нужен отдых.');
    else if (s.player.morale <= 0) finish(s, 'lost', 'Настроение на нуле. Продолжать подготовку не получается.');
    else if (s.minutes >= C.DEADLINE) finish(s, 'lost', '18:00. Преподаватель ушёл, зачёт не сдан.');
  }
  // Command boundary: all rule-changing actions validate first, then return a new model.
  function dispatch(state, command) {
    const fail = message => ({ ok: false, state, message });
    if (!command || typeof command.type !== 'string') return fail('Неизвестное действие.');
    if (state.phase !== 'playing') return fail('День уже завершён. Начни новый, чтобы попробовать другую стратегию.');
    const s = copy(state);
    let message = '';
    switch (command.type) {
      case 'TALK': {
        const e = entity(command.id);
        if (!e || e.kind === 'pickup' || !nearby(s, e.id)) return fail('Подойди ближе к собеседнику или предмету.');
        if (!s.talked.includes(e.id)) s.talked.push(e.id);
        event(s, 'interaction', { target: e.id });
        message = e.name;
        break;
      }
      case 'PICKUP': {
        const e = entity(command.id);
        if (!e || e.kind !== 'pickup' || !nearby(s, e.id)) return fail('Здесь нечего подобрать. Подойди к предмету.');
        if (Object.values(s.inventory).reduce((a, b) => a + b, 0) >= 8) return fail('В рюкзаке нет места: используй предмет.');
        s.collected.push(e.id);
        s.inventory[e.item]++;
        message = `${C.ITEMS[e.item].name} в рюкзаке. Нажми I, чтобы использовать.`;
        event(s, 'item_picked_up', { item: e.item });
        break;
      }
      case 'USE_ITEM': {
        if (!has(C.ITEMS, command.item) || s.inventory[command.item] <= 0) return fail('Такого предмета нет в рюкзаке.');
        s.inventory[command.item]--;
        applyEffects(s, C.ITEMS[command.item]);
        s.metrics.itemsUsed++;
        message = `Использован предмет: ${C.ITEMS[command.item].name}.`;
        event(s, 'item_used', { item: command.item });
        break;
      }
      case 'BUY': {
        if (!nearby(s, 'vendor')) return fail('Покупки доступны у буфета.');
        if (!has(C.ITEMS, command.item) || !C.ITEMS[command.item].price) return fail('Этот предмет не продаётся.');
        const item = C.ITEMS[command.item];
        if (s.player.money < item.price) return fail('Недостаточно денег.');
        if (Object.values(s.inventory).reduce((a, b) => a + b, 0) >= 8) return fail('Рюкзак полон.');
        s.player.money -= item.price;
        s.inventory[command.item]++;
        s.minutes = Math.min(C.DEADLINE, s.minutes + 10);
        message = `Куплен предмет: ${item.name}. Используй его в рюкзаке.`;
        event(s, 'item_bought', { item: command.item });
        break;
      }
      case 'ACTIVITY': {
        if (!has(C.ACTIVITIES, command.id)) return fail('Такого занятия нет.');
        const activity = C.ACTIVITIES[command.id];
        if (!nearby(s, activity.at)) return fail('Подойди к месту занятия.');
        applyEffects(s, activity);
        s.minutes = Math.min(C.DEADLINE, s.minutes + activity.minutes);
        if (command.id === 'group') s.friendship = true;
        earnXp(s, activity.xp);
        s.metrics.actions++;
        if (activity.theory || activity.practice) s.metrics.studies++;
        if (command.id === 'rest') s.metrics.rests++;
        message = `${activity.name}: прошло ${activity.minutes} мин.`;
        event(s, 'activity', { activity: command.id, energy: s.player.energy, focus: s.player.focus, morale: s.player.morale });
        break;
      }
      case 'LEVEL_UP': {
        if (!['theory', 'practice'].includes(command.stat) || s.player.skillPoints < 1) return fail('Нет свободных очков развития.');
        if (s.player[command.stat] >= 12) return fail('Характеристика уже максимальна.');
        s.player.skillPoints--;
        s.player[command.stat]++;
        message = command.stat === 'theory' ? 'Теория выросла на 1.' : 'Практика выросла на 1.';
        event(s, 'skill_chosen', { stat: command.stat });
        break;
      }
      case 'EXAM': {
        if (!nearby(s, 'professor')) return fail('Зачёт принимает преподаватель в главном корпусе.');
        if (!['theory', 'practice'].includes(command.approach)) return fail('Выбери теорию или практику.');
        const preview = examPreview(s, command.approach);
        s.attempts++;
        s.minutes = Math.min(C.DEADLINE, s.minutes + 60);
        applyEffects(s, { energy: -10, focus: -10 });
        event(s, 'exam_attempt', { approach: command.approach, points: preview.points, ready: preview.ready, onTime: preview.time, success: preview.passes });
        message = `Проверка: ${preview.points}/14. `;
        if (preview.passes) {
          message += 'Зачёт сдан!';
          finish(s, 'won', `Зачёт сдан в ${clock(s.minutes)}. Ты пережил этот день в МФТИ!`);
        } else {
          applyEffects(s, { morale: -18 });
          message += !preview.time ? 'Ответ не закончен до 18:00.' : !preview.ready ? 'Не хватило энергии (20) или концентрации (30).' : 'Не хватило подготовки. Можно подготовиться и попробовать снова.';
        }
        break;
      }
      default: return fail('Неизвестное действие.');
    }
    if (command.type !== 'TALK') log(s, message);
    if (s.phase === 'playing') checkSurvival(s);
    return { ok: true, state: s, message };
  }

  function validateSave(value) {
    const invalid = () => { throw new Error('Сохранение повреждено или имеет неподдерживаемый формат.'); };
    if (!value || value.version !== C.SAVE_VERSION || !['playing', 'won', 'lost'].includes(value.phase)) invalid();
    const integer = (n, min, max) => Number.isInteger(n) && n >= min && n <= max;
    const p = value.player;
    if (!p || !fits(p.x, p.y) || !integer(value.minutes, 0, C.DEADLINE)) invalid();
    for (const key of STATS) if (!integer(p[key], 0, key === 'theory' || key === 'practice' ? 12 : 100)) invalid();
    for (const [key, max] of Object.entries({ money: 60, xp: 1000, level: 3, skillPoints: 2 })) if (!integer(p[key], key === 'level' ? 1 : 0, max)) invalid();
    if (!value.inventory || Object.keys(value.inventory).length !== 3) invalid();
    for (const key of Object.keys(C.ITEMS)) if (!has(value.inventory, key) || !integer(value.inventory[key], 0, 8)) invalid();
    if (Object.values(value.inventory).reduce((a, b) => a + b, 0) > 8) invalid();
    const validList = (list, allowed) => Array.isArray(list) && list.length <= allowed.length && new Set(list).size === list.length && list.every(x => allowed.includes(x));
    if (!validList(value.collected, ['apple', 'notes']) || !validList(value.talked, C.ENTITIES.filter(e => e.kind !== 'pickup').map(e => e.id))) invalid();
    if (typeof value.friendship !== 'boolean' || !integer(value.attempts, 0, 10)) invalid();
    if (!(value.result === null || (typeof value.result === 'string' && value.result.length < 500))) invalid();
    if ((value.phase === 'playing') !== (value.result === null)) invalid();
    if (value.phase === 'playing' && (value.minutes >= C.DEADLINE || p.energy <= 0 || p.focus <= 0 || p.morale <= 0)) invalid();
    if (!Array.isArray(value.journal) || value.journal.length > 30 || value.journal.some(x => typeof x !== 'string' || x.length > 500)) invalid();
    if (!value.metrics) invalid();
    for (const key of ['actions', 'studies', 'rests', 'itemsUsed']) if (!integer(value.metrics[key], 0, 1000)) invalid();
    if (!Number.isFinite(value.metrics.distance) || value.metrics.distance < 0 || value.metrics.distance > 1e9) invalid();
    if (!Array.isArray(value.events) || value.events.length > 500) invalid();
    for (const e of value.events) if (!e || typeof e !== 'object' || typeof e.type !== 'string' || e.type.length > 80 || !integer(e.minute, 0, C.DEADLINE) || JSON.stringify(e).length > 1000) invalid();
    // Whitelist the top-level schema: a save is data, never executable configuration.
    const clean = initialState();
    for (const key of Object.keys(clean)) clean[key] = copy(value[key]);
    return clean;
  }
  function serialize(s) { return JSON.stringify(validateSave(s)); }
  function deserialize(text) {
    if (typeof text !== 'string' || text.length > 200000) throw new Error('Файл сохранения слишком большой или пустой.');
    try { return validateSave(JSON.parse(text)); }
    catch { throw new Error('Не удалось загрузить сохранение. Проверь файл и версию игры. Текущий день не изменён.'); }
  }
  function createStore(start = initialState()) {
    let state = validateSave(start);
    const subscribers = new Set();
    return {
      get state() { return state; },
      subscribe(fn) { subscribers.add(fn); return () => subscribers.delete(fn); },
      dispatch(command) {
        const result = dispatch(state, command);
        if (result.ok) { state = result.state; for (const fn of subscribers) fn(state, result); }
        return result;
      },
      replace(next) { state = validateSave(next); for (const fn of subscribers) fn(state, { ok: true, message: 'Сохранение загружено.' }); },
      move(dx, dy) { return move(state, dx, dy); }
    };
  }
  return { initialState, clock, entity, nearby, nearest, fits, move, score, examPreview, dispatch, serialize, deserialize, validateSave, createStore };
});
