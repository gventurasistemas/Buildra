select '{{ ' Hello ' | trim | lower | upper }}:{{ range(3) | join('-') }}' as filter_value
