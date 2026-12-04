const view = document.getElementById('view');
const fmt = (n) => Number(n).toLocaleString('ru-RU', { maximumFractionDigits: 2 }) + ' ₽';
const fdate = (d) => new Date(d).toLocaleDateString('ru-RU', { timeZone: 'Europe/Moscow' });
const esc = (s) => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const STATUS = { active: 'Активна', paused: 'Приостановлена', expired: 'Истекла', cancelled: 'Отменена',
                 success: 'Успешно', failed: 'Ошибка', refunded: 'Возврат', pending: 'Ожидание' };
const tag = (s) => `<span class="tag t-${Object.hasOwn(STATUS, s) ? s : ''}">${esc(STATUS[s] || s)}</span>`;
const logo = (svc) => `<div class="slogo" style="background:${/^#[0-9a-f]{6}$/i.test(svc.color) ? svc.color : '#4f46e5'}">${esc([...(svc.name || svc.serviceName || '')][0])}</div>`;
let navigation = 0;

function toast(msg, bad = false) {
  const t = document.getElementById('toast'); t.textContent = msg; t.className = 'toast' + (bad ? ' bad' : '');
  clearTimeout(t._h); t._h = setTimeout(() => t.classList.add('hidden'), 3000);
}
function requireAuth() { if (!API.token) { location.hash = '#/login'; return false; } return true; }

// ---------- шапка ----------
function renderHeader(route) {
  document.querySelectorAll('#nav-links a').forEach(a => a.classList.toggle('on', a.dataset.r === route));
  const box = document.getElementById('user-box');
  if (API.user) {
    const token = API.token;
    const ini = API.user.fullName.trim().split(/\s+/).map(w => w[0]).join('').slice(0, 2).toUpperCase();
    box.innerHTML = `<button type="button" class="avatar" title="Выйти" aria-label="Выйти">${esc(ini)}</button>`;
    box.querySelector('.avatar').onclick = () => { API.logout(); location.hash = '#/catalog'; renderHeader('catalog'); };
    API.notifications().then(n => {
      if (token !== API.token) return;
      const c = n.filter(x => !x.isRead).length, el = document.getElementById('bell-count');
      el.textContent = c; el.classList.toggle('hidden', c === 0);
    }).catch(() => {});
  } else {
    box.innerHTML = `<a class="btn sm" href="#/login">Войти</a>`;
    document.getElementById('bell-count').classList.add('hidden');
  }
}

// ---------- каталог ----------
let catState = { categoryId: 0, search: '', sort: 'name' };
async function pageCatalog() {
  const current = navigation;
  const cats = await API.categories();
  if (current !== navigation) return;
  view.innerHTML = `
    <div class="hero">
      <div><h2>Каталог сервисов</h2><p id="catalog-count" aria-live="polite"></p></div>
      <div class="search"><input id="q" aria-label="Поиск по названию" placeholder="Поиск по названию…" value="${esc(catState.search)}">
        <select id="sort" aria-label="Сортировка"><option value="name" ${catState.sort==='name'?'selected':''}>Сортировка: по названию</option>
        <option value="price" ${catState.sort==='price'?'selected':''}>Сначала дешёвые</option></select></div>
    </div>
    <div class="chips"><button data-c="0" class="${catState.categoryId==0?'on':''}">Все</button>
      ${cats.map(c => `<button data-c="${c.categoryId}" class="${catState.categoryId==c.categoryId?'on':''}">${esc(c.name)}</button>`).join('')}</div>
    <div class="grid" id="catalog-results"></div>`;
  const results = view.querySelector('#catalog-results');
  const count = view.querySelector('#catalog-count');
  let filterSequence = 0;
  const renderResults = async () => {
    const sequence = ++filterSequence;
    try {
      const services = await API.services(catState);
      if (current !== navigation || sequence !== filterSequence) return;
      count.textContent = `${cats.length} категорий · ${services.length} сервисов`;
      results.innerHTML = services.length ? services.map(s => `
      <div class="card">${logo(s)}<h3>${esc(s.name)}</h3><p>${esc(s.description)}</p>
        <div class="price">${s.hasActivePlans ? `от <b>${fmt(s.minPrice)}</b>` : 'Тарифы недоступны'}</div>
        <a class="btn sm" href="#/service/${s.serviceId}">Подробнее</a></div>`).join('')
        : '<div class="empty">Ничего не найдено</div>';
    } catch (e) { if (current === navigation && sequence === filterSequence) results.textContent = e.message; }
  };
  const chips = view.querySelectorAll('.chips button');
  chips.forEach(b => b.onclick = () => {
    catState.categoryId = Number(b.dataset.c);
    chips.forEach(chip => chip.classList.toggle('on', chip === b));
    renderResults();
  });
  let timer;
  view.querySelector('#q').oninput = (e) => {
    catState.search = e.target.value;
    clearTimeout(timer);
    ++filterSequence;
    timer = setTimeout(() => { if (current === navigation) renderResults(); }, 250);
  };
  view.querySelector('#sort').onchange = (e) => { catState.sort = e.target.value; renderResults(); };
  await renderResults();
}

