-- Refresh sports JSON values for the last 6 months
call user_25.refresh_sports_json_values(now() - interval '12 months', now());
