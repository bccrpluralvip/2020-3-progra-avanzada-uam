ROLLBACK;
BEGIN;

DO $$
DECLARE
    sport_type text;
BEGIN
    -- Reuse the type declared by the existing matches.sport column.
    SELECT pg_catalog.format_type(a.atttypid, a.atttypmod)
    INTO STRICT sport_type
    FROM pg_catalog.pg_attribute AS a
    WHERE a.attrelid = 'user_25.matches'::regclass
      AND a.attname = 'sport'
      AND NOT a.attisdropped;

    EXECUTE pg_catalog.format($ddl$
        CREATE TABLE IF NOT EXISTS user_25.sports_json_values (
            sport %s NOT NULL,
            json_stat text NOT NULL,
            display_json_stat text NOT NULL,
            PRIMARY KEY (sport, json_stat)
        )
    $ddl$, sport_type);
END;
$$;


-- CREATE TABLE IF NOT EXISTS sports_json_values (
--     sport matches.sport NOT NULL,
--     json_stat text NOT NULL,
--     display_json_stat text NOT NULL,
--     PRIMARY KEY (sport, json_stat)
-- );

-- Support refreshes over a small date range of match history.
CREATE INDEX IF NOT EXISTS matches_played_at_idx ON matches (played_at);

-- The start is inclusive and the end is exclusive.
CREATE OR REPLACE PROCEDURE refresh_sports_json_values(
    p_from timestamptz,
    p_to timestamptz
)
LANGUAGE plpgsql
AS $$
BEGIN
    IF p_from IS NULL OR p_to IS NULL OR p_from >= p_to THEN
        RAISE EXCEPTION 'Supply a start timestamp earlier than the end timestamp'
            USING ERRCODE = '22023';
    END IF;

    -- Each top-level key names a stat. Nested fields hold its values.
    WITH stat_keys AS (
        SELECT DISTINCT m.sport, s.json_stat
        FROM matches AS m
        CROSS JOIN LATERAL jsonb_object_keys(
            CASE WHEN jsonb_typeof(m.stats_json) = 'object' THEN m.stats_json
                 ELSE '{}'::jsonb
            END
        ) AS s(json_stat)
        WHERE m.played_at >= p_from
          AND m.played_at < p_to
    )
    INSERT INTO sports_json_values (sport, json_stat, display_json_stat)
    SELECT sport, json_stat, json_stat
    FROM stat_keys
    ORDER BY sport, json_stat
    ON CONFLICT (sport, json_stat) DO NOTHING;
END;
$$;

COMMIT;