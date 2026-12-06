# Справочник HTTP API SubHub

Базовый адрес при обычном запуске — `http://127.0.0.1:5080`. Если порт изменился, используйте URL из окна лаунчера. Все маршруты ниже начинаются с `/api`. Идентификатор `{id}` — целое число. Передавайте JSON с заголовком `Content-Type: application/json`, а для защищённых методов — `Authorization: Bearer <токен>`.

Названия полей JSON в `camelCase`. Даты без времени — `YYYY-MM-DD`. Метки времени передаются в ISO 8601. Суммы в рублях передаются числами. `204` означает успешное выполнение без тела ответа. Автоматическая валидация ASP.NET Core возвращает `400` с `errors`, а ошибки бизнес-правил часто содержат `message`. Отсутствующий, истёкший или недействительный токен даёт `401`, а токен действующей учётной записи неподходящей роли — `403`. Для необработанных ошибок сервер использует Problem Details.

OpenAPI и Swagger UI доступны по `/swagger/v1/swagger.json` и `/swagger/index.html` в окружении `Development`. Обычный лаунчер задаёт `Production`. Как запустить API в режиме разработки, описано в [руководстве по эксплуатации](operations.md).

## Публичные методы

| Метод и маршрут | Вход | Результат |
|---|---|---|
| `POST /api/auth/register` | `RegisterRequest` | `200 AuthResponse`, `409` для занятого email, `400` при ошибке данных |
| `POST /api/auth/login` | `LoginRequest` | `200 AuthResponse`, `401` при неверных данных, `403` при блокировке |
| `GET /api/categories` | — | `200 CategoryDto[]`, сортировка по имени |
| `GET /api/services` | Необязательные `categoryId`, `search`, `sort=name` или `sort=price` | `200 ServiceDto[]`, только активные сервисы, `plans: null` в списке |
| `GET /api/services/{id}` | ID сервиса | `200 ServiceDto` с активными тарифами по цене или `404` |

Поиск каталога по названию не учитывает регистр и воспринимает спецсимволы SQL-шаблонов буквально. У сервиса с пустым списком активных тарифов `minPrice: 0` и `hasActivePlans: false`. Интерфейс показывает недоступность тарифов.

## Пользовательские методы

Роль `user` и действующий JWT обязательны. Методы работают с данными текущего пользователя.

| Метод и маршрут | Вход | Результат |
|---|---|---|
| `GET /api/subscriptions/my` | — | `200 SubscriptionDto[]`, новые записи первыми |
| `POST /api/subscriptions` | `SubscribeRequest` | `200 SubscriptionDto`, `404` для недоступного тарифа, `409` для дубля, `422` при отклонении платежа |
| `PATCH /api/subscriptions/{id}/cancel` | ID подписки | `204` для отмены или ранее отменённой записи, `404` для чужой или отсутствующей, `409` для истёкшей |
| `PATCH /api/subscriptions/{id}/auto-renew` | JSON-значение `true` или `false` | `204`, `404`, `409` для подписки без действующего активного срока |
| `POST /api/subscriptions/{id}/renew` | `RenewRequest` | Повторное оформление завершённой подписки. Коды оплаты как при создании, `409` для неподходящего статуса и `404` для чужой или отсутствующей записи |
| `GET /api/payments/my` | Необязательный `year` | `200 PaymentDto[]`, новые платежи первыми. Границы года в московской зоне, для числа вне 1900–9998 возвращается пустой список |
| `GET /api/notifications/my` | — | `200 NotificationDto[]`, новые записи первыми |
| `PATCH /api/notifications/read-all` | — | `204` после отметки всех уведомлений текущего пользователя |

При `422` отказ записывается в историю платежей. Повторное оформление завершённой записи выполняет новую оплату и создаёт новую подписку.

## Административные методы

Все маршруты раздела начинаются с `/api/admin` и требуют токен с ролью `admin`.

### Каталог

| Метод и маршрут | Вход | Результат |
|---|---|---|
| `GET /api/admin/services` | Необязательные `search`, `categoryId` | `200 ServiceDto[]` с активными и скрытыми сервисами и тарифами |
| `GET /api/admin/services/categories` | — | `200 CategoryDto[]` |
| `POST /api/admin/services` | `ServiceUpsert` | `200 ServiceDto` с новым ID, `400` для неверной категории или данных |
| `PUT /api/admin/services/{id}` | `ServiceUpsert` | `204`, `400` для неверной категории, `404` |
| `DELETE /api/admin/services/{id}` | — | `204` после удаления или скрытия при наличии истории, `404` |
| `POST /api/admin/plans` | `PlanUpsert` | `200 PlanDto` с новым ID, `400` для неверного сервиса или цены, `409` для занятого имени тарифа |
| `PUT /api/admin/plans/{id}` | `PlanUpsert` | `204`, `400` при попытке сменить сервис или при неверной цене, `404`, `409` для занятого имени |
| `DELETE /api/admin/plans/{id}` | — | `204` после удаления или скрытия при наличии истории, `404` |

### Пользователи и подписки

| Метод и маршрут | Вход | Результат |
|---|---|---|
| `GET /api/admin/users` | Необязательный `search` по email или ФИО | `200 UserAdminDto[]` |
| `PATCH /api/admin/users/{id}/block` | JSON-значение `true` или `false` | `204`, `400` при попытке блокировать администратора, `404` |
| `GET /api/admin/subscriptions` | `status`, `serviceId`, `search`, `page=1`, `pageSize=25` | `200 PagedResult<SubscriptionDto>`, `400` для неверного статуса или пагинации |
| `PATCH /api/admin/subscriptions/{id}/status` | JSON-строка со статусом, например `"paused"` | `204`, `400` для неизвестного статуса, `404`, `409` для недопустимого перехода |

