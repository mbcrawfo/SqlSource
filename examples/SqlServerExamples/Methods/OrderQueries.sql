-- The queries of the orders, at the folder's output, methods, whose markers put their methods on the class rather than
-- in an extension class.  ListOrdersOfUser, FindOrder, ListOrdersByStatuses and ShipOrder are public static methods of
-- OrderQueries, which take the connection first, and CountOrderLines is a method of the class's private nested class
-- Sql, the default of a nested class, which only OrderQueries' own code calls.  ListOrdersByStatuses filters by a list:
-- @statuses, written after IN with no parentheses, is an IEnumerable<string>? of its input model, and a null list
-- leaves every order in.  The generator parameter of the header applies to every query of the file, and FindOrder
-- and ShipOrder each add another to it.  ShipOrder's, open-connection=off, makes its method throw when the connection
-- is not open, in place of opening it.
-- generator: async-method-suffix

-- name: ListOrdersOfUser -> many
-- summary: The orders of one user, newest first.
-- member-location: class
-- visibility: public
SELECT
    id,
    placed_at,
    shipped_on
FROM orders
WHERE user_id = @userId
ORDER BY placed_at DESC;

-- name: FindOrder -> one-optional
-- summary: One order, or null.
-- generator: sort-output
-- member-location: class
-- visibility: public
SELECT
    id,
    user_id,
    placed_at,
    shipped_on
FROM orders
WHERE id = @orderId;

-- name: CountOrderLines -> one
-- summary: The number of lines of one order.
-- member-location: nested-class
SELECT COUNT(*) AS line_count
FROM order_lines
WHERE order_id = @orderId;

-- name: ListOrdersByStatuses -> many
-- summary: The orders in any of the given statuses, or every order when the list is null, newest first.
-- member-location: class
-- visibility: public
SELECT
    id,
    status,
    placed_at
FROM orders
WHERE (@statuses IS NULL OR status IN @statuses)
ORDER BY placed_at DESC;

-- name: ShipOrder -> rowcount
-- summary: Ships an order that has not shipped.
-- rowcount: the method returns 1 when it ships the order, and 0 when the order has shipped or does not exist.
-- generator: open-connection=off
-- member-location: class
-- visibility: public
UPDATE orders
SET
    status = 'shipped',
    shipped_on = CAST(SYSUTCDATETIME() AS date)
WHERE id = @orderId AND shipped_on IS NULL;
