{% snapshot orders_snapshot %}
{{ config(target_schema=target.schema, unique_key='id', strategy='timestamp', updated_at='updated_at') }}
select id, updated_at from {{ ref('orders') }}
{% endsnapshot %}
