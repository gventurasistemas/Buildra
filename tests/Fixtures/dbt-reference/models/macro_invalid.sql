{% macro only(value) %}{{ value }}{% endmacro %}
select '{{ only(other='x') }}' as invalid_value
