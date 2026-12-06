-- name: SetNickname
-- param: @nickname varchar(50)
-- param: @id int
UPDATE accounts SET nickname = @nickname WHERE id = @id;
