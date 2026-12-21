# P41.29 — Docker e implantação

Há um Dockerfile non-root parametrizado e `docker-compose.yml` com PostgreSQL 17, API, Worker, Scheduler e Angular/Nginx, volume persistente e healthchecks/dependências. Os hosts Worker e Scheduler agora têm entrypoints executáveis, o bundle Angular compila (260,74 kB inicial) e `docker compose config --quiet` passa com senha fornecida por ambiente.

Smoke test Docker concluído em 15/12/2026: build das quatro imagens, PostgreSQL healthy, API `/health/live`/`/health/ready` HTTP 200, Web `/health` HTTP 200, reinício de API/Worker/Scheduler/Web e novos HTTP 200. Memória observada: API 40,21 MiB, Scheduler 4,72 MiB, Web 11,38 MiB, PostgreSQL 43,13 MiB. A execução de projeto ELT físico depende de credenciais de adapter além do PostgreSQL de metadados.
