-- name: FindAccountsByName
-- param: @name varchar(100)
SELECT id FROM accounts WHERE name = @name OR nickname = @name;
