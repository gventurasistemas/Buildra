SELECT id, customer_id, ordered_at, amount
FROM {{ source('raw', 'orders') }}
