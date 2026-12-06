# Сборка, эксплуатация и проверка SubHub

## Требования

| Назначение | Требуется |
|---|---|
| Запуск готовой локальной сборки | Windows 10 версии 2004 или новее, x64, Windows PowerShell, PostgreSQL 16 или 17 с утилитами `initdb`, `postgres`, `pg_isready`, `pg_ctl` и `psql`. Проверялось с PostgreSQL 17.6 |
| Сборка исходников | SDK .NET 8, доступ к NuGet или локальный кеш зависимостей |
| Автоматические проверки | Node.js с встроенным Fetch API, локальный Chrome или Edge и пакет `playwright-core` для браузерных проверок |

Лаунчер сначала ищет PostgreSQL в `PATH`, затем в стандартных каталогах 17 и 16. Для другой установки передайте `-PostgresBin` или укажите `SUBHUB_POSTGRES_BIN`.

## Сборка и запуск

Выполните эти команды из корня клона в PowerShell.

```powershell
dotnet build .\SubHub.sln -c Release
dotnet publish .\src\SubHub.Api -c Release -r win-x64 --self-contained true -o .\publish\api
dotnet publish .\src\SubHub.Desktop -c Release -r win-x64 --self-contained true -o .\publish\desktop
.\Start-SubHub.cmd
```

В репозитории лежат исходники, SQL и тесты. Самодостаточные сборки создаются в `publish` и запускаются без отдельно установленного .NET Runtime. В готовой локальной копии, где папка `publish` уже заполнена, достаточно запустить `Start-SubHub.cmd`. Актуальная веб-версия берётся из `src/SubHub.Api/wwwroot` при публикации API. Корневой `index.html` в репозитории — ранний макет, он не раздаётся лаунчером.

При первом запуске скрипт создаёт каталог `runtime`, отдельный кластер PostgreSQL и демонстрационные записи. Он ждёт доступности базы и успешного ответа `GET /api/categories`, затем открывает браузер и SubHub Admin. Адрес веба печатается в консоли. Оставьте окно лаунчера открытым во время работы.

| Вход | Логин |
|---|---|
| Веб-кабинет | `ivanov@subhub.test` |
| SubHub Admin | `admin@subhub.local` |

При первом запуске для демонстрационных аккаунтов генерируется общий пароль. Файл находится в `runtime/demo-password.key` либо в каталоге, заданном `-RuntimePath`. Вводить нужно содержимое файла из запущенной копии проекта. Для оплаты используйте тестовые значения `4512` и `0000` для успешного результата и отказа соответственно.

Если нужно заново открыть клиент, повторно запустите тот же `Start-SubHub.cmd`. При работающем стенде лаунчер находит готовый API и открывает клиенты с его адресом. Для штатной остановки нажмите **Ctrl+C** в основном окне лаунчера. При следующем запуске сохраняется прежняя база. Если PostgreSQL остался запущен, лаунчер сверяет путь к кластеру и при совпадении использует этот экземпляр.

## Аргументы лаунчера

| Аргумент | По умолчанию | Назначение |
|---|---|---|
| `-PostgresBin <путь>` | Автоопределение | Каталог `bin` PostgreSQL |
| `-RuntimePath <путь>` | `runtime` рядом со скриптом | Кластер, секреты, состояние запуска и журналы |
| `-ApiPath <путь>` | `publish/api/SubHub.Api.exe` | Исполняемый файл API |
| `-DesktopPath <путь>` | `publish/desktop/SubHub.Desktop.exe` | Исполняемый файл WPF |
| `-ApiPort <число>` | `5080` | Порт HTTP на `127.0.0.1` |
| `-DatabasePort <число>` | `55432` | Порт PostgreSQL на `127.0.0.1` |
| `-NoBrowser` | Выключен | Не открывать браузер |
| `-NoDesktop` | Выключен | Не открывать WPF |
| `-ReadyFile <путь>` | Не задан | После готовности записать базовый URL в файл для тестов |

Порты указываются в диапазоне 1024–65535 и должны различаться. Если порт не задан явно, при занятости лаунчер ищет свободный в диапазоне 5081–5112 для API и 15432–15463 для PostgreSQL. При явно указанном занятом порте скрипт завершится с ошибкой. Автоматический выбор учитывает адрес API при запуске WPF через переменную `SUBHUB_API_URL`.

