import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import path from 'node:path';

const [base = 'http://127.0.0.1:5080/', runtime, pg = 'psql', port = '55432'] = process.argv.slice(2);
if (!runtime) throw new Error('Usage: node api-smoke.mjs BASE_URL TEST_RUNTIME PSQL_PATH PG_PORT');
const suffix = Date.now();
const password = readFileSync(path.join(runtime, 'demo-password.key'), 'utf8').trim();
const email = `smoke-${suffix}@subhub.local`;
const psqlEnv = { ...process.env, PGCLIENTENCODING: 'UTF8', PGCONNECT_TIMEOUT: '4',
  PGPASSWORD: readFileSync(path.join(runtime, 'postgres.key'), 'utf8') };
const sql = (query) => execFileSync(pg, ['-X', '-qAt', '-v', 'ON_ERROR_STOP=1', '-h', '127.0.0.1', '-p',
  port, '-U', 'postgres', '-d', 'subhub', '-c', query], { env: psqlEnv, encoding: 'utf8' }).trim();

async function request(method, route, token, body) {
  const res = await fetch(new URL(`api/${route}`, base), {
    method, headers: { ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }) },
    body: body === undefined ? undefined : JSON.stringify(body), signal: AbortSignal.timeout(15000),
  });
  const raw = await res.text();
  let json;
  try { json = JSON.parse(raw); } catch { json = raw; }
  return { code: res.status, json };
}

async function expect(code, method, route, token, body) {
  const res = await request(method, route, token, body);
  assert.equal(res.code, code, `${method} ${route}: ${JSON.stringify(res.json)}`);
  return res.json;
}

const results = [];
async function test(name, fn) {
  try { await fn(); results.push([name, 'PASS']); console.log(`PASS ${name}`); }
  catch (error) { results.push([name, 'FAIL']); console.error(`FAIL ${name}: ${error.message}`); }
}