При фильтрации подписок `search` проверяет email, ФИО и название сервиса. Размер страницы от 1 до 250. Подписки отсортированы по убыванию ID. Правила блокировки, реактивации и хранения истории описаны в [документации базы](database.md).

### Отчёты и аудит

| Метод и маршрут | Вход | Результат |
|---|---|---|
| `GET /api/admin/reports/dashboard` | — | `200 DashboardDto`. Метрики, динамика выручки, рейтинг сервисов и последние восемь платежей |
| `GET /api/admin/reports/revenue` | `from` и `to` в виде `YYYY-MM-DD` | `200 RevenuePoint[]`, `400` для неверного периода |
| `GET /api/admin/reports/top-services` | — | `200 TopService[]`. Сортировка по числу активных подписок, затем по имени и ID |
| `GET /api/admin/reports/status-summary` | — | `200`, массив `{ status, count }` по имеющимся статусам |
| `POST /api/admin/reports/run-maintenance` | — | `200`, объект `{ expired, renewed, notifications }`. Операция регистрируется в журнале |
| `GET /api/admin/audit` | `take=200`, пределы 1–1000 | `200`, массив `{ logId, createdAt, admin, action, entity, entityId }`, новые записи первыми |

Выручка учитывает только успешные платежи. Диапазон полуоткрытый `[from, to)` в московской зоне. `from` должен быть не раньше 1900 года, `from < to`, максимальная разница — 3660 дней. В WPF последний день периода включается через передачу следующей даты в `to`.

## Объекты запросов

| Тип | Поля и ограничения |
|---|---|
| `RegisterRequest` | `email` — корректный адрес до 255 символов, `password` — от 6 до 72 символов и не более 72 UTF-8 байт, `fullName` — до 150 символов. Все поля обязательны |
| `LoginRequest` | `email` — до 255 символов, `password` — до 72 символов и не более 72 UTF-8 байт. Оба поля обязательны |
| `SubscribeRequest` | `planId` — положительное число, `cardLast4` — строка из четырёх цифр, `autoRenew` — логическое значение |
| `RenewRequest` | `cardLast4` и `autoRenew` как при покупке. План определяется по исходной подписке |
| `ServiceUpsert` | `categoryId` — положительный ID, `name` — до 150 символов, `description` — до 10 000 символов или `null`, `color` — `#RRGGBB`, `isActive` — логическое значение |
| `PlanUpsert` | `serviceId` — положительный ID, `name` — до 100 символов, `price` — 0–999999 с точностью до копеек, `periodDays` — 1–3650, `features` — строка до 10 000 символов или `null`, `isPopular` и `isActive` — логические значения |

В `PlanUpsert.features` перечисляйте возможности через точку с запятой. API возвращает их массивом без пустых элементов. Указывайте логические поля явно, чтобы запрос отражал нужное действие.

## Объекты ответов

| Тип | Поля JSON |
|---|---|
| `AuthResponse` | `token, userId, fullName, role` |
| `CategoryDto` | `categoryId, name` |
| `ServiceDto` | `serviceId, name, description, color, categoryName, categoryId, minPrice, isActive, plans, hasActivePlans` |
| `PlanDto` | `planId, name, price, periodDays, features, isPopular, isActive` |
| `SubscriptionDto` | `subscriptionId, userId, userName, email, serviceName, color, planName, price, periodDays, status, startDate, endDate, autoRenew` |
| `PaymentDto` | `paymentId, paidAt, serviceName, planName, cardLast4, status, amount` |
| `NotificationDto` | `notificationId, message, createdAt, isRead` |
| `UserAdminDto` | `userId, email, fullName, role, createdAt, isBlocked, activeSubs` |
| `PagedResult<T>` | `items, total, page, pageSize` |
| `DashboardDto` | `activeSubs, monthRevenue, expiringIn7Days, failedPayments7Days, revenue, topServices, lastEvents` |
| `RevenuePoint` | `month, revenue, paymentsCount` |
| `TopService` | `serviceId, name, color, activeSubs, totalRevenue` |
| `EventRow` | `at, kind, email, details` |

## Примеры

Для проверки API из PowerShell используйте тестовый стенд. Подставьте его фактический URL, а пароль считайте из каталога этого стенда.

```powershell
$base = 'http://127.0.0.1:5080'
$services = Invoke-RestMethod "$base/api/services?sort=price"
$services | Select-Object name, minPrice, hasActivePlans

$login = @{
    email = 'ivanov@subhub.test'
    password = (Get-Content -LiteralPath '.\runtime\demo-password.key' -Raw).Trim()
} | ConvertTo-Json
$session = Invoke-RestMethod "$base/api/auth/login" -Method Post -ContentType 'application/json' -Body $login
$headers = @{ Authorization = "Bearer $($session.token)" }
Invoke-RestMethod "$base/api/subscriptions/my" -Headers $headers
```

Пример тела для `POST /api/admin/plans`. Возьмите `serviceId` из ответа административного каталога.

```json
{
  "serviceId": 1,
  "name": "Стандарт",
  "price": 299.00,
  "periodDays": 30,
  "features": "Доступ с двух устройств; Офлайн-режим",
  "isPopular": false,
  "isActive": true
}
```

Источники в репозитории — [контроллеры](../src/SubHub.Api/Controllers), [DTO](../src/SubHub.Api/Dtos/Dtos.cs) и [тесты API](../tests/api-smoke.mjs).
