-- The queries of the shipments, at the default output, repository, whose methods run on a connection that
-- ShipmentRepository borrows.  The header's open-connection=off makes each throw when that connection is not open, so
-- that the code that gave it is the only code that opens it.
-- generator: open-connection=off

-- name: ListUnshippedOrders
-- summary: The orders that have not shipped, in the order of their ids.
SELECT
    id,
    user_id
FROM orders
WHERE shipped_on IS NULL
ORDER BY id;
