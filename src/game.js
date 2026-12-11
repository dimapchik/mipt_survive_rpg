(function () {
  'use strict';
  const C = window.MiptContent, G = window.MiptCore;
  const $ = id => document.getElementById(id);
  const canvas = $('world'), ctx = canvas.getContext('2d');
  const modal = $('modal');
  const store = G.createStore();
  const STORAGE_KEY = 'mipt-survive-rpg.v1';
  const keys = new Set();
  let started = false, modalType = '', dialogueId = null, lastNearby = '', lastFrame = 0, lastSaved = 0;
  let cachedSave = null, storageError = '';
  try { const raw = localStorage.getItem(STORAGE_KEY); if (raw) cachedSave = G.deserialize(raw); }
  catch { storageError = 'Автосейв недоступен или повреждён. Можно играть и скачивать сохранения вручную.'; }
  function notice(message, error = false) { $('notice').textContent = message; $('notice').classList.toggle('error', error); }
  function autosave() {
    if (!started) return;
    try { localStorage.setItem(STORAGE_KEY, G.serialize(store.state)); cachedSave = store.state; $('save-status').textContent = 'Автосейв · ' + G.clock(store.state.minutes); }
    catch { $('save-status').textContent = 'Автосейв недоступен · скачай сейв'; }
  }
  function download(name, text) {
    const url = URL.createObjectURL(new Blob([text], { type: 'application/json;charset=utf-8' }));
    const link = document.createElement('a'); link.href = url; link.download = name; link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  function exportSave() {
    download('mipt-save.json', G.serialize(store.state));
    notice('Сохранение скачано. Его можно загрузить в этой же версии игры на другом компьютере.');
  }
  function exportReport() {
    const s = store.state;
    download('mipt-playtest.json', JSON.stringify({ build: C.BUILD, note: 'Локальные игровые события. Это один прогон, не вывод о подтверждении гипотезы.', outcome: s.phase, minutes: s.minutes, attempts: s.attempts, metrics: s.metrics, finalStats: s.player, events: s.events }, null, 2));
    notice('Отчёт плейтеста скачан. Данные не отправляются на сервер.');
  }
  function openModal(type, title, label = 'ДО ЗАЧЁТА', closable = true) {
    keys.clear(); modalType = type;
    $('modal-title').textContent = title; $('modal-label').textContent = label;
    $('modal-body').replaceChildren(); $('modal-actions').replaceChildren();
    $('close-modal').hidden = !closable;
    if (!modal.open) modal.showModal();
  }
  function closeModal() {
    if (modalType === 'start' || modalType === 'end') return;
    modal.close(); modalType = ''; dialogueId = null; canvas.focus();
  }
  function paragraph(text, parent = $('modal-body')) { const p = document.createElement('p'); p.textContent = text; parent.append(p); return p; }
  function button(label, fn, detail = '', className = '', disabled = false, parent = $('modal-actions')) {
    const b = document.createElement('button'); b.type = 'button'; b.textContent = label; b.className = className; b.disabled = disabled;
    if (detail) { const small = document.createElement('small'); small.textContent = detail; b.append(small); }
    b.addEventListener('click', fn); parent.append(b); return b;
  }
  function startDay(next = G.initialState()) {
    started = true; modal.close(); modalType = ''; dialogueId = null;
    store.replace(next); autosave(); canvas.focus();
    notice('WASD / стрелки — идти. E — взаимодействовать. Подбери конспект и яблоко в комнате.');
    if (store.state.phase !== 'playing') showEnd();
  }
  function showStart() {
    openModal('start', 'До зачёта — один день.', 'МФТИ / RPG GREYBOX', false);
    $('modal-body').innerHTML = '<p>Ты первокурсник. Сегодня нужно сдать матанализ и сохранить силы. Как подготовиться — решать тебе.</p><ul><li><strong>WASD или стрелки</strong> — перемещение. Ищи проходы в стенах снизу комнат.</li><li><strong>E</strong> — диалог, занятие или подбор предмета. <strong>I</strong> — рюкзак.</li><li>Занятия развивают теорию и практику, но расходуют силы. Отдых и предметы помогают восстановиться.</li><li>Зачёт принимает NPC в главном корпусе. Закончи ответ <strong>до 18:00</strong>. Начни его не позднее 17:00.</li></ul><p>На карте время не идёт: спокойно осмотрись. Последствия каждого действия показаны заранее. Сохранение автоматическое; копию можно скачать.</p>';
    if (storageError) paragraph(storageError);
    button('Начать новый день', () => cachedSave ? confirmRestart() : startDay(), 'Короткий самостоятельный прогон · ориентир 5–10 минут', 'primary');
    if (cachedSave) button('Продолжить · ' + G.clock(cachedSave.minutes), () => startDay(cachedSave), cachedSave.phase === 'playing' ? 'Позиция, предметы и прогресс восстановятся' : 'Посмотреть результат завершённого дня');
    button('Загрузить файл сохранения', () => $('save-file').click());
  }
  function confirmRestart() {
    openModal('restart', 'Начать заново?', 'НОВЫЙ ДЕНЬ', started);
    paragraph('Локальный автосейв будет заменён. Если хочешь сохранить текущий день, сначала скачай его копию.');
    button('Скачать текущий сейв', () => download('mipt-save.json', G.serialize(started ? store.state : cachedSave)));
    button('Начать новый день', () => startDay(), 'С 08:00, без предметов и опыта', 'primary');
    button('Вернуться', () => started ? (store.state.phase === 'playing' ? closeModal() : showEnd()) : showStart());
  }
  function run(command) {
    const result = store.dispatch(command);
    notice(result.message, !result.ok);
    if (!result.ok) return false;
    if (store.state.phase !== 'playing') showEnd();
    else if (modalType === 'dialogue' && dialogueId) showDialogue(dialogueId, false);
    else if (modalType === 'inventory') showInventory();
    return true;
  }
  function effects(a) {
    const labels = { energy: 'энергии', focus: 'концентрации', morale: 'настроения', theory: 'теории', practice: 'практики', xp: 'опыта' };
    return [`${a.minutes} мин`, ...Object.entries(labels).filter(([k]) => a[k]).map(([k, label]) => `${a[k] > 0 ? '+' : '−'}${Math.abs(a[k])} ${label}`)].join(' · ');
  }
  function showDialogue(id, record = true) {
    const e = G.entity(id);
    if (!e || !G.nearby(store.state, id)) return;
    if (e.kind === 'pickup') { run({ type: 'PICKUP', id }); return; }
    if (record && !run({ type: 'TALK', id })) return;
    const d = C.DIALOGUES[id]; dialogueId = id;
    openModal('dialogue', d.title, 'ВЗАИМОДЕЙСТВИЕ');
    paragraph(d.text);
    for (const option of d.options) {
      const a = C.ACTIVITIES[option.action], s = store.state;
      const dangerous = ['energy', 'focus', 'morale'].some(k => s.player[k] + (a[k] || 0) <= 0) || s.minutes + a.minutes >= C.DEADLINE;
      button(option.label, () => run({ type: 'ACTIVITY', id: option.action }), effects(a) + (dangerous ? ' · приведёт к завершению дня!' : ''), dangerous ? 'warning' : 'primary');
    }
    if (id === 'vendor') {
      paragraph(`Сейчас в кошельке: ${store.state.player.money} ₽.`);
      for (const item of ['apple', 'coffee']) button(`Купить: ${C.ITEMS[item].name} · ${C.ITEMS[item].price} ₽`, () => run({ type: 'BUY', item }), '10 мин · ' + C.ITEMS[item].description, '', store.state.player.money < C.ITEMS[item].price);
    }
    if (id === 'professor') {
      const formula = paragraph('Теорема = 2 × теория + практика + ⌊концентрация / 20⌋ + бонус группы. Для задачи теория и практика меняются местами. Бонус группы: +1 после совместного бота.'); formula.className = 'formula';
      for (const approach of ['theory', 'practice']) {
        const preview = G.examPreview(store.state, approach);
        const condition = !preview.time ? 'Не хватит времени до 18:00' : !preview.ready ? 'Нужны энергия ≥20 и концентрация ≥30' : preview.passes ? 'Подготовки достаточно' : 'Не хватает баллов';
        button(approach === 'theory' ? 'Объяснить теорему' : 'Решить задачу', () => run({ type: 'EXAM', approach }), `${preview.points} / 14 · ${condition} · 60 мин · −10 энергии · −10 концентрации · при неудаче −18 настроения`, preview.passes ? 'primary' : 'warning');
      }
    }
    button('Вернуться в кампус', closeModal);
  }
  function showInventory() {
    openModal('inventory', 'Что в рюкзаке', 'ИНВЕНТАРЬ');
    const items = Object.entries(store.state.inventory).filter(([, count]) => count > 0);
    if (!items.length) paragraph('Пока пусто. В общежитии лежат конспект и яблоко. Подойди к ним и нажми E.');
    for (const [id, count] of items) {
      const row = document.createElement('div'); row.className = 'inventory-item';
      const info = document.createElement('div'); const strong = document.createElement('strong'); strong.textContent = `${C.ITEMS[id].name} × ${count}`; info.append(strong); paragraph(C.ITEMS[id].description, info); row.append(info);
      button('Использовать', () => run({ type: 'USE_ITEM', item: id }), '', '', store.state.phase !== 'playing', row);
      $('modal-body').append(row);
    }
    button('Вернуться', closeModal);
  }
  function showHelp() {
    openModal('help', 'Как пережить этот день', 'ПРАВИЛА');
    $('modal-body').innerHTML = '<p><strong>Цель:</strong> сдать зачёт до 18:00. На ответ нужен час, поэтому приходи не позднее 17:00.</p><p><strong>WASD / стрелки</strong> — идти; <strong>E</strong> — взаимодействовать; <strong>I</strong> — рюкзак; <strong>Esc</strong> — закрыть окно. Входы в комнаты находятся внизу; стены непроходимы. Время идёт только при занятиях, покупках и зачёте.</p><p>Теория и практика повышают балл зачёта. За 40 и 80 опыта даётся уровень и очко развития. Выбери характеристику в панели персонажа.</p><p>Энергия, концентрация или настроение на нуле завершают день. Восстанавливай их отдыхом, общением и предметами. Предмет в рюкзаке нужно использовать.</p><p><strong>Зачёт:</strong> 2 × ведущая характеристика + вторая + целая часть концентрации / 20 + 1 после совместного бота. Порог — 14; энергия до ответа ≥20, концентрация ≥30. Выбирай теорему или задачу под своего персонажа. Неудачный ответ отнимает ещё 18 настроения.</p><p>Автосейв хранится в этом браузере. Для переноса используй «Скачать сейв» и «Загрузить». «Выгрузить плейтест» сохраняет локальный JSON для анализа; в сеть ничего не отправляется.</p>';
    button('Понятно', closeModal, '', 'primary');
  }
  function showEnd() {
    const s = store.state;
    openModal('end', s.phase === 'won' ? 'Зачёт в зачётке.' : 'Увидимся на пересдаче.', 'ИТОГ ДНЯ', false);
    paragraph(s.result);
    const grid = document.createElement('div'); grid.className = 'result-grid';
    for (const [label, value] of [['Время', G.clock(s.minutes)], ['Попытки', s.attempts], ['Занятия', s.metrics.studies], ['Отдых', s.metrics.rests]]) {
      const card = document.createElement('div'); card.textContent = label; const strong = document.createElement('strong'); strong.textContent = value; card.append(strong); grid.append(card);
    }
    $('modal-body').append(grid);
    paragraph('Вопрос для плейтеста: какой выбор оказался самым трудным и что ты изменишь в следующем дне? Один прогон ещё не подтверждает гипотезу.');
    button('Ещё один день', confirmRestart, 'Попробовать другую подготовку', 'primary');
    button('Скачать отчёт плейтеста', exportReport);
    button('Скачать сохранение', exportSave);
  }
  function renderHud() {
    const s = store.state, p = s.player;
    $('clock').textContent = G.clock(s.minutes);
    const remaining = C.DEADLINE - s.minutes;
    $('time-left').textContent = `До 18:00 · ${Math.floor(remaining / 60)} ч ${remaining % 60} мин`;
    $('resources').replaceChildren();
    for (const [key, name] of [['energy', 'Энергия'], ['focus', 'Концентрация'], ['morale', 'Настроение']]) {
      const div = document.createElement('div'); div.className = 'resource';
      div.innerHTML = `<div class="resource-label"><span>${name}</span><strong>${p[key]} / 100</strong></div><div class="meter${p[key] < 30 ? ' low' : ''}" role="meter" aria-label="${name}" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${p[key]}"><span style="width:${p[key]}%"></span></div>`;
      $('resources').append(div);
    }
    $('theory').textContent = p.theory; $('practice').textContent = p.practice; $('money').textContent = p.money + ' ₽';
    $('level').textContent = 'Уровень ' + p.level; $('xp').textContent = p.level < 3 ? `${p.xp} / ${p.level * 40} опыта` : `${p.xp} опыта · макс. уровень`;
    $('friendship').textContent = s.friendship ? 'Группа: +1 к зачёту' : 'Без бонуса группы';
    $('level-choices').replaceChildren();
    if (p.skillPoints && s.phase === 'playing') {
      paragraph(`Очков развития: ${p.skillPoints}. Выбери навык:`, $('level-choices'));
      button('+1 теория', () => run({ type: 'LEVEL_UP', stat: 'theory' }), '', '', p.theory >= 12, $('level-choices'));
      button('+1 практика', () => run({ type: 'LEVEL_UP', stat: 'practice' }), '', '', p.practice >= 12, $('level-choices'));
    }
    $('theory-score').textContent = G.score(s, 'theory'); $('practice-score').textContent = G.score(s, 'practice');
    const ready = p.energy >= 20 && p.focus >= 30;
    $('readiness').textContent = !ready ? 'Для ответа нужны энергия ≥20 и концентрация ≥30. Восстановись.' : 'Сил на ответ хватает. Набери 14 баллов одним из способов. На ответ нужен 1 час.';
    $('inventory-count').textContent = Object.values(s.inventory).reduce((a, b) => a + b, 0) + ' / 8';
    $('quest-list').replaceChildren();
    for (const [label, done] of [['Найти собеседника и выбрать занятие', s.talked.length > 0], ['Подобрать и использовать предмет', s.collected.length > 0 && s.metrics.itemsUsed > 0], ['Получить зачёт до 18:00', s.phase === 'won']]) {
      const div = document.createElement('div'); div.className = 'check' + (done ? ' done' : ''); const tick = document.createElement('span'); tick.textContent = done ? '✓' : '□'; div.append(tick, label); $('quest-list').append(div);
    }
    $('journal').replaceChildren();
    for (const text of s.journal.slice(0, 6)) { const li = document.createElement('li'); li.textContent = text; $('journal').append(li); }
  }
  function draw() {
    const s = store.state, p = s.player;
    ctx.fillStyle = '#d8ded4'; ctx.fillRect(0, 0, 960, 640);
    ctx.strokeStyle = '#c9d1c5'; ctx.lineWidth = 1;
    for (let x = 0; x <= 960; x += 40) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, 640); ctx.stroke(); }
    for (let y = 0; y <= 640; y += 40) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(960, y); ctx.stroke(); }
    ctx.fillStyle = '#bfcbbf'; ctx.fillRect(345, 298, 26, 324); ctx.fillRect(160, 302, 668, 27); ctx.fillRect(174, 595, 197, 27);
    for (const r of C.ROOMS) {
      ctx.fillStyle = r.id === 'yard' ? '#cbd6c7' : '#e5e8df'; ctx.fillRect(r.x, r.y, r.w, r.h);
      ctx.fillStyle = '#627267'; ctx.font = '12px Consolas, monospace'; ctx.textAlign = 'left'; ctx.fillText(r.label, r.x + 18, r.y + 30);
      if (r.id !== 'yard') { ctx.fillStyle = '#82927e'; ctx.font = '9px Segoe UI, sans-serif'; ctx.textAlign = 'center'; ctx.fillText('ВХОД', r.x + r.w / 2, r.y + r.h + 12); }
    }
    ctx.fillStyle = '#87978a'; for (const w of C.WALLS) ctx.fillRect(w.x, w.y, w.w, w.h);
    const near = started && s.phase === 'playing' ? G.nearest(s) : null;
    for (const e of C.ENTITIES) {
      if (e.kind === 'pickup' && s.collected.includes(e.id)) continue;
      ctx.save(); ctx.translate(e.x, e.y);
      if (near && near.id === e.id) { ctx.beginPath(); ctx.arc(0, 0, 32, 0, Math.PI * 2); ctx.strokeStyle = '#728c6c'; ctx.lineWidth = 2; ctx.setLineDash([4, 4]); ctx.stroke(); ctx.setLineDash([]); }
      ctx.fillStyle = '#172c3015'; ctx.beginPath(); ctx.ellipse(3, 14, 22, 8, 0, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = e.color; ctx.strokeStyle = '#596e66'; ctx.lineWidth = 2;
      if (e.kind === 'npc') { ctx.fillRect(-12, -6, 24, 25); ctx.strokeRect(-12, -6, 24, 25); ctx.beginPath(); ctx.arc(0, -13, 10, 0, Math.PI * 2); ctx.fill(); ctx.stroke(); }
      else if (e.kind === 'bed') { ctx.fillRect(-28, -16, 56, 32); ctx.strokeRect(-28, -16, 56, 32); ctx.fillStyle = '#dce1d7'; ctx.fillRect(-24, -12, 14, 24); }
      else if (e.kind === 'desk') { ctx.fillRect(-26, -16, 52, 32); ctx.strokeRect(-26, -16, 52, 32); ctx.fillStyle = '#e6e9df'; ctx.fillRect(-10, -8, 20, 15); }
      else if (e.id === 'apple') { ctx.beginPath(); ctx.arc(0, 0, 9, 0, Math.PI * 2); ctx.fill(); ctx.stroke(); }
      else { ctx.fillRect(-9, -12, 18, 24); ctx.strokeRect(-9, -12, 18, 24); }
      ctx.textAlign = 'center'; ctx.fillStyle = '#354e46'; ctx.font = '11px Segoe UI, sans-serif'; ctx.fillText(e.short, 0, 40);
      ctx.restore();
    }
    ctx.fillStyle = '#173e4420'; ctx.beginPath(); ctx.ellipse(p.x + 3, p.y + 12, 18, 7, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = '#346c72'; ctx.strokeStyle = '#ecf1df'; ctx.lineWidth = 3; ctx.beginPath(); ctx.arc(p.x, p.y, 13, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
    ctx.textAlign = 'center'; ctx.fillStyle = '#254a4d'; ctx.font = 'bold 10px Segoe UI, sans-serif'; ctx.fillText('ТЫ', p.x, p.y - 23);
    const nearId = near ? near.id : '';
    if (nearId !== lastNearby) {
      lastNearby = nearId; $('nearby-name').textContent = near ? near.name : 'Подойди к NPC или предмету'; $('interact-button').disabled = !near;
    }
    const room = C.ROOMS.find(r => p.x >= r.x && p.x <= r.x + r.w && p.y >= r.y && p.y <= r.y + r.h);
    $('location').textContent = room ? room.label : 'ДОРОЖКИ КАМПУСА';
  }
  function interact() { if (!started || store.state.phase !== 'playing' || modal.open) return; const e = G.nearest(store.state); if (e) showDialogue(e.id); else notice('Подойди ближе. Взаимодействие доступно в радиусе пунктирного кольца.'); }
  function frame(now) {
    const dt = Math.min((now - lastFrame) / 1000 || 0, .05); lastFrame = now;
    if (started && !modal.open && store.state.phase === 'playing') {
      let x = Number(keys.has('KeyD') || keys.has('ArrowRight')) - Number(keys.has('KeyA') || keys.has('ArrowLeft'));
      let y = Number(keys.has('KeyS') || keys.has('ArrowDown')) - Number(keys.has('KeyW') || keys.has('ArrowUp'));
      const length = Math.hypot(x, y); if (length) store.move(x / length * C.WORLD.speed * dt, y / length * C.WORLD.speed * dt);
      if (now - lastSaved > 5000) { autosave(); lastSaved = now; }
    }
    draw(); requestAnimationFrame(frame);
  }
  store.subscribe(() => { renderHud(); autosave(); });
  window.addEventListener('keydown', e => {
    if (['KeyW', 'KeyA', 'KeyS', 'KeyD', 'ArrowUp', 'ArrowLeft', 'ArrowDown', 'ArrowRight', 'Space'].includes(e.code) && !modal.open) e.preventDefault();
    if (modal.open || !started) return;
    keys.add(e.code); if (e.repeat) return;
    if (e.code === 'KeyE') interact(); if (e.code === 'KeyI') showInventory();
  });
  window.addEventListener('keyup', e => keys.delete(e.code));
  window.addEventListener('blur', () => { keys.clear(); autosave(); });
  window.addEventListener('pagehide', autosave);
  document.addEventListener('visibilitychange', () => { if (document.hidden) { keys.clear(); autosave(); } });
  modal.addEventListener('cancel', e => { e.preventDefault(); closeModal(); });
  $('close-modal').addEventListener('click', closeModal);
  $('interact-button').addEventListener('click', interact);
  $('inventory-button').addEventListener('click', showInventory);
  $('help-button').addEventListener('click', showHelp);
  $('save-button').addEventListener('click', exportSave);
  $('load-button').addEventListener('click', () => $('save-file').click());
  $('report-button').addEventListener('click', exportReport);
  $('restart-button').addEventListener('click', confirmRestart);
  $('save-file').addEventListener('change', async e => {
    const file = e.target.files[0]; if (!file) return;
    try {
      if (file.size > 200000) throw new Error('Файл слишком большой для сохранения этой игры.');
      const next = G.deserialize(await file.text()); startDay(next); notice('Сохранение загружено: ' + G.clock(next.minutes));
    } catch (error) { notice(error.message, true); if (modal.open) paragraph(error.message); }
    finally { e.target.value = ''; }
  });
  renderHud(); draw(); showStart(); requestAnimationFrame(frame);
})();
