-- Frontdoor database roles. Run once per environment by an administrator, connected to the
-- frontdoor database. Locally, Docker runs it on first start; the tests run it on every run.
-- Passwords are not set here: they come from the secret store (ALTER ROLE ... PASSWORD).

-- Owns the tables. Used only by the deploy pipeline, to apply migrations.
CREATE ROLE frontdoor_migrator LOGIN;

-- What the API and workers connect as. Reads and writes rows; can't change tables.
CREATE ROLE frontdoor_app LOGIN;

GRANT CONNECT ON DATABASE frontdoor TO frontdoor_migrator, frontdoor_app;
GRANT USAGE, CREATE ON SCHEMA public TO frontdoor_migrator;
GRANT USAGE ON SCHEMA public TO frontdoor_app;

-- Every table the migrator creates is readable and writable by the app, but not deletable:
-- submissions are history and are never removed by the app.
-- OPEN QUESTION: the outbox table will need DELETE (or a sent flag) once it exists.
ALTER DEFAULT PRIVILEGES FOR ROLE frontdoor_migrator IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE ON TABLES TO frontdoor_app;
ALTER DEFAULT PRIVILEGES FOR ROLE frontdoor_migrator IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO frontdoor_app;
