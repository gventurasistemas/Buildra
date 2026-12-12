SELECT COUNT_BIG(*) AS order_count
FROM {{ ref('stg_orders') }}
