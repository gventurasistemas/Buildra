{% snapshot orders_snapshot %}
{{ config(target_schema=target.schema, unique_key='id', strategy='check', check_cols=['id']) }}
select id, id as updated_at from {{ ref('orders') }}
{% endsnapshot %}
