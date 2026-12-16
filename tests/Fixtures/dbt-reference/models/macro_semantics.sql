{% macro greet(name, punctuation='!') %}Hello {{ name }}{{ punctuation }}{% endmacro %}
{% macro panel() %}<{{ caller() }}>{% endmacro %}
select '{{ greet('Ada') }}|{{ greet(name='Lin', punctuation='?') }}|{% call panel() %}content{% endcall %}' as macro_value
