-- name: AddAccount
-- param: @name varchar(100)
-- param: @country char(2)
INSERT INTO accounts (name, country) VALUES (@name, @country);
