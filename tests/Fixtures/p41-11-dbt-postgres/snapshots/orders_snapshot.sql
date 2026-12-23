{% snapshot orders_snapshot %}
{{ config(target_schema=target.schema, unique_key='id', strategy='timestamp', updated_at='updated_at') }}
select id, TIMESTAMPTZ '2026-12-23 00:00:00+00' as updated_at from {{ ref('orders') }}
{% endsnapshot %}