Эта команда запускает отдельный стенд без открытия клиентов.

```powershell
.\Start-SubHub.cmd -RuntimePath '.\runtime\integration-demo' -ApiPort 5096 -DatabasePort 55456 -NoBrowser -NoDesktop
```

## Настройки и состояние

| Настройка | Значение и назначение |
|---|---|
| `ConnectionStrings__Default` | Строка подключения Npgsql. Лаунчер указывает локальный порт, базу `subhub`, роль `subhub_api` и пароль роли |
| `Jwt__Key` | Симметричный ключ длиной от 32 UTF-8 байт |
| `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpireHours` | `SubHub`, `SubHub.Clients`, 12 по умолчанию |
| `Maintenance__RunAtHour`, `Maintenance__NotifyDaysBefore` | 03:00 по Москве и окно напоминаний 3 дня по умолчанию. Допустимые значения 0–23 и 1–365 |
| `SubHub__StatePath` | Каталог состояния API, включая `data-protection` |
| `ASPNETCORE_ENVIRONMENT`, `ASPNETCORE_URLS` | Лаунчер задаёт `Production` и фактический URL на loopback |
| `SUBHUB_API_URL` | URL сервера для WPF. При запуске без лаунчера значение по умолчанию — `http://127.0.0.1:5080/` |

Остальные параметры доступны в [appsettings.json](../src/SubHub.Api/appsettings.json). В `runtime/postgres/` находятся файлы базы. `postgres.key`, `app-db.key`, `jwt.key` и `demo-password.key` содержат локальные секреты. `launcher-state.json` хранит порты, идентификатор и время запуска процесса API, а `instance.lock` координирует повторные запуски. В Git входят исходники, а `runtime`, `publish`, `bin`, `obj`, `.vs` и `*.key` исключены.

### Swagger и отладка API

В одном окне поднимите отдельный тестовый стенд с портами 5096 и 55456, как в примере выше. В другом окне укажите его каталог и выполните следующие команды.

```powershell
$runtime = (Resolve-Path '.\runtime\integration-demo').Path
$dbPassword = (Get-Content -LiteralPath (Join-Path $runtime 'app-db.key') -Raw).Trim()
$env:ConnectionStrings__Default = "Host=127.0.0.1;Port=55456;Database=subhub;Username=subhub_api;Password=$dbPassword"
$env:Jwt__Key = (Get-Content -LiteralPath (Join-Path $runtime 'jwt.key') -Raw).Trim()
$env:SubHub__StatePath = Join-Path $runtime 'debug-api'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5097'
dotnet run --project .\src\SubHub.Api --no-launch-profile
```

Откройте `http://127.0.0.1:5097/swagger/index.html`. Отладочный API подключается к той же тестовой базе, а обработка подписок сериализуется в PostgreSQL. Останавливайте оба экземпляра после работы.

## Автоматические проверки

Используйте отдельный пустой каталог тестовой базы. Скрипты создают записи и выполняют платежи и смены статусов. В первом окне из корня проекта запустите стенд.

```powershell
$testRuntime = Join-Path (Get-Location).Path ('runtime\check-' + [guid]::NewGuid().ToString('N'))
Write-Host $testRuntime
.\Start-SubHub.cmd -RuntimePath $testRuntime -ApiPort 5096 -DatabasePort 55456 -NoBrowser -NoDesktop
```

Во втором окне подставьте напечатанный путь к тестовому каталогу и фактические пути к PostgreSQL и браузеру.

```powershell
$base = 'http://127.0.0.1:5096/'
$testRuntime = Read-Host 'Абсолютный путь к каталогу тестового стенда'
$pg = 'C:\Program Files\PostgreSQL\17\bin'
$browser = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
$browserDeps = Join-Path $testRuntime 'browser-deps'
npm install --prefix $browserDeps playwright-core@1.65.2
$playwright = Join-Path $browserDeps 'node_modules\playwright-core'

node .\tests\api-smoke.mjs $base $testRuntime (Join-Path $pg 'psql.exe') 55456
node .\tests\web-smoke.mjs $base $playwright $browser $testRuntime
dotnet run --project .\tests\SubHub.Desktop.Check -c Release -- $base (Join-Path $testRuntime 'test-export.xlsx') $testRuntime
```

