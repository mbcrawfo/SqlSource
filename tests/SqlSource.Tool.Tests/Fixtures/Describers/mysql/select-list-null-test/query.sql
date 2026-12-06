-- name: ListAccounts
-- param: @ids int
SELECT id, name FROM accounts WHERE (@ids IS NULL OR id IN @ids);
