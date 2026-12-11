(function (root, factory) {
  const content = factory();
  if (typeof module === 'object' && module.exports) module.exports = content;
  else root.MiptContent = content;
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';
  const WORLD = { width: 960, height: 640, radius: 12, speed: 185, reach: 72 };
  const ROOMS = [
    { id: 'library', label: 'БОТАЛКА', x: 45, y: 70, w: 295, h: 220 },
    { id: 'cafe', label: 'СТОЛОВАЯ', x: 405, y: 70, w: 210, h: 220 },
    { id: 'exam', label: 'ГЛАВНЫЙ КОРПУС', x: 685, y: 70, w: 230, h: 220 },
    { id: 'dorm', label: 'ОБЩЕЖИТИЕ', x: 45, y: 360, w: 295, h: 235 },
    { id: 'yard', label: 'ДВОР КАМПУСА', x: 405, y: 360, w: 510, h: 235 }
  ];
  // Open doorways keep the greybox readable. Every wall is also a collision box.
  const WALLS = [];
  for (const r of ROOMS.filter(r => r.id !== 'yard')) {
    WALLS.push({ x: r.x, y: r.y, w: r.w, h: 8 },
      { x: r.x, y: r.y, w: 8, h: r.h },
      { x: r.x + r.w - 8, y: r.y, w: 8, h: r.h },
      { x: r.x, y: r.y + r.h - 8, w: r.w / 2 - 43, h: 8 },
      { x: r.x + r.w / 2 + 43, y: r.y + r.h - 8, w: r.w / 2 - 43, h: 8 });
  }
  const ENTITIES = [
    { id: 'tutor', name: 'Ася · старшекурсница', short: 'Теория', kind: 'npc', x: 130, y: 175, color: '#91a5a9' },
    { id: 'desk', name: 'Стол с задачами', short: 'Практика', kind: 'desk', x: 265, y: 175, color: '#8c999b' },
    { id: 'vendor', name: 'Буфет', short: 'Еда и кофе', kind: 'npc', x: 510, y: 180, color: '#a5a092' },
    { id: 'professor', name: 'Преподаватель', short: 'Зачёт', kind: 'npc', x: 800, y: 180, color: '#a9acb4' },
    { id: 'bed', name: 'Кровать', short: 'Отдохнуть', kind: 'bed', x: 120, y: 425, color: '#939fa0' },
    { id: 'notes', name: 'Конспект', short: 'Подобрать', kind: 'pickup', item: 'notes', x: 265, y: 475, color: '#cfb783' },
    { id: 'apple', name: 'Яблоко', short: 'Подобрать', kind: 'pickup', item: 'apple', x: 105, y: 535, color: '#cfb783' },
    { id: 'peer', name: 'Лёва · одногруппник', short: 'Совместный бот', kind: 'npc', x: 520, y: 430, color: '#98a69d' }
  ];
  const ITEMS = {
    apple: { name: 'Яблоко', description: '+25 энергии. Расходуется при использовании.', energy: 25, price: 25 },
    coffee: { name: 'Кофе', description: '+25 концентрации, −5 настроения. Расходуется.', focus: 25, morale: -5, price: 40 },
    notes: { name: 'Конспект', description: '+1 к теории навсегда. После чтения расходуется.', theory: 1 }
  };
  const ACTIVITIES = {
    theory: { at: 'tutor', name: 'Разобрать теорию', minutes: 80, energy: -22, focus: -18, morale: -6, theory: 2, xp: 20 },
    practice: { at: 'desk', name: 'Решить задачи', minutes: 80, energy: -24, focus: -12, morale: -8, practice: 2, xp: 20 },
    group: { at: 'peer', name: 'Ботать вместе', minutes: 100, energy: -10, focus: -8, morale: 20, theory: 1, practice: 1, xp: 15 },
    chat: { at: 'peer', name: 'Поговорить о жизни', minutes: 40, energy: -5, morale: 25, xp: 0 },
    rest: { at: 'bed', name: 'Поспать полтора часа', minutes: 90, energy: 35, focus: 20, morale: 10, xp: 0 }
  };
  const DIALOGUES = {
    tutor: { title: 'Ася · старшекурсница', text: 'До зачёта один день. Можно выехать на теории или на практике, но на пустой голове даже знакомые задачи не идут. Я помогу с теорией; задачи — за соседним столом.', options: [{ label: 'Разобрать теорию', action: 'theory' }] },
    desk: { title: 'Стол с задачами', text: 'Вместо ещё одной страницы конспекта можно решить несколько задач. Практика растёт быстрее, но это требует сил.', options: [{ label: 'Решить задачи', action: 'practice' }] },
    bed: { title: 'Комната в общежитии', text: 'Будильник поставлен на полтора часа. Отдых восстановит силы и концентрацию, но приблизит вечер.', options: [{ label: 'Поспать', action: 'rest' }] },
    peer: { title: 'Лёва · одногруппник', text: 'Я путаюсь в доказательствах, зато разобрал задачи. Давай объясним друг другу? Вместе дольше, но и настроение лучше. После совместного бота получишь +1 к результату зачёта.', options: [{ label: 'Ботать вместе', action: 'group' }, { label: 'Просто поговорить', action: 'chat' }] },
    vendor: { title: 'Буфет', text: 'Яблоко восстанавливает энергию, кофе — концентрацию. Покупки попадают в рюкзак: их ещё нужно использовать. У тебя 60 ₽ на день.', options: [] },
    professor: { title: 'Зачёт по матанализу', text: 'Выбирайте: объяснить теорему или решить задачу. Нужно 14 баллов, хотя бы 20 энергии и 30 концентрации до ответа. Одна попытка занимает час; после неудачи можно вернуться, если осталось время.', options: [] }
  };
  return { WORLD, ROOMS, WALLS, ENTITIES, ITEMS, ACTIVITIES, DIALOGUES, DEADLINE: 600, SAVE_VERSION: 1, BUILD: '0.1.0' };
});
