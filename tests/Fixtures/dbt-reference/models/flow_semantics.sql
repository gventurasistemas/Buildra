select '{% for item in '12' %}{{ item }}{% else %}empty{% endfor %}:{{ false and missing }}:{{ true or missing }}' as flow_value
