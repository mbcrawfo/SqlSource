-- name: FindAccountsById
SELECT id, name FROM accounts WHERE (@id IS NULL OR id = @id);
