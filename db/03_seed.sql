-- Демонстрационные данные для новой локальной БД.
\getenv demo_password SUBHUB_DEMO_PASSWORD
CREATE EXTENSION IF NOT EXISTS pgcrypto;

INSERT INTO roles (name) VALUES ('admin'), ('user');
INSERT INTO categories (name) VALUES ('Видео'), ('Музыка'), ('Облачные хранилища'), ('ПО'), ('Игры'), ('Здоровье');

INSERT INTO services (category_id, name, description, color) VALUES
(1, 'КиноСтрим',  'Фильмы и сериалы в HD и 4K, до 4 экранов', '#e5484d'),
(2, 'МузМир',     'Музыка без рекламы, офлайн-режим', '#30a46c'),
(3, 'ОблакоДиск', 'Хранение файлов от 100 ГБ до 1 ТБ', '#0090ff'),
(4, 'КодСтудия',  'IDE для разработчиков, все языки, AI-подсказки', '#8e4ec6'),
(5, 'ГеймПасс',   'Каталог из 300+ игр по подписке', '#f76b15'),
(4, 'ЗаметкиPro', 'Синхронизация заметок и задач', '#12a594'),
(6, 'ФитнесДом',  'Тренировки и планы питания', '#d6409f'),
(4, 'VPN Secure', 'Защищённое соединение, 40 стран', '#6e56cf');

INSERT INTO plans (service_id, name, price, period_days, features, is_popular) VALUES
(1, 'Базовый',  299, 30,  '1 экран;Качество HD;Без рекламы', false),
(1, 'Семейный', 599, 30,  '4 экрана;Качество 4K;Детский профиль', true),
(1, 'Годовой',  2990, 365,'4 экрана, 4K;Экономия 17%;Приоритетная поддержка', false),
(2, 'Стандарт', 199, 30,  'Без рекламы;Офлайн-режим', true),
(3, '100 ГБ',   149, 30,  '100 ГБ', false),
(3, '1 ТБ',     699, 30,  '1 ТБ;Общий доступ', true),
(4, 'Pro',      990, 30,  'Все языки;AI-подсказки', true),
(5, 'Ultimate', 799, 30,  '300+ игр;Облачные сохранения', true),
(6, 'Личный',   129, 30,  'Безлимит заметок', true),
(7, 'Старт',    349, 30,  '50 тренировок', true),
(8, 'Базовый',  249, 30,  '40 стран;5 устройств', true);

INSERT INTO users (role_id, email, password_hash, full_name) VALUES
(1, 'admin@subhub.local', crypt(:'demo_password', gen_salt('bf', 11)), 'Администратор системы'),
(2, 'ivanov@subhub.test', crypt(:'demo_password', gen_salt('bf', 11)), 'Иванов Иван'),
(2, 'petrova@subhub.test', crypt(:'demo_password', gen_salt('bf', 11)), 'Петрова Анна'),
(2, 'sidorov@subhub.test', crypt(:'demo_password', gen_salt('bf', 11)), 'Сидоров Пётр');

INSERT INTO subscriptions (user_id, plan_id, start_date, auto_renew) VALUES
(2, 2, subhub_today() - 25, TRUE),
(2, 5, subhub_today() - 6,  FALSE),
(2, 4, subhub_today() - 14, TRUE),
(3, 2, subhub_today() - 28, TRUE),
(4, 8, subhub_today() - 2,  TRUE);

INSERT INTO payments (subscription_id, amount, paid_at, card_last4)
SELECT s.subscription_id, p.price,
       (s.start_date + TIME '12:00') AT TIME ZONE 'Europe/Moscow', '4512'
FROM subscriptions s JOIN plans p ON p.plan_id = s.plan_id;

-- истёкшая и отменённая для блока «История»
INSERT INTO subscriptions (user_id, plan_id, status, start_date, end_date, auto_renew)
VALUES (2, 7, 'expired', subhub_today() - 70, subhub_today() - 40, FALSE),
       (2, 8, 'cancelled', subhub_today() - 50, subhub_today() - 20, FALSE);
