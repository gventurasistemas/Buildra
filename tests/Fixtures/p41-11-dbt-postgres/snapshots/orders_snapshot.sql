{% snapshot orders_snapshot %}
{{ config(unique_key='id', strategy='check', check_cols=['id']) }}
select id, id as updated_at from {{ ref('orders') }}
{% endsnapshot %}