| Проверка | Покрытие |
|---|---|
| [API](../tests/api-smoke.mjs) | Регистрация и параллельные запросы, поиск, оплата, дубли, права, отмена, обслуживание подписок, администрация каталога, блокировка, отчёты и аудит |
| [Браузер](../tests/web-smoke.mjs) | Ширина 375 px, поиск и фокус, роли при входе, регистрация, имитация оплаты и отказа, кабинет, уведомления и ошибки JavaScript |
| [WPF](../tests/SubHub.Desktop.Check) | Вход администратора, загрузка шести экранов через API, выбор и редактирование тарифа, создание сервиса под поисковым фильтром, ввод цены, экспорт XLSX |

После выполнения остановите тестовый стенд через **Ctrl+C**. Для ручной проверки используйте [перечень сценариев](../tests/test-cases.md).

## Диагностика

| Симптом | Где посмотреть и что проверить |
|---|---|
| `PostgreSQL bin directory` / `PostgreSQL ... is required` | Проверьте путь к `bin`, где находится `postgres.exe`, и задайте `-PostgresBin` |
| `PostgreSQL stopped` или повторный запуск не удаётся | Прочитайте последние строки `runtime/postgres.log` и при необходимости `postgres.out.log`. Проверьте выбранный порт, владельца кластера и соответствие версии PostgreSQL. Используйте то же значение `-RuntimePath`, чтобы сохранить прежние данные |
| `Cannot reserve TCP port` | Узнайте, какой порт указан в ошибке. Для обычного запуска уберите явный параметр порта или выберите два свободных и разных порта для API и базы |
| `API stopped` / `API did not become ready` | Посмотрите `api.log` и `api.err.log`. При повторном старте могут использоваться файлы `api-<дата>.log` и `api-<дата>.err.log`. Проверьте строку подключения, секреты, доступность PostgreSQL и схему |
| Клиенты смотрят на другой адрес | Возьмите адрес из консоли. Откройте клиенты через лаунчер, чтобы WPF получил актуальный `SUBHUB_API_URL` |
| Ошибка входа с демонстрационным логином | Возьмите пароль из каталога запущенного стенда. Для браузера нужен клиентский аккаунт, для WPF — административный |
| После создания сервиса недоступна кнопка «Изменить тариф» | Выберите сервис, создайте первый тариф через **«+ Тариф»** и сохраните его. Редактирование работает по выбранной строке |
| `Incomplete PostgreSQL cluster` | Сохраните текущий `runtime` и проверьте наличие резервной копии. Отдельный пустой `RuntimePath` поднимет демонстрационный стенд, а рабочие данные останутся в исходном каталоге |

В журнале ошибки ищите причину, а не только последний статус процесса. Например, `FATAL: ... address already in use` указывает на конфликт адреса или порта. Восстанавливайте кластер и секреты вместе. Менять значения отдельного `*.key` для исправления входа или порта не требуется.

## Резервирование и обновление

1. Остановите стенд штатно и убедитесь, что его процессы завершены. После этого скопируйте весь `runtime` в защищённое место. Такой снимок хранит кластер вместе с ролями, ключами и демонстрационным паролем.
2. Для восстановления используйте копию каталога по новому пути и запустите её через `-RuntimePath` со свободными портами. Для физической копии кластера используйте ту же основную версию PostgreSQL. Проверьте вход, каталог и историю. Затем переключите рабочий запуск на восстановленный путь.
3. При обновлении исходников сначала сделайте резервную копию, затем пересоберите и опубликуйте API и WPF как в разделе сборки. При изменении SQL отдельно подготовьте миграцию и проверьте её на копии базы. Лаунчер применяет скрипты для новой схемы, а существующую схему автоматически не обновляет.

Для запуска вне loopback подготовьте отдельное окружение, HTTPS, учётные записи без демоданных, защищённое хранение секретов и операционное резервное копирование. Настройка внешнего размещения не входит в обычный запуск SubHub.
