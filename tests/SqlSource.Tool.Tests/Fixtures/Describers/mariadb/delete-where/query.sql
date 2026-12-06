-- name: DeleteAccount
-- param: @id int
DELETE FROM accounts WHERE id = @id;
