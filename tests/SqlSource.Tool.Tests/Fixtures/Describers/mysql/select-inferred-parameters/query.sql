-- name: GetAccountUndeclared
SELECT id, name FROM accounts WHERE id = @id AND name = @name;
