\getenv app_password SUBHUB_DB_APP_PASSWORD
CREATE ROLE subhub_api LOGIN PASSWORD :'app_password';
GRANT CONNECT ON DATABASE subhub TO subhub_api;
GRANT USAGE ON SCHEMA public TO subhub_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO subhub_api;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO subhub_api;
GRANT EXECUTE ON FUNCTION subhub_today(), process_expired_subscriptions(), create_expiry_notifications(integer) TO subhub_api;
