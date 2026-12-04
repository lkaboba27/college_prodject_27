CREATE TYPE subscription_status AS ENUM ('active', 'paused', 'expired', 'cancelled');
CREATE TYPE payment_status AS ENUM ('pending', 'success', 'failed', 'refunded');

CREATE TABLE roles (
    role_id SERIAL PRIMARY KEY,
    name    VARCHAR(30) NOT NULL UNIQUE
);

CREATE TABLE users (
    user_id       SERIAL PRIMARY KEY,
    role_id       INT NOT NULL REFERENCES roles(role_id),
    email         VARCHAR(255) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    full_name     VARCHAR(150) COLLATE "und-x-icu" NOT NULL,
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    is_blocked    BOOLEAN NOT NULL DEFAULT FALSE
);

CREATE TABLE categories (
    category_id SERIAL PRIMARY KEY,
    name        VARCHAR(100) COLLATE "und-x-icu" NOT NULL UNIQUE
);

CREATE TABLE services (
    service_id  SERIAL PRIMARY KEY,
    category_id INT NOT NULL REFERENCES categories(category_id),
    name        VARCHAR(150) COLLATE "und-x-icu" NOT NULL,
    description TEXT,
    website_url VARCHAR(255),
    logo_url    VARCHAR(255),
    color       VARCHAR(7) NOT NULL DEFAULT '#4f46e5',   -- цвет плашки в каталоге (как в макете)
    is_active   BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE plans (
    plan_id     SERIAL PRIMARY KEY,
    service_id  INT NOT NULL REFERENCES services(service_id) ON DELETE CASCADE,
    name        VARCHAR(100) NOT NULL,
    price       NUMERIC(10,2) NOT NULL CHECK (price >= 0),
    period_days INT NOT NULL CHECK (period_days > 0),
    features    TEXT,
    is_popular  BOOLEAN NOT NULL DEFAULT FALSE,          -- бейдж «Популярный»
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    UNIQUE (service_id, name)
);

CREATE TABLE subscriptions (
    subscription_id SERIAL PRIMARY KEY,
    user_id      INT NOT NULL REFERENCES users(user_id),
    plan_id      INT NOT NULL REFERENCES plans(plan_id),
    status       subscription_status NOT NULL DEFAULT 'active',
    start_date   DATE NOT NULL DEFAULT CURRENT_DATE,
    end_date     DATE NOT NULL,
    auto_renew   BOOLEAN NOT NULL DEFAULT TRUE,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    cancelled_at TIMESTAMPTZ,
    paused_by_block BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT chk_dates CHECK (end_date > start_date)
);

CREATE TABLE payments (
    payment_id      SERIAL PRIMARY KEY,
    subscription_id INT NOT NULL REFERENCES subscriptions(subscription_id),
    amount          NUMERIC(10,2) NOT NULL CHECK (amount >= 0),
    paid_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    status          payment_status NOT NULL DEFAULT 'success',
    method          VARCHAR(30) NOT NULL DEFAULT 'card',
    card_last4      VARCHAR(4)
);

CREATE TABLE notifications (
    notification_id SERIAL PRIMARY KEY,
    user_id         INT NOT NULL REFERENCES users(user_id),
    subscription_id INT REFERENCES subscriptions(subscription_id),
    message         TEXT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    expiry_for      DATE,
    is_read         BOOLEAN NOT NULL DEFAULT FALSE
);

CREATE TABLE audit_log (
    log_id     SERIAL PRIMARY KEY,
    admin_id   INT NOT NULL REFERENCES users(user_id),
    action     VARCHAR(100) NOT NULL,
    entity     VARCHAR(50) NOT NULL,
    entity_id  INT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX idx_subscriptions_user   ON subscriptions(user_id);
CREATE INDEX idx_subscriptions_status ON subscriptions(status, end_date);
CREATE INDEX idx_payments_paid_at     ON payments(paid_at);
CREATE INDEX idx_payments_subscription ON payments(subscription_id);
CREATE UNIQUE INDEX uq_notification_expiry ON notifications(subscription_id, expiry_for);
CREATE INDEX idx_services_category    ON services(category_id);
