-- name: GetAccount
-- param: @id int
-- param: @name varchar(100)
SELECT id, name FROM accounts WHERE id = @id AND name = @name;
