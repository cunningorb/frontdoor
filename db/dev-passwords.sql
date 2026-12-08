-- DEV ONLY: fixed passwords for the local Docker database. Never used outside a laptop.
ALTER ROLE frontdoor_migrator PASSWORD 'dev-only';
ALTER ROLE frontdoor_app PASSWORD 'dev-only';
