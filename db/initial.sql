CREATE TABLE IF NOT EXISTS __ef_migrations_history (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;
CREATE TABLE submissions (
    id uuid NOT NULL,
    title character varying(200) NOT NULL,
    submitter_id character varying(320) NOT NULL,
    owning_team character varying(100) NOT NULL,
    status character varying(32) NOT NULL,
    current_commit character varying(64) NOT NULL,
    approved_commit character varying(64),
    approved_by character varying(320),
    pending_sign_off character varying(2000),
    CONSTRAINT pk_submissions PRIMARY KEY (id)
);

CREATE INDEX ix_submissions_owning_team_status ON submissions (owning_team, status);

CREATE INDEX ix_submissions_submitter_id ON submissions (submitter_id);

INSERT INTO __ef_migrations_history (migration_id, product_version)
VALUES ('20261208153602_Initial', '10.0.15');

COMMIT;

