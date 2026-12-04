CREATE OR REPLACE FUNCTION subhub_today() RETURNS DATE LANGUAGE sql STABLE AS $$
    SELECT (now() AT TIME ZONE 'Europe/Moscow')::date;
$$;

ALTER TABLE subscriptions ALTER COLUMN start_date SET DEFAULT subhub_today();

-- расчёт end_date при вставке
CREATE OR REPLACE FUNCTION set_subscription_end_date() RETURNS TRIGGER AS $$
BEGIN
    IF NEW.end_date IS NULL THEN
        SELECT NEW.start_date + p.period_days INTO NEW.end_date FROM plans p WHERE p.plan_id = NEW.plan_id;
    END IF;
    RETURN NEW;
END; $$ LANGUAGE plpgsql;

CREATE TRIGGER trg_sub_end_date BEFORE INSERT ON subscriptions
FOR EACH ROW EXECUTE FUNCTION set_subscription_end_date();

-- одна активная подписка на тариф
CREATE UNIQUE INDEX uq_active_sub_per_plan ON subscriptions(user_id, plan_id) WHERE status = 'active';

-- планировщик: продление и истечение
CREATE OR REPLACE FUNCTION process_expired_subscriptions()
RETURNS TABLE (expired_count INT, renewed_count INT) AS $$
DECLARE v_expired INT := 0; v_renewed INT := 0;
BEGIN
    PERFORM pg_advisory_xact_lock(7510021);
    WITH renewed AS (
        UPDATE subscriptions s
        SET start_date = subhub_today(), end_date = subhub_today() + p.period_days
        FROM plans p JOIN services sv ON sv.service_id = p.service_id, users u
        WHERE s.plan_id = p.plan_id AND s.user_id = u.user_id AND NOT u.is_blocked
          AND p.is_active AND sv.is_active AND s.status = 'active'
          AND s.auto_renew AND s.end_date <= subhub_today()
        RETURNING s.subscription_id, p.price
    )
    INSERT INTO payments (subscription_id, amount) SELECT subscription_id, price FROM renewed;
    GET DIAGNOSTICS v_renewed = ROW_COUNT;

    UPDATE subscriptions SET status = 'expired', auto_renew = false
    WHERE status = 'active' AND end_date <= subhub_today();
    GET DIAGNOSTICS v_expired = ROW_COUNT;

    RETURN QUERY SELECT v_expired, v_renewed;
END; $$ LANGUAGE plpgsql;

-- уведомления за N дней
CREATE OR REPLACE FUNCTION create_expiry_notifications(days_before INT DEFAULT 3) RETURNS INT AS $$
DECLARE v_count INT;
BEGIN
    INSERT INTO notifications (user_id, subscription_id, expiry_for, message)
    SELECT s.user_id, s.subscription_id,
           s.end_date,
           format('Подписка «%s · %s» заканчивается %s', sv.name, p.name, to_char(s.end_date, 'DD.MM.YYYY'))
    FROM subscriptions s
    JOIN plans p ON p.plan_id = s.plan_id
    JOIN services sv ON sv.service_id = p.service_id
    WHERE s.status = 'active' AND s.end_date > subhub_today()
      AND s.end_date <= subhub_today() + days_before
    ON CONFLICT (subscription_id, expiry_for) DO NOTHING;
    GET DIAGNOSTICS v_count = ROW_COUNT;
    RETURN v_count;
END; $$ LANGUAGE plpgsql;

-- представления для WPF-отчётов
CREATE OR REPLACE VIEW v_user_subscriptions AS
SELECT s.subscription_id, u.user_id, u.full_name, u.email,
       sv.service_id, sv.name AS service_name, sv.color, p.plan_id, p.name AS plan_name, p.price, p.period_days,
       s.status::text AS status, s.start_date, s.end_date, s.auto_renew
FROM subscriptions s
JOIN users u ON u.user_id = s.user_id
JOIN plans p ON p.plan_id = s.plan_id
JOIN services sv ON sv.service_id = p.service_id;

CREATE OR REPLACE VIEW v_revenue_by_month AS
SELECT date_trunc('month', paid_at AT TIME ZONE 'Europe/Moscow')::date AS month, SUM(amount) AS revenue, COUNT(*) AS payments_count
FROM payments WHERE status = 'success' GROUP BY 1 ORDER BY 1;

CREATE OR REPLACE VIEW v_top_services AS
SELECT sv.service_id, sv.name, sv.color,
       COUNT(DISTINCT s.subscription_id) FILTER (WHERE s.status = 'active') AS active_subs,
       COALESCE(SUM(pm.amount) FILTER (WHERE pm.status = 'success'), 0) AS total_revenue
FROM services sv
LEFT JOIN plans p ON p.service_id = sv.service_id
LEFT JOIN subscriptions s ON s.plan_id = p.plan_id
LEFT JOIN payments pm ON pm.subscription_id = s.subscription_id
GROUP BY sv.service_id, sv.name, sv.color
ORDER BY active_subs DESC, sv.name, sv.service_id;