// ---------- сервис ----------
async function pageService(id) {
  const current = navigation;
  const s = await API.service(id);
  if (current !== navigation) return;
  view.innerHTML = `
    <div class="crumbs"><a href="#/catalog">Каталог</a> / ${esc(s.categoryName)} / ${esc(s.name)}</div>
    <div class="shead">${logo(s)}<div><h2>${esc(s.name)}</h2><p>${esc(s.description)}</p></div></div>
    <h3 class="sec">Выберите тариф</h3>
    <div class="plans">${s.plans.length ? s.plans.map(p => `
      <div class="plan ${p.isPopular ? 'hot' : ''}">${p.isPopular ? '<span class="badge">Популярный</span>' : ''}
        <h4>${esc(p.name)}</h4><div class="pp">${fmt(p.price)} <small>/ ${p.periodDays} дней</small></div>
        <ul>${p.features.map(f => `<li>${esc(f)}</li>`).join('')}</ul>
        <button class="btn ${p.isPopular ? '' : 'ghost'}" data-p="${p.planId}">Подписаться</button></div>`).join('') : '<div class="empty">Доступных тарифов пока нет</div>'}</div>`;
  view.querySelectorAll('[data-p]').forEach(b => b.onclick = () => {
    if (!requireAuth()) return;
    const p = s.plans.find(x => x.planId == b.dataset.p);
    openPayModal(s, p);
  });
}

function openPayModal(service, plan, renewId = null) {
  const current = navigation;
  const root = document.getElementById('modal-root');
  root.innerHTML = `<div class="modal"><div class="box">
    <h3>Оплата подписки</h3>
    <div class="row"><span>${esc(service.name || service.serviceName)} · ${esc(plan.name || plan.planName)}</span><span>${plan.periodDays} дней</span></div>
    <div class="row total"><span>К оплате</span><span>${fmt(plan.price)}</span></div>
    <label for="card">Последние четыре цифры тестовой карты</label>
    <input class="input" id="card" inputmode="numeric" autocomplete="off" placeholder="Например, 4512" maxlength="4">
    <label><input type="checkbox" id="ar" checked> Автопродление каждые ${plan.periodDays} дней</label>
    <div class="err" id="perr"></div>
    <div style="display:flex;gap:8px;justify-content:flex-end"><button class="btn ghost" id="cancel">Отмена</button><button class="btn" id="pay">Оплатить ${fmt(plan.price)}</button></div>
  </div></div>`;
  const cancel = root.querySelector('#cancel');
  const pay = root.querySelector('#pay');
  const error = root.querySelector('#perr');
  const card = root.querySelector('#card');
  card.focus();
  cancel.onclick = () => root.innerHTML = '';
  pay.onclick = async () => {
    if (!/^[0-9]{4}$/.test(card.value)) { error.textContent = 'Введите четыре цифры'; return; }
    const request = { cardLast4: card.value, autoRenew: root.querySelector('#ar').checked };
    try {
      pay.disabled = cancel.disabled = true;
      if (renewId) await API.renew(renewId, request);
      else await API.subscribe({ planId: plan.planId, ...request });
      if (current !== navigation) return;
      root.innerHTML = ''; toast('Подписка оформлена');
      if (location.hash === '#/cabinet') await route(); else location.hash = '#/cabinet';
    } catch (e) { error.textContent = e.message; pay.disabled = cancel.disabled = false; }
  };
}

// ---------- кабинет ----------
function sideMenu(active, unread = 0) {
  return `<div class="side">
    <a href="#/cabinet" class="${active==='cabinet'?'on':''}">Мои подписки</a>
    <a href="#/payments" class="${active==='payments'?'on':''}">Платежи</a>
    <a href="#/notifications" class="${active==='notifications'?'on':''}">Уведомления ${unread ? `<em>${unread}</em>` : ''}</a>
  </div>`;
}

