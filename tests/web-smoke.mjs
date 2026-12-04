import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { readFileSync } from 'node:fs';
import path from 'node:path';

const [base = 'http://127.0.0.1:5080/', modulePath, browserPath, runtime] = process.argv.slice(2);
if (!modulePath || !browserPath || !runtime) throw new Error('Pass the paths to playwright-core, the browser, and the test runtime.');
const password = readFileSync(path.join(runtime, 'demo-password.key'), 'utf8').trim();
const { chromium } = createRequire(import.meta.url)(path.resolve(modulePath));
const browser = await chromium.launch({ executablePath: browserPath, headless: true });
try {
  const page = await browser.newPage({ viewport: { width: 375, height: 850 } });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  const email = `browser-${Date.now()}@subhub.local`;
  const text = (label) => page.getByText(label, { exact: true }).first();
  async function noOverflow() {
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1));
  }
  await page.goto(base);
  await text('КиноСтрим').waitFor();
  await noOverflow();
  assert.equal(await page.locator('#catalog-results').evaluate(e => getComputedStyle(e).gridTemplateColumns.split(' ').length), 1);
  await page.getByRole('button', { name: 'Видео', exact: true }).click();
  await page.waitForFunction(() => document.querySelectorAll('#catalog-results .card').length === 1);
  await page.getByRole('button', { name: 'Все', exact: true }).click();
  const search = page.getByRole('textbox', { name: 'Поиск по названию' });
  await search.fill('мУз');
  await text('МузМир').waitFor();
  await page.waitForFunction(() => document.querySelectorAll('#catalog-results .card').length === 1);
  assert.equal(await search.evaluate(e => e === document.activeElement), true);
  console.log('PASS T3/T4 catalogue, search focus and mobile column');

  async function login(user, pass) {
    await page.goto(`${base}#/login`);
    await page.locator('[name=email]').fill(user);
    await page.locator('[name=password]').fill(pass);
    await page.locator('form button').click();
  }
  await login('admin@subhub.local', password);
  await page.getByText('Учётная запись администратора', { exact: false }).waitFor();
  await login('admin@subhub.local', 'wrong');
  await text('Неверный email или пароль').waitFor();
  console.log('PASS T2/T13a browser login errors and admin refusal');

  await page.goto(`${base}#/register`);
  await page.locator('[name=fullName]').fill('Клиент Проверки');
  await page.locator('[name=email]').fill(email);
  await page.locator('[name=password]').fill(password);
  await page.locator('form button').click();
  await text('Ближайшее списание').waitFor();
  const video = (await (await fetch(`${base}api/services?search=${encodeURIComponent('КиноСтрим')}`)).json())[0];
  await page.goto(`${base}#/service/${video.serviceId}`);
  await page.getByRole('button', { name: 'Подписаться' }).first().click();
  await page.locator('#card').fill('4512');
  await page.locator('#pay').click();
  await page.getByRole('button', { name: 'Управлять' }).waitFor();
  await noOverflow();
  assert.equal(await page.locator('.cab').evaluate(e => getComputedStyle(e).gridTemplateColumns.split(' ').length), 1);
  assert.equal(await page.locator('.side').evaluate(e => e.getBoundingClientRect().bottom <= e.parentElement.lastElementChild.getBoundingClientRect().top), true);
  await page.getByRole('button', { name: 'Управлять' }).click();
  await page.locator('#ar').uncheck();
  await text('Сохранено').waitFor();
  await page.locator('#close').click();
  console.log('PASS T5/T21 registration, successful payment, management and mobile cabinet');

  await page.goto(`${base}#/service/${video.serviceId}`);
  await page.getByRole('button', { name: 'Подписаться' }).nth(1).click();
  await page.locator('#card').fill('0000');
  await page.locator('#pay').click();
  await text('Платёж отклонён банком').waitFor();
  await page.locator('#cancel').click();
  await page.goto(`${base}#/payments`);
  await text('Ошибка').waitFor();
  await text('Успешно').waitFor();
  await noOverflow();
  await page.goto(`${base}#/notifications`);
  await page.getByRole('button', { name: 'Отметить прочитанными' }).click();
  await page.waitForFunction(() => document.getElementById('bell-count').classList.contains('hidden'));
  assert.deepEqual(errors, []);
  console.log('PASS T6 history and read notifications, no page errors');
} finally {
  await browser.close();
}