let user, admin, other, video, music, active, rejected, expiring, renewed, warned, patched, service, plan;
await test('Startup / API and seed', async () => {
  assert.match(await (await fetch(base)).text(), /SubHub/);
  admin = await expect(200, 'POST', 'auth/login', null, { email: 'admin@subhub.local', password });
  other = await expect(200, 'POST', 'auth/login', null, { email: 'ivanov@subhub.test', password });
  assert.equal(admin.role, 'admin');
  assert.equal(other.role, 'user');
  assert.equal(sql('SELECT count(*) FROM v_user_subscriptions'), '7');
});
await test('F1 / T1 duplicate + concurrent registration', async () => {
  const draft = { email, password, fullName: 'Проверка Сборки' };
  const calls = await Promise.all([request('POST', 'auth/register', null, draft), request('POST', 'auth/register', null, draft)]);
  assert.deepEqual(calls.map(r => r.code).sort(), [200, 409]);
  user = calls.find(r => r.code === 200).json;
  assert.match((await expect(409, 'POST', 'auth/register', null, { ...draft, email: email.toUpperCase() })).message, /существует/);
});
await test('F1 / T2 incorrect password and input validation', async () => {
  assert.match((await expect(401, 'POST', 'auth/login', null, { email, password: 'wrong' })).message, /Неверный/);
  await expect(400, 'POST', 'auth/register', null, { email: 'bad', password, fullName: ' ' });
});
await test('F2–F3 / T3 category and T4 Cyrillic search', async () => {
  const categories = await expect(200, 'GET', 'categories');
  const category = categories.find(c => c.name === 'Видео');
  assert.ok(category);
  const videos = await expect(200, 'GET', `services?categoryId=${category.categoryId}`);
  assert.deepEqual(videos.map(s => s.name), ['КиноСтрим']);
  const results = await expect(200, 'GET', 'services?search=' + encodeURIComponent('мУз'));
  assert.deepEqual(results.map(s => s.name), ['МузМир']);
  video = await expect(200, 'GET', `services/${videos[0].serviceId}`);
  music = await expect(200, 'GET', `services/${results[0].serviceId}`);
  assert.ok(video.plans.length >= 3);
});
await test('F4–F6 / T5 payment, subscription and signup notice', async () => {
  active = await expect(200, 'POST', 'subscriptions', user.token,
    { planId: video.plans.find(p => p.name === 'Семейный').planId, cardLast4: '4512', autoRenew: true });
  assert.equal(active.status, 'active');
  assert.ok((await expect(200, 'GET', 'subscriptions/my', user.token)).some(s => s.subscriptionId === active.subscriptionId));
  assert.ok((await expect(200, 'GET', 'payments/my', user.token)).some(p => p.status === 'success' && p.cardLast4 === '4512'));
  assert.ok((await expect(200, 'GET', 'notifications/my', user.token)).some(n => /оформлена/.test(n.message)));
});
await test('F5 / T6 declined payment stays in history; invalid card rejected', async () => {
  const draft = { planId: music.plans[0].planId, cardLast4: '0000', autoRenew: true };
  assert.match((await expect(422, 'POST', 'subscriptions', user.token, draft)).message, /отклонён/);
  rejected = (await expect(200, 'GET', 'subscriptions/my', user.token)).find(s => s.serviceName === 'МузМир');
  assert.equal(rejected.status, 'cancelled');
  assert.equal(rejected.autoRenew, false);
  assert.ok((await expect(200, 'GET', 'payments/my', user.token)).some(p => p.status === 'failed' && p.cardLast4 === '0000'));
  await expect(400, 'POST', 'subscriptions', user.token, { ...draft, cardLast4: 'abcd' });
});
await test('F4 / T7 duplicate + two concurrent payments', async () => {
  const current = video.plans.find(p => p.name === 'Семейный');
  await expect(409, 'POST', 'subscriptions', user.token, { planId: current.planId, cardLast4: '4512', autoRenew: true });
  const draft = { planId: video.plans.find(p => p.name === 'Базовый').planId, cardLast4: '4512', autoRenew: false };
  const responses = await Promise.all([request('POST', 'subscriptions', user.token, draft), request('POST', 'subscriptions', user.token, draft)]);
  assert.deepEqual(responses.map(r => r.code).sort(), [200, 409]);
  expiring = responses.find(r => r.code === 200).json;
  assert.equal(sql(`SELECT count(*) FROM payments WHERE subscription_id = ${expiring.subscriptionId}`), '1');
});
await test('F7 / T8 cancellation, ownership and renewal choice', async () => {
  await expect(404, 'PATCH', `subscriptions/${active.subscriptionId}/cancel`, other.token);
  await expect(204, 'PATCH', `subscriptions/${active.subscriptionId}/auto-renew`, user.token, false);
  await expect(204, 'PATCH', `subscriptions/${active.subscriptionId}/cancel`, user.token);
  const firstCancelled = sql(`SELECT cancelled_at FROM subscriptions WHERE subscription_id = ${active.subscriptionId}`);
  assert.ok(firstCancelled);
  await expect(204, 'PATCH', `subscriptions/${active.subscriptionId}/cancel`, user.token);
  assert.equal(sql(`SELECT status || ':' || auto_renew FROM subscriptions WHERE subscription_id = ${active.subscriptionId}`), 'cancelled:false');
  assert.equal(sql(`SELECT cancelled_at FROM subscriptions WHERE subscription_id = ${active.subscriptionId}`), firstCancelled);
  await expect(409, 'PATCH', `subscriptions/${active.subscriptionId}/auto-renew`, user.token, true);
  const again = await expect(200, 'POST', `subscriptions/${active.subscriptionId}/renew`, user.token, { cardLast4: '4512', autoRenew: false });
  assert.equal(again.autoRenew, false);
  assert.notEqual(again.subscriptionId, active.subscriptionId);
});
await test('F8–F9 / T9–T11 maintenance, one charge and one reminder across parallel runs', async () => {
  renewed = await expect(200, 'POST', `subscriptions/${rejected.subscriptionId}/renew`, user.token, { cardLast4: '4512', autoRenew: true });
  warned = await expect(200, 'POST', 'subscriptions', user.token,
    { planId: video.plans.find(p => p.name === 'Годовой').planId, cardLast4: '4512', autoRenew: true });
  sql(`UPDATE subscriptions SET start_date = subhub_today()-90, end_date = subhub_today()-35
       WHERE subscription_id IN (${renewed.subscriptionId},${expiring.subscriptionId});
       UPDATE subscriptions SET end_date=subhub_today()+3 WHERE subscription_id=${warned.subscriptionId};`);
  const runs = await Promise.all([expect(200, 'POST', 'admin/reports/run-maintenance', admin.token),
    expect(200, 'POST', 'admin/reports/run-maintenance', admin.token)]);
  assert.equal(runs.reduce((n, r) => n + r.expired, 0), 1);
  assert.equal(runs.reduce((n, r) => n + r.renewed, 0), 1);
  assert.equal(sql(`SELECT status FROM subscriptions WHERE subscription_id=${expiring.subscriptionId}`), 'expired');
  assert.equal(sql(`SELECT end_date = subhub_today() + 30 FROM subscriptions WHERE subscription_id=${renewed.subscriptionId}`), 't');
  assert.equal(sql(`SELECT count(*) FROM payments WHERE subscription_id=${renewed.subscriptionId}`), '2');
  assert.equal(sql(`SELECT count(*) FROM notifications WHERE subscription_id=${warned.subscriptionId} AND expiry_for IS NOT NULL`), '1');
  await expect(204, 'PATCH', 'notifications/read-all', user.token);
  assert.ok((await expect(200, 'GET', 'notifications/my', user.token)).every(n => n.isRead));
});
await test('T12–T13c protected endpoint policy', async () => {
  await expect(403, 'GET', 'admin/users', user.token);
  await expect(401, 'GET', 'subscriptions/my');
  await expect(403, 'GET', 'subscriptions/my', admin.token);
});
await test('F10 / T14–T15 catalogue administration and archival', async () => {
  const categories = await expect(200, 'GET', 'admin/services/categories', admin.token);
  const draft = { categoryId: categories[0].categoryId, name: `Проверка ${suffix}`, color: '#325a90', isActive: true };
  await expect(400, 'POST', 'admin/services', admin.token, { ...draft, categoryId: 99999 });
  service = await expect(200, 'POST', 'admin/services', admin.token, draft);
  const tariff = { serviceId: service.serviceId, name: 'Проверочный', price: -1, periodDays: 30, isActive: true };
  await expect(400, 'POST', 'admin/plans', admin.token, tariff);
  plan = await expect(200, 'POST', 'admin/plans', admin.token, { ...tariff, price: 0 });
  await expect(409, 'POST', 'admin/plans', admin.token, { ...tariff, price: 0 });
  patched = await expect(200, 'POST', 'subscriptions', user.token, { planId: plan.planId, cardLast4: '4512', autoRenew: false });
  await expect(204, 'DELETE', `admin/plans/${plan.planId}`, admin.token);
  const retained = (await expect(200, 'GET', 'admin/services', admin.token)).find(s => s.serviceId === service.serviceId);
  assert.ok(retained.plans.some(p => p.planId === plan.planId && !p.isActive));
  await expect(204, 'DELETE', `admin/services/${service.serviceId}`, admin.token);
  await expect(404, 'GET', `services/${service.serviceId}`);
  assert.ok((await expect(200, 'GET', 'subscriptions/my', user.token)).some(s => s.subscriptionId === patched.subscriptionId));
  await expect(404, 'POST', 'subscriptions', other.token, { planId: plan.planId, cardLast4: '4512', autoRenew: true });
});
await test('F11 / T16 blocked token, separate pause reasons and resume', async () => {
  await expect(204, 'PATCH', `admin/subscriptions/${patched.subscriptionId}/status`, admin.token, 'paused');
  await expect(204, 'PATCH', `admin/users/${user.userId}/block`, admin.token, true);
  await expect(403, 'POST', 'auth/login', null, { email, password });
  await expect(401, 'GET', 'subscriptions/my', user.token);
  assert.equal(sql(`SELECT count(*) FROM subscriptions WHERE user_id=${user.userId} AND status='active'`), '0');
  await expect(204, 'PATCH', `admin/users/${user.userId}/block`, admin.token, false);
  assert.equal(sql(`SELECT status FROM subscriptions WHERE subscription_id=${patched.subscriptionId}`), 'paused');
  assert.equal(sql(`SELECT status FROM subscriptions WHERE subscription_id=${warned.subscriptionId}`), 'active');
  await expect(400, 'PATCH', `admin/users/${admin.userId}/block`, admin.token, true);
});
await test('F12 / T17 list filters, total and invalid pagination', async () => {
  const filtered = await expect(200, 'GET', `admin/subscriptions?status=paused&search=${encodeURIComponent(email)}&page=1&pageSize=1`, admin.token);
  assert.equal(filtered.total, 1);
  assert.equal(filtered.items[0].email, email);
  assert.equal(filtered.items[0].status, 'paused');
  await expect(400, 'GET', 'admin/subscriptions?page=0', admin.token);
  await expect(400, 'GET', 'admin/subscriptions?status=42', admin.token);
});
await test('F13 / T18 dashboard, exact report dates and no duplicate subscription counts', async () => {
  const dash = await expect(200, 'GET', 'admin/reports/dashboard', admin.token);
  const month = sql(`SELECT date_trunc('month',subhub_today())::date`);
  const dayAfter = sql('SELECT subhub_today() + 1');
  const day = sql('SELECT subhub_today()');
  const revenue = await expect(200, 'GET', `admin/reports/revenue?from=${month}&to=${dayAfter}`, admin.token);
  assert.equal(revenue.reduce((n, r) => n + r.revenue, 0), dash.monthRevenue);
  const exact = await expect(200, 'GET', `admin/reports/revenue?from=${day}&to=${dayAfter}`, admin.token);
  assert.equal(exact.reduce((n, r) => n + r.revenue, 0), Number(sql(`SELECT coalesce(sum(amount),0) FROM payments
      WHERE status='success' AND (paid_at AT TIME ZONE 'Europe/Moscow')::date=subhub_today()`)));
  const row = (await expect(200, 'GET', 'admin/reports/top-services', admin.token)).find(s => s.name === 'МузМир');
  assert.equal(row.activeSubs, 2);
  assert.ok((await expect(200, 'GET', 'admin/reports/status-summary', admin.token)).some(s => s.status === 'paused'));
});
await test('F15 / T20 journal has creator and actual plan ID', async () => {
  const entries = await expect(200, 'GET', 'admin/audit', admin.token);
  assert.ok(entries.some(e => e.action === 'create' && e.entity === 'plan' && e.admin === 'admin@subhub.local' && e.entityId === plan.planId));
  assert.ok(entries.some(e => e.action === 'run' && e.entity === 'maintenance'));
});

const passed = results.filter(([, status]) => status === 'PASS').length;
console.log(`API/SQL checks: ${passed}/${results.length}`);
process.exitCode = passed === results.length ? 0 : 1;