async function pageCabinet() {
  if (!requireAuth()) return;
  const current = navigation;
  const [subs, notes] = await Promise.all([API.mySubs(), API.notifications()]);
  if (current !== navigation) return;
  const active = subs.filter(s => s.status === 'active'), history = subs.filter(s => s.status !== 'active');
  const monthly = active.reduce((a, s) => a + s.price * 30 / s.periodDays, 0);
  const next = active.filter(s => s.autoRenew).sort((a, b) => a.endDate.localeCompare(b.endDate))[0];
  const today = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Moscow', dateStyle: 'short' }).format(new Date());
  const daysTo = (d) => (Date.parse(d) - Date.parse(today)) / 864e5;
  const row = (s, dim = false) => {
    const total = (new Date(s.endDate) - new Date(s.startDate)) / 864e5, left = daysTo(s.endDate);
    const pct = Math.min(100, Math.max(0, 100 - left / total * 100));
    return `<div class="sub ${dim ? 'dim' : ''}">${logo(s)}
      <div><h4>${esc(s.serviceName)} · ${esc(s.planName)} ${tag(s.status)}</h4>
        <p>${dim ? (s.status === 'expired' ? 'Окончание ' : s.status === 'paused' ? 'Оплачено до ' : 'Оплаченный период до ') + fdate(s.endDate)
                 : `Автопродление ${s.autoRenew ? 'включено' : 'выключено'} · до ${fdate(s.endDate)}`}</p>
        ${dim ? '' : `<div class="prog ${left <= 7 ? 'w' : ''}"><i style="width:${pct}%"></i></div>`}</div>
      <div class="right"><b>${fmt(s.price)}</b>${dim ? '' : `раз в ${s.periodDays} дней`}</div>
      ${dim ? (s.status === 'paused' ? '' : `<button class="btn sm" data-renew="${s.subscriptionId}">Возобновить</button>`)
            : `<button class="btn ghost sm" data-manage="${s.subscriptionId}">Управлять</button>`}</div>`;
  };
  view.innerHTML = `<div class="cab">${sideMenu('cabinet', notes.filter(n => !n.isRead).length)}<div>
    <div class="kpis">
      <div class="kpi"><span>Активных</span><b>${active.length}</b><small>подписки</small></div>
      <div class="kpi"><span>В месяц</span><b>${fmt(monthly)}</b><small>сумма списаний</small></div>
      <div class="kpi"><span>Ближайшее списание</span><b>${next ? fdate(next.endDate) : '—'}</b>
        <small class="${next && daysTo(next.endDate) <= 7 ? 'w' : ''}">${next ? 'через ' + daysTo(next.endDate) + ' дн.' : 'автопродлений нет'}</small></div>
    </div>
    <h3 class="sec">Активные</h3>
    <div class="list">${active.length ? active.map(s => row(s)).join('') : '<div class="empty">Активных подписок нет. <a href="#/catalog" style="color:var(--accent);font-weight:700">Перейти в каталог</a></div>'}</div>
    ${history.length ? `<h3 class="sec" style="margin-top:22px">История</h3><div class="list">${history.map(s => row(s, true)).join('')}</div>` : ''}
  </div></div>`;

  view.querySelectorAll('[data-manage]').forEach(b => b.onclick = () => {
    const s = subs.find(x => x.subscriptionId == b.dataset.manage);
    const root = document.getElementById('modal-root');
    root.innerHTML = `<div class="modal"><div class="box"><h3>${esc(s.serviceName)} · ${esc(s.planName)}</h3>
      <div class="row"><span>Действует до</span><b>${fdate(s.endDate)}</b></div>
      <label><input type="checkbox" id="ar" ${s.autoRenew ? 'checked' : ''}> Автопродление</label>
      <div style="display:flex;gap:8px;justify-content:space-between"><button class="btn danger" id="cancelSub">Отменить подписку</button><button class="btn ghost" id="close">Закрыть</button></div></div></div>`;
    root.querySelector('#close').onclick = () => root.innerHTML = '';
    root.querySelector('#ar').onchange = async (e) => {
      const field = e.target;
      field.disabled = true;
      try { await API.autoRenew(s.subscriptionId, field.checked); toast('Сохранено'); }
      catch (error) { field.checked = !field.checked; toast(error.message, true); }
      finally { field.disabled = false; }
    };
    root.querySelector('#cancelSub').onclick = async () => {
      if (!confirm('Отменить подписку и отключить автопродление?')) return;
      try { await API.cancel(s.subscriptionId); toast('Подписка отменена'); if (navigation === current) await route(); }
      catch (error) { toast(error.message, true); }
    };
  });
  view.querySelectorAll('[data-renew]').forEach(b => b.onclick = () => {
    const s = subs.find(x => x.subscriptionId == b.dataset.renew);
    openPayModal(s, s, s.subscriptionId);
  });
}

