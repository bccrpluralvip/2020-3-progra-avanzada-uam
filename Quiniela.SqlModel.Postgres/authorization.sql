BEGIN;

CREATE TABLE IF NOT EXISTS user_25.auth_profiles (
    profile_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    provider text NOT NULL,
    subject text NOT NULL,
    display_name text,
    email text,
    CONSTRAINT auth_profiles_provider_subject_key UNIQUE (provider, subject)
);

CREATE TABLE IF NOT EXISTS user_25.auth_roles (
    role_name text PRIMARY KEY
);

INSERT INTO user_25.auth_roles (role_name)
VALUES ('Visitor'), ('User'), ('Admin'), ('Quinieler')
ON CONFLICT DO NOTHING;

CREATE TABLE IF NOT EXISTS user_25.auth_profile_roles (
    profile_id bigint NOT NULL REFERENCES user_25.auth_profiles (profile_id) ON DELETE CASCADE,
    role_name text NOT NULL REFERENCES user_25.auth_roles (role_name),
    PRIMARY KEY (profile_id, role_name)
);

ALTER TABLE user_25.auth_profiles ADD COLUMN IF NOT EXISTS forecast_user_id integer
    UNIQUE REFERENCES user_25.users (user_id) ON DELETE SET NULL;

COMMIT;
