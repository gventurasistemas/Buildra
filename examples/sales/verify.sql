-- Expected rows: (101, 150.00), (102, 200.00); order_count = 3.
SELECT customer_id,total FROM buildra_analytics.revenue ORDER BY customer_id;
SELECT order_count FROM buildra_analytics.order_count;