// ---------- платежи ----------
async function pagePayments() {
  if (!requireAuth()) return;
  const current = navigation;
  const year = new Intl.DateTimeFormat('ru-RU', { timeZone: 'Europe/Moscow', year: 'numeric' }).format(new Date());
  const [pays, notes] = await Promise.all([API.myPayments(year), API.notifications()]);
  if (navigation !== current) return;
  const total = pays.filter(p => p.status === 'success').reduce((a, p) => a + p.amount, 0);
  view.innerHTML = `<div class="cab">${sideMenu('payments', notes.filter(n => !n.isRead).length)}<div>
    <div class="hero" style="margin-bottom:14px"><div><h2 style="font-size:22px">История платежей</h2><p>Всего за ${year} год: ${fmt(total)}</p></div></div>
    ${pays.length ? `<div class="table-scroll" role="region" aria-label="Платежи" tabindex="0"><table class="tbl"><tr><th>Дата</th><th>Сервис / тариф</th><th>Способ</th><th>Статус</th><th style="text-align:right">Сумма</th></tr>
      ${pays.map(p => `<tr><td>${fdate(p.paidAt)}</td><td>${esc(p.serviceName)} · ${esc(p.planName)}</td>
        <td><span class="mono">•••• ${esc(p.cardLast4 || '----')}</span></td><td>${tag(p.status)}</td>
        <td class="num">${p.status === 'refunded' ? '−' : ''}${fmt(p.amount)}</td></tr>`).join('')}</table></div>`
      : '<div class="empty">Платежей пока нет</div>'}</div></div>`;
}

// ---------- уведомления ----------
async function pageNotifications() {
  if (!requireAuth()) return;
  const current = navigation;
  const notes = await API.notifications();
  if (navigation !== current) return;
  view.innerHTML = `<div class="cab">${sideMenu('notifications', notes.filter(n => !n.isRead).length)}<div>
    <div class="hero" style="margin-bottom:14px"><div><h2 style="font-size:22px">Уведомления</h2></div><button class="btn ghost sm" id="readall">Отметить прочитанными</button></div>
    <div class="list">${notes.length ? notes.map(n => `<div class="sub" style="grid-template-columns:1fr auto;${n.isRead ? 'opacity:.6' : ''}">
      <div><h4>${esc(n.message)}</h4></div><div class="right">${fdate(n.createdAt)}</div></div>`).join('') : '<div class="empty">Уведомлений нет</div>'}</div></div></div>`;
  view.querySelector('#readall').onclick = async () => {
    try { await API.readAll(); if (navigation === current) await route(); }
    catch (error) { toast(error.message, true); }
  };
}

// ---------- вход / регистрация ----------
function pageLogin(register = false) {
  const current = navigation;
  view.innerHTML = `<form class="auth" id="f">
    <h2>${register ? 'Регистрация' : 'Вход в SubHub'}</h2>
    ${register ? '<input class="input" name="fullName" placeholder="Имя и фамилия" required>' : ''}
    <input class="input" name="email" type="email" placeholder="Email" required>
    <input class="input" name="password" type="password" placeholder="Пароль" ${register ? 'minlength="6"' : ''} required>
    <div class="err" id="aerr"></div>
    <button class="btn">${register ? 'Создать аккаунт' : 'Войти'}</button>
    <div class="alt">${register ? 'Уже есть аккаунт? <a href="#/login">Войти</a>' : 'Нет аккаунта? <a href="#/register">Зарегистрироваться</a>'}</div>
  </form>`;
  view.querySelector('#f').onsubmit = async (e) => {
    e.preventDefault();
    const form = e.currentTarget;
    const data = Object.fromEntries(new FormData(form));
    const button = form.querySelector('button');
    button.disabled = true;
    try {
      const r = register ? await API.register(data) : await API.login(data);
      if (current !== navigation) return;
      API.setAuth(r); location.hash = '#/cabinet';
    } catch (err) { form.querySelector('#aerr').textContent = err.message; }
    finally { button.disabled = false; }
  };
}

// ---------- роутер ----------
async function route() {
  const current = ++navigation;
  const [name, arg] = (location.hash || '#/catalog').slice(2).split('/');   // '#/service/3' → ['service','3']
  document.getElementById('modal-root').innerHTML = '';
  renderHeader(name);
  try {
    switch (name) {
      case 'service': await pageService(arg); break;
      case 'cabinet': await pageCabinet(); break;
      case 'payments': await pagePayments(); break;
      case 'notifications': await pageNotifications(); break;
      case 'login': pageLogin(false); break;
      case 'register': pageLogin(true); break;
      default: await pageCatalog();
    }
  } catch (e) { if (current === navigation) view.innerHTML = `<div class="empty">${esc(e.message)}</div>`; }
}
window.addEventListener('hashchange', route);
route();
