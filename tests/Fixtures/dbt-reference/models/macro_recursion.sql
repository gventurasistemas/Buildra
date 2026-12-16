{% macro countdown(value) %}{% if value == 0 %}end{% else %}{{ countdown(value - 1) }}{% endif %}{% endmacro %}
select '{{ countdown(3) }}' as recursion_value
