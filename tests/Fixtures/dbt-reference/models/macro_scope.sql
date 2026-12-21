{% set value = 'outer' %}{% macro change(value) %}{% set value = 'inner' %}{{ value }}{% endmacro %}
select '{{ change('arg') }}:{{ value }}' as scope_value
